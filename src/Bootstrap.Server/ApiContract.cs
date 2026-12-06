using Bootstrap.BuildingBlocks.Http;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Bootstrap.Server;

/// <summary>The OpenAPI document of the API, the contract that contracts/openapi.json publishes.</summary>
internal static class ApiContract
{
    public static IServiceCollection AddApiContract(this IServiceCollection services) =>
        // OpenAPI 3.1, not the 3.2 default of .NET 11: the validators and EventCatalog read 3.1.
        services.AddOpenApi(options =>
        {
            options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1;
            // Every use case nests a type named Request; its schema is named after the use case (CreateListRequest), as before
            // the slices, so the published contract keeps its names.
            options.CreateSchemaReferenceId = type => type.Type is { IsNested: true, Name: "Request", DeclaringType: { } useCase }
                ? useCase.Name + "Request"
                : OpenApiOptions.CreateDefaultSchemaReferenceId(type);
            // A text field's limit is the value object's, on the request property; the validator checks it through the factory.
            options.AddSchemaTransformer((schema, context, _) =>
            {
                if (context.JsonPropertyInfo?.AttributeProvider?.GetCustomAttributes(typeof(MaxTextAttribute), inherit: false) is [MaxTextAttribute text, ..])
                {
                    schema.MaxLength = text.Length;
                    schema.MinLength = 0;
                }
                return Task.CompletedTask;
            });
            // The filter reads Idempotency-Key from the request; the document says so on each endpoint that takes it.
            options.AddOperationTransformer((operation, context, _) =>
            {
                if (context.Description.ActionDescriptor.EndpointMetadata.OfType<IdempotencyKeyMetadata>().Any())
                {
                    operation.Parameters ??= [];
                    operation.Parameters.Add(new OpenApiParameter
                    {
                        Name = IdempotencyExtensions.Header,
                        In = ParameterLocation.Header,
                        Description = "Makes a retry safe: the same key with the same body gets the first response again, and another body a 422.",
                        Schema = new OpenApiSchema { Type = JsonSchemaType.String, MinLength = 1, MaxLength = IdempotentRequest.KeyMaxLength },
                    });
                }
                return Task.CompletedTask;
            });
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "Bootstrap API";
                document.Info.Description = "The HTTP API of Bootstrap's modules, described by ASP.NET Core from the endpoints.";
                // Paths in route order, not in the order the use cases are mapped, so renaming a use case leaves the contract as it is.
                var paths = new OpenApiPaths();
                foreach (var (route, item) in document.Paths.OrderBy(path => path.Key, StringComparer.Ordinal))
                    paths.Add(route, item);
                document.Paths = paths;
                return Task.CompletedTask;
            });
        });
}
