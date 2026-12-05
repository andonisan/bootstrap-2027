using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.Logging;

namespace Bootstrap.Modules.Todos.Telemetry;

/// <summary>
/// The spans and metrics the Todos module promises. observability/telemetry-catalog.json lists them,
/// the functional tests prove they are emitted, and the dashboards and alerts may only query them.
/// </summary>
internal sealed partial class TodosTelemetry
{
    // Named after the assembly: the service defaults listen to every "Bootstrap.*" source and meter.
    public const string Name = "Bootstrap.Modules.Todos";

    public const string ListIdTag = "todos.list.id";
    public const string ItemIdTag = "todos.item.id";

    public static readonly ActivitySource Source = new(Name);

    // From a minute to a month: an item is done in minutes or in weeks, never in milliseconds.
    private static readonly double[] TimeToCompleteBuckets = [60, 600, 3600, 21_600, 86_400, 259_200, 604_800, 2_592_000];

    private readonly Counter<long> _listsCreated;
    private readonly Counter<long> _itemsAdded;
    private readonly Counter<long> _itemsCompleted;
    private readonly Counter<long> _itemsReopened;
    private readonly Histogram<double> _timeToComplete;
    private readonly ILogger<TodosTelemetry> _logger;

    public TodosTelemetry(IMeterFactory meters, ILogger<TodosTelemetry> logger)
    {
        _logger = logger;
        var meter = meters.Create(Name);
        _listsCreated = meter.CreateCounter<long>("bootstrap.todos.lists.created", "{list}", "Lists created");
        _itemsAdded = meter.CreateCounter<long>("bootstrap.todos.items.added", "{item}", "Items added to a list");
        _itemsCompleted = meter.CreateCounter<long>("bootstrap.todos.items.completed", "{item}", "Items that went from open to done");
        _itemsReopened = meter.CreateCounter<long>("bootstrap.todos.items.reopened", "{item}", "Items that went from done to open");
        _timeToComplete = meter.CreateHistogram("bootstrap.todos.items.time_to_complete", "s",
            "Time from adding an item to completing it", advice: new InstrumentAdvice<double> { HistogramBucketBoundaries = TimeToCompleteBuckets });

        // A series that appears with its first increment hides that increment from rate() and increase():
        // every counter starts at zero.
        _listsCreated.Add(0);
        _itemsAdded.Add(0);
        _itemsCompleted.Add(0);
        _itemsReopened.Add(0);
    }

    /// <summary>Starts the span of one operation on a list, or on one of its items.</summary>
    public static Activity? StartActivity(string name, Guid? listId = null, Guid? itemId = null)
    {
        var activity = Source.StartActivity(name);
        if (activity is not null)
            Tag(activity, listId, itemId);
        return activity;
    }

    public static void Tag(Activity? activity, Guid? listId, Guid? itemId = null)
    {
        if (listId is { } list)
            activity?.SetTag(ListIdTag, list.ToString());
        if (itemId is { } item)
            activity?.SetTag(ItemIdTag, item.ToString());
    }

    public void ListCreated() => _listsCreated.Add(1);

    public void ItemAdded() => _itemsAdded.Add(1);

    public void ItemCompleted(Guid listId, Guid itemId, TimeSpan sinceAdded)
    {
        _itemsCompleted.Add(1);
        _timeToComplete.Record(Math.Max(0, sinceAdded.TotalSeconds));
        Log.ItemCompleted(_logger, itemId, listId);
    }

    public void ItemReopened(Guid listId, Guid itemId)
    {
        _itemsReopened.Add(1);
        Log.ItemReopened(_logger, itemId, listId);
    }

    private static partial class Log
    {
        [LoggerMessage(EventId = 1001, EventName = "TodoItemCompleted", Level = LogLevel.Information, Message = "Item {ItemId} of list {ListId} completed")]
        public static partial void ItemCompleted(ILogger logger, Guid itemId, Guid listId);

        [LoggerMessage(EventId = 1002, EventName = "TodoItemReopened", Level = LogLevel.Information, Message = "Item {ItemId} of list {ListId} reopened")]
        public static partial void ItemReopened(ILogger logger, Guid itemId, Guid listId);
    }
}
