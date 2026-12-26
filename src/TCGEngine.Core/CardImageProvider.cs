// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TCGEngine.Core;

/// <summary>
/// Where a card illustration comes from, apart from the store it lands in.
/// </summary>
/// <remarks>
/// <para>
/// <b>An interface, not a URL, in the signature.</b> The store knows how to validate and file a
/// PNG and nothing about HTTP. A downloader that took a URL would put a network call inside the
/// thing that has to be testable without one, and the tests for "a truncated PNG is rejected"
/// would then need a server to run. Splitting it means the download tests run against a local
/// HTTP server and the store tests run against nothing at all.
/// </para>
/// <para>
/// <b>One card per call.</b> Not a batch: a batch hides which card failed, and a provider that
/// silently returns 400 images for a 500-card request gives the caller no way to tell which
/// hundred are missing. The caller decides the order, which matters for rate limits.
/// </para>
/// </remarks>
public interface ICardImageProvider
{
    /// <summary>The name a player sees: which service this is and whether it needs a key.</summary>
    string Name { get; }

    /// <summary>
    /// Fetches one card's illustration, or null when the provider does not have that card.
    /// </summary>
    /// <param name="key">The card, by name and printing.</param>
    /// <param name="cancellation">Cancels a request the player no longer wants.</param>
    Task<CardImageFetch?> FetchAsync(
        CardImageKey key, CancellationToken cancellation = default);
}

/// <summary>One fetched illustration, before it has been checked or written anywhere.</summary>
/// <param name="Bytes">The raw bytes as they arrived.</param>
/// <param name="SourceUrl">Where they came from, for the report the player reads.</param>
/// <param name="Checksum">A SHA-256 of the bytes, so a corrupt transfer is visible.</param>
public sealed record CardImageFetch(byte[] Bytes, string SourceUrl, string Checksum)
{
    /// <summary>
    /// The printing's presentation treatment (<c>foil</c> or <c>etched</c>), or empty when the
    /// provider could not verify one.
    /// </summary>
    /// <remarks>
    /// An additive member with a default, so the positional constructor and the deconstruction that
    /// older call sites use keep working unchanged. A provider that has no verified finish leaves
    /// it empty rather than guessing.
    /// </remarks>
    public string Finish { get; init; } = "";

    /// <summary>
    /// The printing's named foil treatment (<c>traditional</c>, <c>surge</c>, ...), or empty when
    /// none could be verified. Additive, so the positional constructor and deconstruction an older
    /// call site uses keep working; the raw <see cref="Finish"/> stays exactly as verified.
    /// </summary>
    public string? FoilTreatment { get; init; }

    /// <summary>
    /// The printing's image-layout class (<c>normal</c>, <c>full-art</c>, <c>special</c>), or empty
    /// when it could not be told. Additive, so old call sites are unaffected.
    /// </summary>
    public string ArtLayout { get; init; } = "";

    /// <summary>
    /// Whether the printing source marks this printing's art as textless. Additive; a provider that cannot
    /// verify it leaves it false.
    /// </summary>
    public bool Textless { get; init; }
    public string Artist { get; init; } = "";
}

/// <summary>What one download attempt did, whatever went wrong.</summary>
/// <param name="Key">The card that was asked for.</param>
/// <param name="Outcome">What happened.</param>
/// <param name="Detail">A sentence the player can read, never an exception dump.</param>
/// <param name="SavedPath">Where the image landed, when it did.</param>
public sealed record CardImageResult(
    CardImageKey Key,
    CardImageOutcome Outcome,
    string Detail,
    string? SavedPath = null)
{
    /// <summary>Whether this attempt added an illustration the store did not have.</summary>
    public bool Added => Outcome == CardImageOutcome.Saved;
}

/// <summary>The five things that can happen to one card.</summary>
public enum CardImageOutcome
{
    /// <summary>Written to the store. The only outcome that is a success.</summary>
    Saved,

    /// <summary>The store already had it. Not an error and not worth a request next time.</summary>
    AlreadyPresent,

    /// <summary>The provider has no image for this card. The store remembers, so it is not asked again.</summary>
    NotOffered,

    /// <summary>
    /// Provider metadata or image bytes were rejected: wrong identity, invalid metadata or unusable PNG.
    /// </summary>
    /// <remarks>
    /// This is a different outcome from a failure because the answer is the same either way and
    /// the difference is in the report. A player who sees "the file was cut off" knows to try
    /// again; a player who sees "download failed" does not.
    /// </remarks>
    Rejected,

    /// <summary>The provider was unreachable, timed out, or answered with an error status.</summary>
    Failed,
}

