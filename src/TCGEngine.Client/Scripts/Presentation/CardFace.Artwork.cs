// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class CardFace
{
    private ICardArtworkContext? _artworkContext;
    private CardArtworkCache? _artworkCache;
    private CardArtworkCache.Entry? _artworkEntry;
    private bool _explicitImageSource;
    private string? _imageGame;
    private CardImageKey? _imageKey;
    private ulong _nextAcquire;
    private (string Game, CardImageKey Key)? _acquireRequest;
    private bool _waitingForArtworkSlot;
    internal event Action? SurfaceChanged;
    private CardArtworkCache.Entry? _detailEntry;
    private bool _detailed;
    private ulong _nextDetail;

    /// <summary>
    /// This face shows one card large: it takes the detailed print (<see cref="CardArtworkCache"/>) while it is drawn with more
    /// lines than the usual one has. On a surface of its own (the viewer's) it always does.
    /// </summary>
    internal bool Detailed { get => _detailed; set { if (_detailed == value) return; _detailed = value; SyncDetail(); } }
    internal bool ShowsDetail => CachedImage is not null && ReferenceEquals(CachedImage, _detailEntry?.Texture);

    internal Texture2D? CachedImage => Revealed && Card is not null ? _detailEntry?.Texture ?? _artworkEntry?.Texture : null;
    internal bool HasCachedImage => CachedImage is not null;
    internal string ArtworkCredit => "";

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        for (var parent = GetParent(); parent is not null; parent = parent.GetParent())
            if (parent is ICardArtworkContext context) { _artworkContext = context; break; }
        SyncArtwork();
    }

    /// <summary>Explicit catalogue printing; null game means no lookup, never a default game.</summary>
    public void SetImageSource(string? gameId, CardImageKey? key = null)
    {
        _explicitImageSource = true; _imageGame = gameId; _imageKey = key;
        SyncArtwork();
    }

    internal void SetCatalogueImageKey(CardImageKey key)
    { _imageKey = key; SyncArtwork(); }

    public override void _Process(double delta) { SyncArtwork(); SyncFoil(); }

    internal void RefreshArtworkContext() => SyncArtwork();

    private static bool ValidArtworkGame(string game)
    {
        foreach (var c in game)
            if (!char.IsAsciiLetterOrDigit(c) && c != '-') return false;
        return true;
    }

    private void SyncArtwork()
    {
        // Retained hidden UI must not pin resident slots; showing it reacquires from the cache.
        if (!IsInsideTree() || IsQueuedForDeletion() || !IsVisibleInTree())
        { _acquireRequest = null; _nextAcquire = 0; SetArtworkSlotWaiting(false); ReleaseArtwork(); return; }
        var game = _explicitImageSource ? _imageGame : _artworkContext?.ArtworkGameId;
        // Match views carry authorized printing metadata; older name-only views retain the bounded local fallback.
        var key = _imageKey ?? (Card is null ? (CardImageKey?)null :
            new CardImageKey(Card.Name, Card.SetCode ?? "", Card.CollectorNumber ?? ""));
        key = VCardVersionPicture(game, key);
        if (!Revealed || Card is null || string.IsNullOrWhiteSpace(game) || game.Length > 64 ||
            !ValidArtworkGame(game) || key is null ||
            !string.Equals(key.Value.CardName, Card.Name, StringComparison.OrdinalIgnoreCase))
        { _acquireRequest = null; _nextAcquire = 0; SetArtworkSlotWaiting(false); ReleaseArtwork(); return; }
        var request = (game, key.Value);
        if (_acquireRequest != request)
        {
            _acquireRequest = request; _nextAcquire = 0;
            SetArtworkSlotWaiting(false);
        }
        if (_artworkEntry is not null && _artworkEntry.Game == game && _artworkEntry.Key == key.Value
            && _artworkCache is { IsAvailable: true }) { SyncDetail(); return; }
        ReleaseArtwork();
        if (!IsInsideTree() || Time.GetTicksMsec() < _nextAcquire) return;
        _artworkCache = CardArtworkCache.For(GetTree());
        _artworkEntry = _artworkCache.Acquire(this, game, key.Value);
        SetArtworkSlotWaiting(_artworkEntry is null);
        _nextAcquire = _artworkEntry is null ? Time.GetTicksMsec() + 1000 : 0;
        QueueRedraw(); SurfaceChanged?.Invoke();
    }

    // Asked for once the usual print is there: a card without a picture has no detailed one either.
    private void SyncDetail()
    {
        var wanted = _detailed && _artworkEntry is { Texture: { } usual } && _artworkCache is { IsAvailable: true } && NeedsDetail(usual);
        if (_detailEntry is { } held && (!wanted || held.Invalidated || held.Game != _artworkEntry!.Game || held.Key != _artworkEntry.Key)) ReleaseDetail();
        if (!wanted || _detailEntry is not null || Time.GetTicksMsec() < _nextDetail) return;
        _detailEntry = _artworkCache!.AcquireDetail(this, _artworkEntry!.Game, _artworkEntry.Key);
        _nextDetail = _detailEntry is null ? Time.GetTicksMsec() + 1000 : 0;
        if (_detailEntry?.Texture is not null) { SyncFoil(); QueueRedraw(); SurfaceChanged?.Invoke(); }
    }

    private bool NeedsDetail(Texture2D usual)
    {
        if (GetViewport() is SubViewport) return true;
        var lines = RenderSize.Y * GetGlobalTransform().Scale.Y * DeviceUi.DisplayScale(this);
        // Given back a little later than taken, so a card that grows and shrinks does not change its print all the time.
        return lines > usual.GetHeight() * (_detailEntry is null ? 1.02f : .85f);
    }

    private void ReleaseDetail()
    {
        if (_detailEntry is null) return;
        if (_artworkCache is not null && GodotObject.IsInstanceValid(_artworkCache)) _artworkCache.Release(this, _detailEntry);
        var shown = _detailEntry.Texture is not null; _detailEntry = null;
        if (shown) { SyncFoil(); QueueRedraw(); SurfaceChanged?.Invoke(); }
    }

    private void SetArtworkSlotWaiting(bool waiting)
    {
        if (_waitingForArtworkSlot == waiting) return;
        _waitingForArtworkSlot = waiting;
        QueueRedraw(); SurfaceChanged?.Invoke();
    }

    internal void OnArtworkChanged(CardArtworkCache.Entry entry)
    {
        if (!ReferenceEquals(entry, _artworkEntry) && !ReferenceEquals(entry, _detailEntry) || !Revealed || Card is null) return;
        SyncFoil();
        QueueRedraw(); SurfaceChanged?.Invoke();
    }

    private void ReleaseArtwork()
    {
        ReleaseDetail();
        if (_artworkEntry is null) return;
        if (_artworkCache is not null && GodotObject.IsInstanceValid(_artworkCache))
            _artworkCache.Release(this, _artworkEntry);
        _artworkEntry = null;
        SyncFoil();
        QueueRedraw(); SurfaceChanged?.Invoke();
    }

    private void DrawCachedFace(Font font, Color border)
    {
        var image = CachedImage!;
        var box = new Rect2(10, 10, RenderSize.X - 20, RenderSize.Y - 20);
        var scale = Math.Min(box.Size.X / image.GetWidth(), box.Size.Y / image.GetHeight());
        var size = image.GetSize() * scale;
        DrawRect(box, MatchStyle.Ink);
        DrawTextureRect(image, new Rect2(box.Position + (box.Size - size) * .5f, size), false);
        // Printed text/stats are static. Keep the live server values and interaction border authoritative.
        DrawRect(new Rect2(10, 10, RenderSize.X - 20, 29), MatchStyle.Ink);
        DrawTitle(font, new Vector2(16, 31), Card!.Name, RenderSize.X - 32, 17, Colors.White);
        var combatStats = CardCombatStats.Text(Card);
        var stats = combatStats ?? CardTypeWords.Line(_artworkContext?.ArtworkGameId, Card.Types);
        DrawRect(new Rect2(10, RenderSize.Y - 40, RenderSize.X - 20, 30), MatchStyle.Ink);
        if (combatStats is null && Card.Damage == 0)
            DrawTypeLine(font, new Vector2(16, RenderSize.Y - 18), stats, 19, Colors.White);
        else
            DrawStatLine(font, new Vector2(16, RenderSize.Y - 18), stats, 19, Card.Damage > 0 ? MatchStyle.Danger : Colors.White,
                Card.Damage > 0 ? $"−{Card.Damage}" : null);
        if (Card.Counters.Count > 0 && !DrawVCardTokenChips(font, new Rect2(12, RenderSize.Y - 62, RenderSize.X - 24, 20), 12))
        {
            DrawRect(new Rect2(10, RenderSize.Y - 63, RenderSize.X - 20, 23), MatchStyle.Ink);
            DrawString(font, new Vector2(16, RenderSize.Y - 46), CounterSummary(Card), HorizontalAlignment.Left, RenderSize.X - 32, 13, Colors.White);
        }
        if (Card.IsToken) DrawString(font, new Vector2(17, 58), "TOKEN", HorizontalAlignment.Left, 90, 12, Colors.White);
        if (Playable) DrawCircle(new Vector2(22, RenderSize.Y - 25), 4, MatchStyle.Mint);
        DrawRect(box, border, false, Selected || Targetable || Playable ? 2 : 1);
    }
}
