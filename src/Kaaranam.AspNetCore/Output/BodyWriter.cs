using System.Text.Json;
using Kaaranam.Engine;
using Kaaranam.Hosting;
using Kaaranam.Masking;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;

namespace Kaaranam.Output;

/// <summary>Gives an empty error response a problem details body with the explanation.</summary>
internal static class BodyWriter
{
    public static async Task TryWriteAsync(
        HttpContext context, ExplanationResult result, Masker masker, string? traceId, InternalErrors errors)
    {
        HttpResponse response = context.Response;
        if (result.Main is not { } main ||
            response.HasStarted ||
            response.StatusCode < 400 ||
            response.ContentLength is not null ||
            response.ContentType is not null ||
            HttpMethods.IsHead(context.Request.Method) ||
            context.Request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        byte[] body;
        try
        {
            var problem = new Dictionary<string, object?>();
            if (TypeFor(response.StatusCode) is { } type)
            {
                problem["type"] = type;
            }

            string title = ReasonPhrases.GetReasonPhrase(response.StatusCode);
            if (title.Length > 0)
            {
                problem["title"] = title;
            }

            problem["status"] = response.StatusCode;
            problem["traceId"] = traceId;
            problem[ProblemDetailsWriter.FieldName] = ProblemDetailsWriter.CreateField(main, result, masker);
            body = JsonSerializer.SerializeToUtf8Bytes(problem);
        }
        catch (Exception exception)
        {
            errors.Report("body", exception);
            return;
        }

        response.ContentType = "application/problem+json";
        response.ContentLength = body.Length;
        try
        {
            await response.Body.WriteAsync(body, context.RequestAborted);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The caller has gone.
        }
    }

    private static string? TypeFor(int status) => status switch
    {
        400 => Rfc9110("15.5.1"),
        401 => Rfc9110("15.5.2"),
        403 => Rfc9110("15.5.4"),
        404 => Rfc9110("15.5.5"),
        405 => Rfc9110("15.5.6"),
        406 => Rfc9110("15.5.7"),
        408 => Rfc9110("15.5.9"),
        409 => Rfc9110("15.5.10"),
        412 => Rfc9110("15.5.13"),
        413 => Rfc9110("15.5.14"),
        414 => Rfc9110("15.5.15"),
        415 => Rfc9110("15.5.16"),
        422 => Rfc9110("15.5.21"),
        426 => Rfc9110("15.5.22"),
        500 => Rfc9110("15.6.1"),
        501 => Rfc9110("15.6.2"),
        502 => Rfc9110("15.6.3"),
        503 => Rfc9110("15.6.4"),
        504 => Rfc9110("15.6.5"),
        _ => null,
    };

    private static string Rfc9110(string section) => $"https://tools.ietf.org/html/rfc9110#section-{section}";
}
