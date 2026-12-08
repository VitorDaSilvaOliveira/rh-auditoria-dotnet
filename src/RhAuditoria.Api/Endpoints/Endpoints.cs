using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RhAuditoria.Api.Auditoria;
using RhAuditoria.Api.Dados;
using RhAuditoria.Api.Dominio;
using RhAuditoria.Api.Seguranca;

namespace RhAuditoria.Api.Endpoints;

public sealed record LoginRequest(string Login, string Senha);
public sealed record LoginResponse(string Token, int Id, int? FuncionarioId, string Login, string Nome, string Perfil);
public sealed record ReprovarRequest(string? Motivo);
public sealed record AtualizarFuncionarioRequest(string Cargo, string Setor, decimal Salario, bool Ativo);

public sealed record FuncionarioDto(int Id, string Nome, string Cargo, string Setor, DateOnly Admissao, bool Ativo, int? GestorId, decimal? Salario);

public sealed record SolicitacaoDto(
    int Id, int FuncionarioId, string Funcionario, DateOnly Data, int Minutos, string Motivo, string Status,
    int SolicitanteId, DateTime CriadaEmUtc, int? DecisorId, DateTime? DecididaEmUtc, string? MotivoDecisao,
    bool PodeDecidir, bool PodeCancelar);

public sealed record AuditoriaDto(long Id, string Tabela, string Chave, string Acao, string Usuario, DateTime DataHoraUtc, JsonElement Alteracoes);

public static class Endpoints
{
    public const string PoliticaGestor = "Gestor";

