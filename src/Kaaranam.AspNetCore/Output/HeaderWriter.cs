using Kaaranam.Engine;
using Kaaranam.Hosting;
using Microsoft.AspNetCore.Http;

namespace Kaaranam.Output;

/// <summary>Writes the rule IDs, and nothing else, to a response header.</summary>
internal static class HeaderWriter
{
    public const string HeaderName = "X-Kaaranam";

    public static Task OnStarting(RequestState state)
    {
        try
        {
            state.WriteHeader();
        }
        catch (Exception exception)
        {
            state.Runtime.Errors.Report("header", exception);
        }

        return Task.CompletedTask;
    }

    public static void Write(HttpContext context, ExplanationResult? result)
    {
        if (result?.Main is { } main)
        {
            context.Response.Headers[HeaderName] = string.Join(", ", [main.RuleId, .. result.Linked.Select(l => l.RuleId)]);
        }
    }
}
