// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Net;
using System.Net.Http;
using System.Net.Sockets;

namespace TCGEngine.Client.Net;

/// <summary>
/// The address this player's connection has on the internet, for the one who hosts: the device itself only knows its address at home.
/// Asked of a public service that answers with the asker's address, and only once somebody has allowed network connections.
/// </summary>
/// <remarks>Knowing it opens nothing: a router still has to pass the port on, and the window says so.</remarks>
public static class PublicAddress
{
    /// <summary>Asked one after the other until one answers. All of them answer over IPv4, which is what the server listens on.
    /// The last one stands on the lists of some advertisement blockers.</summary>
    public static readonly IReadOnlyList<string> Sources = ["https://ipv4.icanhazip.com", "https://checkip.amazonaws.com", "https://api.ipify.org"];

    /// <summary>The address, or null when nobody answered with one that can be reached from outside.</summary>
    public static async Task<IPAddress?> FindAsync(HttpMessageHandler? handler = null, CancellationToken cancel = default)
    {
        using var http = new HttpClient(handler ?? new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false }, disposeHandler: handler is null)
        { Timeout = TimeSpan.FromSeconds(4), MaxResponseContentBufferSize = 256 };
        foreach (var source in Sources)
        {
            try
            {
                var answer = (await http.GetStringAsync(source, cancel).ConfigureAwait(false)).Trim();
                if (IPAddress.TryParse(answer, out var address) && IsPublic(address)) return address;
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or InvalidOperationException && !cancel.IsCancellationRequested) { }
        }
        return null;
    }

    /// <summary>An IPv4 address that others on the internet can reach: not one of a home, a provider's shared or a special network.</summary>
    public static bool IsPublic(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork) return false;
        var part = address.GetAddressBytes();
        return part[0] switch
        {
            0 or 10 or 127 or >= 224 => false,
            100 => part[1] is < 64 or > 127,
            169 => part[1] != 254,
            172 => part[1] is < 16 or > 31,
            192 => part[1] != 168 && !(part[1] == 0 && part[2] is 0 or 2),
            198 => part[1] is not (18 or 19),
            _ => true,
        };
    }
}
