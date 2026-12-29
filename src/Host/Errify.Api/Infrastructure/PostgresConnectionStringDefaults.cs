using System.Data.Common;
using System.Globalization;
using Npgsql;

namespace Errify.Api.Infrastructure;

/// <summary>
/// Normalizes PostgreSQL connection strings (both Npgsql key-value and postgres:// / postgresql:// URIs)
/// and applies production-safe pooling, timeout, and optional SSL defaults unless explicitly specified.
/// </summary>
public static class PostgresConnectionStringDefaults
{
    public const int DefaultMaxPoolSize = 200;
    public const int DefaultCommandTimeoutSeconds = 15;

    public static string Apply(
        string connectionString,
        int defaultMaxPoolSize = DefaultMaxPoolSize,
        int defaultCommandTimeoutSeconds = DefaultCommandTimeoutSeconds,
        SslMode? defaultSslMode = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        string trimmed = connectionString.Trim();
        string normalized = IsPostgresUri(trimmed)
            ? ConvertUriToKeyValue(trimmed)
            : trimmed;

        var raw = new DbConnectionStringBuilder
        {
            ConnectionString = normalized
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

        bool hasExplicitSslMode =
            raw.ContainsKey("SSL Mode") ||
            raw.ContainsKey("SslMode") ||
            raw.ContainsKey("Ssl Mode");

        var builder = new NpgsqlConnectionStringBuilder(raw.ConnectionString);

        if (!hasExplicitMaxPoolSize)
        {
            builder.MaxPoolSize = defaultMaxPoolSize;
        }

        if (!hasExplicitCommandTimeout)
        {
            builder.CommandTimeout = defaultCommandTimeoutSeconds;
        }

        if (defaultSslMode.HasValue && !hasExplicitSslMode)
        {
            builder.SslMode = defaultSslMode.Value;
        }

        return builder.ConnectionString;
    }

    public static string DescribeSafeEndpoint(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return "unknown:5432";
        }

        try
        {
            string trimmed = connectionString.Trim();
            string normalized = IsPostgresUri(trimmed)
                ? ConvertUriToKeyValue(trimmed)
                : trimmed;
            var builder = new NpgsqlConnectionStringBuilder(normalized);
            string host = string.IsNullOrWhiteSpace(builder.Host) ? "unknown" : builder.Host;
            int port = builder.Port > 0 ? builder.Port : 5432;
            return $"{host}:{port} (ssl={builder.SslMode})";
        }
        catch (Exception ex) when (ex is ArgumentException or UriFormatException)
        {
            return "unknown:5432";
        }
    }

    private static bool IsPostgresUri(string value)
    {
        return value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
               value.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase);
    }

    private static string ConvertUriToKeyValue(string rawUri)
    {
        if (!Uri.TryCreate(rawUri, UriKind.Absolute, out Uri? uri) || string.IsNullOrWhiteSpace(uri.Host))
        {
            throw new ArgumentException("Invalid PostgreSQL connection URI.");
        }

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432
        };

        string database = Uri.UnescapeDataString(uri.AbsolutePath.Trim('/'));
        if (!string.IsNullOrWhiteSpace(database))
        {
            builder.Database = database;
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            int separatorIndex = uri.UserInfo.IndexOf(':', StringComparison.Ordinal);
            if (separatorIndex >= 0)
            {
                builder.Username = Uri.UnescapeDataString(uri.UserInfo[..separatorIndex]);
                builder.Password = Uri.UnescapeDataString(uri.UserInfo[(separatorIndex + 1)..]);
            }
            else
            {
                builder.Username = Uri.UnescapeDataString(uri.UserInfo);
            }
        }

        string query = uri.Query.TrimStart('?');
        if (!string.IsNullOrWhiteSpace(query))
        {
            foreach (string pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                int eqIndex = pair.IndexOf('=', StringComparison.Ordinal);
                string key = eqIndex >= 0
                    ? Uri.UnescapeDataString(pair[..eqIndex]).Trim().ToLowerInvariant()
                    : Uri.UnescapeDataString(pair).Trim().ToLowerInvariant();
                string value = eqIndex >= 0
                    ? Uri.UnescapeDataString(pair[(eqIndex + 1)..]).Trim()
                    : string.Empty;

                ApplyQueryParameter(builder, key, value);
            }
        }

        return builder.ConnectionString;
    }

    private static void ApplyQueryParameter(NpgsqlConnectionStringBuilder builder, string key, string value)
    {
        switch (key)
        {
            case "sslmode":
                builder.SslMode = ParseSslMode(value);
                break;
            case "channel_binding":
                builder.ChannelBinding = ParseChannelBinding(value);
                break;
            case "application_name":
                builder.ApplicationName = value;
                break;
            case "connect_timeout":
            case "timeout":
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int connectTimeout) &&
                    connectTimeout >= 0)
                {
                    builder.Timeout = connectTimeout;
                }

                break;
            case "command_timeout":
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int commandTimeout) &&
                    commandTimeout >= 0)
                {
                    builder.CommandTimeout = commandTimeout;
                }

                break;
            case "search_path":
                builder.SearchPath = value;
                break;
            case "pooling":
                if (bool.TryParse(value, out bool pooling))
                {
                    builder.Pooling = pooling;
                }

                break;
            case "maximum_pool_size":
            case "max_pool_size":
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int maxPool) &&
                    maxPool > 0)
                {
                    builder.MaxPoolSize = maxPool;
                }

                break;
            case "minimum_pool_size":
            case "min_pool_size":
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int minPool) &&
                    minPool >= 0)
                {
                    builder.MinPoolSize = minPool;
                }

                break;
        }
    }

    private static SslMode ParseSslMode(string raw)
    {
        return raw.Trim().ToLowerInvariant() switch
        {
            "disable" => SslMode.Disable,
            "allow" => SslMode.Allow,
            "prefer" => SslMode.Prefer,
            "require" => SslMode.Require,
            "verify-ca" or "verifyca" => SslMode.VerifyCA,
            "verify-full" or "verifyfull" => SslMode.VerifyFull,
            _ => throw new ArgumentException($"Unsupported PostgreSQL sslmode '{raw}'.")
        };
    }

    private static ChannelBinding ParseChannelBinding(string raw)
    {
        return raw.Trim().ToLowerInvariant() switch
        {
            "disable" => ChannelBinding.Disable,
            "prefer" => ChannelBinding.Prefer,
            "require" => ChannelBinding.Require,
            _ => throw new ArgumentException($"Unsupported PostgreSQL channel_binding '{raw}'.")
        };
    }
}
