using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Kaaranam.Hosting;

/// <summary>Places Kaaranam outside every other middleware and runs the startup check.</summary>
internal sealed class KaaranamStartupFilter(KaaranamHost host) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        if (host.Start() is { Options.Enabled: true } runtime)
        {
            try
            {
                StartupCheck.Run(app.ApplicationServices, runtime);
            }
            catch (Exception exception)
            {
                runtime.Errors.Report("startup", exception);
            }

            app.Use(following => new KaaranamMiddleware(following, runtime).InvokeAsync);
        }

        next(app);
    };
}
