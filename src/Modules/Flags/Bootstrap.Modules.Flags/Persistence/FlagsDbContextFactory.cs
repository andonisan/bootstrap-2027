using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Bootstrap.Modules.Flags.Persistence;

internal sealed class FlagsDbContextFactory : IDesignTimeDbContextFactory<FlagsDbContext>
{
    public FlagsDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<FlagsDbContext>()
        .UseSqlServer("Server=localhost;Database=design-time", FlagsPersistence.SqlServer)
        .Options);
}
