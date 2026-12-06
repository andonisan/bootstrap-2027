using System.Diagnostics;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;

namespace Bootstrap.Modules.Todos.FunctionalTests;

/// <summary>One log record, copied out of the exporter: OpenTelemetry reuses the LogRecord after export.</summary>
public sealed record CapturedLog(string? Category, string? EventName, ActivityTraceId TraceId, IReadOnlyDictionary<string, object?> Attributes)
{
    /// <summary>The values of the log scopes the record was written in, by key; the last scope wins.</summary>
    public IReadOnlyDictionary<string, object?> Scopes { get; init; } = new Dictionary<string, object?>(StringComparer.Ordinal);
}

/// <summary>
/// What the API exports, kept in memory. The exporters hang off the same OpenTelemetry pipeline the
/// service defaults build, so a source or meter the pipeline does not listen to shows up here as missing.
/// </summary>
public sealed class TelemetryCapture
{
    private readonly SynchronizedList<Activity> _spans = new();
    private readonly Lock _gate = new();
    private readonly List<(Func<Activity, bool> Match, TaskCompletionSource<Activity> Found)> _waiters = [];

    public TelemetryCapture() => _spans.Added = Release;
    private readonly SynchronizedList<MetricSnapshot> _metrics = new();
    private readonly SynchronizedList<CapturedLog> _logs = new();

    public ICollection<Activity> SpanSink => _spans;

    public ICollection<MetricSnapshot> MetricSink => _metrics;

    public BaseExporter<LogRecord> LogExporter => new LogCopier(_logs);

    public IReadOnlyList<Activity> Spans => _spans.Snapshot();

    public IReadOnlyList<CapturedLog> Logs => _logs.Snapshot();

    /// <summary>
    /// The first exported span that matches, already exported or yet to come: the outbox dispatches after the
    /// request returns, so its spans arrive later. Fails after <paramref name="timeout"/>.
    /// </summary>
    public Task<Activity> SpanAsync(Func<Activity, bool> match, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var found = new TaskCompletionSource<Activity>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            if (_spans.Snapshot().FirstOrDefault(match) is { } span)
                return Task.FromResult(span);
            _waiters.Add((match, found));
        }
        return found.Task.WaitAsync(timeout, cancellationToken);
    }

    private void Release(Activity span)
    {
        lock (_gate)
        {
            foreach (var waiter in _waiters.Where(waiter => waiter.Match(span)).ToArray())
            {
                waiter.Found.TrySetResult(span);
                _waiters.Remove(waiter);
            }
        }
    }

    /// <summary>The latest cumulative snapshot of a metric, or null if it was never exported.</summary>
    public MetricSnapshot? Latest(string metric) => _metrics.Snapshot().LastOrDefault(snapshot => snapshot.Name == metric);

    public IReadOnlySet<string> MetricNames => _metrics.Snapshot().Select(snapshot => snapshot.Name).ToHashSet(StringComparer.Ordinal);

    private sealed class LogCopier(SynchronizedList<CapturedLog> logs) : BaseExporter<LogRecord>
    {
        public override ExportResult Export(in Batch<LogRecord> batch)
        {
            foreach (var record in batch)
            {
                var attributes = (record.Attributes ?? []).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
                var scopes = new Dictionary<string, object?>(StringComparer.Ordinal);
                record.ForEachScope(static (scope, values) =>
                {
                    foreach (var (key, value) in scope)
                        values[key] = value;
                }, scopes);
                logs.Add(new CapturedLog(record.CategoryName, record.EventId.Name, record.TraceId, attributes) { Scopes = scopes });
            }

            return ExportResult.Success;
        }
    }

    /// <summary>A list the exporters write from request threads while a test reads it.</summary>
    private sealed class SynchronizedList<T> : ICollection<T>
    {
        private readonly List<T> _items = [];
        private readonly Lock _gate = new();

        public int Count
        {
            get
            {
                lock (_gate)
                    return _items.Count;
            }
        }

        public bool IsReadOnly => false;

        /// <summary>Called after each item is added, outside the list's lock.</summary>
        public Action<T>? Added { get; set; }

        public void Add(T item)
        {
            lock (_gate)
                _items.Add(item);
            Added?.Invoke(item);
        }

        public void Clear()
        {
            lock (_gate)
                _items.Clear();
        }

        public bool Contains(T item)
        {
            lock (_gate)
                return _items.Contains(item);
        }

        public void CopyTo(T[] array, int arrayIndex)
        {
            lock (_gate)
                _items.CopyTo(array, arrayIndex);
        }

        public bool Remove(T item)
        {
            lock (_gate)
                return _items.Remove(item);
        }

        public List<T> Snapshot()
        {
            lock (_gate)
                return [.. _items];
        }

        public IEnumerator<T> GetEnumerator() => Snapshot().GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
