namespace RhAuditoria.Api.Auditoria;

/// <summary>
/// Uma linha da trilha: quem, quando, o quê (tabela + chave + ação) e os campos com valor antigo e novo.
/// Somente inclusão: o DbContext recusa alterar ou excluir registros desta tabela.
/// </summary>
public sealed class AuditoriaRegistro
{
    public long Id { get; set; }
    public string Tabela { get; set; } = "";
    public string Chave { get; set; } = "";
    public string Acao { get; set; } = "";                 // INSERT | UPDATE | DELETE
    public string Alteracoes { get; set; } = "{}";         // JSON: { "Campo": { "de": ..., "para": ... } }
    public int? UsuarioId { get; set; }                    // null = o próprio sistema (carga inicial, rotinas)
    public string UsuarioLogin { get; set; } = "";
    public DateTime DataHoraUtc { get; set; }
}

public static class AcaoAuditoria
{
    public const string Insert = "INSERT";
    public const string Update = "UPDATE";
    public const string Delete = "DELETE";
}
