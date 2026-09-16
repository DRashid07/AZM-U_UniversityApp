using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Azmiu.Api.Data;

public static class DatabaseSetup
{
    /// <summary>
    /// "Postgres" (produksiya, miqrasiyalarla) və ya "Sqlite" (lokal inkişaf, Docker olmadan).
    /// </summary>
    public static IServiceCollection AddAzmiuDatabase(this IServiceCollection services, IConfiguration configuration, IHostEnvironment env)
    {
        var provider = configuration["Database:Provider"] ?? (env.IsDevelopment() ? "Sqlite" : "Postgres");
        var connectionString = configuration.GetConnectionString("DefaultConnection");

        if (string.Equals(provider, "Sqlite", StringComparison.OrdinalIgnoreCase))
        {
            if (!env.IsDevelopment() && !(configuration.GetValue<bool?>("Database:AllowSqliteInProduction") ?? false))
                throw new InvalidOperationException("Database:Provider=Sqlite yalnız inkişaf mühiti üçündür. Produksiyada Postgres istifadə edin.");

            var sqlite = string.IsNullOrWhiteSpace(connectionString) ? "Data Source=azmiu-dev.db" : connectionString;
            services.AddDbContext<AppDbContext>(options => options.UseSqlite(sqlite));
            return services;
        }

        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("ConnectionStrings:DefaultConnection konfiqurasiyada təyin olunmalıdır (appsettings.local.json və ya environment variable).");

        connectionString = new Npgsql.NpgsqlConnectionStringBuilder(connectionString)
        {
            MaxPoolSize = configuration.GetValue<int?>("Database:MaxPoolSize") ?? 20,
            MinPoolSize = configuration.GetValue<int?>("Database:MinPoolSize") ?? 2,
            Timeout = configuration.GetValue<int?>("Database:ConnectionTimeoutSeconds") ?? 20
        }.ConnectionString;

        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
        return services;
    }
}

/// <summary>`dotnet ef migrations add` üçün — miqrasiyalar PostgreSQL üçün yaradılır, bazaya qoşulmur.</summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Port=5433;Database=azmiu;Username=postgres;Password=postgres")
            .Options;
        return new AppDbContext(options);
    }
}
