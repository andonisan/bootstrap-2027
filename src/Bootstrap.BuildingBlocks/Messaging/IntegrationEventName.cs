using System.Text.Json;

namespace Bootstrap.BuildingBlocks.Messaging;

internal static class IntegrationEventName
{
    public static readonly JsonSerializerOptions Json = JsonSerializerOptions.Web;

    public static string Of(Type type) => type.FullName ?? type.Name;
}
