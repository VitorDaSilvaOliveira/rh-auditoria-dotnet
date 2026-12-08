using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using RhAuditoria.Api.Auditoria;
using RhAuditoria.Api.Dominio;

namespace RhAuditoria.Tests;

public class TrilhaAuditoriaTests
{
    private static JsonElement Campos(AuditoriaRegistro registro) => JsonSerializer.Deserialize<JsonElement>(registro.Alteracoes);

    private static async Task<List<AuditoriaRegistro>> TrilhaAsync(BancoTeste banco, string tabela, int id)
    {
        await using var db = banco.Contexto();
        return await db.Auditoria.AsNoTracking()
            .Where(a => a.Tabela == tabela && a.Chave == id.ToString())
            .OrderBy(a => a.Id).ToListAsync();
    }

    private static Funcionario NovoFuncionario() => new()
    {
        Nome = "Fábio Teste", Cpf = "00000000099", Cargo = "Estagiário", Setor = "Logística",
        Salario = 1800m, Admissao = new DateOnly(2026, 1, 5)
    };

    [Fact]
    public async Task Inclusao_registra_INSERT_com_a_chave_gerada_pelo_banco()
    {
        using var banco = await BancoTeste.CriarComCargaInicialAsync();
        var bruno = await banco.UsuarioAsync("bruno.gestor");

        int id;
        await using (var db = banco.Contexto(UsuarioFixo.De(bruno)))
        {
            var novo = NovoFuncionario();
            db.Funcionarios.Add(novo);
            await db.SaveChangesAsync();
            id = novo.Id;
        }

        var registro = Assert.Single(await TrilhaAsync(banco, "Funcionarios", id));
        Assert.Equal(AcaoAuditoria.Insert, registro.Acao);
        Assert.Equal("bruno.gestor", registro.UsuarioLogin);
        Assert.Equal(bruno.Id, registro.UsuarioId);
        Assert.Equal("Fábio Teste", Campos(registro).GetProperty("Nome").GetProperty("para").GetString());
        Assert.Equal(JsonValueKind.Null, Campos(registro).GetProperty("Nome").GetProperty("de").ValueKind);
    }

    [Fact]
    public async Task Alteracao_registra_so_os_campos_que_mudaram_com_de_e_para()
    {
        using var banco = await BancoTeste.CriarComCargaInicialAsync();
        var bruno = await banco.UsuarioAsync("bruno.gestor");

        await using (var db = banco.Contexto(UsuarioFixo.De(bruno)))
        {
            var ana = await db.Funcionarios.SingleAsync(f => f.Nome == "Ana Silva");
            ana.Cargo = "Analista de Logística Sênior";
            ana.Setor = "Logística";                       // mesmo valor: não deve aparecer
            await db.SaveChangesAsync();
        }

        await using var leitura = banco.Contexto();
        var registro = await leitura.Auditoria.SingleAsync(a => a.Tabela == "Funcionarios" && a.Acao == AcaoAuditoria.Update);
        var campos = Campos(registro);

        Assert.Equal(["Cargo"], campos.EnumerateObject().Select(p => p.Name));
        Assert.Equal("Analista de Logística", campos.GetProperty("Cargo").GetProperty("de").GetString());
        Assert.Equal("Analista de Logística Sênior", campos.GetProperty("Cargo").GetProperty("para").GetString());
    }

    [Fact]
    public async Task Salvar_sem_mudanca_real_nao_polui_a_trilha()
    {
        using var banco = await BancoTeste.CriarComCargaInicialAsync();

        await using (var db = banco.Contexto())
        {
            var ana = await db.Funcionarios.SingleAsync(f => f.Nome == "Ana Silva");
            ana.Cargo = ana.Cargo;
            db.Entry(ana).Property(f => f.Cargo).IsModified = true;   // marcado como alterado, mas o valor é o mesmo
            await db.SaveChangesAsync();
        }

        await using var leitura = banco.Contexto();
        Assert.False(await leitura.Auditoria.AnyAsync(a => a.Acao == AcaoAuditoria.Update));
    }

