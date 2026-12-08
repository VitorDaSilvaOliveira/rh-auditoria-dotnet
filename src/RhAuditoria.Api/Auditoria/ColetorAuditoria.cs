using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace RhAuditoria.Api.Auditoria;

/// <summary>
/// Lê o ChangeTracker ANTES de salvar (é a última hora em que os valores antigos ainda existem)
/// e monta a trilha. A chave de registro novo (IDENTITY) só existe DEPOIS de salvar, por isso a
/// montagem termina em <see cref="AuditoriaPendente.Finalizar"/>.
/// </summary>
public static class ColetorAuditoria
{
    public const string Mascara = "***";

    public static readonly JsonSerializerOptions Json = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,   // acentos legíveis no banco
        Converters = { new JsonStringEnumConverter() }            // "Aprovada" em vez de 1
    };

    public static List<AuditoriaPendente> Coletar(ChangeTracker changeTracker)
    {
        changeTracker.DetectChanges();
        var pendentes = new List<AuditoriaPendente>();

        foreach (var entrada in changeTracker.Entries())
        {
            if (entrada.Metadata.ClrType.GetCustomAttribute<AuditavelAttribute>() == null)
                continue;

            var acao = entrada.State switch
            {
                EntityState.Added => AcaoAuditoria.Insert,
                EntityState.Modified => AcaoAuditoria.Update,
                EntityState.Deleted => AcaoAuditoria.Delete,
                _ => null
            };
            if (acao == null)
                continue;

            var campos = new Dictionary<string, AlteracaoCampo>();
            foreach (var propriedade in entrada.Properties)
            {
                if (propriedade.Metadata.IsPrimaryKey())
                    continue;                                      // a chave vai na coluna Chave

                var info = propriedade.Metadata.PropertyInfo;
                if (info?.GetCustomAttribute<NaoAuditarAttribute>() != null)
                    continue;

                AlteracaoCampo? alteracao = acao switch
                {
                    AcaoAuditoria.Insert => new(null, propriedade.CurrentValue),
                    AcaoAuditoria.Delete => new(propriedade.OriginalValue, null),
                    _ => propriedade.IsModified && !Equals(propriedade.OriginalValue, propriedade.CurrentValue)
                        ? new(propriedade.OriginalValue, propriedade.CurrentValue)
                        : null                                     // "alterou" para o mesmo valor: não é mudança
                };
                if (alteracao == null)
                    continue;

                if (info?.GetCustomAttribute<DadoSensivelAttribute>() != null)
                    alteracao = new(alteracao.De is null ? null : Mascara, alteracao.Para is null ? null : Mascara);

                campos[propriedade.Metadata.Name] = alteracao;
            }

            if (acao == AcaoAuditoria.Update && campos.Count == 0)
                continue;                                          // UPDATE sem mudança real não polui a trilha

            pendentes.Add(new AuditoriaPendente(
                entrada,
                entrada.Metadata.GetTableName() ?? entrada.Metadata.ClrType.Name,
                acao,
                campos,
                ChaveAntes: acao == AcaoAuditoria.Insert ? null : LerChave(entrada)));
        }

        return pendentes;
    }

    internal static string LerChave(EntityEntry entrada) =>
        string.Join(",", entrada.Metadata.FindPrimaryKey()!.Properties
            .Select(p => Convert.ToString(entrada.Property(p.Name).CurrentValue, System.Globalization.CultureInfo.InvariantCulture)));
}

public sealed record AlteracaoCampo(
    [property: JsonPropertyName("de")] object? De,
    [property: JsonPropertyName("para")] object? Para);

public sealed record AuditoriaPendente(
    EntityEntry Entrada,
    string Tabela,
    string Acao,
    Dictionary<string, AlteracaoCampo> Campos,
    string? ChaveAntes)
{
    public AuditoriaRegistro Finalizar(IUsuarioAtual usuario, DateTime agoraUtc) => new()
    {
        Tabela = Tabela,
        Chave = ChaveAntes ?? ColetorAuditoria.LerChave(Entrada),   // INSERT: a chave gerada pelo banco
        Acao = Acao,
        Alteracoes = JsonSerializer.Serialize(Campos, ColetorAuditoria.Json),
        UsuarioId = usuario.Id,
        UsuarioLogin = usuario.Login,
        DataHoraUtc = agoraUtc
    };
}
