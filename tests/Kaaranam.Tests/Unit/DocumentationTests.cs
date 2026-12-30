using System.Reflection;
using System.Text.RegularExpressions;
using Kaaranam.Engine;
using Kaaranam.Rules;
using Microsoft.Extensions.DependencyInjection;

namespace Kaaranam.Tests.Unit;

/// <summary>Keeps the rules and their documentation in step.</summary>
public partial class DocumentationTests
{
    private static readonly string _root = FindRoot();

    private static readonly string[] _sections = ["Cause", "What you see in the console", "Evidence", "Fix", "Example"];

    private static BuiltInRule[] AllRules()
    {
        var services = new ServiceCollection();
        services.AddKaaranamJwtBearer();
        return [.. BuiltInRules.Create(), .. services.BuildServiceProvider().GetServices<IResponseRule>().Cast<BuiltInRule>()];
    }

    private static string FindRoot()
    {
        string? directory = AppContext.BaseDirectory;
        while (directory is not null && !File.Exists(Path.Combine(directory, "Kaaranam.slnx")))
        {
            directory = Path.GetDirectoryName(directory);
        }

        return directory ?? throw new InvalidOperationException("The repository root was not found.");
    }

    [GeneratedRegex(@"^\| (K[A-Z0-9]*\.\d+) \|.*\| (?:C|L) \| (?:0\.1|1\.0) \|", RegexOptions.Multiline)]
    private static partial Regex RuleRow();

    [GeneratedRegex("^## (.+?)\\r?$", RegexOptions.Multiline)]
    private static partial Regex Section();

    /// <summary>A code block without a language is output. Samples of code name theirs.</summary>
    [GeneratedRegex("\n\n```\n([^`]+)\n```\n")]
    private static partial Regex OutputBlock();

    [Fact]
    public void Every_rule_in_the_documents_exists_and_the_other_way_round()
    {
        string document = File.ReadAllText(Path.Combine(_root, "docs", "RULES.md"));
        string[] documented = [.. RuleRow().Matches(document).Select(m => m.Groups[1].Value).Order(StringComparer.Ordinal)];
        string[] built = [.. AllRules().Select(r => r.Id).Order(StringComparer.Ordinal)];

        Assert.Equal(documented, built);
    }

    [Fact]
    public void Every_rule_has_a_page()
    {
        foreach (BuiltInRule rule in AllRules())
        {
            string page = Path.Combine(_root, "docs", "rules", rule.Id + ".md");
            Assert.True(File.Exists(page), page + " is missing");
            string text = File.ReadAllText(page);
            Assert.StartsWith("# " + rule.Id, text);
            Assert.Equal(_sections, Section().Matches(text).Select(m => m.Groups[1].Value));
        }
    }

    /// <summary>The site reads this line. Any other wording stops its build.</summary>
    [Fact]
    public void Every_rule_page_has_a_confidence_that_the_site_can_read()
    {
        foreach (BuiltInRule rule in AllRules())
        {
            string[] lines = File.ReadAllLines(Path.Combine(_root, "docs", "rules", rule.Id + ".md"));
            Assert.True(lines[2] is "Confidence: Certain" or "Confidence: Likely", rule.Id + ": " + lines[2]);
        }
    }

    [Fact]
    public void Every_rule_page_shows_the_output_of_its_rule_for_both_environments()
    {
        foreach (BuiltInRule rule in AllRules())
        {
            string text = File.ReadAllText(Path.Combine(_root, "docs", "rules", rule.Id + ".md")).ReplaceLineEndings("\n");
            string[] outputs = [.. OutputBlock().Matches(text).Select(m => m.Groups[1].Value)];

            Assert.True(outputs.Length == 2, rule.Id + " has " + outputs.Length + " outputs");
            Assert.All(outputs, o => Assert.Matches($@"(?<![\w.]){Regex.Escape(rule.Id)}(?![\w.]*\d)", o));
            Assert.Contains("\nFix:", outputs[0]);
            Assert.DoesNotContain('\n', outputs[1]);
            // The other environments are masked with Strict and have no code sample.
            Assert.DoesNotContain("***", outputs[1]);
        }
    }

    [Fact]
    public void Public_api_is_what_the_document_lists()
    {
        string document = File.ReadAllText(Path.Combine(_root, "docs", "API.md"));
        document = document[document.IndexOf("## Every public member", StringComparison.Ordinal)..];
        var documented = Regex.Matches(document, @"^\| `(\w+)` \| (.+) \|$", RegexOptions.Multiline)
            .ToDictionary(
                m => m.Groups[1].Value,
                m => Regex.Matches(m.Groups[2].Value, @"`(\w+)").Select(n => n.Groups[1].Value).Order(StringComparer.Ordinal).ToArray());

        Type[] types = [.. typeof(KaaranamOptions).Assembly.GetExportedTypes(), .. typeof(KaaranamJwtBearerExtensions).Assembly.GetExportedTypes()];
        var built = types.ToDictionary(t => t.Name, t => t
            .GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => m is not ConstructorInfo and not MethodBase { IsSpecialName: true } && m is not FieldInfo { IsSpecialName: true })
            .Select(m => m.Name).Distinct().Order(StringComparer.Ordinal).ToArray());

        Assert.Equal(documented.Keys.Order(), built.Keys.Order());
        foreach ((string type, string[] members) in built)
        {
            Assert.Equal(documented[type], members);
        }
    }
}
