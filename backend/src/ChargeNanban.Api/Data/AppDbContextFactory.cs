using ChargeNanban.Api.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ChargeNanban.Api.Data;

/// <summary>
/// Allows `dotnet ef migrations add` to build the schema model without needing live secrets in .env.
/// When running `dotnet ef database update`, it loads `.env` so the real local DB credentials are used.
/// Never used at runtime.
/// </summary>
public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        DotEnvLoader.LoadIfExists(Directory.GetCurrentDirectory());

        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=chargenanban;Username=design_time;Password=design_time";

        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
        optionsBuilder.UseNpgsql(connectionString, npgsql => npgsql.UseNetTopologySuite());

        return new AppDbContext(optionsBuilder.Options);
    }
}
