using Microsoft.EntityFrameworkCore;
using RhAuditoria.Api.Auditoria;
using RhAuditoria.Api.Dominio;

namespace RhAuditoria.Api.Dados;

public class RhDbContext(DbContextOptions<RhDbContext> options, IUsuarioAtual usuarioAtual, TimeProvider relogio)
    : DbContext(options)
{
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Funcionario> Funcionarios => Set<Funcionario>();
    public DbSet<SolicitacaoAjusteHoras> Solicitacoes => Set<SolicitacaoAjusteHoras>();
    public DbSet<AuditoriaRegistro> Auditoria => Set<AuditoriaRegistro>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Usuario>().HasIndex(u => u.Login).IsUnique();
        modelBuilder.Entity<Usuario>().Property(u => u.Perfil).HasConversion<string>().HasMaxLength(20);

        modelBuilder.Entity<Funcionario>().Property(f => f.Salario).HasPrecision(18, 2);
        modelBuilder.Entity<Funcionario>()
            .HasOne(f => f.Gestor).WithMany().HasForeignKey(f => f.GestorId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<SolicitacaoAjusteHoras>().Property(s => s.Status).HasConversion<string>().HasMaxLength(20);
        modelBuilder.Entity<SolicitacaoAjusteHoras>().HasIndex(s => new { s.FuncionarioId, s.Data });

        modelBuilder.Entity<AuditoriaRegistro>(a =>
        {
            a.ToTable("Auditoria");
            a.Property(x => x.Tabela).HasMaxLength(128);
            a.Property(x => x.Chave).HasMaxLength(100);
            a.Property(x => x.Acao).HasMaxLength(10);
            a.Property(x => x.UsuarioLogin).HasMaxLength(60);
            a.HasIndex(x => new { x.Tabela, x.Chave, x.DataHoraUtc });   // consulta "histórico deste registro"
        });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess) =>
        SaveChangesAsync(acceptAllChangesOnSuccess).GetAwaiter().GetResult();

    /// <summary>
    /// Salva a alteração E a trilha na MESMA transação: ou as duas ficam gravadas, ou nenhuma.
    /// 1) lê os valores antigos/novos no ChangeTracker;
    /// 2) salva a alteração (o banco gera as chaves IDENTITY);
    /// 3) grava a trilha já com a chave dos registros novos;
    /// 4) confirma a transação (se ela foi aberta aqui; se o chamador já tinha uma, quem confirma é ele).
    /// </summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        RecusarAlteracaoNaTrilha();

        var pendentes = ColetorAuditoria.Coletar(ChangeTracker);
        if (pendentes.Count == 0)
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        await using var transacaoPropria = Database.CurrentTransaction == null
            ? await Database.BeginTransactionAsync(cancellationToken)
            : null;

        var linhas = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        var agora = relogio.GetUtcNow().UtcDateTime;
        Auditoria.AddRange(pendentes.Select(p => p.Finalizar(usuarioAtual, agora)));
        await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        if (transacaoPropria != null)
            await transacaoPropria.CommitAsync(cancellationToken);

        return linhas;
    }

    private void RecusarAlteracaoNaTrilha()
    {
        var mexeuNaTrilha = ChangeTracker.Entries<AuditoriaRegistro>()
            .Any(e => e.State is EntityState.Modified or EntityState.Deleted);

        if (mexeuNaTrilha)
            throw new InvalidOperationException("A trilha de auditoria é somente inclusão: registros não podem ser alterados nem excluídos.");
    }
}
