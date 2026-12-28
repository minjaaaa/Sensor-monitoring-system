using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Shared.Data;

// Koristi je samo "dotnet ef" (migracije). Servisi dobijaju konekcioni string iz konfiguracije.
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<SensorDbContext>
{
    public SensorDbContext CreateDbContext(string[] args)
    {
        var cs = Environment.GetEnvironmentVariable("ConnectionStrings__Default")
                 ?? throw new InvalidOperationException(
                     "Postavi promenljivu ConnectionStrings__Default (vidi deploy/.env.example).");
        var options = new DbContextOptionsBuilder<SensorDbContext>().UseNpgsql(cs).Options;
        return new SensorDbContext(options);
    }
}