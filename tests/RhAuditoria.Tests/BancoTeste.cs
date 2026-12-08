using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using RhAuditoria.Api.Auditoria;
using RhAuditoria.Api.Dados;
using RhAuditoria.Api.Dominio;

namespace RhAuditoria.Tests;

/// <summary>Usuário fixo para os testes dizerem "quem" está alterando.</summary>
internal sealed record UsuarioFixo(int? Id, string Login) : IUsuarioAtual
{
    public static UsuarioFixo De(Usuario u) => new(u.Id, u.Login);
}

/// <summary>
/// SQLite em memória (banco relacional de verdade: transação, índice único, concorrência).
/// A conexão fica aberta durante o teste; cada contexto novo enxerga o mesmo banco.
/// </summary>
internal sealed class BancoTeste : IDisposable
{
    private readonly SqliteConnection _conexao = new("DataSource=:memory:");

    private BancoTeste() => _conexao.Open();

    public static async Task<BancoTeste> CriarComCargaInicialAsync()
    {
        var banco = new BancoTeste();
        await using var db = banco.Contexto();
        await db.Database.EnsureCreatedAsync();
        await CargaInicial.ExecutarAsync(db);
        return banco;
    }

    public RhDbContext Contexto(IUsuarioAtual? usuario = null, params IInterceptor[] interceptadores)
    {
        var opcoes = new DbContextOptionsBuilder<RhDbContext>()
            .UseSqlite(_conexao)
            .AddInterceptors(interceptadores)
            .Options;
        return new RhDbContext(opcoes, usuario ?? new UsuarioSistema(), TimeProvider.System);
    }

    public async Task<Usuario> UsuarioAsync(string login)
    {
        await using var db = Contexto();
        return await db.Usuarios.AsNoTracking().SingleAsync(u => u.Login == login);
    }

    public void Dispose() => _conexao.Dispose();
}
