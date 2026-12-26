// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private const int TappedCaptionLimit = 12;
    private Control? _tappedCaptionLayer;
    private Callable _repositionTappedCaptions;
    private readonly List<Label> _tappedCaptionPool = new();
    private readonly Dictionary<CardInstanceId, Rect2> _tappedCaptionFaces = new();
    private readonly List<Rect2> _tappedCaptionReserved = new();
    private IReadOnlyList<CardView> _tappedCaptionCards = Array.Empty<CardView>();

    private void RefreshTappedCaptionCards(PlayerView view)
    {
        if (_tappedCaptionLayer is null)
        {
            _tappedCaptionLayer = new Control { Name = "TappedCardCaptions", MouseFilter = MouseFilterEnum.Ignore };
            _fieldLabels.AddChild(_tappedCaptionLayer);
            _tappedCaptionLayer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            _repositionTappedCaptions = Callable.From(PositionTappedCaptions);
        }
        // Withdraw names at once, including hidden nodes retained for reuse.
        foreach (var label in _tappedCaptionPool) { label.Text = ""; label.Hide(); }
        _tappedCaptionFaces.Clear(); _tappedCaptionReserved.Clear();
        _tappedCaptionCards = Array.Empty<CardView>();
        if (!_presentation.PriorityTable || !TableLayout.IsShared(view)) return;
        var known = view.AllKnownCards.GroupBy(c => c.Id).Where(g => g.Count() == 1)
            .ToDictionary(g => g.Key, g => g.Single());
        // Resolve physical identity once per snapshot, never from remembered actor metadata.
        _tappedCaptionCards = view.Zones.SelectMany(z => z.Cards.Select(r => (Zone: z.Zone, Reference: r)))
            .GroupBy(row => row.Reference.Id).Where(g => g.Count() == 1).Select(g => g.Single())
            .Where(row => row.Zone.Kind == ZoneKind.Battlefield && row.Reference.Revealed && row.Reference.IsTapped
                && known.TryGetValue(row.Reference.Id, out var card) && card.IsTapped && card.Controller.HasValue
                && !string.IsNullOrWhiteSpace(card.Name) && string.Equals(row.Reference.Name, card.Name, StringComparison.Ordinal))
            .Select(row => known[row.Reference.Id]).OrderBy(c => c.Id.Value).ToArray();
    }

    private void PositionTappedCaptions()
    {
        if (_tappedCaptionLayer is null || !IsInstanceValid(this) || !IsInstanceValid(_tappedCaptionLayer)
            || !IsInsideTree() || IsQueuedForDeletion()) return;
        var faces = _tappedCaptionFaces; faces.Clear();
        var reserved = _tappedCaptionReserved; reserved.Clear();
        if (_view is null || _focusedPlayer is not { } focus || !IsVisibleInTree() || GameplayBlocked
            || AltZoomActive || !_presentation.PriorityTable || !TableLayout.IsShared(_view)
            || _view.Outcome is not null || _combatMotion.ActiveCount > 0 || _cards.Values.Any(c => c.EntryMotionActive)
            || !_tappedCaptionCards.Any(c => c.Controller == focus))
        {
            foreach (var label in _tappedCaptionPool) label.Hide();
            return;
        }
        var area = GetNode<Control>("Arena");
        var arenaBounds = area.GetRect();
        var allowed = GetNode<Control>("BoardInput").GetRect().Grow(-4);
        Span<Vector3> corners = stackalloc Vector3[4];
        foreach (var (id, actor) in _cards)
        {
            if (!actor.IsVisibleInTree() || actor.IsQueuedForDeletion()) continue;
            actor.CopyHitCorners(corners);
            var bounds = new Rect2();
            var inFront = true;
            for (var i = 0; i < corners.Length; i++)
            {
                var world = actor.ToGlobal(corners[i]);
                if (_camera.IsPositionBehind(world)) { inFront = false; break; }
                var point = area.Position + _camera.UnprojectPosition(world);
                bounds = i == 0 ? new Rect2(point, Vector2.Zero) : bounds.Expand(point);
            }
            if (inFront && arenaBounds.Intersects(bounds)) faces.Add(id, bounds);
        }
        foreach (var bounds in faces.Values) reserved.Add(bounds.Grow(6));
        foreach (var panel in _seatPanels.Values) if (panel.Visible) reserved.Add(panel.GetRect().Grow(3));
        foreach (var button in _zoneButtons.Values) if (button.Visible) reserved.Add(button.GetRect().Grow(3));
        if (_previewPanel.Visible) reserved.Add(_previewPanel.GetRect().Grow(3));
        var used = 0;
        foreach (var card in _tappedCaptionCards)
        {
            if (used == TappedCaptionLimit) break;
            if (card.Controller != focus || !faces.TryGetValue(card.Id, out var face) || face.Size.X < 48
                || !_cards.TryGetValue(card.Id, out var actor) || !actor.IsRevealed) continue;
            var width = Math.Clamp(face.Size.X, 48, 160);
            var size = new Vector2(width, 22);
            var x = face.GetCenter().X - width / 2;
            Rect2? placement = null;
            for (var attempt = 0; attempt < 2; attempt++)
            {
                var y = attempt == 0 ? face.Position.Y - size.Y - 7 : face.End.Y + 7;
                var candidate = new Rect2(new Vector2(x, y), size);
                if (allowed.Encloses(candidate) && !TappedCaptionIntersectsReserved(candidate))
                { placement = candidate; break; }
            }
            // Dense/edge cases keep the ordinary authorized hover/Alt inspector, never cover a face.
            if (placement is not { } rectangle) continue;
            if (used == _tappedCaptionPool.Count)
            {
                var created = new Label { MouseFilter = MouseFilterEnum.Ignore, ClipText = true,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
                created.AddThemeFontSizeOverride("font_size", 13);
                created.AddThemeColorOverride("font_color", MatchStyle.Gold);
                created.AddThemeStyleboxOverride("normal", MatchStyle.Box(new Color("101923ee"), new Color("716348"), 3));
                _tappedCaptionLayer.AddChild(created); _tappedCaptionPool.Add(created);
            }
            var label = _tappedCaptionPool[used++];
            label.Text = card.Name; label.Position = rectangle.Position; label.Size = rectangle.Size; label.Show();
            reserved.Add(rectangle.Grow(3));
        }
        for (var i = used; i < _tappedCaptionPool.Count; i++) _tappedCaptionPool[i].Hide();
    }

    private bool TappedCaptionIntersectsReserved(Rect2 candidate)
    {
        foreach (var bounds in _tappedCaptionReserved)
            if (bounds.Intersects(candidate)) return true;
        return false;
    }
}
