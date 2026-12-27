using Kaaranam.Engine;
using Kaaranam.Evidence;
using Kaaranam.Hosting;
using Kaaranam.Rules;
using Kaaranam.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;

namespace Kaaranam.Tests.Unit;

public class EngineTests
{
    private readonly CapturedLogs _logs = new();

    private ExplanationEngine Create(IEnumerable<IResponseRule> rules, Action<KaaranamOptions>? configure = null)
    {
        var options = new KaaranamOptions();
        configure?.Invoke(options);
        return new ExplanationEngine(rules, options, new InternalErrors(_logs.CreateLogger("Kaaranam")));
    }

    private sealed class FakeRule(
        string id, Confidence? confidence, int specificity = 100, Producer producers = Producer.Any, RuleKind kind = RuleKind.Main)
        : BuiltInRule(id, producers, kind, specificity)
    {
        public override Explanation? Explain(ResponseEvidence evidence) =>
            confidence is { } level ? Explanation.Create(level, "why " + Id, "fix") : null;
    }

    private sealed class CustomRule(string id, Func<Explanation?> explain) : IResponseRule
    {
        public string Id => id;

        public Explanation? Explain(ResponseEvidence evidence) => explain();
    }

    private static readonly ResponseEvidence _error = new() { StatusCode = 418, EndpointRan = true, EndpointName = "GET /x" };

    [Fact]
    public void Producers_are_found_in_order()
    {
        var binding = new BindingFact("ParameterBindingFailed");
        var refused = new AuthorizationFact(Challenged: true, Forbidden: false);

        // Each line has the evidence of every line below it as well.
        Assert.Equal(Producer.Server, Find(new() { StatusCode = 400, RejectedByServer = true, Exception = new(), RateLimited = true, MatchedEndpoint = "405 HTTP Method Not Supported", Authorization = refused, Binding = binding }));
        Assert.Equal(Producer.Exception, Find(new() { StatusCode = 400, Exception = new(), RateLimited = true, MatchedEndpoint = "405 HTTP Method Not Supported", Authorization = refused, Binding = binding }));
        Assert.Equal(Producer.Limit, Find(new() { StatusCode = 400, RateLimited = true, MatchedEndpoint = "405 HTTP Method Not Supported", Authorization = refused, Binding = binding }));
        Assert.Equal(Producer.Routing, Find(new() { StatusCode = 405, MatchedEndpoint = "405 HTTP Method Not Supported", Authorization = refused, Binding = binding }));
        Assert.Equal(Producer.Authorization, Find(new() { StatusCode = 401, Authorization = refused, Binding = binding }));
        Assert.Equal(Producer.Binding, Find(new() { StatusCode = 400, Binding = binding }));
        Assert.Equal(Producer.App, Find(new() { StatusCode = 400 }));

        static Producer Find(ResponseEvidence evidence) => ExplanationEngine.FindProducer(evidence);
    }

    [Fact]
    public void Confidence_wins_over_specificity()
    {
        ExplanationEngine engine = Create([new FakeRule("L", Confidence.Likely, 900), new FakeRule("C", Confidence.Certain, 1)]);

        Assert.Equal("C", engine.Explain(_error)!.Main!.RuleId);
    }

    [Fact]
    public void Specificity_decides_between_equal_confidence()
    {
        ExplanationEngine engine = Create([new FakeRule("A", Confidence.Certain, 1), new FakeRule("B", Confidence.Certain, 2)]);

        Assert.Equal("B", engine.Explain(_error)!.Main!.RuleId);
    }

    [Fact]
    public void Custom_rule_wins_a_tie_but_not_against_more_confidence()
    {
        var builtIn = new FakeRule("K1", Confidence.Certain, 900);

        Assert.Equal("ACME.1", Create([builtIn, new CustomRule("ACME.1", () => Explanation.Certain("w", "f"))]).Explain(_error)!.Main!.RuleId);
        Assert.Equal("K1", Create([builtIn, new CustomRule("ACME.1", () => Explanation.Likely("w", "f"))]).Explain(_error)!.Main!.RuleId);
    }

    [Fact]
    public void Fallback_is_used_only_when_nothing_else_matches()
    {
        var fallback = new FakeRule("F", Confidence.Certain, 900, kind: RuleKind.Fallback);

        Assert.Equal("L", Create([fallback, new FakeRule("L", Confidence.Likely)]).Explain(_error)!.Main!.RuleId);
        Assert.Equal("F", Create([fallback, new FakeRule("L", null)]).Explain(_error)!.Main!.RuleId);
    }

