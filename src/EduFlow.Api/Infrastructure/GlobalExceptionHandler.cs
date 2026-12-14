using EduFlow.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduFlow.Api.Infrastructure;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (statusCode, title, detail) = exception switch
        {
            DomainException ex => (StatusCodes.Status400BadRequest, "Violação de Regra de Negócio", ex.Message),
            ArgumentException ex => (StatusCodes.Status400BadRequest, "Parâmetro Inválido", ex.Message),
            ResourceNotFoundException ex => (StatusCodes.Status404NotFound, "Recurso Não Encontrado", ex.Message),
            KeyNotFoundException ex => (StatusCodes.Status404NotFound, "Recurso Não Encontrado", ex.Message),
            ForbiddenAccessException ex => (StatusCodes.Status403Forbidden, "Acesso Negado", ex.Message),
            UnauthorizedAccessException ex => (StatusCodes.Status403Forbidden, "Acesso Negado", ex.Message),
            DomainConflictException ex => (StatusCodes.Status409Conflict, "Conflito de Estado", ex.Message),
            DbUpdateException => (StatusCodes.Status409Conflict, "Conflito de Persistência", "Não foi possível concluir a operação devido a uma restrição de integridade de dados."),
            _ => (StatusCodes.Status500InternalServerError, "Erro Interno do Servidor", "Ocorreu um erro inesperado ao processar a requisição.")
        };

        if (statusCode >= 500)
        {
            logger.LogError(exception, "Erro não tratado em {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            logger.LogWarning("Exceção controlada ({StatusCode} - {Title}) em {Method} {Path}: {Detail}",
                statusCode, title, httpContext.Request.Method, httpContext.Request.Path, detail);
        }

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Type = $"https://httpstatuses.com/{statusCode}",
            Instance = httpContext.Request.Path
        };
        problemDetails.Extensions["correlationId"] = httpContext.TraceIdentifier;
        problemDetails.Extensions["error"] = detail;

        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.ContentType = "application/problem+json";
        await httpContext.Response.WriteAsJsonAsync(
            problemDetails,
            options: null,
            contentType: "application/problem+json",
            cancellationToken: cancellationToken);
        return true;
    }
}
