using System.ComponentModel.DataAnnotations;

namespace Kaaranam.TestApp;

#pragma warning disable ASP0029 // Minimal API validation was marked experimental in .NET 10.
[Microsoft.Extensions.Validation.ValidatableType]
#pragma warning restore ASP0029
public sealed class Order
{
    [Range(1, 10)]
    public int Quantity { get; set; } = 1;

    [Required]
    public string? Product { get; set; } = "Tea";

    [StringLength(100, MinimumLength = 8, ErrorMessage = "Too short")]
    public string? Password { get; set; }
}

public sealed class Node
{
    public Node? Next { get; set; }
}

public interface IMissingService;

public sealed class NeedsMissingService(IMissingService missing)
{
    public IMissingService Missing => missing;
}

public sealed class ScopedThing;
