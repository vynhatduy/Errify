using Errify.SharedKernel.Abstractions;

namespace Errify.SharedKernel.Time;

public sealed class SystemRandom : IRandom
{
    public int Next(int maxValue) => Random.Shared.Next(maxValue);

    public int Next(int minValue, int maxValue) => Random.Shared.Next(minValue, maxValue);

    public double NextDouble() => Random.Shared.NextDouble();
}
