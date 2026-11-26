using Errify.SharedKernel.Time;
using FluentAssertions;

namespace Errify.Tests.Unit;

[Trait("Category", "Unit")]
public sealed class SystemRandomTests
{
    [Fact]
    public void Next_ShouldReturnValueWithinRange()
    {
        var random = new SystemRandom();

        int value = random.Next(1, 10);

        value.Should().BeGreaterThanOrEqualTo(1).And.BeLessThan(10);
    }
}
