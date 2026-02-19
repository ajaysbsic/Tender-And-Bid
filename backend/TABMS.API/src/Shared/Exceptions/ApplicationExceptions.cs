using Microsoft.AspNetCore.Mvc;
using System.Net;

namespace TABMS.API.Shared.Exceptions;

/// <summary>
/// Base application exception.
/// </summary>
public class ApplicationException : Exception
{
    public string? Code { get; set; }
    public object? Data { get; set; }

    public ApplicationException(string message, string? code = null, Exception? innerException = null)
        : base(message, innerException)
    {
        Code = code;
    }
}

/// <summary>
/// Entity not found exception.
/// </summary>
public class EntityNotFoundException : ApplicationException
{
    public EntityNotFoundException(string entityName, string id)
        : base($"{entityName} with id {id} not found", "ENTITY_NOT_FOUND")
    {
    }
}

/// <summary>
/// Validation exception.
/// </summary>
public class ValidationException : ApplicationException
{
    public Dictionary<string, string[]> Errors { get; set; } = new();

    public ValidationException(string message, Dictionary<string, string[]>? errors = null)
        : base(message, "VALIDATION_ERROR")
    {
        if (errors != null)
            Errors = errors;
    }

    public ValidationException(Dictionary<string, string[]> errors)
        : base("One or more validation failures have occurred.", "VALIDATION_ERROR")
    {
        Errors = errors;
    }
}

/// <summary>
/// Unauthorized exception.
/// </summary>
public class UnauthorizedException : ApplicationException
{
    public UnauthorizedException(string message = "Unauthorized")
        : base(message, "UNAUTHORIZED")
    {
    }
}

/// <summary>
/// Forbidden exception.
/// </summary>
public class ForbiddenException : ApplicationException
{
    public ForbiddenException(string message = "Forbidden")
        : base(message, "FORBIDDEN")
    {
    }
}

/// <summary>
/// AI execution exception.
/// </summary>
public class AIExecutionException : ApplicationException
{
    public AIExecutionException(string message, Exception? innerException = null)
        : base(message, "AI_EXECUTION_ERROR", innerException)
    {
    }
}

/// <summary>
/// Concurrency exception (optimistic locking failure).
/// </summary>
public class ConcurrencyException : ApplicationException
{
    public ConcurrencyException(string message = "The record has been modified by another user")
        : base(message, "CONCURRENCY_ERROR")
    {
    }
}

/// <summary>
/// Global exception handler middleware.
/// </summary>
public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unhandled exception occurred");
            await HandleExceptionAsync(context, exception);
        }
    }

    private static Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        context.Response.ContentType = "application/json";

        var response = new ErrorResponse
        {
            Message = exception.Message,
            Code = GetErrorCode(exception)
        };

        switch (exception)
        {
            case ValidationException ve:
                context.Response.StatusCode = (int)HttpStatusCode.BadRequest;
                response.Errors = ve.Errors;
                break;

            case EntityNotFoundException:
                context.Response.StatusCode = (int)HttpStatusCode.NotFound;
                break;

            case UnauthorizedException:
                context.Response.StatusCode = (int)HttpStatusCode.Unauthorized;
                break;

            case ForbiddenException:
                context.Response.StatusCode = (int)HttpStatusCode.Forbidden;
                break;

            case ConcurrencyException:
                context.Response.StatusCode = (int)HttpStatusCode.Conflict;
                break;

            case AIExecutionException:
                context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
                break;

            default:
                context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
                response.Message = "An unexpected error occurred";
                response.Code = "INTERNAL_SERVER_ERROR";
                break;
        }

        return context.Response.WriteAsJsonAsync(response);
    }

    private static string GetErrorCode(Exception exception) => exception switch
    {
        ApplicationException ae => ae.Code ?? "APPLICATION_ERROR",
        ArgumentException => "ARGUMENT_ERROR",
        InvalidOperationException => "INVALID_OPERATION",
        _ => "INTERNAL_SERVER_ERROR"
    };
}

/// <summary>
/// Standard error response format.
/// </summary>
public class ErrorResponse
{
    public string Message { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public Dictionary<string, string[]>? Errors { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

