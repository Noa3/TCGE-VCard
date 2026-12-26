// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Net;
using System.Security.Cryptography;
using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>
/// Downloads a VCard card's artwork from the address the catalogue records for it.
/// </summary>
/// <remarks>
/// <para>
/// <b>The catalogue is the address book; nothing is searched.</b> A card is found by its printing
/// identity - set code and collector number, the same pair a deck list and a match view carry - and only
/// when that pair is absent by a name exactly one card prints. The picture is the one
/// <see cref="VCardArtwork.FaceFor"/> chooses, so the deck shelf, the table and the catalogue all agree.
/// </para>
/// <para>
/// <b>Only the publisher's two hosts.</b> Every recorded address lies on
/// <c>cdn.gamersupps.gg</c> or <c>gamersupps.s3.us-east-2.amazonaws.com</c> (measured over all 2989
/// printings); an address elsewhere is refused rather than followed, so a changed data file cannot point
/// the client at an arbitrary server - checked on the address the answer finally came from, so a redirect to
/// another host is refused as well, for any <see cref="HttpClient"/> a caller passes. The client's own callers
/// pass one that follows no redirect at all, so no other host is even contacted; a 3xx is then an unsuccessful
/// answer and a failure the next run retries. The request goes out only when a player confirmed the download in
/// the picture dialog - this class never starts one on its own.
/// </para>
/// <para>
/// <b>Bytes, then the caller's preparation.</b> The files are 588x800 prints on the brand's navy surround,
/// PNG and in 41 cases JPEG. The image store accepts PNG only and the table wants the card without the
/// surround, so the client passes a <c>prepare</c> step (decode, crop, encode as PNG) that runs on the
/// downloaded bytes. A preparation that returns null rejects the file.
/// </para>
/// </remarks>
public sealed class VCardCardImageProvider : ICardImageProvider, IDisposable
{
    /// <summary>The hosts the catalogue's artwork addresses lie on.</summary>
    public static readonly IReadOnlySet<string> AllowedHosts =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "cdn.gamersupps.gg", "gamersupps.s3.us-east-2.amazonaws.com" };

    /// <summary>The largest file accepted; the real ones are about half a megabyte.</summary>
    public const int MaximumBytes = 16 * 1024 * 1024;

    /// <summary>The largest picture accepted, read from the file header before anything decodes it.</summary>
    /// <remarks>
    /// A compressed file under <see cref="MaximumBytes"/> can still decode to a gigabyte of pixels; the real
    /// prints are about 588x800. Four thousand pixels a side leaves room for a higher-resolution reissue.
    /// </remarks>
    public const int MaximumSide = 4096;

    private readonly HttpClient _http;
    private readonly bool _ownsClient;
    private readonly VCardCatalog _catalogue;
    private readonly Func<byte[], byte[]?>? _prepare;
    private readonly ILookup<(string Set, string Number), VCardCard> _byPrinting;
    private readonly ILookup<string, VCardCard> _byName;

    public VCardCardImageProvider(HttpClient http, VCardCatalog catalogue, Func<byte[], byte[]?>? prepare = null, bool ownsClient = false)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(catalogue);
        _http = http;
        _ownsClient = ownsClient;
        _catalogue = catalogue;
        _prepare = prepare;
        _byPrinting = catalogue.Cards.ToLookup(card => (card.SetCode.ToUpperInvariant(), card.CollectorNumber ?? string.Empty));
        _byName = catalogue.Cards.ToLookup(card => card.Name, StringComparer.OrdinalIgnoreCase);
        if (http.DefaultRequestHeaders.UserAgent.Count == 0)
            http.DefaultRequestHeaders.UserAgent.ParseAdd("TCGEngine/1.0 (card image downloader)");
    }

    /// <inheritdoc/>
    public string Name => "VCard artwork (gamersupps.gg)";

    /// <summary>The catalogue card a key names, or null when none or more than one could be meant.</summary>
    public VCardCard? Resolve(CardImageKey key)
    {
        // "228.secret-rare" is the picture of one version of number 228 (VCardVersions.ImageNumber).
        var byPrinting = _byPrinting[(key.SetCode.Trim().ToUpperInvariant(), key.CollectorNumber.Trim().Split('.')[0])].ToList();
        if (byPrinting.Count == 1)
            return byPrinting[0];
        if (byPrinting.Count > 1)
            return byPrinting.SingleOrDefault(card => string.Equals(card.Name, key.CardName, StringComparison.OrdinalIgnoreCase));

        // Only a key without printing identity falls back to the name, and only when the name is unique:
        // a reprint shares its name with the original, and guessing between them would be a wrong picture.
        if (key.SetCode.Length > 0 || key.CollectorNumber.Length > 0)
            return null;
        var byName = _byName[key.CardName].ToList();
        return byName.Count == 1 ? byName[0] : null;
    }

    /// <inheritdoc/>
    public async Task<CardImageFetch?> FetchAsync(CardImageKey key, CancellationToken cancellation = default)
    {
        if (Resolve(key) is not { } card || VCardVersions.UrlFor(card, key.CollectorNumber.Trim()) is not { } address)
            return null;
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || !AllowedHosts.Contains(uri.Host))
            throw new InvalidDataException($"The catalogue's artwork address for {card.Name} is not on a VCard host: {address}");

        using var response = await _http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);

        // The allowlist is about where the bytes come from, not where the request started: an HttpClient may follow
        // redirects on its own (the client app's do not), so the address the response actually came from is checked
        // before the body is read.
        var answered = response.RequestMessage?.RequestUri;
        if (answered is null || answered.Scheme != Uri.UriSchemeHttps || !AllowedHosts.Contains(answered.Host))
            throw new InvalidDataException($"{card.Name}: the artwork request ended on {answered?.Host ?? "an unknown host"}, not on a VCard host.");

        // Only a 404 means "this file does not exist" and is remembered for good. A 403 can be a rate limit or
        // a firewall as well as a missing object, so it is a retryable failure, not a card hidden for ever.
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > MaximumBytes)
            throw new InvalidDataException($"{card.Name}: the file is larger than {MaximumBytes} bytes.");

        await using var stream = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellation).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > MaximumBytes)
                throw new InvalidDataException($"{card.Name}: the file is larger than {MaximumBytes} bytes.");
            buffer.Write(chunk, 0, read);
        }

        var bytes = buffer.ToArray();
        if (TryReadSize(bytes) is not { } size)
            throw new InvalidDataException($"{card.Name}: the downloaded file is neither a PNG nor a JPEG picture.");
        if (size.Width > MaximumSide || size.Height > MaximumSide)
            throw new InvalidDataException($"{card.Name}: the picture is {size.Width}x{size.Height}, larger than {MaximumSide} a side.");
        if (_prepare is not null)
            bytes = _prepare(bytes) ?? throw new InvalidDataException($"{card.Name}: the downloaded file could not be read as a card picture.");

        return new CardImageFetch(bytes, address, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
    }

    /// <summary>
    /// The pixel size a PNG or JPEG header declares, or null for anything else. Reads headers only; nothing
    /// is decoded, which is the point - the size is known before a decoder allocates for it.
    /// </summary>
    public static (int Width, int Height)? TryReadSize(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);

        // PNG: the signature, then the IHDR chunk whose first eight data bytes are width and height.
        if (bytes.Length >= 24 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47
            && bytes[12] == (byte)'I' && bytes[13] == (byte)'H' && bytes[14] == (byte)'D' && bytes[15] == (byte)'R')
            return (BigEndian(bytes, 16), BigEndian(bytes, 20));

        // JPEG: walk the marker segments to the first start-of-frame, and refuse anything a header does not
        // hold before it. A walk that read a length field where there is none - a standalone marker such as
        // RSTn (FF D0..D7) or TEM (FF 01), or a stuffed FF 00 - skipped to bytes of its own choosing, found a
        // small fake frame there and let a decoder read the real, huge one (found in review). Only segments
        // that carry a length and may stand before a frame are walked over; fill bytes (FF FF) are skipped.
        if (bytes.Length < 4 || bytes[0] != 0xFF || bytes[1] != 0xD8)
            return null;
        var at = 2;
        while (at + 3 < bytes.Length)
        {
            if (bytes[at] != 0xFF) return null;
            var marker = bytes[at + 1];
            if (marker == 0xFF) { at++; continue; }
            var length = (bytes[at + 2] << 8) | bytes[at + 3];
            if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
                return length >= 8 && at + 8 < bytes.Length
                    ? ((bytes[at + 7] << 8) | bytes[at + 8], (bytes[at + 5] << 8) | bytes[at + 6])
                    : null;
            var headerSegment = marker is 0xC4 or 0xCC or 0xDB or 0xDD or 0xFE or (>= 0xE0 and <= 0xEF);
            if (!headerSegment || length < 2) return null;
            at += 2 + length;
        }
        return null;
    }

    private static int BigEndian(byte[] bytes, int at)
    {
        var value = ((long)bytes[at] << 24) | ((long)bytes[at + 1] << 16) | ((long)bytes[at + 2] << 8) | bytes[at + 3];
        return value > int.MaxValue ? int.MaxValue : (int)value;
    }

    public void Dispose()
    {
        if (_ownsClient)
            _http.Dispose();
    }
}
