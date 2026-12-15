namespace Errify.SharedKernel.ClientMetadata;

public static class UserAgentParser
{
    public static string? NormalizeIpAddress(string? ipAddress)
    {
        if (string.IsNullOrWhiteSpace(ipAddress))
        {
            return null;
        }

        string trimmed = ipAddress.Trim();
        int commaIndex = trimmed.IndexOf(',', StringComparison.Ordinal);
        if (commaIndex > 0)
        {
            trimmed = trimmed[..commaIndex].Trim();
        }

        if (trimmed.StartsWith("::ffff:", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[7..];
        }

        if (trimmed.Length == 0)
        {
            return null;
        }

        return trimmed.Length <= ClientDeviceInfo.MaxIpAddressLength
            ? trimmed
            : trimmed[..ClientDeviceInfo.MaxIpAddressLength];
    }

    public static string? NormalizeUserAgent(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
        {
            return null;
        }

        string trimmed = userAgent.Trim();
        return trimmed.Length <= ClientDeviceInfo.MaxUserAgentLength
            ? trimmed
            : trimmed[..ClientDeviceInfo.MaxUserAgentLength];
    }

    public static (string Browser, string OperatingSystem, string DeviceType) Parse(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
        {
            return ("Unknown", "Unknown", "Unknown");
        }

        string ua = userAgent;
        string deviceType = DetectDeviceType(ua);
        string os = DetectOperatingSystem(ua);
        string browser = DetectBrowser(ua);

        return (browser, os, deviceType);
    }

    private static string DetectDeviceType(string ua)
    {
        if (ContainsAny(ua, "bot", "crawler", "spider", "slurp", "headless", "curl/", "wget/"))
        {
            return "Bot";
        }

        if (ContainsAny(ua, "iPad", "Tablet", "PlayBook", "Silk", "Kindle") ||
            (ua.Contains("Android", StringComparison.OrdinalIgnoreCase) &&
             !ua.Contains("Mobile", StringComparison.OrdinalIgnoreCase)))
        {
            return "Tablet";
        }

        if (ContainsAny(ua, "Mobile", "iPhone", "iPod", "Android", "Windows Phone", "BlackBerry", "Opera Mini", "IEMobile"))
        {
            return "Mobile";
        }

        return "Desktop";
    }

    private static string DetectOperatingSystem(string ua)
    {
        if (ContainsAny(ua, "iPhone", "iPad", "iPod"))
        {
            return "iOS";
        }

        if (ua.Contains("Android", StringComparison.OrdinalIgnoreCase))
        {
            return "Android";
        }

        if (ua.Contains("Windows NT", StringComparison.OrdinalIgnoreCase) ||
            ua.Contains("Windows Phone", StringComparison.OrdinalIgnoreCase))
        {
            return "Windows";
        }

        if (ua.Contains("CrOS", StringComparison.OrdinalIgnoreCase))
        {
            return "ChromeOS";
        }

        if (ua.Contains("Mac OS X", StringComparison.OrdinalIgnoreCase) ||
            ua.Contains("Macintosh", StringComparison.OrdinalIgnoreCase))
        {
            return "macOS";
        }

        if (ua.Contains("Linux", StringComparison.OrdinalIgnoreCase) ||
            ua.Contains("Ubuntu", StringComparison.OrdinalIgnoreCase) ||
            ua.Contains("X11", StringComparison.OrdinalIgnoreCase))
        {
            return "Linux";
        }

        return "Unknown";
    }

    private static string DetectBrowser(string ua)
    {
        if (ContainsAny(ua, "Edg/", "EdgA/", "EdgiOS/", "Edge/"))
        {
            return "Edge";
        }

        if (ContainsAny(ua, "OPR/", "Opera"))
        {
            return "Opera";
        }

        if (ua.Contains("SamsungBrowser/", StringComparison.OrdinalIgnoreCase))
        {
            return "Samsung Internet";
        }

        if (ContainsAny(ua, "Firefox/", "FxiOS/"))
        {
            return "Firefox";
        }

        if (ContainsAny(ua, "Chrome/", "CriOS/") &&
            !ua.Contains("Chromium", StringComparison.OrdinalIgnoreCase))
        {
            return "Chrome";
        }

        if (ua.Contains("Chromium/", StringComparison.OrdinalIgnoreCase))
        {
            return "Chromium";
        }

        if (ua.Contains("Safari/", StringComparison.OrdinalIgnoreCase) &&
            !ContainsAny(ua, "Chrome/", "CriOS/", "Edg/"))
        {
            return "Safari";
        }

        return "Unknown";
    }

    private static bool ContainsAny(string source, params string[] needles)
    {
        foreach (string needle in needles)
        {
            if (source.Contains(needle, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
