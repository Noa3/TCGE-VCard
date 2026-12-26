// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Net;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Which address a VCard picture is fetched from, what is refused, and what the caller's preparation does -
/// all without the network: a handler stands in for the publisher's hosts.
/// </summary>
public sealed class VCardCardImageProviderTests
{
    private static VCardCatalog Catalogue { get; } = VCardCatalog.Load();

    /// <summary>
    /// Answers every request with the given status and bytes, and records what was asked. With
    /// <paramref name="answeredFrom"/> the answer claims to come from another address - what an HttpClient
    /// reports after it followed a redirect.
    /// </summary>
    private sealed class Publisher(HttpStatusCode status, byte[] body, Uri? answeredFrom = null) : HttpMessageHandler
    {
        public List<Uri> Asked { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked.Add(request.RequestUri!);
            if (answeredFrom is not null) request.RequestUri = answeredFrom;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new ByteArrayContent(body), RequestMessage = request });
        }
    }

    /// <summary>The header of a PNG of the given size: signature, then IHDR with width and height.</summary>
    private static byte[] PngOf(int width, int height) =>
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R',
        (byte)(width >> 24), (byte)(width >> 16), (byte)(width >> 8), (byte)width,
        (byte)(height >> 24), (byte)(height >> 16), (byte)(height >> 8), (byte)height, 8, 6, 0, 0, 0,
    ];

    private static readonly byte[] Png = PngOf(588, 800);

    [Fact]
    public async Task APrintingIsFetchedFromTheAddressTheCatalogueRecordsForIt()
    {
        var publisher = new Publisher(HttpStatusCode.OK, Png);
        using var provider = new VCardCardImageProvider(new HttpClient(publisher), Catalogue, ownsClient: true);

        var fetch = await provider.FetchAsync(new CardImageKey("Monarch", "RS", "1"));

        var monarch = Catalogue.Require("vcard:rs-001");
        Assert.NotNull(fetch);
        Assert.Equal(VCardArtwork.UrlFor(monarch), fetch!.SourceUrl);
        Assert.Equal(new Uri(VCardArtwork.UrlFor(monarch)!), Assert.Single(publisher.Asked));
        Assert.Equal(Png, fetch.Bytes);
        Assert.Equal(64, fetch.Checksum.Length);
    }

    [Fact]
    public void AKeyIsResolvedByItsPrintingAndByNameOnlyWhenTheNameIsUnique()
    {
        using var provider = new VCardCardImageProvider(new HttpClient(new Publisher(HttpStatusCode.OK, Png)), Catalogue, ownsClient: true);

        Assert.Equal("vcard:rs-001", provider.Resolve(new CardImageKey("Monarch", "rs", "1"))?.Id);
        // A printing that does not exist is not quietly swapped for a card of the same name.
        Assert.Null(provider.Resolve(new CardImageKey("Monarch", "RS", "999")));

        // Without printing identity the name decides, but only if exactly one card prints it.
        var names = Catalogue.Cards.GroupBy(card => card.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var unique = names.First(group => group.Count() == 1).Single();
        var shared = names.First(group => group.Count() > 1);
        Assert.Equal(unique.Id, provider.Resolve(new CardImageKey(unique.Name, "", ""))?.Id);
        Assert.Null(provider.Resolve(new CardImageKey(shared.Key, "", "")));
    }

    [Fact]
    public async Task ACardThePublisherNoLongerServesIsReportedAsNotOffered()
    {
        using var provider = new VCardCardImageProvider(new HttpClient(new Publisher(HttpStatusCode.NotFound, [])), Catalogue, ownsClient: true);
        Assert.Null(await provider.FetchAsync(new CardImageKey("Monarch", "RS", "1")));
        Assert.Null(await provider.FetchAsync(new CardImageKey("No such card", "", "")));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    // A 403 can be a rate limit or a firewall; reported as "not offered" the store would hide the card for good.
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task AnErrorStatusIsARetryableFailureNotAMissingCard(HttpStatusCode status)
    {
        using var provider = new VCardCardImageProvider(new HttpClient(new Publisher(status, [])), Catalogue, ownsClient: true);
        await Assert.ThrowsAsync<HttpRequestException>(() => provider.FetchAsync(new CardImageKey("Monarch", "RS", "1")));
    }

    [Fact]
    public async Task AnAnswerFromAnotherHostIsRefusedEvenAfterARedirect()
    {
        // The catalogue address is on an allowed host; the client followed a redirect elsewhere.
        var elsewhere = new Publisher(HttpStatusCode.OK, Png, new Uri("https://example.invalid/Monarch.png"));
        using var provider = new VCardCardImageProvider(new HttpClient(elsewhere), Catalogue, ownsClient: true);
        var refused = await Assert.ThrowsAsync<InvalidDataException>(() => provider.FetchAsync(new CardImageKey("Monarch", "RS", "1")));
        Assert.Contains("example.invalid", refused.Message);

        // A redirect between the two publisher hosts stays allowed, and plain http does not.
        var mirror = new Publisher(HttpStatusCode.OK, Png, new Uri("https://cdn.gamersupps.gg/VCARD/Monarch.png"));
        using var mirrored = new VCardCardImageProvider(new HttpClient(mirror), Catalogue, ownsClient: true);
        Assert.NotNull(await mirrored.FetchAsync(new CardImageKey("Monarch", "RS", "1")));
        var plain = new Publisher(HttpStatusCode.OK, Png, new Uri("http://cdn.gamersupps.gg/VCARD/Monarch.png"));
        using var downgraded = new VCardCardImageProvider(new HttpClient(plain), Catalogue, ownsClient: true);
        await Assert.ThrowsAsync<InvalidDataException>(() => downgraded.FetchAsync(new CardImageKey("Monarch", "RS", "1")));
    }

    /// <summary>A body that does not announce its length, as a chunked transfer does.</summary>
    private sealed class UnannouncedContent(byte[] bytes) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context) => stream.WriteAsync(bytes).AsTask();
        protected override bool TryComputeLength(out long length) { length = 0; return false; }
    }

    /// <summary>Answers with a body whose length is not announced.</summary>
    private sealed class ChunkedPublisher(byte[] body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new UnannouncedContent(body), RequestMessage = request });
    }

    [Fact]
    public async Task AFileOverTheByteLimitIsRefusedBeforeItIsKept()
    {
        var huge = new byte[VCardCardImageProvider.MaximumBytes + 1];
        Png.CopyTo(huge, 0);

        // Announced: refused on the header, before the body is read.
        using var announced = new VCardCardImageProvider(new HttpClient(new Publisher(HttpStatusCode.OK, huge)), Catalogue, ownsClient: true);
        await Assert.ThrowsAsync<InvalidDataException>(() => announced.FetchAsync(new CardImageKey("Monarch", "RS", "1")));

        // Not announced: refused while reading, once the limit is passed.
        using var chunked = new VCardCardImageProvider(new HttpClient(new ChunkedPublisher(huge)), Catalogue, ownsClient: true);
        await Assert.ThrowsAsync<InvalidDataException>(() => chunked.FetchAsync(new CardImageKey("Monarch", "RS", "1")));
    }

    /// <summary>A body that announces a length and records whether anyone read it.</summary>
    private sealed class AnnouncedContent(long announced) : HttpContent
    {
        public bool Read { get; private set; }
        protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context) { Read = true; return Task.CompletedTask; }
        protected override bool TryComputeLength(out long length) { length = announced; return true; }
    }

    [Fact]
    public async Task AnAnnouncedOversizedFileIsRefusedWithoutDownloadingIt()
    {
        // The two checks give the same answer; the announced one saves the player sixteen megabytes of download.
        var body = new AnnouncedContent(VCardCardImageProvider.MaximumBytes + 1L);
        var handler = new DelegatingStub(request => new HttpResponseMessage(HttpStatusCode.OK) { Content = body, RequestMessage = request });
        using var provider = new VCardCardImageProvider(new HttpClient(handler), Catalogue, ownsClient: true);
        await Assert.ThrowsAsync<InvalidDataException>(() => provider.FetchAsync(new CardImageKey("Monarch", "RS", "1")));
        Assert.False(body.Read, "The body of a file announced as too large was read anyway.");
    }

    private sealed class DelegatingStub(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(answer(request));
    }

    [Fact]
    public async Task APictureLargerThanTheSideLimitIsRefusedBeforeAnyDecoderSeesIt()
    {
        var prepared = false;
        var bomb = PngOf(VCardCardImageProvider.MaximumSide + 1, 800);
        using var provider = new VCardCardImageProvider(new HttpClient(new Publisher(HttpStatusCode.OK, bomb)), Catalogue,
            bytes => { prepared = true; return bytes; }, ownsClient: true);
        await Assert.ThrowsAsync<InvalidDataException>(() => provider.FetchAsync(new CardImageKey("Monarch", "RS", "1")));
        Assert.False(prepared);

        // Not a picture at all: refused the same way.
        using var text = new VCardCardImageProvider(new HttpClient(new Publisher(HttpStatusCode.OK, "<html>"u8.ToArray())), Catalogue, ownsClient: true);
        await Assert.ThrowsAsync<InvalidDataException>(() => text.FetchAsync(new CardImageKey("Monarch", "RS", "1")));
    }

    [Fact]
    public void ThePictureSizeIsReadFromPngAndJpegHeaders()
    {
        Assert.Equal((588, 800), VCardCardImageProvider.TryReadSize(PngOf(588, 800)));

        // SOI, an APP0 segment of 16 bytes, then SOF0 with height 800 and width 588 (big-endian).
        byte[] jpeg =
        [
            0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 0, 0, 1, 0, 1, 0, 0,
            0xFF, 0xC0, 0x00, 0x11, 0x08, 0x03, 0x20, 0x02, 0x4C, 0x03, 1, 0x22, 0, 2, 0x11, 1, 3, 0x11, 1,
        ];
        Assert.Equal((588, 800), VCardCardImageProvider.TryReadSize(jpeg));
        Assert.Null(VCardCardImageProvider.TryReadSize("GIF89a"u8.ToArray()));
        Assert.Null(VCardCardImageProvider.TryReadSize([]));

        // Fill bytes before a marker are allowed (T.81 B.1.1.2).
        byte[] filled = [0xFF, 0xD8, 0xFF, 0xFF, 0xFF, 0xC0, 0x00, 0x11, 0x08, 0x03, 0x20, 0x02, 0x4C, 0x03];
        Assert.Equal((588, 800), VCardCardImageProvider.TryReadSize(filled));

        // The usual encoder layout: APP0, APP1, a comment, quantisation, Huffman and restart-interval tables before
        // the frame. Every one of them carries a length the decoder steps over too; refusing one would refuse
        // ordinary pictures.
        byte[] tables =
        [
            0xFF, 0xD8,
            0xFF, 0xE0, 0x00, 0x04, 0, 0,
            0xFF, 0xE1, 0x00, 0x05, 1, 2, 3,
            0xFF, 0xFE, 0x00, 0x03, (byte)'c',
            0xFF, 0xDB, 0x00, 0x04, 0, 0,
            0xFF, 0xC4, 0x00, 0x04, 0, 0,
            0xFF, 0xDD, 0x00, 0x04, 0, 0,
            0xFF, 0xC2, 0x00, 0x11, 0x08, 0x03, 0x20, 0x02, 0x4C, 0x03,
        ];
        Assert.Equal((588, 800), VCardCardImageProvider.TryReadSize(tables));

        // A frame header too short to hold its own size is not read.
        byte[] shortFrame = [0xFF, 0xD8, 0xFF, 0xC0, 0x00, 0x07, 0x08, 0x03, 0x20, 0x02, 0x4C, 0x03];
        Assert.Null(VCardCardImageProvider.TryReadSize(shortFrame));
    }

    [Fact]
    public void AJpegWhoseHeaderCannotBeWalkedHonestlyIsNotGivenASize()
    {
        // The layout found in review: SOI, a standalone RST0 (no length field), then the real 16384x16384
        // frame. Reading FF E1 as RST0's "length" jumped 65 507 bytes ahead to a planted 588x800 frame, while a
        // decoder skips RST0 and reads the huge one.
        var bomb = new byte[65_600];
        byte[] head = [0xFF, 0xD8, 0xFF, 0xD0, 0xFF, 0xE1, 0x00, 0x02,
            0xFF, 0xC0, 0x00, 0x11, 0x08, 0x40, 0x00, 0x40, 0x00, 0x03];
        head.CopyTo(bomb, 0);
        byte[] planted = [0xFF, 0xC0, 0x00, 0x11, 0x08, 0x03, 0x20, 0x02, 0x4C, 0x03];
        planted.CopyTo(bomb, 2 + 2 + 0xFFE1);
        Assert.Null(VCardCardImageProvider.TryReadSize(bomb));

        // The other markers that carry no length, and a scan that starts before any frame, are refused too.
        foreach (var marker in new byte[] { 0xD7, 0x01, 0x00, 0xD9, 0xDA, 0xC8 })
            Assert.Null(VCardCardImageProvider.TryReadSize([0xFF, 0xD8, 0xFF, marker, 0x00, 0x04, 0, 0,
                0xFF, 0xC0, 0x00, 0x11, 0x08, 0x03, 0x20, 0x02, 0x4C, 0x03]));
    }

    [Theory]
    [InlineData("https://images.example.org/")]
    [InlineData("http://cdn.gamersupps.gg/")]
    public async Task ACatalogueAddressOffThePublishersHostsIsRefusedBeforeAnyRequest(string replacement)
    {
        // The catalogue as embedded, with every recorded address moved: what a changed data file would do.
        using var stream = typeof(VCardCatalog).Assembly.GetManifestResourceStream("TCGEngine.Games.VCard.Data.vcard-cards.json")!;
        var json = new StreamReader(stream).ReadToEnd()
            .Replace("https://cdn.gamersupps.gg/", replacement, StringComparison.Ordinal)
            .Replace("https://gamersupps.s3.us-east-2.amazonaws.com/", replacement, StringComparison.Ordinal);
        var moved = VCardCatalog.Parse(json);
        var publisher = new Publisher(HttpStatusCode.OK, Png);
        using var provider = new VCardCardImageProvider(new HttpClient(publisher), moved, ownsClient: true);

        await Assert.ThrowsAsync<InvalidDataException>(() => provider.FetchAsync(new CardImageKey("Monarch", "RS", "1")));
        Assert.Empty(publisher.Asked);
    }

    [Fact]
    public async Task ThePreparationRunsOnTheDownloadedBytesAndCanRejectThem()
    {
        byte[]? seen = null;
        using var prepared = new VCardCardImageProvider(new HttpClient(new Publisher(HttpStatusCode.OK, Png)), Catalogue,
            bytes => { seen = bytes; return [9, 9, 9]; }, ownsClient: true);
        var fetch = await prepared.FetchAsync(new CardImageKey("Monarch", "RS", "1"));
        Assert.Equal(Png, seen);
        Assert.Equal(new byte[] { 9, 9, 9 }, fetch!.Bytes);

        using var refusing = new VCardCardImageProvider(new HttpClient(new Publisher(HttpStatusCode.OK, Png)), Catalogue,
            _ => null, ownsClient: true);
        await Assert.ThrowsAsync<InvalidDataException>(() => refusing.FetchAsync(new CardImageKey("Monarch", "RS", "1")));
    }

    [Fact]
    public void EveryRecordedAddressLiesOnAnAllowedHost()
    {
        // The guard refuses other hosts; this pins that the shipped data never trips it.
        var hosts = Catalogue.Cards.Select(VCardArtwork.UrlFor).OfType<string>().Select(url => new Uri(url).Host).Distinct().ToList();
        Assert.NotEmpty(hosts);
        Assert.All(hosts, host => Assert.Contains(host, VCardCardImageProvider.AllowedHosts));
    }
}
