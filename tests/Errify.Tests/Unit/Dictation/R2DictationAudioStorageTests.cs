using System.Net;
using System.Text;
using Amazon.S3;
using Amazon.S3.Model;
using Errify.Dictation.Application.Abstractions;
using Errify.Dictation.Infrastructure;
using Errify.Dictation.Infrastructure.Storage;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Errify.Tests.Unit.Dictation;

[Trait("Category", "Unit")]
public sealed class R2DictationAudioStorageTests
{
    private static IOptions<DictationStorageOptions> CreateOptions(string? keyPrefix = null)
    {
        return Options.Create(new DictationStorageOptions
        {
            R2 = new R2StorageOptions
            {
                AccountId = "acc123",
                AccessKeyId = "key123",
                SecretAccessKey = "secret123",
                BucketName = "errify-audio",
                KeyPrefix = keyPrefix
            }
        });
    }

    [Fact]
    public async Task SaveAsync_ShouldUploadWithExpectedKeyContentTypeAndDisablePayloadSigning()
    {
        IAmazonS3 s3 = Substitute.For<IAmazonS3>();
        PutObjectRequest? captured = null;
        long? capturedStreamLength = null;
        s3.PutObjectAsync(Arg.Any<PutObjectRequest>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                captured = callInfo.Arg<PutObjectRequest>();
                capturedStreamLength = captured.InputStream?.Length;
                return Task.FromResult(new PutObjectResponse { HttpStatusCode = HttpStatusCode.OK });
            });

        var storage = new R2DictationAudioStorage(s3, CreateOptions(keyPrefix: "dictation/"));
        var packId = Guid.Parse("11111111-2222-3333-4444-555555555555");
        byte[] audio = [0x49, 0x44, 0x33, 0x03];

        string storageKey = await storage.SaveAsync(packId, "0001.MP3", audio);