    public static void MapearEndpoints(this WebApplication app)
    {
        // ======================
        // Autenticação
        // ======================
        app.MapPost("/auth/login", async (LoginRequest req, RhDbContext db, TokenService tokens) =>
        {
            var usuario = await db.Usuarios.Include(u => u.Funcionario).FirstOrDefaultAsync(u => u.Login == req.Login && u.Ativo);
            if (usuario == null ||
                new PasswordHasher<Usuario>().VerifyHashedPassword(usuario, usuario.SenhaHash, req.Senha) == PasswordVerificationResult.Failed)
                return Results.Unauthorized();                 // mesma resposta p/ login e senha errados

            return Results.Ok(new LoginResponse(tokens.Gerar(usuario), usuario.Id, usuario.FuncionarioId, usuario.Login,
                usuario.Funcionario?.Nome ?? usuario.Login, usuario.Perfil.ToString()));
        });

        var api = app.MapGroup("").RequireAuthorization();

        // ======================
        // Funcionários
        // ======================
        api.MapGet("/funcionarios", async (ClaimsPrincipal user, RhDbContext db) =>
        {
            var eu = await UsuarioLogadoAsync(user, db);
            var gestor = eu.Perfil == Perfil.Gestor;

            return await db.Funcionarios.AsNoTracking()
                .Where(f => f.Id == eu.FuncionarioId || (gestor && f.GestorId == eu.FuncionarioId))
                .OrderBy(f => f.Nome)
                .Select(f => new FuncionarioDto(f.Id, f.Nome, f.Cargo, f.Setor, f.Admissao, f.Ativo, f.GestorId,
                    gestor && f.Id != eu.FuncionarioId ? f.Salario : null))   // salário só para o gestor, e da equipe
                .ToListAsync();
        });

        api.MapPut("/funcionarios/{id:int}", async (int id, AtualizarFuncionarioRequest req, ClaimsPrincipal user, RhDbContext db) =>
        {
            var eu = await UsuarioLogadoAsync(user, db);
            var funcionario = await db.Funcionarios.FindAsync(id) ?? throw new NaoEncontradoException("Funcionário não encontrado.");
            if (eu.Perfil != Perfil.Gestor || funcionario.GestorId != eu.FuncionarioId)
                throw new AcessoNegadoException("Só o gestor imediato altera os dados deste funcionário.");
            if (req.Salario <= 0)
                throw new RegraNegocioException("Salário precisa ser maior que zero.");

            funcionario.Cargo = req.Cargo.Trim();
            funcionario.Setor = req.Setor.Trim();
            funcionario.Salario = req.Salario;
            funcionario.Ativo = req.Ativo;
            await db.SaveChangesAsync();                       // a trilha registra só o que mudou de fato
            return Results.NoContent();
        });

        // ======================
        // Solicitações de ajuste de banco de horas (fluxo de aprovação)
        // ======================
        api.MapGet("/solicitacoes", async (ClaimsPrincipal user, RhDbContext db, SolicitacoesService servico) =>
        {
            var eu = await UsuarioLogadoAsync(user, db);
            var lista = await servico.ListarAsync(eu);
            return lista.Select(s => ParaDto(s, eu));
        });

        api.MapPost("/solicitacoes", async (NovaSolicitacao req, ClaimsPrincipal user, RhDbContext db, SolicitacoesService servico) =>
        {
            var eu = await UsuarioLogadoAsync(user, db);
            var criada = await servico.CriarAsync(eu, req);
            await db.Entry(criada).Reference(s => s.Funcionario).LoadAsync();
            return Results.Created($"/solicitacoes/{criada.Id}", ParaDto(criada, eu));
        });

        api.MapPost("/solicitacoes/{id:int}/aprovar", async (int id, ClaimsPrincipal user, RhDbContext db, SolicitacoesService servico) =>
        {
            var eu = await UsuarioLogadoAsync(user, db);
            return ParaDto(await servico.AprovarAsync(eu, id), eu);
        });

        api.MapPost("/solicitacoes/{id:int}/reprovar", async (int id, ReprovarRequest req, ClaimsPrincipal user, RhDbContext db, SolicitacoesService servico) =>
        {
            var eu = await UsuarioLogadoAsync(user, db);
            return ParaDto(await servico.ReprovarAsync(eu, id, req.Motivo), eu);
        });

        api.MapPost("/solicitacoes/{id:int}/cancelar", async (int id, ClaimsPrincipal user, RhDbContext db, SolicitacoesService servico) =>
        {
            var eu = await UsuarioLogadoAsync(user, db);
            return ParaDto(await servico.CancelarAsync(eu, id), eu);
        });

        // ======================
        // Trilha de auditoria (somente gestor)
        // ======================
        api.MapGet("/auditoria/{tabela}/{chave}", async (string tabela, string chave, RhDbContext db) =>
        {
            var registros = await db.Auditoria.AsNoTracking()
                .Where(a => a.Tabela == tabela && a.Chave == chave)
                .OrderBy(a => a.DataHoraUtc).ThenBy(a => a.Id)
                .ToListAsync();

            return registros.Select(a => new AuditoriaDto(a.Id, a.Tabela, a.Chave, a.Acao, a.UsuarioLogin, a.DataHoraUtc,
                JsonSerializer.Deserialize<JsonElement>(a.Alteracoes)));
        }).RequireAuthorization(PoliticaGestor);
    }

    private static async Task<Usuario> UsuarioLogadoAsync(ClaimsPrincipal user, RhDbContext db)
    {
        _ = int.TryParse(user.FindFirst(ClaimsRh.Id)?.Value, out var id);
        var usuario = await db.Usuarios.FindAsync(id);
        if (usuario == null || !usuario.Ativo)
            throw new AcessoNegadoException("Usuário inativo ou inexistente.");   // inativado depois do login cai aqui
        return usuario;
    }

    private static SolicitacaoDto ParaDto(SolicitacaoAjusteHoras s, Usuario eu)
    {
        var pendente = s.Status == StatusSolicitacao.Pendente;
        var podeDecidir = pendente && eu.Perfil == Perfil.Gestor
            && s.Funcionario?.GestorId == eu.FuncionarioId
            && s.FuncionarioId != eu.FuncionarioId
            && s.SolicitanteId != eu.Id;

        return new SolicitacaoDto(s.Id, s.FuncionarioId, s.Funcionario?.Nome ?? "", s.Data, s.Minutos, s.Motivo, s.Status.ToString(),
            s.SolicitanteId, s.CriadaEmUtc, s.DecisorId, s.DecididaEmUtc, s.MotivoDecisao,
            PodeDecidir: podeDecidir,
            PodeCancelar: pendente && s.SolicitanteId == eu.Id);
    }
}
