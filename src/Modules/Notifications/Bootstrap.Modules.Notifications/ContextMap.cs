using Bootstrap.BuildingBlocks.Modules;

// Notifications reads Todos' events in Handlers/ and hands its domain only strings and dates (Notification.ItemAssigned).
[assembly: ContextRelationship("Todos", RelationshipPattern.AntiCorruptionLayer)]
