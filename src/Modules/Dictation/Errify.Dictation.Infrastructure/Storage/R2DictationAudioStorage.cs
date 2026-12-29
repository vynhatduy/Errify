using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Errify.Dictation.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace Errify.Dictation.Infrastructure.Storage;

/// <summary>
/// Stateless Cloudflare R2 (S3-compatible) audio storage adapter for dictation packs.
/// Preserves the {packId:N}/{fileId:N}{ext} key layout used by LocalDictationAudioStorage.
/// </summary>
public sealed class R2DictationAudioStorage(
    IAmazonS3 s3Client,
    IOptions<DictationStorageOptions> options) : IDictationAudioStorage
{
    private const int DeleteBatchSize = 1000;

    private static readonly Dictionary<string, string> ContentTypesByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        [".mp3"] = "audio/mpeg",
        [".wav"] = "audio/wav",
        [".ogg"] = "audio/ogg",
        [".m4a"] = "audio/mp4"
    };

    private R2StorageOptions R2 => options.Value.R2;

    public static AmazonS3Client CreateS3Client(R2StorageOptions r2Options)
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

    public async Task<string> SaveAsync(
        Guid packId,
        string fileName,
        byte[] audioBytes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(audioBytes);

        string ext = Path.GetExtension(fileName);
        string safeExt = string.IsNullOrWhiteSpace(ext) ? ".mp3" : ext.ToLowerInvariant();
        string storageKey = $"{packId:N}/{Guid.NewGuid():N}{safeExt}";
        string objectKey = R2.BuildObjectKey(storageKey);

        using var uploadStream = new MemoryStream(audioBytes, writable: false);
        var request = new PutObjectRequest
        {
            BucketName = R2.BucketName.Trim(),
            Key = objectKey,
            InputStream = uploadStream,
            AutoCloseStream = false,
            ContentType = ResolveContentType(safeExt),
            DisablePayloadSigning = true,
            DisableDefaultChecksumValidation = true
        };

        await s3Client.PutObjectAsync(request, cancellationToken).ConfigureAwait(false);
        return storageKey;
    }

    public async Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(storageKey))
        {
            return null;
        }

        string objectKey = R2.BuildObjectKey(storageKey);
        var request = new GetObjectRequest
        {
            BucketName = R2.BucketName.Trim(),
            Key = objectKey
        };

        try
        {
            using GetObjectResponse response = await s3Client
                .GetObjectAsync(request, cancellationToken)
                .ConfigureAwait(false);

            // Buffer into a seekable MemoryStream so ASP.NET Core Range processing (206 Partial Content) works reliably.
            var seekable = new MemoryStream();
            await response.ResponseStream.CopyToAsync(seekable, cancellationToken).ConfigureAwait(false);
            seekable.Position = 0;
            return seekable;
        }
        catch (AmazonS3Exception ex) when (
            ex.StatusCode == HttpStatusCode.NotFound ||
            string.Equals(ex.ErrorCode, "NoSuchKey", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
    }

    public async Task DeletePackAsync(Guid packId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        string bucketName = R2.BucketName.Trim();
        string prefix = R2.BuildPrefix(packId.ToString("N"));
        string? continuationToken = null;

        do
        {
            ListObjectsV2Response listResponse = await s3Client.ListObjectsV2Async(
                new ListObjectsV2Request
                {
                    BucketName = bucketName,
                    Prefix = prefix,
                    ContinuationToken = continuationToken
                },
                cancellationToken).ConfigureAwait(false);

            List<KeyVersion> toDelete = listResponse.S3Objects
                .Where(static obj => !string.IsNullOrWhiteSpace(obj.Key))
                .Select(static obj => new KeyVersion { Key = obj.Key })
                .ToList();

            for (int offset = 0; offset < toDelete.Count; offset += DeleteBatchSize)
            {
                List<KeyVersion> batch = toDelete.Skip(offset).Take(DeleteBatchSize).ToList();
                await s3Client.DeleteObjectsAsync(
                    new DeleteObjectsRequest
                    {
                        BucketName = bucketName,
                        Objects = batch
                    },
                    cancellationToken).ConfigureAwait(false);
            }

            continuationToken = listResponse.IsTruncated == true
                ? listResponse.NextContinuationToken
                : null;
        }
        while (!string.IsNullOrEmpty(continuationToken));
    }

    private static string ResolveContentType(string extension)
    {
        return ContentTypesByExtension.TryGetValue(extension, out string? contentType)
            ? contentType
            : "application/octet-stream";
    }
}
