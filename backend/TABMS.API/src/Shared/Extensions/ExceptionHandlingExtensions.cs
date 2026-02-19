namespace TABMS.API.Shared.Extensions;

using TABMS.API.Shared.Exceptions;

/// <summary>
/// Extension methods for exception handling middleware registration.
/// </summary>
public static class ExceptionHandlingExtensions
{
    /// <summary>
    /// Adds global exception handling middleware to the application pipeline.
    /// Must be called early in middleware registration (before other middleware).
    /// 
    /// Example usage in Program.cs:
    ///     app.UseExceptionHandling();
    /// </summary>
    public static IApplicationBuilder UseExceptionHandling(this IApplicationBuilder app)
    {
        return app.UseMiddleware<ExceptionHandlingMiddleware>();
    }
}
