namespace Bootstrap.Modules.Todos.Domain;

/// <summary>Whether an <see cref="Item"/> is <b>Open</b> or <b>Done</b>.</summary>
internal enum ItemState
{
    Open,
    Done,
}

/// <summary>Whether an <see cref="Item"/> is <b>Overdue</b>: <b>Open</b>, with a <b>Due date</b> that has passed.</summary>
internal enum DueStatus
{
    OnTrack,
    Overdue,
}
