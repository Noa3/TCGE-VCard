// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Client.Localization;
using TCGEngine.Client.Presentation;
using TCGEngine.Core;

namespace TCGEngine.Client;

public partial class App
{
    private CardImageDialog? _pictureDownload;
    private IReadOnlyDictionary<string, IReadOnlyList<string>> _pictureDeckGames =
        new Dictionary<string, IReadOnlyList<string>>();

    private void OpenDeckPictures(string deckId)
    {
        if (_pictureDownload is { } existing && Godot.GodotObject.IsInstanceValid(existing) && !existing.IsQueuedForDeletion())
        { existing.ShowExistingSelection(); return; }
        if (!_model.DeckLegalities.TryGetValue(deckId, out var legal) || legal.Cards.Count == 0)
        { _status.Text = UiLocalization.Text("images.deck.no_list"); return; }
        var matches = _pictureDeckGames.Where(entry => entry.Value.Contains(deckId, StringComparer.Ordinal)).Select(entry => entry.Key).ToArray();
        var gameId = matches.Length == 1 ? matches[0] : null;
        if (gameId is null || !PicturesOffered(gameId))
        { _status.Text = UiLocalization.Text("images.deck.no_source"); return; }
        var wanted = legal.Cards.Select(card => new CardImageKey(card.Name, card.SetCode, card.CollectorNumber)).ToArray();
        OpenSelectedPictures(gameId, deckId, wanted);
    }

    /// <summary>
    /// The pictures of a VCard deck, from the room's button: a starter deck (the module's own list, the one the
    /// server deals) or a deck this client uploaded (App.VCardUploads), because the server's deck details describe no
    /// VCard deck.
    /// </summary>
    private void OpenVCardDeckPictures(string deckId)
    {
        if (VCardDeckCards(deckId) is not { } cards) return;
        var catalogue = VCardPictureCatalogue.Value;
        var wanted = cards.Distinct(StringComparer.Ordinal).Select(catalogue.Require)
            .Select(card => new CardImageKey(card.Name, card.SetCode, card.CollectorNumber ?? ""))
            .Concat(VCardVersionPictures(deckId)).ToArray();
        OpenSelectedPictures("vcard", deckId, wanted);
    }

    /// <summary>
    /// The stage game's catalogue for pictures, parsed once: the room's button runs on the UI thread, and the embedded
    /// catalogue is 1.3 MB of JSON. It is immutable, so the download's provider shares it.
    /// </summary>
    private static readonly Lazy<TCGEngine.Games.VCard.VCardCatalog> VCardPictureCatalogue = new(() => TCGEngine.Games.VCard.VCardCatalog.Shared);

    /// <summary>
    /// The pictures of a VCard lesson's two decks, from the lesson's button: the same dialog as a room's, which shows the plan
    /// and downloads only after the player confirms. Without them the table shows its own picture-less faces.
    /// </summary>
    private void OpenLessonPictures(IReadOnlyList<string> cardIds)
    {
        // The background loading takes the lesson's cards first; its dialog is for a player who has not agreed to that.
        if (VCardPictureFeed.Enabled) { PromoteLessonPictures(cardIds); return; }
        var catalogue = VCardPictureCatalogue.Value;
        var wanted = cardIds.Select(catalogue.Require)
            .Select(card => new CardImageKey(card.Name, card.SetCode, card.CollectorNumber ?? "")).ToArray();
        OpenSelectedPictures("vcard", null, wanted);
    }

    private void OpenDraftPictures(string gameId, IReadOnlyList<CardImageKey> wanted)
    {
        var drafts = false;
        drafts |= gameId == "vcard";
        if (!drafts || wanted.Count == 0) return;
        OpenSelectedPictures(gameId, null, wanted);
    }

    private void OpenSelectedPictures(string gameId, string? deckId, IReadOnlyList<CardImageKey> wanted)
    {
        if (_pictureDownload is { } existing && Godot.GodotObject.IsInstanceValid(existing) && !existing.IsQueuedForDeletion())
        { existing.ShowExistingSelection(); return; }
        var prepareRoot = CardImageLoader.CaptureRootPreparation();
        var namedFallback = false;
        var dialog = new CardImageDialog(() => PreparePictureSource(prepareRoot(), gameId, deckId, namedFallback), wanted) { ZIndex = FrontendStyle.DialogLayer };
        OwnPictureDownload(dialog);
    }

    /// <summary>Whether this client can fetch pictures for a game's cards.</summary>
    private static bool PicturesOffered(string gameId) => gameId switch
    {
        "vcard" => true,
        _ => false,
    };

