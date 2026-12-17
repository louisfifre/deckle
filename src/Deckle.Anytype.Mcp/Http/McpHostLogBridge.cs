using System.Collections.Concurrent;
using Deckle.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Deckle.Anytype.Mcp;

internal sealed class McpHostLogBridge : ILoggerProvider
{
    private readonly ConcurrentDictionary<string, Problem> _problems = new(StringComparer.Ordinal);

    private sealed record Problem(string Category, string EventName, string ExType, int Occurrences, int Counted);

    public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);

    public void Dispose()
    {
        foreach (Problem problem in _problems.Values)
        {
            if (problem.Occurrences > 1 && problem.Occurrences != problem.Counted)
            {
                DeckleAnytypeMcpSource.Log.HostInternalLogCounted(
                    problem.Category, problem.EventName, problem.Occurrences, problem.ExType);
            }
        }
    }

    private void Write(string category, EventId eventId, LogLevel level, Exception? exception)
    {
        string eventName = eventId.Name ?? eventId.Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        string exType = ExceptionTypeName.Of(exception);
        Problem problem = _problems.AddOrUpdate(
            category + "|" + eventName,
            _ => new Problem(category, eventName, exType, 1, 0),
            (_, known) => known with { Occurrences = known.Occurrences + 1 });
        if (problem.Occurrences == 1)
        {
            DeckleAnytypeMcpSource.Log.HostInternalLog(category, eventName, level.ToString(), exType);
            return;
        }

        DeckleAnytypeMcpSource.Log.HostInternalLogRepeated(category, eventName, problem.Occurrences, exType);
        if (IsPowerOfTen(problem.Occurrences))
        {
            DeckleAnytypeMcpSource.Log.HostInternalLogCounted(category, eventName, problem.Occurrences, exType);
            _problems.TryUpdate(
                category + "|" + eventName,
                problem with { Counted = problem.Occurrences },
                problem);
        }
    }

    private static bool IsPowerOfTen(int value)
    {
        if (value < 10) return false;
        while (value % 10 == 0) value /= 10;
        return value == 1;
    }

    private sealed class Logger(McpHostLogBridge owner, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) =>
            logLevel >= LogLevel.Warning && logLevel != LogLevel.None;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            owner.Write(category, eventId, logLevel, exception);
        }
    }
}
