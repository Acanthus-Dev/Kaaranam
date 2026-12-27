namespace Kaaranam.Output;

/// <summary>Lets the same rule on the same route through once per window, and counts the rest.</summary>
internal sealed class RepeatSuppressor(TimeSpan window, TimeProvider time)
{
    public const int MaxEntries = 1_000;

    private readonly Dictionary<(string Rule, string Route), Entry> _entries = [];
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

    /// <param name="rule">The rule ID.</param>
    /// <param name="route">The route pattern, or an empty string when no route is known.</param>
    /// <param name="skipped">How many entries were held back since the last one that was let through.</param>
    public bool ShouldWrite(string rule, string route, out int skipped)
    {
        skipped = 0;
        if (window <= TimeSpan.Zero)
        {
            return true;
        }

        long now = time.GetTimestamp();
        lock (_lock)
        {
            if (_entries.TryGetValue((rule, route), out Entry? entry))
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

            _entries[(rule, route)] = new Entry { WrittenAt = now };
            return true;
        }
    }

    private void MakeRoom(long now)
    {
        foreach (var key in _entries.Where(e => time.GetElapsedTime(e.Value.WrittenAt, now) >= window).Select(e => e.Key).ToList())
        {
            _entries.Remove(key);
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
