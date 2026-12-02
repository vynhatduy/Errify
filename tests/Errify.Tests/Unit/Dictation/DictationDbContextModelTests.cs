using Errify.Dictation.Infrastructure.Persistence;
using Errify.SharedKernel.Domain;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Errify.Tests.Unit.Dictation;

[Trait("Category", "Unit")]
public sealed class DictationDbContextModelTests
{
    [Fact]
    public void Model_ShouldBuildSuccessfully_AndIgnoreDomainEvents()
    {
        DbContextOptions<DictationDbContext> options = new DbContextOptionsBuilder<DictationDbContext>()
            .UseNpgsql("Host=localhost;Database=errify_model_test;Username=postgres;Password=postgres")
            .Options;

        using var context = new DictationDbContext(options);

        var model = context.Model;

        model.FindEntityType(typeof(DomainEvent)).Should().BeNull();
    }
}
