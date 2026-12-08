using Microsoft.EntityFrameworkCore;
using RhAuditoria.Api.Dados;

namespace RhAuditoria.Api.Dominio;

public sealed record NovaSolicitacao(DateOnly Data, int Minutos, string Motivo);

/// <summary>
/// Fluxo de aprovação entre perfis:
///  - colaborador abre (só para si mesmo) e pode cancelar enquanto estiver pendente;
///  - só o GESTOR IMEDIATO do funcionário aprova ou reprova (reprovação exige motivo);
///  - ninguém decide a própria solicitação (segregação de funções), nem um gestor sendo também o solicitante;
///  - depois de decidida, não muda mais.
/// Quem fez cada passo e quando fica nos campos da solicitação E na trilha de auditoria.
/// </summary>
public sealed class SolicitacoesService(RhDbContext db, TimeProvider relogio)
{
    public const int LimiteMinutosPorDia = 12 * 60;
    public const int TamanhoMinimoMotivo = 10;

    public async Task<SolicitacaoAjusteHoras> CriarAsync(Usuario solicitante, NovaSolicitacao dados, CancellationToken ct = default)
    {
        if (solicitante.FuncionarioId is not int funcionarioId)
            throw new RegraNegocioException("Usuário sem funcionário vinculado não abre solicitação.");

        if (dados.Minutos == 0 || Math.Abs(dados.Minutos) > LimiteMinutosPorDia)
            throw new RegraNegocioException($"Informe entre 1 e {LimiteMinutosPorDia} minutos (positivo lança, negativo desconta).");

        var hoje = DateOnly.FromDateTime(relogio.GetLocalNow().DateTime);
        if (dados.Data > hoje)
            throw new RegraNegocioException("Não dá para ajustar horas de um dia que ainda não aconteceu.");

        if (string.IsNullOrWhiteSpace(dados.Motivo) || dados.Motivo.Trim().Length < TamanhoMinimoMotivo)
            throw new RegraNegocioException($"Descreva o motivo com pelo menos {TamanhoMinimoMotivo} caracteres.");

        var jaTemPendente = await db.Solicitacoes.AnyAsync(s =>
            s.FuncionarioId == funcionarioId && s.Data == dados.Data && s.Status == StatusSolicitacao.Pendente, ct);
        if (jaTemPendente)
            throw new RegraNegocioException("Já existe uma solicitação pendente para este dia. Cancele-a ou aguarde a decisão.");

        var solicitacao = new SolicitacaoAjusteHoras
        {
            FuncionarioId = funcionarioId,
            Data = dados.Data,
            Minutos = dados.Minutos,
            Motivo = dados.Motivo.Trim(),
            SolicitanteId = solicitante.Id,
            CriadaEmUtc = relogio.GetUtcNow().UtcDateTime
        };
        db.Solicitacoes.Add(solicitacao);
        await db.SaveChangesAsync(ct);
        return solicitacao;
    }

    public Task<SolicitacaoAjusteHoras> AprovarAsync(Usuario gestor, int id, CancellationToken ct = default) =>
        DecidirAsync(gestor, id, StatusSolicitacao.Aprovada, motivo: null, ct);

    public Task<SolicitacaoAjusteHoras> ReprovarAsync(Usuario gestor, int id, string? motivo, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(motivo) || motivo.Trim().Length < TamanhoMinimoMotivo)
            throw new RegraNegocioException($"Para reprovar, explique o motivo (pelo menos {TamanhoMinimoMotivo} caracteres).");

        return DecidirAsync(gestor, id, StatusSolicitacao.Reprovada, motivo.Trim(), ct);
    }

    public async Task<SolicitacaoAjusteHoras> CancelarAsync(Usuario solicitante, int id, CancellationToken ct = default)
    {
        var solicitacao = await db.Solicitacoes.FindAsync([id], ct)
            ?? throw new NaoEncontradoException("Solicitação não encontrada.");

        if (solicitacao.SolicitanteId != solicitante.Id)
            throw new AcessoNegadoException("Só quem abriu a solicitação pode cancelá-la.");

        GarantirPendente(solicitacao);
        solicitacao.Status = StatusSolicitacao.Cancelada;
        solicitacao.DecisorId = solicitante.Id;
        solicitacao.DecididaEmUtc = relogio.GetUtcNow().UtcDateTime;
        await SalvarDecisaoAsync(ct);
        return solicitacao;
    }

    /// <summary>Colaborador vê as próprias; gestor vê as próprias e as da equipe direta.</summary>
    public Task<List<SolicitacaoAjusteHoras>> ListarAsync(Usuario usuario, CancellationToken ct = default)
    {
        var consulta = db.Solicitacoes.AsNoTracking().Include(s => s.Funcionario).AsQueryable();

        consulta = usuario.Perfil == Perfil.Gestor
            ? consulta.Where(s => s.FuncionarioId == usuario.FuncionarioId || s.Funcionario!.GestorId == usuario.FuncionarioId)
            : consulta.Where(s => s.FuncionarioId == usuario.FuncionarioId);

        return consulta.OrderByDescending(s => s.Data).ThenByDescending(s => s.Id).ToListAsync(ct);
    }

    private async Task<SolicitacaoAjusteHoras> DecidirAsync(Usuario gestor, int id, StatusSolicitacao decisao, string? motivo, CancellationToken ct)
    {
        if (gestor.Perfil != Perfil.Gestor)
            throw new AcessoNegadoException("Só gestores aprovam ou reprovam solicitações.");

        var solicitacao = await db.Solicitacoes.FindAsync([id], ct)
            ?? throw new NaoEncontradoException("Solicitação não encontrada.");
        await db.Entry(solicitacao).Reference(s => s.Funcionario).LoadAsync(ct);

        if (solicitacao.SolicitanteId == gestor.Id || solicitacao.FuncionarioId == gestor.FuncionarioId)
            throw new AcessoNegadoException("Ninguém decide a própria solicitação: ela vai para o seu gestor imediato.");

        if (solicitacao.Funcionario!.GestorId != gestor.FuncionarioId)
            throw new AcessoNegadoException("Só o gestor imediato do funcionário decide esta solicitação.");

        GarantirPendente(solicitacao);
        solicitacao.Status = decisao;
        solicitacao.DecisorId = gestor.Id;
        solicitacao.DecididaEmUtc = relogio.GetUtcNow().UtcDateTime;
        solicitacao.MotivoDecisao = motivo;
        await SalvarDecisaoAsync(ct);
        return solicitacao;
    }

    private static void GarantirPendente(SolicitacaoAjusteHoras solicitacao)
    {
        if (solicitacao.Status != StatusSolicitacao.Pendente)
            throw new RegraNegocioException($"A solicitação já está {solicitacao.Status.ToString().ToLowerInvariant()} e não pode mais mudar.");
    }

    private async Task SalvarDecisaoAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflitoException("Outra pessoa decidiu esta solicitação agora há pouco. Atualize a tela.");
        }
    }
}
