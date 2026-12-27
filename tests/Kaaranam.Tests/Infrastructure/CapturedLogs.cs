using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Kaaranam.Tests.Infrastructure;

public sealed record LogEntry(string Category, LogLevel Level, EventId Event, string Message, IReadOnlyDictionary<string, object?> Values, Exception? Exception);

/// <summary>Stands in for the app's own log provider.</summary>
public sealed class CapturedLogs : ILoggerProvider
{
    private readonly ConcurrentQueue<LogEntry> _entries = new();

    public IReadOnlyList<LogEntry> All => [.. _entries];

    public IReadOnlyList<LogEntry> Kaaranam => [.. _entries.Where(e => e.Category == "Kaaranam")];

    /// <summary>Entries about responses, without startup warnings and errors.</summary>
    public IReadOnlyList<LogEntry> Explanations => [.. Kaaranam.Where(e => e.Values.ContainsKey("RuleId"))];

    public IReadOnlyList<LogEntry> Warnings => [.. Kaaranam.Where(e => !e.Values.ContainsKey("RuleId"))];

    public ILogger CreateLogger(string categoryName) => new Logger(categoryName, _entries);

    public void Dispose()
    {
    }

    private sealed class Logger(string category, ConcurrentQueue<LogEntry> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var values = new Dictionary<string, object?>();
            foreach ((string key, object? value) in state as IEnumerable<KeyValuePair<string, object?>> ?? [])
            {
                values[key] = value;
            }

            entries.Enqueue(new LogEntry(category, logLevel, eventId, formatter(state, exception), values, exception));
        }
    }
}
