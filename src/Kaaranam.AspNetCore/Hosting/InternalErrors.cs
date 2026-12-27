using System.Collections.Concurrent;
using Kaaranam.Masking;
using Microsoft.Extensions.Logging;

namespace Kaaranam.Hosting;

/// <summary>Reports each kind of failure inside Kaaranam once, and never throws.</summary>
internal sealed class InternalErrors(ILogger logger)
{
    private const int MaxReported = 200;

    private readonly ConcurrentDictionary<string, bool> _reported = new();

    public void Report(string source, Exception exception)
    {
        try
        {
            if (_reported.Count < MaxReported && _reported.TryAdd(source, true))
            {
                // Only the type: the message may contain a secret or a submitted value.
                logger.LogWarning(
                    "Kaaranam failed in {Source} with {ExceptionType}. The response is not affected. This is reported once.",
                    source, exception.GetType().Name);
            }
        }
        catch (Exception)
        {
            // Logging itself failed. There is nowhere left to report it, and the request must go on.
        }
    }

    public void Warn(string message)
    {
        try
        {
            logger.LogWarning("{Message}", message);
        }
        catch (Exception)
        {
            // As above.
        }
    }
}
