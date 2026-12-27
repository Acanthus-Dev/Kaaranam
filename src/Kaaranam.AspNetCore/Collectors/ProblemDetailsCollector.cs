using Kaaranam.Evidence;
using Kaaranam.Hosting;
using Kaaranam.Output;
using Microsoft.AspNetCore.Http;

namespace Kaaranam.Collectors;

/// <summary>Sees problem details as they are created, after the app's own callback.</summary>
internal static class ProblemDetailsCollector
{
    public static void Attach(ProblemDetailsOptions options)
    {
        Action<ProblemDetailsContext>? app = options.CustomizeProblemDetails;
        options.CustomizeProblemDetails = context =>
        {
            app?.Invoke(context);
            if (RequestState.From(context.HttpContext) is { } request)
            {
                Collect(request, context);
            }
        };
    }

    private static void Collect(RequestState request, ProblemDetailsContext context)
    {
        if (context.Exception is { } exception)
        {
            request.Record("exceptions", evidence => evidence.AddException(exception));
        }

        if (context.ProblemDetails is HttpValidationProblemDetails { Errors.Count: > 0 } validation)
        {
            request.Record("validation", evidence => evidence.AddValidationErrors(
            [
                .. validation.Errors.SelectMany(e => e.Value.Select(message => new ModelErrorFact(e.Key, message))),
            ]));
        }

        int status = context.ProblemDetails.Status ?? context.HttpContext.Response.StatusCode;
        if (status >= 400)
        {
            ProblemDetailsWriter.TryAdd(request, context.ProblemDetails, status, asDictionary: false);
        }
    }
}
