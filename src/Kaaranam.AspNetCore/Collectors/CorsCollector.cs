using Kaaranam.Evidence;
using Kaaranam.Hosting;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http;

namespace Kaaranam.Collectors;

/// <summary>Records the result of every CORS evaluation.</summary>
internal sealed class CorsCollector(ICorsService inner) : ICorsService, IEvidenceDecorator
{
    public CorsResult EvaluatePolicy(HttpContext context, CorsPolicy policy)
    {
        CorsResult result = inner.EvaluatePolicy(context, policy);
        if (result is not null && RequestState.From(context) is { } request)
        {
            request.Record("CORS", evidence => evidence.AddCors(CreateFact(context.Request, policy, result)));
        }

        return result!;
    }

    public void ApplyResult(CorsResult result, HttpResponse response) => inner.ApplyResult(result, response);

    private static CorsFact CreateFact(HttpRequest request, CorsPolicy policy, CorsResult result)
    {
        string? origin = request.Headers.Origin.Count == 0 ? null : request.Headers.Origin.ToString();
        string? method = null;
        string? header = null;

        if (result is { IsPreflightRequest: true, IsOriginAllowed: true })
        {
            // Browsers always allow GET, HEAD and POST.
            string requested = request.Headers.AccessControlRequestMethod.ToString();
            if (!policy.AllowAnyMethod && requested is not ("GET" or "HEAD" or "POST") &&
                !policy.Methods.Contains(requested, StringComparer.OrdinalIgnoreCase))
            {
                method = requested;
            }
            else if (!policy.AllowAnyHeader)
            {
                header = request.Headers.GetCommaSeparatedValues("Access-Control-Request-Headers")
                    .FirstOrDefault(h => !policy.Headers.Contains(h, StringComparer.OrdinalIgnoreCase));
            }
        }

        return new CorsFact(origin, result.IsOriginAllowed, result.IsPreflightRequest)
        {
            NotAllowed = method ?? header,
            NotAllowedIsMethod = method is not null,
        };
    }
}
