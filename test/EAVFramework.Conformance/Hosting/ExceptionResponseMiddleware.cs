using Microsoft.AspNetCore.Http;

namespace EAVFramework.Conformance.Hosting;

/// <summary>Answers an unhandled exception with status 500, and with its text so that a failing test explains itself.</summary>
public sealed class ExceptionResponseMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception exception) when (!context.Response.HasStarted)
        {
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsJsonAsync(new { exception = exception.GetType().Name, detail = exception.ToString() });
        }
    }
}
