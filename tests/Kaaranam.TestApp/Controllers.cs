using Microsoft.AspNetCore.Mvc;

namespace Kaaranam.TestApp;

[ApiController]
[Route("api/orders")]
public sealed class OrdersController : ControllerBase
{
    [HttpGet("{id:int}")]
    public IActionResult Get(int id) => id == 1 ? Ok(new Order()) : NotFound();

    [HttpPost]
    public IActionResult Create(Order order) => Ok(order);

    [HttpPost("reject")]
    public IActionResult Reject(Order order) => BadRequest();

    [HttpGet("problem")]
    public IActionResult ProblemResult() => Problem(statusCode: 409, title: "Conflict here");

    [HttpGet("forbidden")]
    public IActionResult Forbidden() => StatusCode(403);

    [HttpGet("json-only")]
    [Produces("application/json")]
    public Order JsonOnly() => new();

    [HttpPost("xml-only")]
    [Consumes("application/xml")]
    public IActionResult XmlOnly() => Ok();

    [HttpPost("https")]
    [RequireHttps]
    public IActionResult Https() => Ok();

    [HttpGet("throw")]
    public IActionResult Throw() => throw new InvalidOperationException("The order store is closed");
}

public sealed class PlainController : Controller
{
    [HttpPost("/plain/order")]
    public IActionResult Create([FromForm] Order order) => ModelState.IsValid ? Ok() : BadRequest(ModelState);

    [HttpPost("/plain/protected")]
    [ValidateAntiForgeryToken]
    public IActionResult Protected() => Ok();
}
