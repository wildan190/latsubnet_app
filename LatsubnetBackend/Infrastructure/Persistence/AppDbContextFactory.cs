using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LatsubnetBackend.Infrastructure.Persistence;

/// <summary>
/// Design-time factory for EF Core migrations without requiring a live MySQL server.
/// </summary>
public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
        var serverVersion = new MySqlServerVersion(new Version(8, 4, 0));

        optionsBuilder.UseMySql(
            "Server=localhost;Port=3306;Database=latsubnet_ppob;User=latsubnet;Password=latsubnet_pass;",
            serverVersion);

        return new AppDbContext(optionsBuilder.Options);
    }
}