    private static (CardImageStore, ICardImageProvider, IDisposable?, string?) PreparePictureSource(
        string root, string gameId, string? deckId, bool allowNamedFallback = false)
    {
        IDisposable? ownedProvider = null;
        try
        {
            var store = new CardImageStore(root, gameId);
            var local = deckId is null
                ? GameOwnPictures(root, gameId)
                : ExistingPictureSources(root, gameId, deckId);
            ICardImageProvider provider = local;
            if (gameId == "vcard")
            {
                // The catalogue records each print's address on the publisher's hosts; the framing step
                // cuts the brand surround away and stores the card as PNG (JPEG prints included). Redirects are
                // not followed: no other host is contacted at all, and a moved file is a retryable failure.
                var remote = new TCGEngine.Games.VCard.VCardCardImageProvider(
                    new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(20) },
                    VCardPictureCatalogue.Value, VCardArtworkFraming.Prepare, ownsClient: true);
                ownedProvider = remote;
                provider = new FallbackCardImageProvider(local, remote);
            }
            else
            {
                // Any other game shows the pictures the player already has.
            }

            // The folder, not a sentence: the dialog words it on the scene thread in the current language.
            var result = (store, provider, ownedProvider, CardImageLoader.FallbackFolder);
            ownedProvider = null;
            return result;
        }
        finally { ownedProvider?.Dispose(); }
    }

    // Each local source carries the catalogue wording the dialog shows for it: the game's and the deck's own-card
    // folders have the same folder name, and only these names tell them apart.
    internal static ICardImageProvider ExistingPictureSources(string root, string gameId, string deckId) =>
        new FallbackCardImageProvider(
            GameOwnPictures(root, gameId),
            CardImageSourceNames.Named(new LocalCardImageProvider(Path.Combine(root, CardImageKey.Sanitize(deckId), "own-cards")),
                CardImageSourceNames.DeckOwnCards, "own-cards"),
            CardImageSourceNames.Named(new LegacyPictureProvider(Path.Combine(root, CardImageKey.Sanitize(deckId))), CardImageSourceNames.DeckCache));

    private static ICardImageProvider GameOwnPictures(string root, string gameId) =>
        CardImageSourceNames.Named(new LocalCardImageProvider(Path.Combine(root, gameId, "own-cards")), CardImageSourceNames.GameOwnCards, "own-cards");

    private sealed class LegacyPictureProvider(string root) : ICardImageProvider
    {
        private readonly LocalCardImageProvider _local = new(root);
        public string Name => "Existing deck cache";
        public Task<CardImageFetch?> FetchAsync(CardImageKey key, CancellationToken cancellation = default) =>
            _local.FetchAsync(new CardImageKey(key.Key, string.Empty, string.Empty), cancellation);
    }

    internal CardImageDialog OpenPictureDownload(CardImageStore store, ICardImageProvider provider,
        IReadOnlyList<CardImageKey> wanted, IDisposable? ownedProvider)
        => AttachPictureDownload(store, provider, wanted, ownedProvider, prepareInBackground: false);

    private CardImageDialog AttachPictureDownload(CardImageStore store, ICardImageProvider provider,
        IReadOnlyList<CardImageKey> wanted, IDisposable? ownedProvider, bool prepareInBackground)
    {
        if (_pictureDownload is { } existing && Godot.GodotObject.IsInstanceValid(existing) && !existing.IsQueuedForDeletion())
        {
            ownedProvider?.Dispose();
            existing.ShowExistingSelection();
            return existing;
        }
        var dialog = new CardImageDialog(store, provider, wanted, ownedProvider, prepareInBackground) { ZIndex = FrontendStyle.DialogLayer };
        OwnPictureDownload(dialog);
        return dialog;
    }

    private void OwnPictureDownload(CardImageDialog dialog)
    {
        _pictureDownload = dialog;
        dialog.Closed += () => { if (ReferenceEquals(_pictureDownload, dialog)) _pictureDownload = null; };
        AddChild(dialog);
        RefreshPictureDownloadSlot();
    }

    /// <summary>Where the running download shows its progress; a lesson's panel keeps clear of it.</summary>
    private Godot.Rect2? PictureDock() => _pictureDownload is { } dialog && Godot.GodotObject.IsInstanceValid(dialog) ? dialog.DockRect : null;

    private void RefreshPictureDownloadSlot()
    {
        if (_pictureDownload is { } dialog && Godot.GodotObject.IsInstanceValid(dialog) && !dialog.IsQueuedForDeletion())
            dialog.SetBackgroundSlot(_matchScreen?.GetNodeOrNull<Godot.Control>("Rail/Content/ImageDownloadSlot"));
    }

    private void ReleasePictureDownloadSlot()
    {
        if (_pictureDownload is { } dialog && Godot.GodotObject.IsInstanceValid(dialog) && !dialog.IsQueuedForDeletion())
            dialog.SetBackgroundSlot(null);
    }
}
