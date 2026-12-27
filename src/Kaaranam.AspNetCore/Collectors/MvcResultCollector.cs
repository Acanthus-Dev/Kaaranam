using Kaaranam.Evidence;
using Kaaranam.Hosting;
using Kaaranam.Output;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Core.Infrastructure;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Kaaranam.Collectors;

/// <summary>Records MVC results and model errors, and adds the explanation to problem details results.</summary>
internal sealed class MvcResultCollector : IAlwaysRunResultFilter, IOrderedFilter
{
    public int Order => int.MinValue;

    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (RequestState.From(context.HttpContext) is not { } request)
        {
            return;
        }

        int? status = (context.Result as IStatusCodeActionResult)?.StatusCode ??
            ((context.Result as ObjectResult)?.Value as ProblemDetails)?.Status;
        if (status is null or < 400)
        {
            return;
        }

        request.Record("MVC results", evidence => evidence.AddMvc(CreateFact(context, status)));
        if (context.Result is ObjectResult { Value: ProblemDetails problem })
        {
            ProblemDetailsWriter.TryAdd(request, problem, status.Value, UsesNewtonsoft(context.HttpContext));
        }
    }

    public void OnResultExecuted(ResultExecutedContext context)
    {
        // The app may keep this object for the next request, so leave it as it was.
        if (context.Result is ObjectResult { Value: ProblemDetails problem } && RequestState.From(context.HttpContext) is not null)
        {
            problem.Extensions.Remove(ProblemDetailsWriter.FieldName);
        }
    }

    private static MvcFact CreateFact(ResultExecutingContext context, int? status)
    {
        string? missingBody = context.HttpContext.RequestServices.GetService<IOptions<MvcOptions>>()?.Value
            .ModelBindingMessageProvider.MissingRequestBodyRequiredValueAccessor();
        var errors = new List<ModelErrorFact>();
        bool bodyMissing = false;

        foreach ((string key, ModelStateEntry? entry) in context.ModelState)
        {
            foreach (ModelError error in entry?.Errors ?? [])
            {
                bodyMissing |= error.ErrorMessage == missingBody;
                errors.Add(new ModelErrorFact(key, string.IsNullOrEmpty(error.ErrorMessage) ? "is not valid" : error.ErrorMessage));
            }
        }

        return new MvcFact(context.Result.GetType().Name, status)
        {
            Errors = errors,
            BodyMissing = bodyMissing,
            BodyParameter = context.ActionDescriptor.Parameters
                .FirstOrDefault(p => p.BindingInfo?.BindingSource == BindingSource.Body)?.Name,
            AntiforgeryFailed = context.Result is IAntiforgeryValidationFailedResult,
            RequiresHttps = context.Filters.OfType<RequireHttpsAttribute>().Any(),
        };
    }

    private static bool UsesNewtonsoft(HttpContext context) =>
        context.RequestServices.GetService<IOptions<MvcOptions>>()?.Value.OutputFormatters
            .Any(f => f.GetType().Name.Contains("Newtonsoft", StringComparison.Ordinal)) == true;
}
