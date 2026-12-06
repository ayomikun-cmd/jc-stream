using Npgsql;

namespace CovenantMedia.Infrastructure;

/// <summary>
/// The database moved from the shared host's SQL Server to Postgres on Neon, which is reached by a
/// DATABASE_URL that Vercel injects. Npgsql does not read postgres:// URIs, so the URL is translated into a
/// connection string here, and a plain "Host=...;Database=..." value still works for local runs and tests.
/// </summary>
public static class DatabaseConnection
{
    /// <summary>The connection the site uses: the pooling endpoint when Vercel provides one.</summary>
    public static string Resolve(IConfiguration configuration) => Read(configuration, unpooled: false);

    /// <summary>
    /// The connection `dotnet ef` uses. Schema changes take a session-level advisory lock, which a
    /// transaction-pooling endpoint cannot hold, so the unpooled URL is preferred when it exists.
    /// </summary>
    public static string ResolveForMigrations(IConfiguration configuration) => Read(configuration, unpooled: true);

    private static string Read(IConfiguration configuration, bool unpooled)
    {
        // appsettings.json still carries the retired SQL Server string for older local setups. Npgsql rejects
        // keywords such as Trusted_Connection, so only a Postgres value from configuration is used and the URL
        // Vercel injects wins whenever the configured one is not Postgres.
        var configured = configuration.GetConnectionString("MediaDatabase");
        if (IsPostgres(configured))
            return FromUrlOrString(configured!);

        var value = unpooled
            ? FirstNonEmpty(Environment.GetEnvironmentVariable("DATABASE_URL_UNPOOLED"), Environment.GetEnvironmentVariable("POSTGRES_URL_NON_POOLING"))
            : null;

        value ??= FirstNonEmpty(
            Environment.GetEnvironmentVariable("DATABASE_URL"),
            Environment.GetEnvironmentVariable("POSTGRES_URL"),
            unpooled ? Environment.GetEnvironmentVariable("POSTGRES_URL_NON_POOLING") : null);

        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException("No database configured: point ConnectionStrings:MediaDatabase at Postgres or set DATABASE_URL.");

        return FromUrlOrString(value);
    }

    private static bool IsPostgres(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && (value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
            || value.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase)
            || value.TrimStart().StartsWith("Host=", StringComparison.OrdinalIgnoreCase));

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

    private static string FromUrlOrString(string value)
    {
        if (!value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
            && !value.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
            return value;

        var uri = new Uri(value);
        var userInfo = uri.UserInfo.Split(':', 2);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort ? 5432 : uri.Port,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = userInfo.Length > 0 ? Uri.UnescapeDataString(userInfo[0]) : null,
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : null,
            // Neon refuses unencrypted connections.
            SslMode = SslMode.Require
        };

        foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            var key = Uri.UnescapeDataString(parts[0]);
            if (key.Length == 0 || !builder.ContainsKey(key)) continue;
            try { builder[key] = Uri.UnescapeDataString(parts.Length > 1 ? parts[1] : ""); }
            catch (ArgumentException) { /* a query value Npgsql will not take: keep the default instead */ }
            catch (FormatException) { }
        }

        return builder.ConnectionString;
    }
}
