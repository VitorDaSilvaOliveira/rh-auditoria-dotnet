using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using RhAuditoria.Api.Dominio;

namespace RhAuditoria.Api.Seguranca;

/// <summary>Converte as exceções de negócio em ProblemDetails com o status HTTP certo.</summary>
public sealed class TratadorErros(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext contexto, Exception excecao, CancellationToken ct)
    {
        var (status, titulo) = excecao switch
        {
            RegraNegocioException => (StatusCodes.Status422UnprocessableEntity, "Regra de negócio"),
            AcessoNegadoException => (StatusCodes.Status403Forbidden, "Acesso negado"),
            NaoEncontradoException => (StatusCodes.Status404NotFound, "Não encontrado"),
            ConflitoException => (StatusCodes.Status409Conflict, "Conflito"),
            BadHttpRequestException b => (b.StatusCode, "Requisição inválida"),   // JSON malformado, encoding errado...
            _ => (0, "")
        };
        if (status == 0)
            return false;                                  // erro inesperado: segue para o tratamento padrão (500)

        contexto.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = contexto,
            ProblemDetails = new ProblemDetails { Status = status, Title = titulo, Detail = excecao.Message }
        });
    }
}
