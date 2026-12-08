namespace RhAuditoria.Api.Auditoria;

/// <summary>Quem está fazendo a alteração. Sem usuário logado = "sistema".</summary>
public interface IUsuarioAtual
{
    int? Id { get; }
    string Login { get; }
}

/// <summary>Lê o usuário das claims do JWT da requisição atual.</summary>
public sealed class UsuarioDoToken(IHttpContextAccessor acessor) : IUsuarioAtual
{
    public int? Id =>
        int.TryParse(acessor.HttpContext?.User.FindFirst(ClaimsRh.Id)?.Value, out var id) ? id : null;

    public string Login =>
        acessor.HttpContext?.User.FindFirst(ClaimsRh.Login)?.Value ?? UsuarioSistema.LoginSistema;
}

public sealed class UsuarioSistema : IUsuarioAtual
{
    public const string LoginSistema = "sistema";
    public int? Id => null;
    public string Login => LoginSistema;
}

public static class ClaimsRh
{
    public const string Id = "sub";
    public const string Login = "login";
    public const string Perfil = "perfil";
}
