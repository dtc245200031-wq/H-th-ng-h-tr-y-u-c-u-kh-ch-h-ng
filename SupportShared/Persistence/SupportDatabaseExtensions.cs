using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace SupportShared.Persistence;

public static class SupportDatabaseExtensions
{
    public static IServiceCollection AddSupportDatabase(
        this IServiceCollection services,
        IConfiguration configuration,
        string contentRootPath)
    {
        var configuredConnection = configuration.GetConnectionString("SupportDatabase");
        var connection = new SqliteConnectionStringBuilder(configuredConnection);

        if (string.IsNullOrWhiteSpace(configuredConnection))
        {
            var dataDirectory = Path.GetFullPath(Path.Combine(contentRootPath, "..", "data"));
            Directory.CreateDirectory(dataDirectory);
            connection.DataSource = Path.Combine(dataDirectory, "support.db");
        }
        else if (connection.DataSource != ":memory:")
        {
            connection.DataSource = Path.GetFullPath(connection.DataSource, contentRootPath);
            var dataDirectory = Path.GetDirectoryName(connection.DataSource);
            if (!string.IsNullOrEmpty(dataDirectory))
                Directory.CreateDirectory(dataDirectory);
        }

        services.AddDbContext<SupportDbContext>(options =>
            options.UseSqlite(connection.ToString()));
        return services;
    }
}
