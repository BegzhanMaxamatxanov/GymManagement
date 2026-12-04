using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace GymManagementApi;

/// <summary>
/// Creates <see cref="AppDbContext"/> for the EF Core CLI, so that generating migrations
/// does not require booting the API (which needs secrets and a running database).
/// </summary>
public sealed class AppDbContextDesignTimeFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    /// <inheritdoc />
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=gymdb_design")
            .Options;

        return new AppDbContext(options);
    }
}
