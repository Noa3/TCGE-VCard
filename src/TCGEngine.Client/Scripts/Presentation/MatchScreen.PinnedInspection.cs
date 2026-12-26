// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private sealed record PinnedPublicInspection(CardView Card, Vector2 Position, Vector2 Size,
        int Scroll, int AttachmentPage, bool MembersVisible);

    private PinnedPublicInspection? CapturePinnedPublicInspection(PlayerView next)
    {
        if (_view is null || _view.Viewer != next.Viewer || next.Outcome is not null
            || !PreviewPinned || !_previewPanel.Visible || _preview.Card is not { } shown
            || _previewPanel.GetNode<Label>("Content/Details/InspectionNotice").Visible)
            return null;
        var previous = PublicBoardCard(_view, shown.Id);
        var current = PublicBoardCard(next, shown.Id);
        // A private printed preview must never become a retained live inspector by sharing an ID.
        if (!ReferenceEquals(previous, shown) || current is null) return null;
        return new(current, _previewPanel.Position, _previewPanel.Size,
            _previewPanel.GetNode<ScrollContainer>("Content/Details/Scroll").ScrollVertical,
            _attachmentPage, _previewPanel.GetNode<ItemList>("Content/Details/AttachmentList").Visible);
    }

    private static CardView? PublicBoardCard(PlayerView view, CardInstanceId id)
    {
        if (!CardDamageTracker.IsDisclosed(view, id)
            || !view.Zones.Any(zone => TableLayout.IsBoard(zone.Zone.Kind) && zone.Cards.Any(card => card.Id == id)))
            return null;
        var cards = view.AllKnownCards.Where(card => card.Id == id).Take(2).ToArray();
        return cards.Length == 1 ? cards[0] : null;
    }

    private void RestorePinnedPublicInspection(PinnedPublicInspection? retained)
    {
        if (retained is null || _view is null || !_cards.TryGetValue(retained.Card.Id, out var actor) || !actor.IsRevealed)
            return;
        // Use only the new authorized CardView; never preserve old stats, keywords or attachment text.
        Preview(retained.Card);
        _boardPreview = true; _previewPin.Visible = true; _previewPin.ButtonPressed = true;
        _previewPanel.Position = retained.Position; _previewPanel.Size = retained.Size;
        _attachmentPage = retained.AttachmentPage;
        var links = AttachmentPresentation.Resolve(_view, retained.Card.Id);
        _previewPanel.GetNode<ItemList>("Content/Details/AttachmentList").Visible = retained.MembersVisible && links.Members.Count > 0;
        PopulateAttachmentPage(links);
        _previewPanel.GetNode<ScrollContainer>("Content/Details/Scroll").ScrollVertical = retained.Scroll;
        ClampBoardPreview(); RefreshViewConnections();
    }
}
