// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Net.Http;
using System.Net.Security;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace TCGEngine.Client.Net;

/// <summary>The server of whoever built this program, when the build names one.</summary>
/// <remarks>
/// <para>
/// <b>Where it is stands in a file that only the packages carry</b> (<c>OfficialServer/official-server.json</c>:
/// <c>{"address": "wss://host:port/ws", "certificates": ["SHA-256 of a certificate", ...]}</c>). A build without the file has no
/// such server and asks for an address.
/// </para>
/// <para>
/// <b>The rest of the client knows only <see cref="Alias"/>.</b> It is what the form, the saved sign-in, the way back to a match
/// and every message carry; the real address is put in by <see cref="Handler"/>, in the last step before the network, and what
/// goes wrong there is told without it. The alias is an address that can exist nowhere (RFC 2606), so a way round the handler
/// fails instead of asking somebody else.
/// </para>
/// </remarks>
public sealed class OfficialServer
{
    /// <summary>Stands for the official server wherever an address is stored, compared or shown.</summary>
    public const string Alias = "wss://official.invalid/ws";
    private const string AliasHost = "official.invalid";

    private readonly Uri _address;
    private readonly HashSet<string> _certificates;

    private OfficialServer(Uri address, IEnumerable<string> certificates)
    {
        _address = address;
        _certificates = certificates.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The server this build names, or null.</summary>
    public static OfficialServer? Current { get; } = Read();

    public static bool IsAlias(string? address) =>
        Uri.TryCreate((address ?? "").Trim(), UriKind.Absolute, out var uri) && uri.Host == AliasHost;

    private static OfficialServer? Read()
    {
        using var file = Assembly.GetExecutingAssembly().GetManifestResourceStream("TCGEngine.Client.OfficialServer.json");
        if (file is null) return null;
        using var text = new StreamReader(file);
        return Parse(text.ReadToEnd());
    }

    /// <summary>Reads the file; null when it names no TLS server, so that a slip there never leads to an open line.</summary>
    public static OfficialServer? Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (!Uri.TryCreate(root.GetProperty("address").GetString(), UriKind.Absolute, out var address) || address.Scheme != "wss" || address.Host.Length == 0) return null;
            var certificates = root.TryGetProperty("certificates", out var pins) ? pins.EnumerateArray().Select(pin => pin.GetString() ?? "").ToArray() : [];
            return certificates.All(pin => pin.Length == 64 && pin.All(Uri.IsHexDigit)) ? new(address, certificates) : null;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException) { return null; }
    }

    /// <summary>A certificate is good when the system trusts it for this name, or when it is one of those the build names.</summary>
    public bool Trusts(X509Certificate? certificate, SslPolicyErrors errors) =>
        errors == SslPolicyErrors.None
        || certificate is not null && _certificates.Contains(Convert.ToHexString(SHA256.HashData(certificate.GetRawCertData())));

    /// <summary>What the client's own connections run on: an ordinary handler that knows where the official server is.</summary>
    public static HttpMessageHandler Handler() => new Way(Current);
    public static HttpMessageHandler Handler(OfficialServer? server) => new Way(server);

    private static SocketsHttpHandler Plain() => new() { AllowAutoRedirect = false, UseCookies = false, PooledConnectionLifetime = TimeSpan.Zero };

    private sealed class Way : HttpMessageHandler
    {
        private readonly OfficialServer? _server;
        private readonly HttpMessageInvoker _others = new(Plain());
        private readonly HttpMessageInvoker? _own;

        public Way(OfficialServer? server)
        {
            _server = server;
            if (server is null) return;
            var handler = Plain();
            // Only this way accepts the named certificates; every other server is checked as usual.
            handler.SslOptions.RemoteCertificateValidationCallback = (_, certificate, _, errors) => server.Trusts(certificate, errors);
            _own = new(handler);
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri is not { Host: AliasHost } alias) return await _others.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (_server is null || _own is null) throw new HttpRequestException("This build names no official server.");
            var real = _server._address;
            request.RequestUri = new UriBuilder(alias) { Host = real.Host, Port = real.IsDefaultPort ? -1 : real.Port }.Uri;
            try { return await _own.SendAsync(request, cancellationToken).ConfigureAwait(false); }
            // The system's own texts name the host ("Connection refused (host:port)"), and texts end up on screens and in logs.
            catch (Exception ex) when (ex is HttpRequestException or IOException or System.Security.Authentication.AuthenticationException)
            { throw new HttpRequestException("The official server could not be reached.", null, (ex as HttpRequestException)?.StatusCode); }
            finally { request.RequestUri = alias; }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _others.Dispose(); _own?.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
