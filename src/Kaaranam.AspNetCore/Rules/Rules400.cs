using Kaaranam.Engine;
using Kaaranam.Evidence;
using Kaaranam.Masking;
using static Kaaranam.FrameworkContracts;
using static Kaaranam.Masking.MaskedText;
using static Kaaranam.Masking.MaskedValue;

namespace Kaaranam.Rules;

internal sealed class BindingFailedRule() : BuiltInRule("K400.1", Producer.Exception | Producer.Binding, specificity: 200)
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        if (evidence.Binding is not { Event: Events.ParameterBindingFailed } binding)
        {
            return null;
        }

        MaskedValue name = Name(binding.ParameterName);
        MaskedValue type = Name(RuleText.ShortType(binding.ParameterType));
        return Explanation.Create(
            Confidence.Certain,
            Of("Parameter {0} expects {1}, but got '{2}'", name, type, Input(binding.Value, binding.ParameterName))
                .IfHidden(Of("Parameter {0} expects {1}, but got a value that does not fit", name, type)),
            Of("Send a valid {0}, or change the parameter type", type));
    }
}

internal sealed class RequiredParameterRule() : BuiltInRule("K400.2", Producer.Exception | Producer.Binding, specificity: 200)
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        evidence.Binding is { Event: Events.RequiredParameterNotProvided } binding
            ? Explanation.Create(
                Confidence.Certain,
                Of("Required parameter {0} was not sent in the {1}", Name(binding.ParameterName), Name(binding.Source)),
                "Send it, or make the parameter nullable",
                """app.MapGet("/items", (int? page) => Results.Ok());""")
            : null;
}

internal sealed class InvalidJsonRule() : BuiltInRule("K400.3", Producer.Exception | Producer.Binding, specificity: 210)
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        string? path;
        if (evidence.Binding is { Event: Events.InvalidJsonRequestBody } binding)
        {
            path = binding.JsonPath;
        }
        else if (evidence is { InvalidMvcJson: true, StatusCode: 400 })
        {
            // System.Text.Json's path is the key of the model error.
            path = evidence.Mvc?.Errors.FirstOrDefault(e => e.Field.StartsWith('$'))?.Field;
        }
        else
        {
            return null;
        }

        return Explanation.Create(
            Confidence.Certain,
            string.IsNullOrEmpty(path) || path == "$" ? "The JSON body is invalid" : Of("The JSON body is invalid at {0}", Name(path)),
            "Correct that field's type or the JSON syntax");
    }
}

internal sealed class MissingBodyRule() : BuiltInRule("K400.4", Producer.Exception | Producer.Binding, specificity: 210)
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        string? name;
        if (evidence.Binding is { Event: Events.ImplicitBodyNotProvided or Events.UnexpectedRequestWithoutBody } binding)
        {
            name = binding.ParameterName;
        }
        else if (evidence is { Mvc.BodyMissing: true, InvalidMvcJson: false, StatusCode: 400 })
        {
            name = evidence.Mvc.BodyParameter;
        }
        else
        {
            return null;
        }

        if (evidence.Binding is { Event: Events.UnexpectedRequestWithoutBody })
        {
            return Explanation.Create(
                Confidence.Certain, Of("No request body was sent for {0}", Name(name)), "Send the form fields as the request body");
        }

        return name is null
            ? Explanation.Create(
                Confidence.Certain, "No request body was sent", "Send a body with Content-Type: application/json")
            : Explanation.Create(
                Confidence.Certain,
                Of("No request body was sent for {0}", Name(name)),
                Of("Send a body with Content-Type: application/json. If {0} is a service, register it", Name(name)));
    }
}

internal sealed class ValidationRule() : BuiltInRule("K400.5", Producer.Binding, specificity: 150)
{
    private const int MaxFields = 10;

    public override Explanation? Explain(ResponseEvidence evidence)
    {
        IReadOnlyList<ModelErrorFact> errors = evidence.Mvc is { Errors.Count: > 0 } mvc ? mvc.Errors : evidence.ValidationErrors ?? [];
        if (errors.Count == 0 || evidence.StatusCode != 400 || evidence.InvalidMvcJson || evidence.Mvc is { BodyMissing: true })
        {
            return null;
        }

        string fields = string.Join(", ", errors.Select(e => FieldName(e.Field)).Distinct(StringComparer.Ordinal).Take(MaxFields));
        ModelErrorFact[] shown = [.. errors.Take(MaxFields)];
        MaskedText fix = Of(
            string.Join("; ", shown.Select((_, i) => $"{{{i * 2}}}: {{{(i * 2) + 1}}}")),
            [.. shown.SelectMany(e => new[] { Name(FieldName(e.Field)), Message(e.Message.TrimEnd('.'), e.Field) })]);

        return Explanation.Create(
            Confidence.Certain,
            Of("Validation failed for: {0}", Name(fields)),
            fix.IfHidden("Correct these fields and send the request again"));
    }

