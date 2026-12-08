namespace RhAuditoria.Api.Auditoria;

/// <summary>Toda inclusão, alteração e exclusão desta entidade vai para a trilha de auditoria.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class AuditavelAttribute : Attribute;

/// <summary>Campo que nunca vai para a trilha (ex.: hash de senha).</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class NaoAuditarAttribute : Attribute;

/// <summary>
/// Dado pessoal sensível (LGPD): a trilha registra QUE mudou, mas guarda "***" no lugar do valor.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class DadoSensivelAttribute : Attribute;
