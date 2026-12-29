using System.Text;
using System.Xml.Linq;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.Extensions.Options;

namespace Errify.Web.Services.Security;

public sealed class R2DataProtectionOptions
{
    public const string DefaultKeyPrefix = "dataprotection/errify-web";

    public string AccountId { get; set; } = string.Empty;

    public string AccessKeyId { get; set; } = string.Empty;

    public string SecretAccessKey { get; set; } = string.Empty;

    public string BucketName { get; set; } = string.Empty;

    public string KeyPrefix { get; set; } = DefaultKeyPrefix;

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
            throw new InvalidOperationException("R2 AccountId or ServiceUrl must be configured for DataProtection.");
        }

        return $"https://{AccountId.Trim()}.r2.cloudflarestorage.com";
    }

    public string BuildPrefix()
    {
        string raw = string.IsNullOrWhiteSpace(KeyPrefix) ? DefaultKeyPrefix : KeyPrefix;
        string[] segments = raw.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 || segments.Any(static s => s == "." || s == ".."))
        {
            throw new InvalidOperationException("Invalid DataProtection R2 key prefix.");
        }

        return $"{string.Join('/', segments)}/";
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

    public static R2DataProtectionOptions FromConfiguration(IConfiguration configuration)
    {
        const string section = "DataProtection:R2";
        return new R2DataProtectionOptions
        {
            AccountId = FirstNonEmpty(configuration[$"{section}:AccountId"], configuration["R2_ACCOUNT_ID"]),
            AccessKeyId = FirstNonEmpty(configuration[$"{section}:AccessKeyId"], configuration["R2_ACCESS_KEY_ID"]),
            SecretAccessKey = FirstNonEmpty(configuration[$"{section}:SecretAccessKey"], configuration["R2_SECRET_ACCESS_KEY"]),
            BucketName = FirstNonEmpty(configuration[$"{section}:BucketName"], configuration["R2_BUCKET_NAME"]),
            KeyPrefix = FirstNonEmpty(
                configuration[$"{section}:KeyPrefix"],
                configuration["R2_DATAPROTECTION_PREFIX"],
                DefaultKeyPrefix),
            ServiceUrl = FirstNonEmptyNullable(configuration[$"{section}:ServiceUrl"], configuration["R2_SERVICE_URL"])
        };
    }

    private static string FirstNonEmpty(string? primary, string? fallback, string defaultValue = "")
    {
        if (!string.IsNullOrWhiteSpace(primary))
        {
            return primary.Trim();
        }

        if (!string.IsNullOrWhiteSpace(fallback))
        {
            return fallback.Trim();
        }

        return defaultValue;
    }

    private static string? FirstNonEmptyNullable(string? primary, string? fallback)
    {
        string value = FirstNonEmpty(primary, fallback);
        return string.IsNullOrEmpty(value) ? null : value;
    }
}

/// <summary>
/// Persists ASP.NET Core DataProtection key rings as XML objects in Cloudflare R2,
/// keeping Errify.Web stateless and free of direct database dependencies.
/// </summary>
public sealed class R2XmlRepository : IXmlRepository
{
    private readonly IAmazonS3 _s3Client;
    private readonly R2DataProtectionOptions _options;
    private readonly ILogger<R2XmlRepository>? _logger;

    public R2XmlRepository(
        IAmazonS3 s3Client,
        IOptions<R2DataProtectionOptions> options,
        ILogger<R2XmlRepository>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(s3Client);
        ArgumentNullException.ThrowIfNull(options);

        _s3Client = s3Client;
        _options = options.Value;
        _logger = logger;
    }

    public static AmazonS3Client CreateS3Client(R2DataProtectionOptions r2Options)
    {
        ArgumentNullException.ThrowIfNull(r2Options);

        var credentials = new BasicAWSCredentials(
            r2Options.AccessKeyId.Trim(),
            r2Options.SecretAccessKey.Trim());

        var config = new AmazonS3Config
        {
            ServiceURL = r2Options.ResolveServiceUrl(),
            ForcePathStyle = true,
            AuthenticationRegion = "auto",
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
        };

        return new AmazonS3Client(credentials, config);
    }

    public IReadOnlyCollection<XElement> GetAllElements()
    {
        return GetAllElementsAsync().GetAwaiter().GetResult();
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        ArgumentNullException.ThrowIfNull(element);
        StoreElementAsync(element, friendlyName).GetAwaiter().GetResult();
    }

    private async Task<IReadOnlyCollection<XElement>> GetAllElementsAsync()
    {
        string bucketName = _options.BucketName.Trim();
        string prefix = _options.BuildPrefix();
        string? continuationToken = null;
        var elements = new List<XElement>();

        do
        {
            ListObjectsV2Response listResponse = await _s3Client.ListObjectsV2Async(
                new ListObjectsV2Request
                {
                    BucketName = bucketName,
                    Prefix = prefix,
                    ContinuationToken = continuationToken
                }).ConfigureAwait(false);

            foreach (S3Object obj in listResponse.S3Objects)
            {
                if (string.IsNullOrWhiteSpace(obj.Key) ||
                    !obj.Key.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                try
                {
                    using GetObjectResponse getResponse = await _s3Client.GetObjectAsync(
                        new GetObjectRequest
                        {
                            BucketName = bucketName,
                            Key = obj.Key
                        }).ConfigureAwait(false);

                    using var reader = new StreamReader(getResponse.ResponseStream, Encoding.UTF8);
                    string xml = await reader.ReadToEndAsync().ConfigureAwait(false);
                    elements.Add(XElement.Parse(xml));
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning(ex, "Skipping unreadable DataProtection key object {ObjectKey}.", obj.Key);
                }
            }

            continuationToken = listResponse.IsTruncated == true
                ? listResponse.NextContinuationToken
                : null;
        }
        while (!string.IsNullOrEmpty(continuationToken));

        return elements;
    }

    private async Task StoreElementAsync(XElement element, string friendlyName)
    {
        string safeName = SanitizeFriendlyName(friendlyName);
        string key = $"{_options.BuildPrefix()}{safeName}.xml";
        byte[] payload = Encoding.UTF8.GetBytes(element.ToString(SaveOptions.DisableFormatting));

        using var uploadStream = new MemoryStream(payload, writable: false);
        await _s3Client.PutObjectAsync(
            new PutObjectRequest
            {
                BucketName = _options.BucketName.Trim(),
                Key = key,
                InputStream = uploadStream,
                AutoCloseStream = false,
                ContentType = "application/xml",
                DisablePayloadSigning = true,
                DisableDefaultChecksumValidation = true
            }).ConfigureAwait(false);

        _logger?.LogInformation("Stored DataProtection key ring element in R2 under {ObjectKey}.", key);
    }

    private static string SanitizeFriendlyName(string? friendlyName)
    {
        if (string.IsNullOrWhiteSpace(friendlyName))
        {
            return $"key-{Guid.NewGuid():N}";
        }

        var builder = new StringBuilder(friendlyName.Length);
        foreach (char ch in friendlyName.Trim())
        {
            if (char.IsLetterOrDigit(ch) || ch == '-' || ch == '_')
            {
                builder.Append(ch);
            }
            else
            {
                builder.Append('-');
            }
        }

        string sanitized = builder.ToString().Trim('-');
        while (sanitized.Contains("--", StringComparison.Ordinal))
        {
            sanitized = sanitized.Replace("--", "-", StringComparison.Ordinal);
        }

        return string.IsNullOrWhiteSpace(sanitized) ? $"key-{Guid.NewGuid():N}" : sanitized;
    }
}
