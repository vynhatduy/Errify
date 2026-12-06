using System.Data.Common;
using Npgsql;

namespace Errify.Api.Infrastructure;

/// <summary>
/// Ensures PostgreSQL connection strings carry production-safe pooling and command timeout defaults
/// unless explicitly overridden by configuration.
/// </summary>
public static class PostgresConnectionStringDefaults
{
    public const int DefaultMaxPoolSize = 200;
    public const int DefaultCommandTimeoutSeconds = 15;

    public static string Apply(
        string connectionString,
        int defaultMaxPoolSize = DefaultMaxPoolSize,
        int defaultCommandTimeoutSeconds = DefaultCommandTimeoutSeconds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        var raw = new DbConnectionStringBuilder
        {
            ConnectionString = connectionString
        };

        bool hasExplicitMaxPoolSize =
            raw.ContainsKey("Maximum Pool Size") ||
            raw.ContainsKey("MaxPoolSize") ||
            raw.ContainsKey("Max Pool Size");

        if (raw.TryGetValue("Max Pool Size", out object? legacyMaxPoolValue))
        {
            raw.Remove("Max Pool Size");
            if (!raw.ContainsKey("Maximum Pool Size") && !raw.ContainsKey("MaxPoolSize"))
            {
                raw["Maximum Pool Size"] = legacyMaxPoolValue;
            }
        }

        bool hasExplicitCommandTimeout =
            raw.ContainsKey("Command Timeout") ||
            raw.ContainsKey("CommandTimeout");

        var builder = new NpgsqlConnectionStringBuilder(raw.ConnectionString);

        if (!hasExplicitMaxPoolSize)
        {
            builder.MaxPoolSize = defaultMaxPoolSize;
        }

        if (!hasExplicitCommandTimeout)
        {
            builder.CommandTimeout = defaultCommandTimeoutSeconds;
        }

        return builder.ConnectionString;
    }
}
