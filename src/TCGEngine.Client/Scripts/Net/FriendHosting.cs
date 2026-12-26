// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace TCGEngine.Client.Net;

/// <summary>Explicit host binding and local interface addresses, never firewall or NAT changes.</summary>
public static class FriendHosting
{
    public static bool IsHostedEndpoint(string? address, int port) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme == "ws"
        && uri.IsLoopback && uri.Port == port && uri.AbsolutePath == "/ws"
        && string.IsNullOrEmpty(uri.UserInfo) && string.IsNullOrEmpty(uri.Query);

    public static IPAddress BindAddress(bool allowNetwork) => allowNetwork ? IPAddress.Any : IPAddress.Loopback;

    public static IReadOnlyList<string> JoinAddresses(IEnumerable<IPAddress> addresses, int port)
    {
        if (port is < 1 or > 65535) throw new ArgumentOutOfRangeException(nameof(port));
        return addresses.Where(address => address.AddressFamily == AddressFamily.InterNetwork
                && !IPAddress.IsLoopback(address) && !address.Equals(IPAddress.Any) && !address.Equals(IPAddress.Broadcast))
            .Select(address => $"ws://{address}:{port}/ws").Distinct(StringComparer.Ordinal).OrderBy(value => value, StringComparer.Ordinal).ToArray();
    }

    public static IReadOnlyList<string> LocalJoinAddresses(int port)
    {
        try
        {
            return JoinAddresses(NetworkInterface.GetAllNetworkInterfaces()
                .Where(adapter => adapter.OperationalStatus == OperationalStatus.Up && adapter.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .SelectMany(adapter => adapter.GetIPProperties().UnicastAddresses).Select(address => address.Address), port);
        }
        catch (NetworkInformationException) { return Array.Empty<string>(); }
    }
}
