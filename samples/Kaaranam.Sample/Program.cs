// A small app that fails in many ways. Run it with "dotnet run --project samples/Kaaranam.Sample --framework net10.0",
// open the addresses below, and read the explanations in the console.
//
//   GET  /                     works: no explanation
//   GET  /orders/abc           404: a route constraint was not met
//   GET  /ordrs                404: no route, with a suggestion
//   GET  /orders/99            404: the endpoint did not find the order
//   GET  /search               400: a required parameter is missing
//   POST /orders               400: send { "quantity": "many" } as JSON
//   GET  /reports              401 without a token, 403 with one
//   GET  /broken               500: a service is not registered
//   GET  /licence              402: explained by the app's own rule
//
// For a token without the needed role, run this in the sample's folder:
//   dotnet user-jwts create --name Asha --audience http://localhost
// It writes the settings that the app needs to appsettings.Development.json.
using Kaaranam;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddAuthentication().AddJwtBearer();
builder.Services.AddAuthorization();
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins("https://shop.example")));

// After the calls above.
builder.Services.AddKaaranam();
builder.Services.AddKaaranamJwtBearer();
builder.Services.AddKaaranamRule<LicenceExpiredRule>();

WebApplication app = builder.Build();

app.UseCors();

app.MapGet("/", () => "Kaaranam sample. Program.cs lists the addresses to try.");
app.MapGet("/orders/{id:int}", (int id) => id == 1 ? Results.Ok(new Order(3)) : Results.NotFound());
app.MapPost("/orders", (Order order) => Results.Ok(order));
app.MapGet("/search", (string text) => "Searched for " + text);
app.MapGet("/reports", () => "The reports").RequireAuthorization(p => p.RequireRole("Manager"));
app.MapGet("/broken", (IServiceProvider services) => services.GetRequiredService<IReportStore>().ToString());
app.MapGet("/licence", () => Results.StatusCode(StatusCodes.Status402PaymentRequired));

app.Run();

internal sealed record Order(int Quantity);

internal interface IReportStore;

internal sealed class LicenceExpiredRule : IResponseRule
{
    public string Id => "ACME402.1";

    public Explanation? Explain(ResponseEvidence evidence) =>
        evidence.StatusCode == 402 && evidence.EndpointRan
            ? Explanation.Certain(why: "The customer's licence has expired", fix: "Renew it in the admin portal")
            : null;
}
