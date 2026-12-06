using Bootstrap.BuildingBlocks.Http;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Bootstrap.Server;

internal static class ApiContract
{
    public static IServiceCollection AddApiContract(this IServiceCollection services) =>
        services.AddOpenApi(options =>
        {
            options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1;
            options.CreateSchemaReferenceId = type => type.Type is { IsNested: true, Name: "Request", DeclaringType: { } useCase }
                ? useCase.Name + "Request"
                : OpenApiOptions.CreateDefaultSchemaReferenceId(type);
            options.AddSchemaTransformer((schema, context, _) =>
            {
                if (context.JsonPropertyInfo?.AttributeProvider?.GetCustomAttributes(typeof(MaxTextAttribute), inherit: false) is [MaxTextAttribute text, ..])
                {
                    schema.MaxLength = text.Length;
                    schema.MinLength = 0;
                }
                return Task.CompletedTask;
            });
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
                var paths = new OpenApiPaths();
                foreach (var (route, item) in document.Paths.OrderBy(path => path.Key, StringComparer.Ordinal))
                    paths.Add(route, item);
                document.Paths = paths;
                return Task.CompletedTask;
            });
        });
}
