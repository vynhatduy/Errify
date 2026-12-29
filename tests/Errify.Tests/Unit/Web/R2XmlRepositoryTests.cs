using System.Net;
using System.Text;
using System.Xml.Linq;
using Amazon.S3;
using Amazon.S3.Model;
using Errify.Web.Services.Security;
using FluentAssertions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Errify.Tests.Unit.Web;

[Trait("Category", "Unit")]
public sealed class R2XmlRepositoryTests
{
    private static IOptions<R2DataProtectionOptions> CreateOptions()
    {
        return Options.Create(new R2DataProtectionOptions
        {
            AccountId = "acc123",
            AccessKeyId = "key123",
            SecretAccessKey = "secret123",
            BucketName = "errify-audio",
            KeyPrefix = "dataprotection/errify-web"
        });
    }

    [Fact]
    public void StoreElement_ShouldUploadSanitizedXmlKeyWithDisablePayloadSigning()
    {
        IAmazonS3 s3 = Substitute.For<IAmazonS3>();
        PutObjectRequest? captured = null;
        s3.PutObjectAsync(Arg.Any<PutObjectRequest>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                captured = callInfo.Arg<PutObjectRequest>();
                return Task.FromResult(new PutObjectResponse { HttpStatusCode = HttpStatusCode.OK });
            });

        var repository = new R2XmlRepository(s3, CreateOptions());
        var element = new XElement("key", new XAttribute("id", "abc-123"));

        repository.StoreElement(element, "../key/unsafe name");

        captured.Should().NotBeNull();
        captured!.BucketName.Should().Be("errify-audio");
        captured.Key.Should().StartWith("dataprotection/errify-web/");
        captured.Key.Should().EndWith(".xml");
        captured.Key.Should().NotContain("..");
        captured.Key.Should().NotContain(" ");
        captured.ContentType.Should().Be("application/xml");
        captured.DisablePayloadSigning.Should().BeTrue();
    }

    [Fact]
    public void GetAllElements_ShouldPaginateAndParseXmlKeys()
    {
        IAmazonS3 s3 = Substitute.For<IAmazonS3>();
        s3.ListObjectsV2Async(Arg.Any<ListObjectsV2Request>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                ListObjectsV2Request req = callInfo.Arg<ListObjectsV2Request>();
                req.Prefix.Should().Be("dataprotection/errify-web/");

                if (string.IsNullOrEmpty(req.ContinuationToken))
                {
                    return Task.FromResult(new ListObjectsV2Response
                    {
                        IsTruncated = true,
                        NextContinuationToken = "p2",
                        S3Objects =
                        [
                            new S3Object { Key = "dataprotection/errify-web/key-1.xml" },
                            new S3Object { Key = "dataprotection/errify-web/readme.txt" }
                        ]
                    });
                }

                return Task.FromResult(new ListObjectsV2Response
                {
                    IsTruncated = false,
                    S3Objects = [new S3Object { Key = "dataprotection/errify-web/key-2.xml" }]
                });
            });

        s3.GetObjectAsync(Arg.Any<GetObjectRequest>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                GetObjectRequest req = callInfo.Arg<GetObjectRequest>();
                string id = req.Key.EndsWith("key-1.xml", StringComparison.Ordinal) ? "1" : "2";
                string xml = $"<key id=\"{id}\" />";
                return Task.FromResult(new GetObjectResponse
                {
                    HttpStatusCode = HttpStatusCode.OK,
                    ResponseStream = new MemoryStream(Encoding.UTF8.GetBytes(xml))
                });
            });

        var repository = new R2XmlRepository(s3, CreateOptions());

        IReadOnlyCollection<XElement> elements = repository.GetAllElements();

        elements.Select(static e => (string?)e.Attribute("id")).Should().Equal("1", "2");
    }
}