        storageKey.Should().StartWith($"{packId:N}/");
        storageKey.Should().EndWith(".mp3");
        captured.Should().NotBeNull();
        captured!.BucketName.Should().Be("errify-audio");
        captured.Key.Should().Be($"dictation/{storageKey}");
        captured.ContentType.Should().Be("audio/mpeg");
        captured.DisablePayloadSigning.Should().BeTrue();
        capturedStreamLength.Should().Be(audio.Length);
    }

    [Fact]
    public async Task OpenReadAsync_ShouldReturnSeekableMemoryStream()
    {
        IAmazonS3 s3 = Substitute.For<IAmazonS3>();
        byte[] payload = Encoding.UTF8.GetBytes("fake-mp3-audio-payload");
        s3.GetObjectAsync(Arg.Any<GetObjectRequest>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                GetObjectRequest req = callInfo.Arg<GetObjectRequest>();
                req.BucketName.Should().Be("errify-audio");
                req.Key.Should().Be("pack1/item1.mp3");
                return Task.FromResult(new GetObjectResponse
                {
                    HttpStatusCode = HttpStatusCode.OK,
                    ResponseStream = new NonSeekableReadStream(payload)
                });
            });

        var storage = new R2DictationAudioStorage(s3, CreateOptions());

        await using Stream? result = await storage.OpenReadAsync("pack1/item1.mp3");

        result.Should().NotBeNull();
        result!.CanSeek.Should().BeTrue();
        result.Position.Should().Be(0);
        using var copy = new MemoryStream();
        await result.CopyToAsync(copy);
        copy.ToArray().Should().Equal(payload);
    }

    [Fact]
    public async Task OpenReadAsync_ShouldReturnNull_WhenObjectDoesNotExist()
    {
        IAmazonS3 s3 = Substitute.For<IAmazonS3>();
        s3.GetObjectAsync(Arg.Any<GetObjectRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new AmazonS3Exception("Not found")
            {
                StatusCode = HttpStatusCode.NotFound,
                ErrorCode = "NoSuchKey"
            });

        var storage = new R2DictationAudioStorage(s3, CreateOptions());

        Stream? result = await storage.OpenReadAsync("pack1/missing.mp3");

        result.Should().BeNull();
    }

    [Theory]
    [InlineData("../secret.txt")]
    [InlineData("pack/../../secret.txt")]
    [InlineData("/leading/slash.mp3")]
    [InlineData("pack\\item.mp3")]
    public async Task OpenReadAsync_ShouldRejectPathTraversalKeys(string unsafeKey)
    {
        IAmazonS3 s3 = Substitute.For<IAmazonS3>();
        var storage = new R2DictationAudioStorage(s3, CreateOptions());

        Func<Task> act = () => storage.OpenReadAsync(unsafeKey);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task DeletePackAsync_ShouldPaginateAndDeleteAllObjectsUnderPackPrefix()
    {
        IAmazonS3 s3 = Substitute.For<IAmazonS3>();
        var packId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        string expectedPrefix = $"{packId:N}/";
        var deletedKeys = new List<string>();

        s3.ListObjectsV2Async(Arg.Any<ListObjectsV2Request>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                ListObjectsV2Request req = callInfo.Arg<ListObjectsV2Request>();
                req.BucketName.Should().Be("errify-audio");
                req.Prefix.Should().Be(expectedPrefix);

                if (string.IsNullOrEmpty(req.ContinuationToken))
                {
                    return Task.FromResult(new ListObjectsV2Response
                    {
                        IsTruncated = true,
                        NextContinuationToken = "page-2",
                        S3Objects = [new S3Object { Key = $"{expectedPrefix}1.mp3" }]
                    });
                }

                req.ContinuationToken.Should().Be("page-2");
                return Task.FromResult(new ListObjectsV2Response
                {
                    IsTruncated = false,
                    S3Objects = [new S3Object { Key = $"{expectedPrefix}2.mp3" }]
                });
            });

        s3.DeleteObjectsAsync(Arg.Any<DeleteObjectsRequest>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                DeleteObjectsRequest req = callInfo.Arg<DeleteObjectsRequest>();
                deletedKeys.AddRange(req.Objects.Select(static o => o.Key));
                return Task.FromResult(new DeleteObjectsResponse { HttpStatusCode = HttpStatusCode.OK });
            });

        var storage = new R2DictationAudioStorage(s3, CreateOptions());

        await storage.DeletePackAsync(packId);

        deletedKeys.Should().Equal($"{expectedPrefix}1.mp3", $"{expectedPrefix}2.mp3");
    }

    [Fact]
    public void AddDictationModule_ShouldSelectR2WhenFlatEnvVarsConfigured_AndFallbackToLocalOtherwise()
    {
        IConfiguration localConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();
        var localServices = new ServiceCollection();
        localServices.AddDictationModule("Host=localhost;Database=errify;Username=u;Password=p", localConfig);
        using ServiceProvider localProvider = localServices.BuildServiceProvider();
        localProvider.GetRequiredService<IDictationAudioStorage>()
            .GetType().Name.Should().Be("LocalDictationAudioStorage");

        IConfiguration r2Config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["R2_ACCOUNT_ID"] = "acc123",
                ["R2_ACCESS_KEY_ID"] = "key123",
                ["R2_SECRET_ACCESS_KEY"] = "secret123",
                ["R2_BUCKET_NAME"] = "errify-audio"
            })
            .Build();
        var r2Services = new ServiceCollection();
        r2Services.AddDictationModule("Host=localhost;Database=errify;Username=u;Password=p", r2Config);
        using ServiceProvider r2Provider = r2Services.BuildServiceProvider();
        r2Provider.GetRequiredService<IDictationAudioStorage>()
            .Should().BeOfType<R2DictationAudioStorage>();
    }

    [Fact]
    public void AddDictationModule_ShouldFailFast_WhenR2ConfigurationIsPartial()
    {
        IConfiguration partialConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["R2_ACCOUNT_ID"] = "acc123",
                ["R2_BUCKET_NAME"] = "errify-audio"
            })
            .Build();

        var services = new ServiceCollection();
        Action act = () => services.AddDictationModule(
            "Host=localhost;Database=errify;Username=u;Password=p",
            partialConfig);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*R2*");
    }

    private sealed class NonSeekableReadStream(byte[] data) : Stream
    {
        private readonly MemoryStream _inner = new(data, writable: false);

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
            => _inner.Read(buffer, offset, count);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => _inner.ReadAsync(buffer, cancellationToken);

        public override long Seek(long offset, SeekOrigin origin)
            => throw new NotSupportedException();

        public override void SetLength(long value)
            => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count)
            => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
