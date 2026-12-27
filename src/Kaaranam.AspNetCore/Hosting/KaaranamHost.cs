using Microsoft.Extensions.Logging;

namespace Kaaranam.Hosting;

/// <summary>Holds the runtime, so that the container disposes it with the app.</summary>
internal sealed class KaaranamHost(IServiceProvider services, ILoggerFactory loggerFactory) : IDisposable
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

    public void Dispose() => _runtime?.Dispose();
}
