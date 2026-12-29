using System.Globalization;

namespace Errify.AIIntegration.Infrastructure.Caching;

/// <summary>
/// Normalizes Redis connection strings so standard redis:// and rediss:// URIs (e.g., Upstash TLS)
/// work seamlessly with StackExchange.Redis key-value configuration syntax.
/// </summary>
public static class RedisConnectionStringParser
{
    public static string Normalize(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        string trimmed = connectionString.Trim();
        if (IsRedisUri(trimmed))
        {
            return ConvertUriToStackExchangeFormat(trimmed);
        }

        if (ContainsOption(trimmed, "abortConnect"))
        {
            return trimmed;
        }

        return $"{trimmed},abortConnect=false";
    }

    private static bool IsRedisUri(string value)
    {
        return value.StartsWith("redis://", StringComparison.OrdinalIgnoreCase) ||
               value.StartsWith("rediss://", StringComparison.OrdinalIgnoreCase);
    }

    private static string ConvertUriToStackExchangeFormat(string rawUri)
    {
        if (!Uri.TryCreate(rawUri, UriKind.Absolute, out Uri? uri) || string.IsNullOrWhiteSpace(uri.Host))
        {
            throw new ArgumentException("Invalid Redis connection URI.");
        }

        bool useSsl = string.Equals(uri.Scheme, "rediss", StringComparison.OrdinalIgnoreCase);
        int port = uri.Port > 0 ? uri.Port : 6379;
        var parts = new List<string>
        {
            $"{uri.Host}:{port}"
        };

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            int separatorIndex = uri.UserInfo.IndexOf(':', StringComparison.Ordinal);
            if (separatorIndex >= 0)
            {
                string user = Uri.UnescapeDataString(uri.UserInfo[..separatorIndex]);
                string password = Uri.UnescapeDataString(uri.UserInfo[(separatorIndex + 1)..]);
                if (!string.IsNullOrEmpty(user))
                {
                    parts.Add($"user={user}");
                }

                if (!string.IsNullOrEmpty(password))
                {
                    parts.Add($"password={password}");
                }
            }
            else
            {
                string password = Uri.UnescapeDataString(uri.UserInfo);
                if (!string.IsNullOrEmpty(password))
                {
                    parts.Add($"password={password}");
                }
            }
        }

        string dbSegment = uri.AbsolutePath.Trim('/');
        if (!string.IsNullOrEmpty(dbSegment) &&
            int.TryParse(dbSegment, NumberStyles.Integer, CultureInfo.InvariantCulture, out int dbIndex) &&
            dbIndex >= 0)
        {
            parts.Add($"defaultDatabase={dbIndex.ToString(CultureInfo.InvariantCulture)}");
        }

        parts.Add($"ssl={(useSsl ? "true" : "false")}");
        parts.Add("abortConnect=false");
        parts.Add("connectTimeout=5000");
        parts.Add("syncTimeout=5000");

        return string.Join(',', parts);
    }

    private static bool ContainsOption(string connectionString, string optionName)
    {
        foreach (string segment in connectionString.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int eqIndex = segment.IndexOf('=', StringComparison.Ordinal);
            if (eqIndex <= 0)
            {
                continue;
            }

            string key = segment[..eqIndex].Trim();
            if (string.Equals(key, optionName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
