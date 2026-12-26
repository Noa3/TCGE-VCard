// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private bool _handPreview;
    private (Vector2 Size, Vector2 PinOffset, Vector2 PinSize)? _boardPreviewPlacement;

    private void PreparePreviewTextLayout()
    {
        var details = _previewPanel.GetNode<VBoxContainer>("Content/Details");
        // Hidden containers have not allocated their labels yet. Shape at the authored
        // column minimum, not one pixel, before text can inflate the panel's hit area.
        // The containers still own the final widths; no text is trimmed or deferred.
        foreach (var label in details.GetChildren().OfType<Label>()
            .Where(label => label.AutowrapMode != TextServer.AutowrapMode.Off))
            label.Size = new Vector2(Math.Max(details.CustomMinimumSize.X, label.Size.X), label.Size.Y);
    }

    private void BindPublicCardPreview(Button button, CardInstanceId id, bool clearOnExit = false)
    {
        var snapshot = _view;
        bool IsCurrent() => snapshot is not null && ReferenceEquals(snapshot, _view)
            && IsInstanceValid(this) && IsInsideTree() && !IsQueuedForDeletion() && IsVisibleInTree()
            && IsInstanceValid(button) && button.IsInsideTree() && !button.IsQueuedForDeletion() && button.IsVisibleInTree();
        void Show()
        {
            if (!IsCurrent()) return;
            // Remembered metadata alone is not current disclosure, even on an attached row.
            var references = snapshot!.Zones.SelectMany(zone => zone.Cards).Where(card => card.Id == id).Take(2).ToArray();
            var cards = snapshot.AllKnownCards.Where(card => card.Id == id).Take(2).ToArray();
            if (references is not [{ Revealed: true }]) { Preview(null); return; }
            if (cards.Length == 1) { Preview(cards[0]); return; }
            if (snapshot.InspectableCards.Count(card => card.Id == id && card.Zone.Kind == ZoneKind.Library) == 1
                && PreviewInspection(id)) return;
            Preview(null);
        }
        button.Pressed += Show;
        button.MouseEntered += Show;
        if (clearOnExit) button.MouseExited += () =>
        {
            if (IsCurrent() && _preview.Card?.Id == id) Preview(null);
        };
    }

    private void PreviewHand(CardView? card)
    {
        if (AltZoomActive) return;
        // A hand exit may only retire its own preview, not a newer board/zone inspection.
        if (card is null && !_handPreview) return;
        _handPreviewPlacement = null;
        Preview(card); _handPreview = card is not null; ClampHandPreview();
    }

    private void ClampHandPreview()
    {
        if (!_handPreview || !_previewPanel.Visible) return;
        // Keep the interactive rules scroll above the lifted fan, not over its mouse targets.
        var available = Math.Max(0, _hand.Position.Y - 56);
        if (TouchReading && _seats.Count < 3) { PlaceTouchReading(available); return; }
        var minimum = _previewPanel.GetCombinedMinimumSize();
        var envelope = PreviewReadingEnvelope();
        var height = Math.Max(minimum.Y, Math.Min(envelope.Y, available));
        _previewPanel.Size = new Vector2(Math.Max(minimum.X, envelope.X), height);
        if (_seats.Count < 3)
        {
            _previewPanel.Position = BesideKeepOut(new Vector2(_previewHome.X,
                Math.Max(0, Math.Min(_previewHome.Y, available - height))));
            return;
        }
        var area = PlaySurfaceRect();
        _previewPanel.Position = new Vector2(Math.Clamp(_previewPanel.Position.X, 0, Math.Max(0, area.End.X - _previewPanel.Size.X)),
            Math.Clamp(_previewPanel.Position.Y, 0, Math.Max(0, available - height)));
        PositionSharedHandPreview(available);
    }
    private CheckButton _previewPin = null!;
    private Vector2 _previewHome;
    private Vector2 _previewHomeSize;
    private bool PreviewPinned => _boardPreview && _previewPin.ButtonPressed;

    private bool HandlePreviewReadingShortcut(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.I,
                CtrlPressed: false, AltPressed: false, ShiftPressed: false, MetaPressed: false }
            || !IsVisibleInTree() || !_boardPreview || !_previewPanel.IsVisibleInTree()
            || !_previewPin.IsVisibleInTree() || _previewPin.Disabled || !_preview.Revealed || _preview.Card is null)
            return false;
        var owner = GetViewport().GuiGetFocusOwner();
        if (owner is LineEdit or TextEdit || owner is not null && !IsAncestorOf(owner)) return false;
        // Toggle only the existing authorized reading surface, never selection or gameplay intent.
        _previewPin.ButtonPressed = !_previewPin.ButtonPressed;
        return true;
    }

    private void UpdatePreviewArtworkNotice()
    {
        var notice = _previewPanel.GetNode<Label>("Content/Details/ArtworkNotice");
        // The placeholder face already says that there is no picture. Table mode keeps this line for what it
        // cannot show otherwise: that the art is a downloaded image, and whose work it is.
        notice.Visible = _preview.Revealed && _preview.Card is not null
            && (!_tableMode || _preview.HasCachedImage || _preview.ArtworkCredit.Length > 0);
        notice.Text = !notice.Visible ? "" : _preview.HasCachedImage
            ? TCGEngine.Client.Localization.UiLocalization.Text("match.inspection.artwork_cached")
            : TCGEngine.Client.Localization.UiLocalization.Text("match.inspection.artwork_placeholder");
        if (notice.Visible && _preview.ArtworkCredit.Length > 0) notice.Text += "\n" + _preview.ArtworkCredit;
        // The copy's finish where the view names one (a foil or etched copy), in the player's language: the table's
        // treatment where it names one ("Galaxy foil"), otherwise the finish itself.
        var finish = _previewPanel.GetNode<Label>("Content/Details/FinishNotice");
        var named = _preview.Revealed && _preview.Card is { Finish.Length: > 0 } ? _preview.FoilLabel : "";
        finish.Visible = named.Length > 0;
        finish.Text = named.Length == 0 ? "" : TCGEngine.Client.Localization.UiLocalization.Text("match.inspection.finish", named);
    }

    private bool PreviewInspection(CardInstanceId id)
    {
        var printed = _view?.InspectableCards.SingleOrDefault(card => card.Id == id);
        if (printed is null) return false;
        // This temporary CardView belongs only to the print preview, never _known or an actor.
        Preview(new CardView(id, printed.Name, printed.OracleText, printed.Types,
            Array.Empty<string>(), Array.Empty<(string, int)>(), printed.PrintedPower, printed.PrintedToughness,
            0, false, null, Array.Empty<CardInstanceId>())
            { SetCode = printed.SetCode, CollectorNumber = printed.CollectorNumber, PrintedManaCost = printed.PrintedManaCost, Finish = printed.Finish });
        var notice = _previewPanel.GetNode<Label>("Content/Details/InspectionNotice");
        notice.Visible = true;
        RefreshInspectionLanguage();
        _boardPreview = TableLayout.IsBoard(printed.Zone.Kind);
        _previewPin.Visible = _boardPreview && !TouchReading;
        if (_boardPreview) PositionBoardPreview(Pointer);
        return true;
    }

    private void RefreshInspectionLanguage()
    {
        var notice = _previewPanel.GetNode<Label>("Content/Details/InspectionNotice");
        if (!notice.Visible || _view is null || _preview.Card is not { } card) return;
        var printed = _view.InspectableCards.Where(item => item.Id == card.Id).Take(2).ToArray();
        var publiclyRevealed = printed is [{ Zone.Kind: ZoneKind.Library } item]
            && _view.Zones.Where(zone => zone.Zone == item.Zone).SelectMany(zone => zone.Cards)
                .Count(reference => reference.Id == card.Id && reference.Revealed) == 1;
        notice.AddThemeColorOverride("font_color", publiclyRevealed ? MatchStyle.Mint : MatchStyle.Gold);
        notice.Text = TCGEngine.Client.Localization.UiLocalization.Text(publiclyRevealed
            ? "match.inspection.public_printed" : "match.inspection.private_printed");
    }

    private void ClampBoardPreview()
    {
        // Zone/stack readers can also inflate during initial container layout. Apply the
        // same settled envelope there; the hand retains its separate fan-aware placement.
        if (_handPreview || !_previewPanel.Visible) return;
        var area = PlaySurfaceRect();
        // Scroll content may temporarily grow the container during minimum-size settlement.
        // Return to the authored reading envelope without shrinking below the GUI minimum.
        var minimum = _previewPanel.GetCombinedMinimumSize();
        var reading = PreviewReadingEnvelope();
        var envelope = new Vector2(Math.Max(minimum.X, reading.X), Math.Max(minimum.Y, reading.Y));
        if (_previewPanel.Size.X > envelope.X || _previewPanel.Size.Y > envelope.Y)
            _previewPanel.Size = new Vector2(Math.Min(_previewPanel.Size.X, envelope.X), Math.Min(_previewPanel.Size.Y, envelope.Y));
        var size = _previewPanel.Size;
        // Keep an explicitly chosen duel edge fallback; ordinary reading margins stay unchanged.
        var edgeLeft = _presentation.IsDuel && _boardPreview && Mathf.IsEqualApprox(_previewPanel.Position.X, area.Position.X);
        var edgeRight = _presentation.IsDuel && _boardPreview && Mathf.IsEqualApprox(_previewPanel.Position.X + size.X, area.End.X);
        var minX = area.Position.X + (edgeLeft ? 0 : 20);
        var minY = area.Position.Y + 72;
        _previewPanel.Position = new Vector2(
            Math.Clamp(_previewPanel.Position.X, minX, Math.Max(minX, area.End.X - size.X - (edgeRight ? 0 : 12))),
            Math.Clamp(_previewPanel.Position.Y, minY, Math.Max(minY, Math.Min(area.End.Y, _hand.Position.Y) - size.Y)));
        // Containers can settle after hover entry. Re-score only changed reading geometry;
        // never move a pinned panel or chase a pointer already interacting with its contents.
        if (_boardPreview && !PreviewPinned && !_previewPanel.GetRect().HasPoint(Pointer) && _boardPreviewPlacement is { } placed)
        {
            var pinOffset = _previewPanel.GetGlobalTransform().AffineInverse() * _previewPin.GlobalPosition;
            if (!placed.Size.IsEqualApprox(_previewPanel.Size) || !placed.PinOffset.IsEqualApprox(pinOffset)
                || !placed.PinSize.IsEqualApprox(_previewPin.Size)) PositionBoardPreview(Pointer);
        }
    }

    private void PositionBoardPreview(Vector2 pointer)
    {
        var area = PlaySurfaceRect();
        var size = _previewPanel.Size;
        var top = area.Position.Y + 72;
        var bottom = Math.Max(top, Math.Min(area.End.Y, _hand.Position.Y) - size.Y);
        var y = Math.Clamp(205f, top, bottom);
        var left = new Vector2(area.Position.X + 20, y);
        var right = new Vector2(Math.Max(left.X, area.End.X - size.X - 12), y);
        var pinOffset = _previewPanel.GetGlobalTransform().AffineInverse() * _previewPin.GlobalPosition;
        // Retain edge placements on ties; the middle can clear two crowded edges.
        var middleX = (left.X + right.X) * .5f;
        var middleY = (top + bottom) * .5f;
        Span<Vector2> candidates = stackalloc Vector2[] { left, right, new(left.X, top), new(right.X, top),
            new(middleX, y), new(middleX, top),
            new(left.X, bottom), new(right.X, bottom), new(middleX, bottom),
            new(left.X, middleY), new(right.X, middleY), new(middleX, middleY),
            new(area.Position.X, y), new(area.End.X - size.X, y) };
        if (!_presentation.IsDuel) candidates = candidates[..12];
        Span<int> covered = stackalloc int[candidates.Length]; covered.Clear();
        Span<bool> pinBlocked = stackalloc bool[candidates.Length]; pinBlocked.Clear();
        Span<Vector2> quad = stackalloc Vector2[4];
        Span<Vector3> corners = stackalloc Vector3[4];
        // Score geometry only: concealed faces need no identity, controller or remembered metadata.
        // Project each actor once, even when all twelve reading locations need comparison.
        foreach (var actor in _cards.Values)
        {
            actor.CopyHitCorners(corners);
            for (var i = 0; i < 4; i++)
                quad[i] = area.Position + _camera.UnprojectPosition(actor.ToGlobal(corners[i]));
            for (var i = 0; i < candidates.Length; i++)
            {
                if (ZoneBadgeGeometry.Intersects(quad, new Rect2(candidates[i], size).Grow(4))) covered[i]++;
                if (ZoneBadgeGeometry.Intersects(quad, new Rect2(candidates[i] + pinOffset, _previewPin.Size).Grow(4)))
                    pinBlocked[i] = true;
            }
        }
        // A lesson's panel is worse to cover than any card.
        foreach (var kept in KeptOut())
            for (var i = 0; i < candidates.Length; i++)
                if (kept.Intersects(new Rect2(candidates[i], size))) covered[i] += 100;
        var best = -1;
        for (var i = 0; i < candidates.Length; i++)
        {
            // Only use flush edges when none of the established locations clears the pointer.
            if (i == 12 && best >= 0) break;
            var bounds = new Rect2(candidates[i], size);
            if (!area.Encloses(bounds) || bounds.Grow(8).HasPoint(pointer)) continue;
            // Keep the reading control reachable first, then obscure the fewest card faces.
            // Stable candidate order breaks ties, rather than making an open preview jitter.
            if (best < 0 || pinBlocked[best] && !pinBlocked[i]
                || pinBlocked[i] == pinBlocked[best] && covered[i] < covered[best]) best = i;
        }
        if (best >= 0) _previewPanel.Position = candidates[best];
        _boardPreviewPlacement = (size, pinOffset, _previewPin.Size);
    }
}