/// <summary>
/// Downloads card illustrations into a <see cref="CardImageStore"/>, one card at a time.
/// </summary>
/// <remarks>
/// <para>
/// <b>Nothing is written without a yes.</b> The constructor does not download; the caller has to
/// call <see cref="RunAsync"/> with a budget and a confirmation, or use the preview step first. A
/// downloader that starts on construction is a downloader that fills a disk while the player is
/// reading a dialog.
/// </para>
/// <para>
/// <b>Every byte is checked before it is filed.</b> <see cref="CardImageStore.Save"/> rejects
/// anything that is not a PNG, and rejects anything below the size floor, and writes through a
/// temp file so an interrupted write cannot leave a half picture where a good one was. That
/// check is the store's and the downloader does not second-guess it: one place decides what a
/// valid image is.
/// </para>
/// <para>
/// <b>A card the provider does not have is remembered, not retried.</b> Asking again on every
/// start turns a 500-card deck with 60 missing illustrations into 60 requests a session forever.
/// The store keeps the missing set, and a card the player later adds to a deck is asked about
/// again because it was never marked.
/// </para>
/// </remarks>
public sealed class CardImageDownloader
{
    private readonly CardImageStore _store;
    private readonly ICardImageProvider _provider;
    /// <summary>
    /// Waits between requests. A parameter so a test can run four hundred cards instantly and a
    /// real provider still gets its delay.
    /// </summary>
    private readonly Func<TimeSpan, Task>? _delay;

    public CardImageDownloader(
        CardImageStore store,
        ICardImageProvider provider,
        Func<TimeSpan, Task>? delay = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(provider);

        _store = store;
        _provider = provider;
        _delay = delay;
    }

    /// <summary>The provider this downloader asks.</summary>
    public string ProviderName => _provider.Name;

    /// <summary>
    /// The cards worth asking about, in the order they should be asked.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Cards already in the store come last, not first. A player re-running this after adding ten
    /// cards should not wait through four hundred requests for images they have before the new
    /// ones start arriving, and neither should a player who cancelled halfway through.
    /// </para>
    /// <para>
    /// The store's manifest lookup and current file existence are the filter, not a separate
    /// cache: a file deleted after loading the manifest is eligible for download again.
    /// </para>
    /// </remarks>
    public IReadOnlyList<CardImageKey> Missing(IReadOnlyList<CardImageKey> wanted)
    {
        ArgumentNullException.ThrowIfNull(wanted);

        return wanted
            .Where(k => !HasStoredFile(k) && !_store.IsMissing(k))
            .ToList();
    }

    /// <summary>
    /// Downloads up to <paramref name="budget"/> cards, one at a time, and reports each.
    /// </summary>
    /// <param name="wanted">The cards to fetch, in the caller's order.</param>
    /// <param name="budget">
    /// How many requests to make. A budget of zero is a legal call and returns nothing, which is
    /// what the preview step does.
    /// </param>
    /// <param name="betweenRequests">
    /// Wait between requests. Providers rate-limit, and a burst of four hundred requests from one
    /// player is how a provider decides this client is abuse rather than a person.
    /// </param>
    /// <param name="onResult">Called once per card, as it finishes.</param>
    /// <param name="cancellation">Stops the run. Cards already written stay written.</param>
    public async Task<IReadOnlyList<CardImageResult>> RunAsync(
        IReadOnlyList<CardImageKey> wanted,
        int budget,
        TimeSpan betweenRequests,
        Action<CardImageResult>? onResult = null,
        CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(wanted);

        if (budget < 0)
            throw new ArgumentOutOfRangeException(nameof(budget), budget, "A budget cannot be negative.");

        if (betweenRequests < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(betweenRequests), betweenRequests, "A request interval cannot be negative.");

        var ergebnisse = new List<CardImageResult>();
        var gefragt = 0;

        foreach (var key in wanted)
        {
            if (gefragt >= budget)
                break;

            if (cancellation.IsCancellationRequested)
                break;

            // Ein Erfolg, der schon da war, zaehlt nicht als Request: der Spieler soll sein
            // Budget fuer Karten ausgeben, die er noch nicht hat, nicht fuer Bestandsaufnahme.
            if (HasStoredFile(key))
            {
                var vorhanden = new CardImageResult(
                    key, CardImageOutcome.AlreadyPresent, "Already in the store.");
                ergebnisse.Add(vorhanden);
                onResult?.Invoke(vorhanden);
                continue;
            }

            // Und eine Karte, von der der Anbieter schon einmal gesagt hat, dass er sie nicht
            // hat, wird gar nicht erst gefragt. Ohne diese Zeile fragt jeder Start dieselben
            // sechzig Karten erneut, die es dort nicht gibt - bei jedem Start, fuer immer.
            if (_store.IsMissing(key))
            {
                var bekannt = new CardImageResult(
                    key, CardImageOutcome.NotOffered, "The provider does not have this card.");
                ergebnisse.Add(bekannt);
                onResult?.Invoke(bekannt);
                continue;
            }

            CardImageResult ergebnis;
            try
            {
                if (gefragt > 0 && betweenRequests > TimeSpan.Zero)
                {
                    if (_delay is null)
                        await Task.Delay(betweenRequests, cancellation).ConfigureAwait(false);
                    else
                        await _delay(betweenRequests).WaitAsync(cancellation).ConfigureAwait(false);
                }
                cancellation.ThrowIfCancellationRequested();
                ergebnis = await FetchOneAsync(key, cancellation).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                break; // Preserve completed images/results, never report cancellation as a failed card.
            }

            ergebnisse.Add(ergebnis);
            onResult?.Invoke(ergebnis);
            gefragt++;
        }

        return ergebnisse;
    }