    [Fact]
    public void Rule_of_another_producer_is_not_asked()
    {
        ExplanationEngine engine = Create([new FakeRule("R", Confidence.Certain, producers: Producer.Routing)]);

        Assert.Null(engine.Explain(_error)!.Main);
    }

    [Fact]
    public void Throwing_rule_is_skipped_and_reported_once()
    {
        ExplanationEngine engine = Create(
            [new CustomRule("ACME.1", () => throw new InvalidOperationException("marker")), new FakeRule("K1", Confidence.Certain)]);

        Assert.Equal("K1", engine.Explain(_error)!.Main!.RuleId);
        engine.Explain(_error);

        LogEntry warning = Assert.Single(_logs.Kaaranam);
        Assert.Contains("ACME.1", warning.Message);
        Assert.DoesNotContain("marker", warning.Message);
    }

    [Fact]
    public void Disabled_rule_gives_way_and_unknown_id_is_a_problem()
    {
        ExplanationEngine engine = Create(
            [new FakeRule("K1", Confidence.Certain, 2), new FakeRule("K2", Confidence.Certain, 1)],
            o =>
            {
                o.DisabledRules.Add("k1");
                o.DisabledRules.Add("K401.3");
                o.DisabledRules.Add("K999.9");
            });

        Assert.Equal("K2", engine.Explain(_error)!.Main!.RuleId);
        Assert.Contains("K999.9", Assert.Single(engine.Problems));
    }

    [Theory]
    [InlineData("K402.1")]
    [InlineData("k999")]
    [InlineData("KCORS.9")]
    [InlineData("KAPP.2")]
    [InlineData("KNONE")]
    [InlineData("")]
    public void Reserved_id_is_refused(string id)
    {
        ExplanationEngine engine = Create([new CustomRule(id, () => Explanation.Certain("w", "f"))]);

        Assert.Single(engine.Problems);
        Assert.Null(engine.Explain(_error)!.Main);
    }

    [Theory]
    [InlineData("ACME402.1")]
    [InlineData("KITCHEN.1")]
    public void Other_ids_are_free(string id) =>
        Assert.Empty(Create([new CustomRule(id, () => null)]).Problems);

    [Fact]
    public void Nothing_matches()
    {
        ExplanationResult result = Create([]).Explain(_error)!;

        Assert.Null(result.Main);
        Assert.Empty(result.Linked);
        Assert.Null(Create([]).Explain(new() { StatusCode = 200 }));
    }

    [Fact]
    public void Cors_is_main_for_a_success_and_linked_for_an_error()
    {
        ExplanationEngine engine = Create(BuiltInRules.Create());
        var blocked = new CorsFact("https://a.example", OriginAllowed: false, IsPreflight: false);

        ExplanationResult success = engine.Explain(new() { StatusCode = 200, Origin = blocked.Origin, Cors = blocked })!;
        ExplanationResult error = engine.Explain(new() { StatusCode = 418, EndpointRan = true, EndpointName = "x", Origin = blocked.Origin, Cors = blocked })!;

        Assert.Equal("KCORS.1", success.Main!.RuleId);
        Assert.Equal("KAPP.1", error.Main!.RuleId);
        Assert.Equal("KCORS.1", Assert.Single(error.Linked).RuleId);
    }

    [Fact]
    public void Hints_need_the_setting()
    {
        var rule = new CustomRule("ACME.1", () => Explanation.Hint("w", "f"));
        var success = new ResponseEvidence { StatusCode = 200 };

        Assert.Null(Create([rule]).Explain(success));
        Assert.Null(Create([rule]).Explain(_error)!.Main);
        Assert.Equal("ACME.1", Create([rule], o => o.Output.Hints = true).Explain(success)!.Main!.RuleId);
    }

    [Fact]
    public void Bad_request_behind_a_500_is_linked()
    {
        ExplanationResult result = Create(BuiltInRules.Create()).Explain(new()
        {
            StatusCode = 500,
            Exception = new BadHttpRequestException("Request body too large. The max is 10.", 413),
        })!;

        Assert.Equal("K413.1", result.Main!.RuleId);
        Assert.Equal("K500.11", Assert.Single(result.Linked).RuleId);
    }
}
