using Kaaranam.Engine;

namespace Kaaranam.Rules;

/// <summary>Every rule in this package. docs/RULES.md is the source of truth for matching and wording.</summary>
internal static class BuiltInRules
{
    public static BuiltInRule[] Create() =>
    [
        new BindingFailedRule(), new RequiredParameterRule(), new InvalidJsonRule(), new MissingBodyRule(),
        new ValidationRule(), new AntiforgeryRule(), new CrossSiteRule(), new HostNotAllowedRule(),
        new MalformedRequestRule(), new EndpointReturned400Rule(),

        new NoCredentialsRule(), new HeaderNotReadRule(), new WrongSchemeRule(), new AuthenticationNotRunRule(),
        new EndpointReturned401Rule(), new CredentialsRejectedRule(),

        new MissingRoleRule(), new MissingClaimRule(), new MisplacedRoleRule(), new RequirementNotMetRule(),
        new HttpsRequiredRule(), new WebSocketOriginRule(), new EndpointReturned403Rule(),

        new NoRouteRule(), new ConstraintRule(), new EndpointReturned404Rule(), new StaticFileRule(),

        new MethodNotAllowedRule(), new PreflightReachedRoutingRule(), new NotAcceptableRule(),
        new TooLargeRule(), new UnsupportedMediaTypeRule(),

        new OriginNotAllowedRule(), new PreflightNotAllowedRule(), new CorsNotEvaluatedRule(), new NoCorsPolicyRule(),

        new RateLimitRule(), new HealthCheckRule(), new RequestTimeoutRule(),

        new ServiceNotRegisteredRule(), new ScopedServiceRule(), new ObjectCycleRule(), new PostgresDateRule(),
        new DbContextInUseRule(), new DatabaseRule(), new MiddlewareMissingRule(), new NoDefaultSchemeRule(),
        new AmbiguousRouteRule(), new NullValueRule(), new BadRequestAs500Rule(), new OtherExceptionRule(),

        new EndpointReturnedOtherRule(),
    ];
}

/// <summary>Short forms that the rule files share.</summary>
internal static class RuleText
{
    /// <summary>"System.Int32" and "Shop.Orders.IOrderStore" become "Int32" and "IOrderStore". "Nullable&lt;int&gt;" becomes "int", and arrays keep their "[]".</summary>
    public static string ShortType(string? type)
    {
        if (string.IsNullOrEmpty(type))
        {
            return "a value";
        }

        if (type.EndsWith("[]", StringComparison.Ordinal))
        {
            return ShortType(type[..^2]) + "[]";
        }

        const string nullable = "Nullable<";
        if (type.StartsWith(nullable, StringComparison.Ordinal) && type.EndsWith('>'))
        {
            return ShortType(type[nullable.Length..^1]);
        }

        int generic = type.IndexOfAny(['`', '<', '[']);
        int end = generic < 0 ? type.Length : generic;
        int start = type.LastIndexOfAny(['.', '+'], end - 1) + 1;
        string name = type[start..end];
        return generic < 0 ? name : name + "<…>";
    }
}
