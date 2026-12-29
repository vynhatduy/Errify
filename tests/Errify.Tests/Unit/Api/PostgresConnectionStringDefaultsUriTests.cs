using Errify.Api.Infrastructure;
using FluentAssertions;
using Npgsql;

namespace Errify.Tests.Unit.Api;

[Trait("Category", "Unit")]
public sealed class PostgresConnectionStringDefaultsUriTests
{
    [Fact]
    public void Apply_ShouldParsePostgresqlUriWithSslAndChannelBinding()
    {
        string result = PostgresConnectionStringDefaults.Apply(
            "postgresql://errify_user:p%40ssword@ep-cool-sky.neon.tech:5432/errify?sslmode=require&channel_binding=require",
            defaultMaxPoolSize: 15,
            defaultCommandTimeoutSeconds: 15);

        var parsed = new NpgsqlConnectionStringBuilder(result);
        parsed.Host.Should().Be("ep-cool-sky.neon.tech");
        parsed.Port.Should().Be(5432);
        parsed.Database.Should().Be("errify");
        parsed.Username.Should().Be("errify_user");
        parsed.Password.Should().Be("p@ssword");
        parsed.SslMode.Should().Be(SslMode.Require);
        parsed.ChannelBinding.Should().Be(ChannelBinding.Require);
        parsed.MaxPoolSize.Should().Be(15);
        parsed.CommandTimeout.Should().Be(15);
    }

    [Fact]
    public void Apply_ShouldApplyDefaultSslModeWhenProvided_AndPreserveExplicitValue()
    {
        string applied = PostgresConnectionStringDefaults.Apply(
            "Host=db.example.com;Port=5432;Database=errify;Username=u;Password=p",
            defaultMaxPoolSize: 15,
            defaultCommandTimeoutSeconds: 20,
            defaultSslMode: SslMode.Require);

        var appliedBuilder = new NpgsqlConnectionStringBuilder(applied);
        appliedBuilder.SslMode.Should().Be(SslMode.Require);
        appliedBuilder.MaxPoolSize.Should().Be(15);
        appliedBuilder.CommandTimeout.Should().Be(20);

        string preserved = PostgresConnectionStringDefaults.Apply(
            "Host=db.example.com;Port=5432;Database=errify;Username=u;Password=p;SSL Mode=VerifyFull",
            defaultMaxPoolSize: 15,
            defaultCommandTimeoutSeconds: 20,
            defaultSslMode: SslMode.Require);

        new NpgsqlConnectionStringBuilder(preserved).SslMode.Should().Be(SslMode.VerifyFull);
    }

    [Fact]
    public void DescribeSafeEndpoint_ShouldReturnHostPortAndSslWithoutPassword()
    {
        string description = PostgresConnectionStringDefaults.DescribeSafeEndpoint(
            "postgresql://admin:top-secret-pass@ep-demo.neon.tech:5432/errify?sslmode=require");

        description.Should().Contain("ep-demo.neon.tech:5432");
        description.Should().Contain("Require");
        description.Should().NotContain("top-secret-pass");
        description.Should().NotContain("admin");
    }
}
