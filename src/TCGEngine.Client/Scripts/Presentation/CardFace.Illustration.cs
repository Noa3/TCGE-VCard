// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class CardFace
{
    internal string RenderedArtworkStatus { get; private set; } = "";

    public override void _Notification(int what)
    {
        if (what == NotificationVisibilityChanged) { SyncArtwork(); return; }
        if (what != NotificationTranslationChanged) return;
        QueueRedraw(); SurfaceChanged?.Invoke();
    }

    private Rect2 IllustrationSource(Vector2 imageSize, string layout, Rect2 destination)
    {
        var normalized = layout == "normal" ? new Rect2(.065f, .125f, .87f, .43f)
            : new Rect2(.025f, .12f, .95f, Card!.Types.Contains("Land", StringComparer.OrdinalIgnoreCase) ? .58f : .42f);
        var source = new Rect2(normalized.Position * imageSize, normalized.Size * imageSize);
        var ratio = destination.Size.X / destination.Size.Y;
        var crop = source.Size.X / source.Size.Y > ratio ? new Vector2(source.Size.Y * ratio, source.Size.Y)
            : new Vector2(source.Size.X, source.Size.X / ratio);
        return new Rect2(source.GetCenter() - crop / 2, crop);
    }

    private void DrawIllustration(Rect2 destination)
    {
        // This renderer is entered only after the current reference authorizes a face.
        if (!Revealed || Card is null) return;
        if (CachedImage is { } cached)
        {
            var imageSize = cached.GetSize();
            var layout = _artworkEntry?.ArtLayout;
            if (layout is "normal" or "full-art")
            {
                // Only an explicitly classified ordinary portrait printing uses an art-window crop.
                DrawTextureRectRegion(cached, destination, IllustrationSource(imageSize, layout, destination));
                DrawRect(destination, new Color("1a2632"), false, 1);
                return;
            }
            if (layout == "special")
            {
                var fit = Math.Min(destination.Size.X / imageSize.X, destination.Size.Y / imageSize.Y);
                var fitted = imageSize * fit;
                DrawRect(destination, MatchStyle.Ink);
                DrawTextureRect(cached, new Rect2(destination.GetCenter() - fitted / 2, fitted), false);
                return;
            }
            if (_artworkEntry?.Game == "vcard")
            {
                // A VCard print is mostly picture: show its art window, not the middle of the whole card.
                DrawTextureRectRegion(cached, destination, VCardArtWindow(imageSize, destination));
                DrawRect(destination, new Color("1a2632"), false, 1);
                return;
            }
            var ratio = destination.Size.X / destination.Size.Y;
            var cropSize = imageSize.X / imageSize.Y > ratio ? new Vector2(imageSize.Y * ratio, imageSize.Y) : new Vector2(imageSize.X, imageSize.X / ratio);
            DrawTextureRectRegion(cached, destination, new Rect2((imageSize - cropSize) * .5f, cropSize));
            DrawRect(destination, new Color("1a2632"), false, 1);
            return;
        }
        var game = _explicitImageSource ? _imageGame : _artworkContext?.ArtworkGameId;
        if (string.Equals(game, "vcard", StringComparison.Ordinal))
            DrawVCardPlaceholder(destination);
        else
        {
            DrawEngravedField(destination, new Color("bdb29d"), MatchStyle.Ink);
            Medallion(destination.GetCenter(), destination.Size.Y * .3f, MatchStyle.Gold);
        }
        DrawRect(destination, new Color("1a2632"), false, 1);
        RenderedArtworkStatus = UiLocalization.Text(_waitingForArtworkSlot ? "card.artwork.waiting_slot"
            : _artworkEntry?.IsLoading == true ? "card.artwork.loading_local" : "card.artwork.unavailable");
        // A card without a picture shows its designed face; the banner says only that a picture which exists failed to load.
        if (_artworkEntry?.FailureReported != true) return;

        // Keep live compact keywords below the badge, and counters/token state above it.
        var bottomInset = DisplayMode == CardDisplayMode.Compact && CardKeywordLabels.HasLabels(Card) ? 30 : 6;
        var width = Math.Min(184, destination.Size.X - 8);
        var label = new Rect2(destination.Position + new Vector2((destination.Size.X - width) / 2,
            destination.Size.Y - bottomInset - 24), new Vector2(width, 24));
        DrawRect(label, MatchStyle.Ink with { A = .95f });
        DrawRect(label, MatchStyle.Gold, false, 2);
        var icon = label.Position + new Vector2(8, 5);
        DrawRect(new Rect2(icon, new Vector2(17, 14)), MatchStyle.Gold, false, 1);
        DrawPolyline(new[] { icon + new Vector2(2, 11), icon + new Vector2(6, 6),
            icon + new Vector2(10, 10), icon + new Vector2(14, 5) }, MatchStyle.Gold, 1, true);
        var loading = _artworkEntry?.IsLoading == true;
        if (!loading && !_waitingForArtworkSlot) DrawLine(icon + new Vector2(1, 15), icon + new Vector2(18, -1), MatchStyle.Gold, 2, true);
        RenderedArtworkStatus = UiLocalization.Text(_waitingForArtworkSlot ? "card.artwork.waiting_slot"
            : loading ? "card.artwork.loading_local" : "card.artwork.unavailable");
        var statusSize = 14;
        while (statusSize > 10 && ThemeDB.FallbackFont.GetStringSize(RenderedArtworkStatus, fontSize: statusSize).X > label.Size.X - 39)
            statusSize--;
        DrawString(ThemeDB.FallbackFont, label.Position + new Vector2(33, 18), RenderedArtworkStatus,
            HorizontalAlignment.Left, label.Size.X - 39, statusSize, MatchStyle.Gold);
    }
}
