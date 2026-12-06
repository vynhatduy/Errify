using System.Net;
using System.Net.Sockets;

namespace Errify.AIIntegration.Infrastructure.Security;

public static class OutboundUrlGuard
{
    public static SocketsHttpHandler CreateSafeSocketsHttpHandler(bool allowPrivateNetwork = false)
    {
        return new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            ConnectCallback = async (context, cancellationToken) =>
            {
                string host = context.DnsEndPoint.Host;
                if (!allowPrivateNetwork)
                {
                    if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                        host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase) ||
                        host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase) ||
                        host.EndsWith(".local", StringComparison.OrdinalIgnoreCase))
                    {
                        throw new HttpRequestException(
                            $"Outbound connection to internal host '{host}' is blocked by SSRF policy.");
                    }
                }

                IPAddress[] addresses = await Dns
                    .GetHostAddressesAsync(host, cancellationToken)
                    .ConfigureAwait(false);

                if (addresses.Length == 0)
                {
                    throw new HttpRequestException($"Unable to resolve host '{host}'.");
                }

                IPAddress? selectedAddress = null;
                foreach (IPAddress address in addresses)
                {
                    if (!allowPrivateNetwork && IsDisallowedIpAddress(address))
                    {
                        throw new HttpRequestException(
                            $"Outbound connection to non-public address for host '{host}' is blocked by SSRF policy.");
                    }

                    selectedAddress ??= address;
                }

                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp)
                {
                    NoDelay = true
                };

                try
                {
                    await socket.ConnectAsync(selectedAddress!, context.DnsEndPoint.Port, cancellationToken)
                        .ConfigureAwait(false);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            }
        };
    }

    public static bool IsDisallowedIpAddress(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (IPAddress.IsLoopback(address) ||
            address.Equals(IPAddress.Any) ||
            address.Equals(IPAddress.None) ||
            address.Equals(IPAddress.Broadcast) ||
            address.Equals(IPAddress.IPv6Any) ||
            address.Equals(IPAddress.IPv6None))
        {
            return true;
        }

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            byte[] b = address.GetAddressBytes();
            if (b[0] == 0)
            {
                return true; // 0.0.0.0/8
            }

            if (b[0] == 10)
            {
                return true; // 10.0.0.0/8
            }

            if (b[0] == 100 && b[1] >= 64 && b[1] <= 127)
            {
                return true; // 100.64.0.0/10 (CGNAT)
            }

            if (b[0] == 127)
            {
                return true; // 127.0.0.0/8 (Loopback)
            }

            if (b[0] == 169 && b[1] == 254)
            {
                return true; // 169.254.0.0/16 (Link-local / Cloud Metadata)
            }

            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
            {
                return true; // 172.16.0.0/12
            }

            if (b[0] == 192 && b[1] == 168)
            {
                return true; // 192.168.0.0/16
            }

            if (b[0] == 192 && b[1] == 0 && b[2] == 0)
            {
                return true; // 192.0.0.0/24
            }

            if (b[0] == 198 && (b[1] == 18 || b[1] == 19))
            {
                return true; // 198.18.0.0/15
            }

            if (b[0] >= 224)
            {
                return true; // Multicast & Reserved
            }

            return false;
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast)
            {
                return true;
            }

            byte[] b = address.GetAddressBytes();
            if ((b[0] & 0xFE) == 0xFC)
            {
                return true; // fc00::/7 (Unique Local)
            }

            return false;
        }

        return true;
    }

    public static bool IsSameEndpointOrigin(string? leftUrl, string? rightUrl)
    {
        if (string.IsNullOrWhiteSpace(leftUrl) || string.IsNullOrWhiteSpace(rightUrl))
        {
            return false;
        }

        if (!Uri.TryCreate(leftUrl.Trim(), UriKind.Absolute, out Uri? left) ||
            !Uri.TryCreate(rightUrl.Trim(), UriKind.Absolute, out Uri? right))
        {
            return false;
        }

        return string.Equals(left.Scheme, right.Scheme, StringComparison.OrdinalIgnoreCase) &&
               string.Equals(left.Host, right.Host, StringComparison.OrdinalIgnoreCase) &&
               left.Port == right.Port;
    }
}
