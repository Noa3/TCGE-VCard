// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.



/// <summary>The body of an account registration.</summary>
public sealed record KontoAnfrage(string? Name, string? Password);

/// <summary>The body of a login.</summary>
public sealed record LoginAnfrage(string? Name, string? Password);

/// <summary>
/// A fixed-window rate limit, in memory, per key.
/// </summary>
/// <remarks>
/// <para>
/// <b>What this protects and what it does not.</b> It stops one address from creating five hundred
/// accounts or trying ten thousand passwords a minute, which is the shape an attack actually takes
/// against an open endpoint. It is per process and in memory, so a restart clears it and several
/// servers behind one address share nothing - a distributed limit needs shared storage, and a single
/// game server does not yet have any.
/// </para>
/// <para>
/// <b>It is not a security control and is not called one.</b> The key is the client address, which
/// is a header when a proxy is in front and can be forged; this is honest about being a speed bump
/// rather than pretending to be a wall.
/// </para>
/// </remarks>
public static class RateLimit
{
    private static readonly Dictionary<string, Fenster> _fenster = new(StringComparer.Ordinal);
    private static readonly object _gate = new();

    /// <summary>Whether one more request is allowed for this key.</summary>
    /// <param name="schluessel">What is being limited - usually an address plus an endpoint.</param>
    /// <param name="erlaubt">How many, per window.</param>
    /// <param name="fenster">How long the window lasts.</param>
    public static bool Erlaubt(string schluessel, int erlaubt, TimeSpan fenster)
    {
        lock (_gate)
        {
            var jetzt = DateTimeOffset.UtcNow;

            // Every address that ever asked leaves an entry behind; the longest window is ten minutes.
            if (_fenster.Count > 2000) Aufraeumen(TimeSpan.FromMinutes(10));

            if (!_fenster.TryGetValue(schluessel, out var f) || jetzt - f.Start >= fenster)
            {
                _fenster[schluessel] = new Fenster(jetzt, 1);
                return true;
            }

            if (f.Count >= erlaubt)
                return false;

            f.Count++;
            return true;
        }
    }

    private struct Fenster
    {
        public Fenster(DateTimeOffset start, int count)
        {
            Start = start;
            Count = count;
        }

        public DateTimeOffset Start;
        public int Count;
    }

    /// <summary>The address of the socket, and of nothing else.</summary>
    /// <remarks>
    /// <para>
    /// <b>The header is not read, and the reason is that reading it defeats the limiter.</b>
    /// "X-Forwarded-For" is forgeable by anybody who can send a request, so a client that wants a
    /// thousand attempts from one address sends a thousand different values in that header and
    /// every one of them becomes a new key in the dictionary. The limiter then protects nothing and
    /// costs a growing dictionary - the attack is cheaper than the defence.
    /// </para>
    /// <para>
    /// <b>Behind a proxy this under-counts, and that is the honest direction.</b> Every client
    /// behind one proxy shares the proxy's address, so they share a budget. The alternative is a
    /// header a client controls. A server that needs the real address reads it from the transport
    /// the proxy sits on, not from a request header, and this method is what it compares against.
    /// </para>
    /// </remarks>
    public static string ClientIp(HttpContext http) =>
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    /// <summary>Drops windows that have expired, so the dictionary cannot grow without bound.</summary>
    public static void Aufraeumen(TimeSpan nach)
    {
        lock (_gate)
        {
            var jetzt = DateTimeOffset.UtcNow;

            foreach (var schluessel in _fenster.Where(kv => jetzt - kv.Value.Start >= nach).Select(kv => kv.Key).ToList())
                _fenster.Remove(schluessel);
        }
    }
}
