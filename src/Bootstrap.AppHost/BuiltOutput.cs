using Aspire.Hosting.ApplicationModel;

namespace Bootstrap.AppHost;

public static class BuiltOutput
{
    private const string AspireBuild = "__dotnet-project-build";

    public static void UseBuiltOutput(this IDistributedApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var build = builder.Resources.OfType<ExecutableResource>()
            .Single(resource => string.Equals(resource.Name, AspireBuild, StringComparison.Ordinal));
        builder.CreateResourceBuilder(build).WithArgs(context =>
        {
            context.Args.Clear();
            context.Args.Add("--version");
        });
    }
}
