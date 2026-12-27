using Microsoft.AspNetCore.Diagnostics;

namespace Kaaranam.TestApp;

/// <summary>Setup D: the app handles every exception itself, which also silences the framework's diagnostic event.</summary>
public sealed class OwnExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        httpContext.Response.StatusCode = exception is BadHttpRequestException badRequest ? badRequest.StatusCode : 500;
        await httpContext.Response.WriteAsync("handled by the app", cancellationToken);
        return true;
    }
}
