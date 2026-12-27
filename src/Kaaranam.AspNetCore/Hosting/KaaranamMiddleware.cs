using System.Diagnostics;
using Kaaranam.Engine;
using Kaaranam.Output;
using Microsoft.AspNetCore.Http;

namespace Kaaranam.Hosting;

/// <summary>The outermost middleware. Owns the evidence of a request and writes the outputs.</summary>
internal sealed class KaaranamMiddleware(RequestDelegate next, KaaranamRuntime runtime)
{
    public Task InvokeAsync(HttpContext context)
    {
        foreach (PathString ignored in runtime.IgnoredPaths)
        {
            if (context.Request.Path.StartsWithSegments(ignored, StringComparison.OrdinalIgnoreCase))
            {
                return IgnoreAsync(context);
            }
        }

        return InvokeCoreAsync(context);
    }

    /// <summary>Async on purpose: its stack frame shows that a bad request error came from inside the app.</summary>
    private async Task IgnoreAsync(HttpContext context) => await next(context);

    private async Task InvokeCoreAsync(HttpContext context)
    {
        var state = new RequestState(runtime, context);
        context.Features.Set(state);
        RequestState.Current = state;

        // Registered first, so it runs last and sees the final status.
        if (runtime.Options.Output.ResponseHeader)
        {
            context.Response.OnStarting(static s => HeaderWriter.OnStarting((RequestState)s), state);
        }

        try
        {
            await next(context);
            await FinishAsync(state, context);
        }
        catch (Exception exception)
        {
            FinishEscaped(state, context, exception);
            throw;
        }
        finally
        {
            state.Complete();
            RequestState.Current = null;
        }
    }

    /// <summary>Must not throw: an exception here would look like one from the app.</summary>
    private async Task FinishAsync(RequestState state, HttpContext context)
    {
        try
        {
            if (context.RequestAborted.IsCancellationRequested && context.Response.StatusCode >= 400)
            {
                return; // The caller has gone, so nobody received this response.
            }

            ExplanationResult? result = state.Explain(context.Response.StatusCode);
            if (result is null)
            {
                return;
            }

            // An empty response starts after this method, when the evidence is gone, so its header is written here.
            if (runtime.Options.Output.ResponseHeader && !context.Response.HasStarted)
            {
                HeaderWriter.Write(context, result);
            }

            string? traceId = TraceId(context);
            if (runtime.Options.Output.ResponseBody)
            {
                await BodyWriter.TryWriteAsync(context, result, runtime.Masker, traceId, runtime.Errors);
            }

            runtime.WriteLog(result, traceId);
        }
        catch (Exception exception)
        {
            runtime.Errors.Report("output", exception);
        }
    }

    private void FinishEscaped(RequestState state, HttpContext context, Exception exception)
    {
        try
        {
            if (context.RequestAborted.IsCancellationRequested &&
                exception is OperationCanceledException or IOException and not BadHttpRequestException)
            {
                return;
            }

            state.Record("exceptions", evidence => evidence.AddException(exception, escaped: true));
            int status = exception is BadHttpRequestException badRequest ? badRequest.StatusCode :
                context.Response.HasStarted ? context.Response.StatusCode :
                StatusCodes.Status500InternalServerError;
            if (state.Explain(status) is { } result)
            {
                runtime.WriteLog(result, TraceId(context));
            }
        }
        catch (Exception own)
        {
            runtime.Errors.Report("output", own);
        }
    }

    private static string TraceId(HttpContext context) => Activity.Current?.Id ?? context.TraceIdentifier;
}
