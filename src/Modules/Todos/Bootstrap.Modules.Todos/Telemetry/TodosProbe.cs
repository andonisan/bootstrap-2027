using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.Modules.Todos.Domain;

namespace Bootstrap.Modules.Todos.Telemetry;

internal sealed class TodosProbe(TodosTelemetry telemetry) :
    IDomainEventHandler<ListCreated>, IDomainEventHandler<ItemAdded>, IDomainEventHandler<ItemCompleted>, IDomainEventHandler<ItemReopened>
{
    public void Handle(ListCreated domainEvent) => telemetry.ListCreated();

    public void Handle(ItemAdded domainEvent) => telemetry.ItemAdded();

    public void Handle(ItemCompleted domainEvent) =>
        telemetry.ItemCompleted(domainEvent.ListId.Value, domainEvent.ItemId.Value, domainEvent.OccurredAt.Value - domainEvent.AddedAt.Value);

    public void Handle(ItemReopened domainEvent) => telemetry.ItemReopened(domainEvent.ListId.Value, domainEvent.ItemId.Value);
}
