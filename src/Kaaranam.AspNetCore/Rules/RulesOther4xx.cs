using Kaaranam.Engine;
using Kaaranam.Evidence;
using Kaaranam.Masking;
using static Kaaranam.FrameworkContracts;
using static Kaaranam.Masking.MaskedText;
using static Kaaranam.Masking.MaskedValue;

namespace Kaaranam.Rules;

internal sealed class MethodNotAllowedRule() : BuiltInRule("K405.1", Producer.Routing)
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        if (evidence.MatchedEndpoint != BuiltInEndpoints.MethodNotAllowed || evidence.IsPreflight)
        {
            return null;
        }

        IReadOnlyList<RouteMatch> routes = evidence.Routes?.FindRoutesForPath() ?? [];
        string allowed = evidence.AllowedMethods is { Length: > 0 } header
            ? header
            : string.Join(", ", routes.SelectMany(r => r.Methods).Distinct(StringComparer.OrdinalIgnoreCase));
        MaskedValue method = Name(evidence.Method);

        return Explanation.Create(
            Confidence.Certain,
            Of("{0} exists, but not for {1}. Allowed: {2}", Input(evidence.Path), method, Name(allowed))
                .IfHidden(Of("{0} exists, but not for {1}. Allowed: {2}",
                    Name(routes.Count > 0 ? routes[0].Pattern : "This address"), method, Name(allowed))),
            "Use an allowed method");
    }
}

internal sealed class PreflightReachedRoutingRule() : BuiltInRule("K405.2", Producer.Routing)
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        evidence is { StatusCode: 405, IsPreflight: true, Cors: null, NoCorsPolicy: false }
            ? Explanation.Create(
                Confidence.Certain,
                "A browser's CORS check reached routing because no CORS handling ran",
                "Add UseCors() after routing and before authorization",
                """
                app.UseRouting();
                app.UseCors();
                app.UseAuthorization();
                """)
            : null;
}

internal sealed class NotAcceptableRule() : BuiltInRule("K406.1", Producer.App | Producer.Binding)
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        evidence is { StatusCode: 406, NoFormatter: true }
            ? Explanation.Create(
                Confidence.Certain,
                Of("The app cannot produce {0}", Input(evidence.Accept)).IfHidden("The app cannot produce the requested content type"),
                "Request application/json, or add a formatter")
            : null;
}

internal sealed class TooLargeRule() : BuiltInRule("K413.1", Producer.Exception | Producer.Server, specificity: 200)
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        string? setting = evidence.BadRequest?.StatusCode switch
        {
            413 => "MaxRequestBodySize",
            414 => "MaxRequestLineSize",
            431 => "MaxRequestHeadersTotalSize or MaxRequestHeaderCount",
            _ => null,
        };
        return setting is null
            ? null
            : Explanation.Create(
                Confidence.Certain,
                Of("The request is larger than the server allows: {0}", Message(evidence.BadRequest!.Message.TrimEnd('.')))
                    .IfHidden("The request is larger than the server allows"),
                Of("Send a smaller request, or raise {0} in the server's limits", Name(setting)));
    }
}

internal sealed class UnsupportedMediaTypeRule()
    : BuiltInRule("K415.1", Producer.Exception | Producer.Routing | Producer.Binding | Producer.App, specificity: 150)
{
    // The caller controls the header, so only these are shown at Standard. Parameters are never needed to explain a 415.
    private static readonly string[] WellKnown =
    [
        "application/json", "application/problem+json", "application/json-patch+json", "application/merge-patch+json",
        "application/xml", "application/x-www-form-urlencoded", "application/octet-stream", "application/pdf",
        "application/grpc", "application/graphql", "application/x-ndjson", "application/zip",
        "multipart/form-data", "multipart/mixed",
        "text/plain", "text/json", "text/xml", "text/html", "text/csv",
        "image/png", "image/jpeg", "image/gif", "image/webp", "image/svg+xml",
    ];

    public override Explanation? Explain(ResponseEvidence evidence)
    {
        bool bindingFailed = evidence.Binding is { Event: Events.UnexpectedContentType or Events.UnexpectedNonFormContentType };
        if (evidence.MatchedEndpoint != BuiltInEndpoints.UnsupportedMediaType && !bindingFailed &&
            evidence is not { StatusCode: 415, Mvc.ResultType: "UnsupportedMediaTypeResult" })
        {
            return null;
        }

        string[] accepted =
        [
            .. (evidence.Routes?.FindRoutesForPath() ?? [])
                .Where(r => r.Methods.Count == 0 || r.Methods.Contains(evidence.Method, StringComparer.OrdinalIgnoreCase))
                .SelectMany(r => r.ContentTypes).Distinct(StringComparer.OrdinalIgnoreCase),
        ];
        if (accepted.Length == 0)
        {
            accepted = [evidence.Binding is { Event: Events.UnexpectedNonFormContentType } ? "a form content type" : "application/json"];
        }

        MaskedValue list = Name(string.Join(", ", accepted));
        return Explanation.Create(
            Confidence.Certain,
            string.IsNullOrEmpty(evidence.ContentType)
                ? Of("No Content-Type was sent; this endpoint accepts {0}", list)
                : Of("Content-Type was {0}; this endpoint accepts {1}", Sent(evidence.ContentType), list)
                    .IfHidden(Of("The request's Content-Type is not supported; this endpoint accepts {0}", list)),
            "Send an accepted type");
    }

    private static MaskedValue Sent(string contentType)
    {
        string mediaType = contentType.Split(';')[0].Trim();
        return WellKnown.FirstOrDefault(known => known.Equals(mediaType, StringComparison.OrdinalIgnoreCase)) is { } match
            ? Config(match)
            : Input(contentType);
    }
}
