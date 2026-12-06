using Aspire.Hosting.ApplicationModel;
using Bootstrap.AppHost;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap.ChaosTests;

public sealed class PostgresImageTests(ChaosApp chaos)
{
    [Fact]
    public void The_AppHost_runs_PostgreSQL_at_the_fixed_tag_the_functional_tests_use()
    {
        var model = chaos.App.Services.GetRequiredService<DistributedApplicationModel>();
        var image = model.Resources.OfType<PostgresServerResource>().Single().Annotations.OfType<ContainerImageAnnotation>().Single();

        Assert.Equal("library/postgres", image.Image);
        Assert.Equal(PostgresImage.Tag, image.Tag);
        Assert.DoesNotContain("latest", image.Tag, StringComparison.Ordinal);
    }
}
