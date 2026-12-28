using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Shared.Data;

public static class ServiceCollectionExtensions
{
    // U Program.cs svakog servisa: builder.Services.AddSensorDb(builder.Configuration);
    public static IServiceCollection AddSensorDb(this IServiceCollection services, IConfiguration config)
    {
        var cs = config.GetConnectionString("Default")
                 ?? throw new InvalidOperationException("Nedostaje ConnectionStrings:Default.");
        return services.AddDbContext<SensorDbContext>(o => o.UseNpgsql(cs));
    }
}