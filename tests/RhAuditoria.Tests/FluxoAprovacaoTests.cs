using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RhAuditoria.Api.Auditoria;
using RhAuditoria.Api.Dominio;

namespace RhAuditoria.Tests;

public class FluxoAprovacaoTests
{
    private static readonly DateOnly Ontem = DateOnly.FromDateTime(DateTime.Today.AddDays(-1));
    private static readonly NovaSolicitacao HoraExtra = new(Ontem, 90, "Inventário do cliente estendeu o turno");

    private static async Task<int> AnaSolicitaAsync(BancoTeste banco, NovaSolicitacao? dados = null)
    {
        var ana = await banco.UsuarioAsync("ana.silva");
        await using var db = banco.Contexto(UsuarioFixo.De(ana));
        return (await new SolicitacoesService(db, TimeProvider.System).CriarAsync(ana, dados ?? HoraExtra)).Id;
    }

    private static async Task<SolicitacaoAjusteHoras> ComoAsync(BancoTeste banco, string login, Func<SolicitacoesService, Usuario, Task<SolicitacaoAjusteHoras>> acao)
    {
        var usuario = await banco.UsuarioAsync(login);
        await using var db = banco.Contexto(UsuarioFixo.De(usuario));
        return await acao(new SolicitacoesService(db, TimeProvider.System), usuario);
    }

    [Fact]
    public async Task Colaborador_solicita_gestor_aprova_e_a_trilha_conta_a_historia()
    {
        using var banco = await BancoTeste.CriarComCargaInicialAsync();
        var id = await AnaSolicitaAsync(banco);

        var aprovada = await ComoAsync(banco, "bruno.gestor", (s, u) => s.AprovarAsync(u, id));

        Assert.Equal(StatusSolicitacao.Aprovada, aprovada.Status);
        Assert.Equal((await banco.UsuarioAsync("bruno.gestor")).Id, aprovada.DecisorId);
        Assert.NotNull(aprovada.DecididaEmUtc);

        await using var db = banco.Contexto();
        var trilha = await db.Auditoria.Where(a => a.Tabela == "Solicitacoes" && a.Chave == id.ToString()).OrderBy(a => a.Id).ToListAsync();
        Assert.Equal(["INSERT por ana.silva", "UPDATE por bruno.gestor"], trilha.Select(a => $"{a.Acao} por {a.UsuarioLogin}"));

        var status = JsonSerializer.Deserialize<JsonElement>(trilha[1].Alteracoes).GetProperty("Status");
        Assert.Equal("Pendente", status.GetProperty("de").GetString());
        Assert.Equal("Aprovada", status.GetProperty("para").GetString());
    }

    [Fact]
    public async Task Colaborador_nao_aprova()
    {
        using var banco = await BancoTeste.CriarComCargaInicialAsync();
        var id = await AnaSolicitaAsync(banco);

        await Assert.ThrowsAsync<AcessoNegadoException>(() => ComoAsync(banco, "carlos.souza", (s, u) => s.AprovarAsync(u, id)));
    }

    [Fact]
    public async Task Gestor_que_nao_e_o_imediato_nao_aprova()
    {
        using var banco = await BancoTeste.CriarComCargaInicialAsync();
        var id = await AnaSolicitaAsync(banco);

        // Elisa é gestora do Bruno, não da Ana
        await Assert.ThrowsAsync<AcessoNegadoException>(() => ComoAsync(banco, "elisa.gestora", (s, u) => s.AprovarAsync(u, id)));
    }

    [Fact]
    public async Task Ninguem_decide_a_propria_solicitacao_ela_sobe_para_o_gestor_dele()
    {
        using var banco = await BancoTeste.CriarComCargaInicialAsync();
        var daBruno = await ComoAsync(banco, "bruno.gestor", (s, u) => s.CriarAsync(u, HoraExtra));

        await Assert.ThrowsAsync<AcessoNegadoException>(() => ComoAsync(banco, "bruno.gestor", (s, u) => s.AprovarAsync(u, daBruno.Id)));

        var aprovada = await ComoAsync(banco, "elisa.gestora", (s, u) => s.AprovarAsync(u, daBruno.Id));
        Assert.Equal(StatusSolicitacao.Aprovada, aprovada.Status);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("não")]
    public async Task Reprovar_exige_motivo(string? motivo)
    {
        using var banco = await BancoTeste.CriarComCargaInicialAsync();
        var id = await AnaSolicitaAsync(banco);

        await Assert.ThrowsAsync<RegraNegocioException>(() => ComoAsync(banco, "bruno.gestor", (s, u) => s.ReprovarAsync(u, id, motivo)));
    }

