using Microsoft.Extensions.Logging;

namespace Kaaranam.Hosting;

/// <summary>Creates the runtime once, when the app starts.</summary>
internal sealed class KaaranamHost(IServiceProvider services, ILoggerFactory loggerFactory)
{
    private KaaranamRuntime? _runtime;

    /// <summary>Creates the runtime, or returns null if that fails. The app then runs without Kaaranam.</summary>
    public KaaranamRuntime? Start()
    {
        ILogger logger = loggerFactory.CreateLogger(KaaranamRuntime.LogCategory);
        var errors = new InternalErrors(logger);
        try
        {
            _runtime ??= new KaaranamRuntime(services, errors, logger);
            return _runtime;
        }
        catch (Exception exception)
        {
            errors.Report("startup", exception);
            return null;
        }
    }
}
