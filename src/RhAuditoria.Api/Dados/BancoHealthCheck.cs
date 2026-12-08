using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace RhAuditoria.Api.Dados;

/// <summary>
/// /health só fica "Healthy" se a API conseguir falar com o banco.
/// É o que o deploy consulta para decidir entre seguir ou fazer rollback.
/// </summary>
public sealed class BancoHealthCheck(RhDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default) =>
        await db.Database.CanConnectAsync(ct)
            ? HealthCheckResult.Healthy("Banco acessível.")
            : HealthCheckResult.Unhealthy("Sem conexão com o banco.");
}
