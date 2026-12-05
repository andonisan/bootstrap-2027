using Aspire.Hosting.ApplicationModel;
using Bootstrap.AppHost;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap.ChaosTests;

public sealed class SqlServerImageTests(ChaosApp chaos)
{
    [Fact]
    public void The_AppHost_runs_SQL_Server_at_the_fixed_tag_the_functional_tests_use()
    {
        var model = chaos.App.Services.GetRequiredService<DistributedApplicationModel>();
        var image = model.Resources.OfType<SqlServerServerResource>().Single().Annotations.OfType<ContainerImageAnnotation>().Single();

        Assert.Equal("mssql/server", image.Image);
        Assert.Equal(SqlServerImage.Tag, image.Tag);
        Assert.DoesNotContain("latest", image.Tag, StringComparison.Ordinal);
    }
}
