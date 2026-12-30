// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace TCGEngine.Server;

/// <summary>
/// The server's TLS certificate as files that somebody else renews. An authority like Let's Encrypt gives one out for a few weeks at a
/// time; a server that read its files only at the start would have to be restarted for each, and a restart ends every match.
/// </summary>
/// <remarks>
/// The file is sent whole: the server's certificate and the authority's intermediate ones after it ("fullchain.pem"). Without those a
/// device that does not know the intermediate refuses a certificate that is perfectly good.
/// </remarks>
public sealed class CertificateFiles
{
    /// <summary>How long the files are left alone after a look at them.</summary>
    public static readonly TimeSpan Rest = TimeSpan.FromMinutes(1);

    private readonly string _certificateFile;
    private readonly string _keyFile;
    private readonly TimeProvider _time;
    private readonly Action<string> _tell;
    private readonly object _looking = new();
    private volatile SslStreamCertificateContext _current;
    private byte[] _seen;
    private DateTimeOffset _next;

    /// <param name="keyFile">The private key; null when it stands in the certificate's file.</param>
    /// <param name="tell">Hears of a renewed certificate, and of one that could not be used.</param>
    /// <exception cref="IOException">A file cannot be read.</exception>
    /// <exception cref="CryptographicException">The files hold no certificate with its key.</exception>
    public CertificateFiles(string certificateFile, string? keyFile, Action<string>? tell = null, TimeProvider? time = null)
    {
        _certificateFile = certificateFile; _keyFile = keyFile ?? certificateFile;
        _tell = tell ?? (_ => { }); _time = time ?? TimeProvider.System;
        var (certificate, key) = Read();
        _seen = Mark(certificate, key);
        _current = Load(certificate, key);
        _next = _time.GetUtcNow() + Rest;
    }

    /// <summary>What the next connection is met with. Connections that are open keep what they have.</summary>
    public SslStreamCertificateContext Current { get { Look(); return _current; } }

    private void Look()
    {
        if (_time.GetUtcNow() < _next || !Monitor.TryEnter(_looking)) return;
        try
        {
            if (_time.GetUtcNow() < _next) return;
            _next = _time.GetUtcNow() + Rest;
            var (certificate, key) = Read();
            var mark = Mark(certificate, key);
            if (mark.AsSpan().SequenceEqual(_seen)) return;
            // Two files are never replaced in one moment: a certificate beside the old key fails here and is tried again after the rest.
            var renewed = Load(certificate, key);
            if (renewed.TargetCertificate.NotAfter.ToUniversalTime() <= _time.GetUtcNow().UtcDateTime)
                throw new CryptographicException("it has expired already");
            _current = renewed; _seen = mark;
            _tell($"The renewed certificate is in use; it is good until {renewed.TargetCertificate.NotAfter.ToUniversalTime():yyyy-MM-dd}.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            _tell($"The certificate's files changed and could not be used, the server goes on with the one it has: {ex.Message}");
        }
        finally { Monitor.Exit(_looking); }
    }

    private (string Certificate, string Key) Read() => (File.ReadAllText(_certificateFile), File.ReadAllText(_keyFile));

    private static byte[] Mark(string certificate, string key) => SHA256.HashData(Encoding.UTF8.GetBytes(certificate + "\n" + key));

    private static SslStreamCertificateContext Load(string certificate, string key)
    {
        using var pem = X509Certificate2.CreateFromPem(certificate, key);
        // A key straight from a PEM file is not one every platform's TLS can use; through PKCS #12 it is.
        var own = new X509Certificate2(pem.Export(X509ContentType.Pkcs12));
        var all = new X509Certificate2Collection(); all.ImportFromPem(certificate);
        var others = new X509Certificate2Collection(all.Where(entry => !entry.RawData.AsSpan().SequenceEqual(own.RawData)).ToArray());
        return SslStreamCertificateContext.Create(own, others, offline: true);
    }
}