    private static string FieldName(string field) => field.Length == 0 ? "the request" : field;
}

internal sealed class AntiforgeryRule() : BuiltInRule("K400.6", Producer.Exception | Producer.Binding, specificity: 160)
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        bool matches = !CrossSiteRule.IsCrossSite(evidence) && evidence.IntendedStatusCode == 400 &&
            (evidence.Binding is { Event: Events.InvalidAntiforgeryToken } ||
                evidence.Mvc is { AntiforgeryFailed: true } ||
                (evidence.AntiforgeryInvalid && evidence.Binding is null && evidence.Mvc is not { Errors.Count: > 0 }));
        return matches
            ? Explanation.Create(
                Confidence.Certain,
                "The antiforgery token is missing or invalid",
                "Send the token. For APIs that use bearer tokens, call DisableAntiforgery()")
            : null;
    }
}

internal sealed class CrossSiteRule() : BuiltInRule("K400.7", Producer.Exception | Producer.Binding, specificity: 170)
{
    public static bool IsCrossSite(ResponseEvidence evidence) =>
        evidence.AntiforgeryInvalid && evidence.AntiforgeryError?.GetType().Name == CsrfValidationExceptionName;

    public override Explanation? Explain(ResponseEvidence evidence)
    {
        if (!IsCrossSite(evidence) || evidence.IntendedStatusCode != 400 ||
            evidence.Binding is { Event: not Events.InvalidAntiforgeryToken })
        {
            return null;
        }

        const string blocked = ".NET 11 blocked this form post because it came from another site";
        return Explanation.Create(
            Confidence.Certain,
            evidence.Origin is null ? blocked : Of(blocked + ": {0}", Config(evidence.Origin)).IfHidden(blocked),
            "Add the origin to a CORS policy that also allows credentials, " +
                "or call DisableAntiforgery() if the endpoint does not use cookies",
            """
            builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
                .WithOrigins("https://<trusted-site>")
                .AllowCredentials()));
            """);
    }
}

internal sealed class HostNotAllowedRule() : BuiltInRule("K400.8", Producer.Limit)
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        if (!evidence.HostRejected)
        {
            return null;
        }

        return evidence.RejectedHost is null
            ? Explanation.Create(Confidence.Certain, "The request has no host name, and AllowedHosts requires one", "Send a Host header")
            : Explanation.Create(
                Confidence.Certain,
                Of("Host {0} is not in AllowedHosts", Input(evidence.RejectedHost)).IfHidden("The request's host is not in AllowedHosts"),
                "Add it to AllowedHosts");
    }
}

internal sealed class MalformedRequestRule() : BuiltInRule("K400.9", Producer.Server)
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        evidence is { RejectedByServer: true, StatusCode: 400, Exception: { } exception }
            ? Explanation.Create(
                Confidence.Certain,
                Of("The server rejected a malformed request: {0}", Message(exception.Message.TrimEnd('.')))
                    .IfHidden("The server rejected a malformed request"),
                "Check the client or proxy. If it is a TLS error, use the https address")
            : null;
}

internal sealed class EndpointReturned400Rule() : BuiltInRule("K400.10", Producer.App, RuleKind.Fallback)
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        if (evidence is not { StatusCode: 400, EndpointRan: true })
        {
            return null;
        }

        // Minimal API validation leaves no other trace when the problem details service is not registered.
        return evidence.Mvc is null &&
            evidence.ResponseContentType?.StartsWith("application/problem+json", StringComparison.OrdinalIgnoreCase) == true
                ? Explanation.Create(
                    Confidence.Likely,
                    Of("{0} or its validation returned 400", Name(evidence.EndpointName)),
                    "Look at the response body and in that handler. Call AddProblemDetails() for a full explanation")
                : Explanation.Create(
                    Confidence.Certain, Of("{0} returned 400 itself", Name(evidence.EndpointName)), "Look in that handler");
    }
}
