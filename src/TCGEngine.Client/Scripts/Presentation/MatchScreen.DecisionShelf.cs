// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>The table's shelf of cards to choose from (<see cref="DecisionCardShelf"/>) and what a click on it selects.</summary>
public partial class MatchScreen
{
    private DecisionCardShelf? _shelf;

    /// <summary>The open shelf, for checks; null while the question has none.</summary>
    public DecisionCardShelf? CardShelf => _shelf is { Visible: true } ? _shelf : null;

    /// <summary>
    /// The faces of a question whose cards lie neither on the table nor in the hand, or null when it is no such question:
    /// every card option must be disclosed, and an answer that is an order keeps its numbered list.
    /// </summary>
    private IReadOnlyList<DecisionCardShelf.Entry>? ShelfEntries(DecisionView decision)
    {
        if (!_tableMode || _view is null || decision.RequiresOrdering || decision.Kind == DecisionKind.ChooseBlockerPiles
            || DecisionLabels.IsLibraryPick(decision)) return null;
        var offered = decision.Options.Where(option => option.Card is not null && !TableHidesOption(decision, option)).ToArray();
        if (offered.Length == 0 || offered.Select(option => option.Card).Distinct().Count() != offered.Length
            || offered.Any(option => _cards.ContainsKey(option.Card!.Value) || _hand.CardIds.Contains(option.Card.Value))) return null;
        var cards = offered.Select(option => (Option: option, Card: OptionCard(option))).ToArray();
        if (cards.Any(entry => entry.Card is null)) return null;
        return cards.GroupBy(entry => (entry.Card!.Name, entry.Card.SetCode, entry.Card.CollectorNumber, entry.Option.Enabled, entry.Option.Label))
            .Select(group => new DecisionCardShelf.Entry(group.Select(entry => entry.Option.Id).ToArray(), group.First().Card!, group.Key.Enabled)).ToArray();
    }

    /// <summary>The face of a card option: what the view discloses, or what the game can tell from the option's own words.</summary>
    private CardView? OptionCard(DecisionOption option)
    {
        var card = DisclosedCard(option.Card!.Value);
        if (card is null) GameNamedCard(option, ref card);
        return card;
    }

    /// <summary>
    /// A game whose question names a hidden card (a search of a deck it may not show) gives the printed card of that
    /// name; the option already names it, so the face tells the player nothing the row did not.
    /// </summary>
    partial void GameNamedCard(DecisionOption option, ref CardView? card);

    private CardView? DisclosedCard(CardInstanceId id)
    {
        if (_known.TryGetValue(id, out var known)) return known;
        var printed = _view?.InspectableCards.Where(card => card.Id == id).Take(2).ToArray();
        return printed is [{ } card] ? new CardView(id, card.Name, card.OracleText, card.Types, [], [], card.PrintedPower, card.PrintedToughness,
            0, false, null, []) { SetCode = card.SetCode, CollectorNumber = card.CollectorNumber, PrintedManaCost = card.PrintedManaCost, Finish = card.Finish } : null;
    }

    /// <summary>Shows or closes the shelf for the question the rail was just built for; true when it stands in for the rows.</summary>
    private bool RefreshCardShelf(DecisionView? decision)
    {
        if (decision is null || ShelfEntries(decision) is not { } entries) { _shelf?.Close(); return false; }
        if (_shelf is null)
        {
            _shelf = new DecisionCardShelf { Name = "CardShelf" }; AddChild(_shelf);
            _shelf.Chosen += ChooseShelfCard; _shelf.Pointed += PointAtShelfCard;
        }
        // A reading card left open over the table would lie on top of the faces.
        if (!_shelf.Visible && _previewPanel.Visible) { Preview(null); _hovered = null; }
        // Between the seat panels and the prompt card, above the resting hand.
        var rail = GetNode<Control>("Rail"); var left = GetNode<Control>("Player").GetRect().End.X + 16;
        var right = (rail.Visible ? rail.Position.X : Size.X) - 16; var bottom = Math.Max(420, _hand.Position.Y - 6);
        _shelf.Present(decision, entries, _selectedOptions, _sending, new Color(_presentation.Accent), new Rect2(left, 12, right - left, bottom - 12));
        return true;
    }

    /// <summary>True when the disclosed library holds nothing the shelf does not show already.</summary>
    private bool ShelfShowsWholeLibrary(DecisionView decision) =>
        _view!.InspectableCards.Where(card => card.Zone.Kind == ZoneKind.Library).All(card => decision.Options.Any(option => option.Card == card.Id));

    private void ChooseShelfCard(DecisionCardShelf.Entry entry)
    {
        if (_view?.PendingDecisions.FirstOrDefault() is not { } decision || AltZoomActive) return;
        // Equal copies share a face: each click takes one more of them, and once all are taken the next gives them back.
        var free = entry.Options.FirstOrDefault(id => !_selectedOptions.Contains(id));
        var taken = entry.Options.Where(_selectedOptions.Contains).ToArray();
        if (taken.Length > 0 && (free is null || _selectedOptions.Count >= decision.MaxSelections))
        { foreach (var id in taken) ToggleOption(decision, id); return; }
        if (free is not null) ToggleOption(decision, free);
    }

    private void PointAtShelfCard(DecisionCardShelf.Entry? entry, bool onTheLeft)
    {
        if (entry is null || _shelf is not { Visible: true } shelf) { if (!_boardPreview && !PreviewPinned) Preview(null); return; }
        if (GameplayBlocked || shelf.ReadsByItself) return;
        Preview(entry.Card);
        // Beside the shelf where there is room, otherwise over the half the player is not pointing at.
        var place = shelf.PanelRect; var size = _previewPanel.Size; var rail = GetNode<Control>("Rail");
        var free = (rail.Visible ? rail.Position.X : Size.X) - 12;
        _previewPanel.Position = new Vector2(place.End.X + 12 + size.X <= free ? place.End.X + 12
            : onTheLeft ? place.End.X - size.X - 8 : place.Position.X + 8, place.Position.Y + 52);
    }
}
