using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Bootstrap.Modules.Flags.Persistence;

internal sealed class FlagsDbContextFactory : IDesignTimeDbContextFactory<FlagsDbContext>
{
    public FlagsDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<FlagsDbContext>()
        .UseNpgsql("Host=localhost;Database=design-time", FlagsPersistence.Postgres)
        .Options);
}