    /// <summary>
    /// What one card would cost: how many requests, and what the store already covers.
    /// </summary>
    /// <remarks>
    /// The number the player reads before agreeing to anything. It counts requests rather than
    /// cards, because a card already in the store is not a request, and because a card the store
    /// knows is missing is not a request either.
    /// </remarks>
    public CardImagePlan Plan(IReadOnlyList<CardImageKey> wanted)
    {
        ArgumentNullException.ThrowIfNull(wanted);

        var offen = new List<CardImageKey>();
        var have = 0;

        foreach (var key in wanted)
        {
            if (HasStoredFile(key))
                have++;
            else if (!_store.IsMissing(key))
                offen.Add(key);
        }

        return new CardImagePlan(
            _provider.Name,
            wanted.Count,
            have,
            offen.Count,
            _store.Root);
    }

    private bool HasStoredFile(CardImageKey key)
    {
        // A loaded manifest can outlive its files; do not make scene/render lookups perform IO.
        var image = _store.Find(key);
        return image is not null && File.Exists(image.Path);
    }

    private async Task<CardImageResult> FetchOneAsync(
        CardImageKey key, CancellationToken cancellation)
    {
        CardImageFetch? fetch;

        try
        {
            fetch = await _provider.FetchAsync(key, cancellation).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            throw;
        }
        catch (InvalidDataException e)
        {
            // An identity/metadata rejection is not a connectivity failure or a definitive absence.
            cancellation.ThrowIfCancellationRequested();
            return new CardImageResult(key, CardImageOutcome.Rejected, $"{_provider.Name} rejected the image response: {e.Message}");
        }
        catch (Exception e) when (e is HttpRequestException or IOException or TaskCanceledException
                                      or InvalidOperationException or UriFormatException)
        {
            // Diese Ausnahmen sind alle "der Anbieter war nicht erreichbar". Sie zu unterscheiden
            // wuerde dem Spieler eine Genauigkeit geben, die er nicht nutzen kann: die Antwort
            // ist in allen Faellen dieselbe.
            cancellation.ThrowIfCancellationRequested();
            return new CardImageResult(
                key, CardImageOutcome.Failed, $"{_provider.Name} could not be reached: {e.Message}");
        }

        // A provider may ignore cancellation and return after Stop. Do not commit that late result.
        cancellation.ThrowIfCancellationRequested();
        if (fetch is null)
        {
            _store.MarkMissing(key);
            return new CardImageResult(
                key, CardImageOutcome.NotOffered, $"{_provider.Name} has no image for this card.");
        }

        try
        {
            var pfad = _store.Save(key, fetch.Bytes, fetch.Finish, fetch.FoilTreatment, fetch.ArtLayout, fetch.Textless, fetch.Artist);
            return new CardImageResult(
                key, CardImageOutcome.Saved, $"Saved {fetch.Bytes.Length} bytes.", pfad);
        }
        catch (InvalidDataException e)
        {
            // Abgelehnt, nicht fehlgeschlagen: die Datei kam an und war kaputt. Das merkt sich
            // nicht als "fehlt", denn beim naechsten Lauf soll es noch einmal versucht werden -
            // ein abgeschnittener Download ist meistens einer, der beim zweiten Mal ankommt.
            return new CardImageResult(
                key, CardImageOutcome.Rejected, e.Message);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A per-image storage failure is retryable and must not abandon the remaining queue.
            return new CardImageResult(key, CardImageOutcome.Failed, $"Image could not be stored: {e.Message}");
        }
    }
}

/// <summary>What a download would do, before the player agrees to it.</summary>
/// <param name="Provider">Which provider would be asked.</param>
/// <param name="Wanted">How many cards the deck names.</param>
/// <param name="Have">How many selected cards have a stored file, excluding unrelated cache entries.</param>
/// <param name="Requests">How many requests this would make.</param>
/// <param name="StorePath">Where the images would land, so the player can see it is beside the client.</param>
public sealed record CardImagePlan(
    string Provider,
    int Wanted,
    int Have,
    int Requests,
    string StorePath);
