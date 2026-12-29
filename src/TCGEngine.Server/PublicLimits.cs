// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Net;

namespace TCGEngine.Server;

/// <summary>How many connections a server on the open internet holds, in all and from one address. Zero means no limit.</summary>
/// <remarks>
/// A household or a mobile provider's gateway shares one address, so the limit per address is a bound on one attacker and not
/// "one player per address". A server for friends sets neither.
/// </remarks>
public sealed class ConnectionGate(int total, int perAddress)
{
    private readonly object _gate = new();
    private readonly Dictionary<string, int> _open = new(StringComparer.Ordinal);
    private int _all;

    public int Open { get { lock (_gate) return _all; } }

    /// <summary>Lets a connection in until the pass is disposed; null with the status to answer when there is no room.</summary>
    public IDisposable? TryEnter(IPAddress? address, out int refusal)
    {
        var key = KeyOf(address);
        lock (_gate)
        {
            _open.TryGetValue(key, out var here);
            refusal = total > 0 && _all >= total ? StatusCodes.Status503ServiceUnavailable
                : perAddress > 0 && here >= perAddress ? StatusCodes.Status429TooManyRequests : 0;
            if (refusal != 0) return null;
            _open[key] = here + 1; _all++;
        }
        return new Pass(this, key);
    }

    /// <summary>One line at home: an IPv4 address, or the /64 a provider gives a household on IPv6.</summary>
    public static string KeyOf(IPAddress? address)
    {
        if (address is null) return "unknown";
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetworkV6) return address.ToString();
        return Convert.ToHexString(address.GetAddressBytes().AsSpan(0, 8));
    }

    private void Leave(string key)
    {
        lock (_gate)
        {
            _all--;
            if (_open.TryGetValue(key, out var here) && here > 1) _open[key] = here - 1; else _open.Remove(key);
        }
    }

    private sealed class Pass(ConnectionGate gate, string key) : IDisposable
    {
        private int _left;
        public void Dispose() { if (Interlocked.Exchange(ref _left, 1) == 0) gate.Leave(key); }
    }
}

/// <summary>
/// How fast one connection may talk. Four seconds' worth may come at once; after that the server reads no faster than the rate,
/// so a client that floods is slowed down by its own line and nothing it sent is lost. Zero means no limit.
/// </summary>
public sealed class MessageAllowance(int perSecond, TimeProvider? clock = null)
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private double _left = perSecond * 4.0;
    private DateTimeOffset _at = (clock ?? TimeProvider.System).GetUtcNow();

    /// <summary>Counts one message; the pause before the next one is read.</summary>
    public TimeSpan Take()
    {
        if (perSecond <= 0) return TimeSpan.Zero;
        var now = _clock.GetUtcNow();
        _left = Math.Min(perSecond * 4.0, _left + Math.Max(0, (now - _at).TotalSeconds) * perSecond) - 1;
        _at = now;
        return _left >= 0 ? TimeSpan.Zero : TimeSpan.FromSeconds(-_left / perSecond);
    }
}