    [Fact]
    public async Task Exclusao_registra_DELETE_com_os_valores_antigos()
    {
        using var banco = await BancoTeste.CriarComCargaInicialAsync();
        int id;
        await using (var db = banco.Contexto())
        {
            var novo = NovoFuncionario();
            db.Funcionarios.Add(novo);
            await db.SaveChangesAsync();
            id = novo.Id;
            db.Funcionarios.Remove(novo);
            await db.SaveChangesAsync();
        }

        var trilha = await TrilhaAsync(banco, "Funcionarios", id);
        Assert.Equal([AcaoAuditoria.Insert, AcaoAuditoria.Delete], trilha.Select(a => a.Acao));
        var exclusao = Campos(trilha[1]);
        Assert.Equal("Fábio Teste", exclusao.GetProperty("Nome").GetProperty("de").GetString());
        Assert.Equal(JsonValueKind.Null, exclusao.GetProperty("Nome").GetProperty("para").ValueKind);
    }

    [Fact]
    public async Task Dado_sensivel_aparece_mascarado_e_hash_de_senha_nunca_entra()
    {
        using var banco = await BancoTeste.CriarComCargaInicialAsync();

        await using (var db = banco.Contexto())
        {
            var ana = await db.Funcionarios.SingleAsync(f => f.Nome == "Ana Silva");
            ana.Salario = 5600m;
            await db.SaveChangesAsync();
        }

        await using var leitura = banco.Contexto();
        var salario = Campos(await leitura.Auditoria.SingleAsync(a => a.Acao == AcaoAuditoria.Update)).GetProperty("Salario");
        Assert.Equal(ColetorAuditoria.Mascara, salario.GetProperty("de").GetString());       // registra QUE mudou...
        Assert.Equal(ColetorAuditoria.Mascara, salario.GetProperty("para").GetString());     // ...sem expor o valor

        var insercoes = await leitura.Auditoria.Where(a => a.Acao == AcaoAuditoria.Insert).ToListAsync();
        Assert.DoesNotContain(insercoes, a => a.Alteracoes.Contains("5100") || a.Alteracoes.Contains("00000000003"));
        Assert.DoesNotContain(insercoes, a => a.Alteracoes.Contains("SenhaHash"));
    }

    [Fact]
    public async Task Sem_usuario_logado_a_trilha_mostra_sistema()
    {
        using var banco = await BancoTeste.CriarComCargaInicialAsync();
        await using var db = banco.Contexto();

        var cargaInicial = await db.Auditoria.Where(a => a.Acao == AcaoAuditoria.Insert).ToListAsync();

        Assert.NotEmpty(cargaInicial);
        Assert.All(cargaInicial, a => { Assert.Null(a.UsuarioId); Assert.Equal(UsuarioSistema.LoginSistema, a.UsuarioLogin); });
    }

    [Fact]
    public async Task Trilha_e_somente_inclusao()
    {
        using var banco = await BancoTeste.CriarComCargaInicialAsync();
        await using var db = banco.Contexto();
        var registro = await db.Auditoria.FirstAsync();

        registro.UsuarioLogin = "alguem.apagando.rastro";
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());

        db.ChangeTracker.Clear();
        db.Auditoria.Remove(await db.Auditoria.FirstAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Se_a_trilha_falhar_a_alteracao_tambem_e_desfeita()
    {
        using var banco = await BancoTeste.CriarComCargaInicialAsync();

        await using (var db = banco.Contexto(null, new FalhaAoGravarTrilha()))
        {
            db.Funcionarios.Add(NovoFuncionario());
            await Assert.ThrowsAsync<IOException>(() => db.SaveChangesAsync());
        }

        await using var leitura = banco.Contexto();
        Assert.False(await leitura.Funcionarios.AnyAsync(f => f.Nome == "Fábio Teste"));   // mesma transação: nada ficou
    }

    /// <summary>Simula o banco recusando a gravação da trilha (disco cheio, permissão...).</summary>
    private sealed class FalhaAoGravarTrilha : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<AuditoriaRegistro>().Any(e => e.State == EntityState.Added))
                throw new IOException("Falha simulada ao gravar a trilha de auditoria.");
            return base.SavingChangesAsync(eventData, result, ct);
        }
    }
}
