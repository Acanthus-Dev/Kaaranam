using Kaaranam.Masking;

namespace Kaaranam.Tests.Unit;

public class MaskingTests
{
    private const string Jwt = "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiJhbGljZSJ9.c2lnbmF0dXJlLW1hcmtlcg";

    private static Masker Create(MaskingLevel level, Action<KaaranamMaskingOptions>? configure = null)
    {
        var options = new KaaranamMaskingOptions { Level = level };
        configure?.Invoke(options);
        return new Masker(options);
    }

    [Theory]
    [InlineData("Name", "Orders", "Orders", "Orders", "Orders")]
    [InlineData("Input", "submitted", "submitted", "su***", "***")]
    [InlineData("Input", "abcd", "abcd", "***", "***")]
    [InlineData("Personal", "alice@example.com", "alice@example.com", "al***", "***")]
    [InlineData("Configuration", "Manager", "Manager", "Manager", "***")]
    [InlineData("ExceptionText", "It broke", "It broke", "It broke", "***")]
    public void Every_class_at_every_level(string maskClass, string value, string off, string standard, string strict)
    {
        var masked = new MaskedValue(Enum.Parse<MaskClass>(maskClass), value);

        Assert.Equal(off, Create(MaskingLevel.Off).Render(masked));
        Assert.Equal(standard, Create(MaskingLevel.Standard).Render(masked));
        Assert.Equal(strict, Create(MaskingLevel.Strict).Render(masked));
    }

    [Fact]
    public void Exception_text_in_strict_is_the_type_name()
    {
        var value = MaskedValue.Message(new InvalidOperationException("detail"));

        Assert.Equal("InvalidOperationException", Create(MaskingLevel.Strict).Render(value));
    }

    public static TheoryData<string, string> Secrets() => new()
    {
        { Jwt, "c2lnbmF0dXJlLW1hcmtlcg" },
        { $"The token '{Jwt}' was refused", "eyJzdWIiOiJhbGljZSJ9" },
        { "eyJhbGciOiJkaXIifQ..aXY.Y2lwaGVy.dGFnLW1hcmtlcg", "dGFnLW1hcmtlcg" },
        { "Header was Bearer marker-1", "marker-1" },
        { "Header was Basic bWFya2VyLTI=", "bWFya2VyLTI" },
        { "Authorization: ApiKey marker-3", "marker-3" },
        { "Cookie: session=marker-4; other=marker-4b", "marker-4" },
        { "Server=db;User Id=sa;Password=marker-5;Encrypt=true", "marker-5" },
        { "Server=db;Pwd='marker 6';", "marker 6" },
        { "Server=db;Password=\"marker;7\";", "marker;7" },
        { "AccountName=x;AccountKey=marker8==;EndpointSuffix=y", "marker8" },
        { "Endpoint=sb://x/;SharedAccessKeyName=n;SharedAccessKey=marker9=", "marker9" },
        { "https://x.blob/y?sv=1&sig=marker10%3D", "marker10" },
        { "postgres://admin:marker11@db/shop", "marker11" },
        { "{\"password\":\"marker 12\",\"name\":\"x\"}", "marker 12" },
        { "{\"password\":\"mark\\\"er13\"}", "er13" },
        { "{\\\"password\\\":\\\"marker14\\\"}", "marker14" },
        { "{\"password\":\"cut off marker", "marker" },
        { "Server=db;Password=\"a\"\"marker\";", "marker" },
        { "client_secret=marker15&x=1", "marker15" },
        { "newPassword: marker16", "marker16" },
        { "x-api-key: marker17", "marker17" },
        { "pin=8642", "8642" },
        { "cardNumber = 4111111111111111", "4111111111111111" },
        { "aadhaar: 999988887777", "999988887777" },
        { "-----BEGIN PRIVATE KEY-----\nmarker18\nmarker18\n-----END PRIVATE KEY-----", "marker18" },
        { "-----BEGIN RSA PRIVATE KEY-----\nmarker19", "marker19" },
    };

    [Theory]
    [MemberData(nameof(Secrets))]
    public void Secrets_are_hidden_in_every_class_at_every_level(string text, string marker)
    {
        foreach (MaskingLevel level in Enum.GetValues<MaskingLevel>())
        {
            Masker masker = Create(level);
            foreach (MaskClass maskClass in Enum.GetValues<MaskClass>())
            {
                Assert.DoesNotContain(marker, masker.Render(new MaskedValue(maskClass, text)));
            }

            Assert.DoesNotContain(marker, masker.Render(MaskedText.Untrusted(text)));
        }
    }

    [Theory]
    [InlineData("Unable to resolve service for type 'Shop.IOrders'")]
    [InlineData("The spinning wheel: 4 turns")]
    [InlineData("Column 'company: x' is unknown")]
    public void Ordinary_text_is_kept(string text) =>
        Assert.Equal(text, Create(MaskingLevel.Off).Render(MaskedValue.Message(text)));

    [Theory]
    [InlineData("password", true)]
    [InlineData("$.user.newPassword", true)]
    [InlineData("items[0].pin", true)]
    [InlineData("spin", false)]
    [InlineData("quantity", false)]
    public void Values_of_secret_fields_are_hidden(string field, bool hidden)
    {
        string shown = Create(MaskingLevel.Off).Render(MaskedValue.Input("plain-value", field));

        Assert.Equal(hidden ? "***" : "plain-value", shown);
    }

    [Fact]
    public void Clearing_the_field_names_does_not_turn_off_secret_removal()
    {
        Masker masker = Create(MaskingLevel.Off, o => o.Fields.Clear());

        Assert.Equal("password=***", masker.Render(MaskedValue.Message("password=marker")));
    }

    [Fact]
    public void Apps_can_hide_more()
    {
        Masker masker = Create(MaskingLevel.Off, o =>
        {
            o.Fields.Add("employeeCode");
            o.Patterns.Add(@"ORD-\d+");
            o.ClaimTypes.Add("department");
        });

        Assert.Equal("employeeCode=***", masker.Render(MaskedValue.Message("employeeCode=E77")));
        Assert.Equal("Order *** failed", masker.Render(MaskedValue.Message("Order ORD-123 failed")));
        Assert.Equal("***", masker.Render(MaskedValue.Config("Finance") with { ClaimType = "department" }));
    }

    [Fact]
    public void Slow_pattern_hides_the_whole_value()
    {
        Masker masker = Create(MaskingLevel.Off, o => o.Patterns.Add("^(a+)+$"));

        Assert.Equal("***", masker.Render(MaskedValue.Message(new string('a', 40) + "!")));
    }

    [Fact]
    public void Invalid_pattern_is_reported_and_ignored()
    {
        Masker masker = Create(MaskingLevel.Off, o => o.Patterns.Add("("));

        Assert.Equal(["("], masker.Scrubber.InvalidPatterns);
        Assert.Equal("text", masker.Render(MaskedValue.Message("text")));
    }

    [Fact]
    public void Values_cannot_forge_log_lines() =>
        Assert.Equal("a 500 GET /fake", Create(MaskingLevel.Off).Render(MaskedValue.Input("a\r\n500 GET /fake")));

    [Fact]
    public void Hidden_value_switches_to_a_sentence_that_still_makes_sense()
    {
        MaskedText text = MaskedText.Of("Needs role {0}", MaskedValue.Config("Manager")).IfHidden("Needs a role");

        Assert.Equal("Needs role Manager", Create(MaskingLevel.Standard).Render(text));
        Assert.Equal("Needs a role", Create(MaskingLevel.Strict).Render(text));
    }
}
