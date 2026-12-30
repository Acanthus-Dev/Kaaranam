using Kaaranam.Engine;
using Kaaranam.Rules;

namespace Kaaranam.Output;

/// <summary>What makes two explanations the same problem. The caller controls no part of it.</summary>
/// <param name="Rule">The rule ID.</param>
/// <param name="Route">The route pattern, or an empty string when no route is known.</param>
/// <param name="Status">The status code of the response.</param>
/// <param name="Exception">The type name of the root exception, or null when there is none.</param>
/// <param name="Linked">The IDs of the linked rules.</param>
internal readonly record struct RepeatKey(string Rule, string Route, int Status, string? Exception, string Linked)
{
    public static RepeatKey For(ExplanationResult result) => new(
        result.Main?.RuleId ?? ExplanationResult.NoRuleId,
        result.Evidence.RoutePattern ?? "",
        result.Evidence.StatusCode,
        result.Evidence.Exception is { } exception ? ExceptionChain.Root(exception).GetType().FullName : null,
        string.Join(',', result.Linked.Select(l => l.RuleId)));
}

/// <summary>Lets the same problem through once per window, and counts the rest.</summary>
internal sealed class RepeatSuppressor(TimeSpan window, TimeProvider time)
{
    public const int MaxEntries = 1_000;

    private readonly Dictionary<RepeatKey, Entry> _entries = [];
    private readonly Lock _lock = new();

    public int Count
    {
        get
        {
            lock (_lock)
            {
                return _entries.Count;
            }
        }
    }

    /// <param name="key">The problem.</param>
    /// <param name="skipped">How many entries were held back since the last one that was let through.</param>
    public bool ShouldWrite(RepeatKey key, out int skipped)
    {
        skipped = 0;
        if (window <= TimeSpan.Zero)
        {
            return true;
        }

        long now = time.GetTimestamp();
        lock (_lock)
        {
            if (_entries.TryGetValue(key, out Entry? entry))
            {
                if (time.GetElapsedTime(entry.WrittenAt, now) < window)
                {
                    entry.Skipped++;
                    return false;
                }

                skipped = entry.Skipped;
                entry.Skipped = 0;
                entry.WrittenAt = now;
                return true;
            }

            if (_entries.Count >= MaxEntries)
            {
                MakeRoom(now);
            }

            _entries[key] = new Entry { WrittenAt = now };
            return true;
        }
    }

    private void MakeRoom(long now)
    {
        foreach (RepeatKey old in _entries.Where(e => time.GetElapsedTime(e.Value.WrittenAt, now) >= window).Select(e => e.Key).ToList())
        {
            _entries.Remove(old);
        }

        if (_entries.Count >= MaxEntries)
        {
            _entries.Remove(_entries.MinBy(e => e.Value.WrittenAt).Key);
        }
    }

    private sealed class Entry
    {
        public long WrittenAt { get; set; }

        public int Skipped { get; set; }
    }
}
