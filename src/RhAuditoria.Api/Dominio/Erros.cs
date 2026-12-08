namespace RhAuditoria.Api.Dominio;

/// <summary>Regra de negócio violada (HTTP 422).</summary>
public sealed class RegraNegocioException(string mensagem) : Exception(mensagem);

/// <summary>Usuário logado, mas sem permissão para esta ação (HTTP 403).</summary>
public sealed class AcessoNegadoException(string mensagem) : Exception(mensagem);

/// <summary>Registro não existe ou não é visível para o usuário (HTTP 404).</summary>
public sealed class NaoEncontradoException(string mensagem) : Exception(mensagem);

/// <summary>Outra pessoa mudou o registro entre a leitura e a gravação (HTTP 409).</summary>
public sealed class ConflitoException(string mensagem) : Exception(mensagem);
