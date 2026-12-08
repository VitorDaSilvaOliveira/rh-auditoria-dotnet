using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using RhAuditoria.Api.Auditoria;
using RhAuditoria.Api.Dominio;

namespace RhAuditoria.Api.Seguranca;

public sealed class OpcoesJwt
{
    public const string Emissor = "rh-auditoria";
    public string Chave { get; init; } = "";
    public int MinutosValidade { get; init; } = 480;

    public SymmetricSecurityKey ChaveAssinatura() => new(Encoding.UTF8.GetBytes(Chave));
}

public sealed class TokenService(OpcoesJwt opcoes, TimeProvider relogio)
{
    public string Gerar(Usuario usuario)
    {
        var agora = relogio.GetUtcNow().UtcDateTime;
        var descritor = new SecurityTokenDescriptor
        {
            Issuer = OpcoesJwt.Emissor,
            Audience = OpcoesJwt.Emissor,
            IssuedAt = agora,
            NotBefore = agora,
            Expires = agora.AddMinutes(opcoes.MinutosValidade),
            Subject = new ClaimsIdentity(
            [
                new Claim(ClaimsRh.Id, usuario.Id.ToString()),
                new Claim(ClaimsRh.Login, usuario.Login),
                new Claim(ClaimsRh.Perfil, usuario.Perfil.ToString())
            ]),
            SigningCredentials = new SigningCredentials(opcoes.ChaveAssinatura(), SecurityAlgorithms.HmacSha256)
        };
        return new JsonWebTokenHandler().CreateToken(descritor);
    }
}