    [Fact]
    public async Task Reprovacao_guarda_o_motivo()
    {
        using var banco = await BancoTeste.CriarComCargaInicialAsync();
        var id = await AnaSolicitaAsync(banco);

        var reprovada = await ComoAsync(banco, "bruno.gestor", (s, u) => s.ReprovarAsync(u, id, "Horário não confere com o ponto"));

        Assert.Equal(StatusSolicitacao.Reprovada, reprovada.Status);
        Assert.Equal("Horário não confere com o ponto", reprovada.MotivoDecisao);
    }

    [Fact]
    public async Task Depois_de_decidida_nao_muda_mais()
    {
        using var banco = await BancoTeste.CriarComCargaInicialAsync();
        var id = await AnaSolicitaAsync(banco);
        await ComoAsync(banco, "bruno.gestor", (s, u) => s.AprovarAsync(u, id));

        await Assert.ThrowsAsync<RegraNegocioException>(() => ComoAsync(banco, "bruno.gestor", (s, u) => s.ReprovarAsync(u, id, "Mudei de ideia depois")));
        await Assert.ThrowsAsync<RegraNegocioException>(() => ComoAsync(banco, "ana.silva", (s, u) => s.CancelarAsync(u, id)));
    }

    [Fact]
    public async Task Duas_decisoes_ao_mesmo_tempo_a_segunda_recebe_conflito()
    {
        using var banco = await BancoTeste.CriarComCargaInicialAsync();
        var id = await AnaSolicitaAsync(banco);
        var bruno = await banco.UsuarioAsync("bruno.gestor");

        // "Aba 1" do gestor já leu a solicitação (ainda Pendente)...
        await using var aba1 = banco.Contexto(UsuarioFixo.De(bruno));
        await aba1.Solicitacoes.FindAsync(id);

        // ...a "aba 2" aprova e grava primeiro...
        await ComoAsync(banco, "bruno.gestor", (s, u) => s.AprovarAsync(u, id));

        // ...e a aba 1, com a leitura velha, tenta reprovar: o UPDATE ... WHERE Status = 'Pendente' não acha a linha
        await Assert.ThrowsAsync<ConflitoException>(() =>
            new SolicitacoesService(aba1, TimeProvider.System).ReprovarAsync(bruno, id, "Reprovando com tela desatualizada"));

        await using var leitura = banco.Contexto();
        Assert.Equal(StatusSolicitacao.Aprovada, (await leitura.Solicitacoes.FindAsync(id))!.Status);
        Assert.Equal(1, await leitura.Auditoria.CountAsync(a => a.Tabela == "Solicitacoes" && a.Acao == AcaoAuditoria.Update));
    }

    [Fact]
    public async Task Nao_abre_duas_pendentes_para_o_mesmo_dia()
    {
        using var banco = await BancoTeste.CriarComCargaInicialAsync();
        await AnaSolicitaAsync(banco);

        await Assert.ThrowsAsync<RegraNegocioException>(() => AnaSolicitaAsync(banco, HoraExtra with { Minutos = 30 }));
    }

    [Fact]
    public async Task Nao_ajusta_dia_futuro()
    {
        using var banco = await BancoTeste.CriarComCargaInicialAsync();
        var amanha = DateOnly.FromDateTime(DateTime.Today.AddDays(1));

        await Assert.ThrowsAsync<RegraNegocioException>(() => AnaSolicitaAsync(banco, HoraExtra with { Data = amanha }));
    }

    [Fact]
    public async Task So_quem_abriu_cancela()
    {
        using var banco = await BancoTeste.CriarComCargaInicialAsync();
        var id = await AnaSolicitaAsync(banco);

        await Assert.ThrowsAsync<AcessoNegadoException>(() => ComoAsync(banco, "carlos.souza", (s, u) => s.CancelarAsync(u, id)));

        var cancelada = await ComoAsync(banco, "ana.silva", (s, u) => s.CancelarAsync(u, id));
        Assert.Equal(StatusSolicitacao.Cancelada, cancelada.Status);
    }
}
