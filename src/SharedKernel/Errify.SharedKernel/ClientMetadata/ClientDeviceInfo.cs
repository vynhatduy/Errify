namespace Errify.SharedKernel.ClientMetadata;

public sealed record ClientDeviceInfo(
    string? IpAddress,
    string? UserAgent,
    string Browser,
    string OperatingSystem,
    string DeviceType)
{
    public const int MaxIpAddressLength = 64;
    public const int MaxUserAgentLength = 512;
    public const int MaxFieldLength = 64;
    public const int MaxDeviceTypeLength = 32;

    public static ClientDeviceInfo FromRequest(string? ipAddress, string? userAgent)
    {
        string? normalizedIp = UserAgentParser.NormalizeIpAddress(ipAddress);
        string? normalizedUa = UserAgentParser.NormalizeUserAgent(userAgent);
        (string browser, string os, string deviceType) = UserAgentParser.Parse(normalizedUa);

        return new ClientDeviceInfo(normalizedIp, normalizedUa, browser, os, deviceType);
    }
}
