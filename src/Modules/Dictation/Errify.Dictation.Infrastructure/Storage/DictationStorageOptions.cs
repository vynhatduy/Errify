namespace Errify.Dictation.Infrastructure.Storage;

public sealed class DictationStorageOptions
{
    public const string SectionName = "DictationStorage";

    public string RootPath { get; set; } = Path.Combine(
        AppContext.BaseDirectory,
        "App_Data",
        "dictation-audio");

    public string? SeedZipPath { get; set; }

    public R2StorageOptions R2 { get; set; } = new();

    public bool UseR2 => R2.IsConfigured;
}

public sealed class R2StorageOptions
{
    public string AccountId { get; set; } = string.Empty;

    public string AccessKeyId { get; set; } = string.Empty;

    public string SecretAccessKey { get; set; } = string.Empty;

    public string BucketName { get; set; } = string.Empty;

    public string? PublicUrl { get; set; }

    public string? KeyPrefix { get; set; }

    public string? ServiceUrl { get; set; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(AccountId) &&
        !string.IsNullOrWhiteSpace(AccessKeyId) &&
        !string.IsNullOrWhiteSpace(SecretAccessKey) &&
        !string.IsNullOrWhiteSpace(BucketName);

    public bool HasAnyValue =>
        !string.IsNullOrWhiteSpace(AccountId) ||
        !string.IsNullOrWhiteSpace(AccessKeyId) ||
        !string.IsNullOrWhiteSpace(SecretAccessKey) ||
        !string.IsNullOrWhiteSpace(BucketName);

    public string ResolveServiceUrl()
    {
        if (!string.IsNullOrWhiteSpace(ServiceUrl))
        {
            return ServiceUrl.Trim().TrimEnd('/');
        }

        if (string.IsNullOrWhiteSpace(AccountId))
        {
            throw new InvalidOperationException("R2 AccountId or ServiceUrl must be configured.");
        }

        return $"https://{AccountId.Trim()}.r2.cloudflarestorage.com";
    }

    public string[] GetMissingRequiredFields()
    {
        var missing = new List<string>(4);
        if (string.IsNullOrWhiteSpace(AccountId))
        {
            missing.Add("R2_ACCOUNT_ID");
        }

        if (string.IsNullOrWhiteSpace(AccessKeyId))
        {
            missing.Add("R2_ACCESS_KEY_ID");
        }

        if (string.IsNullOrWhiteSpace(SecretAccessKey))
        {
            missing.Add("R2_SECRET_ACCESS_KEY");
        }

        if (string.IsNullOrWhiteSpace(BucketName))
        {
            missing.Add("R2_BUCKET_NAME");
        }

        return [.. missing];
    }

    public string BuildObjectKey(string relativeKey)
    {
        string normalizedRelative = NormalizeAndValidateRelativeKey(relativeKey);
        string prefix = NormalizePrefix();
        return string.IsNullOrEmpty(prefix) ? normalizedRelative : $"{prefix}/{normalizedRelative}";
    }

    public string BuildPrefix(string relativePrefix)
    {
        string normalizedRelative = NormalizeAndValidateRelativeKey(relativePrefix).TrimEnd('/');
        string prefix = NormalizePrefix();
        string combined = string.IsNullOrEmpty(prefix) ? normalizedRelative : $"{prefix}/{normalizedRelative}";
        return $"{combined}/";
    }

    private string NormalizePrefix()
    {
        if (string.IsNullOrWhiteSpace(KeyPrefix))
        {
            return string.Empty;
        }

        return NormalizeAndValidateRelativeKey(KeyPrefix.Trim().Trim('/'));
    }

    public static string NormalizeAndValidateRelativeKey(string rawKey)
    {
        if (string.IsNullOrWhiteSpace(rawKey))
        {
            throw new InvalidOperationException("Invalid dictation storage key.");
        }

        if (rawKey.Contains('\0', StringComparison.Ordinal) ||
            rawKey.Contains('\\', StringComparison.Ordinal) ||
            rawKey.StartsWith('/'))
        {
            throw new InvalidOperationException("Invalid dictation storage key.");
        }

        string[] segments = rawKey.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 || segments.Any(static s => s == "." || s == ".."))
        {
            throw new InvalidOperationException("Invalid dictation storage key.");
        }

        return string.Join('/', segments);
    }
}
