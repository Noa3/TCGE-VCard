// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The deck as grouped rows: sections by what a card is, copies and cost on every row, and the two step
/// buttons where the earlier list needed a selection and a button elsewhere.
/// </summary>
/// <remarks>
/// The plain item list stays in the screen, hidden, and keeps the selection the earlier controls and the check
/// scenes read. The rows are rebuilt from the same builder after every change.
/// </remarks>
public partial class DeckBuilderScreen
{
    private ScrollContainer? _deckRowScroll;
    private VBoxContainer? _deckRowList;
    private readonly List<DeckCardRow> _deckRows = new();
    private IReadOnlyList<DeckSections.Entry> _deckEntries = Array.Empty<DeckSections.Entry>();
    // The copies the rules hold against a card's limit: where the game counts by name, of every printing.
    private Func<CardDefinition, int> _countedCopies = _ => 0;

    private Control BuildDeckRows()
    {
        _deckRowScroll = FrontendStyle.Scroll("DeckRowScroll");
        _deckRowScroll.CustomMinimumSize = new Vector2(0, 140);
        _deckRowList = FrontendStyle.Column(4);
        _deckRowList.Name = "DeckRows"; _deckRowList.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _deckRowScroll.AddChild(_deckRowList);
        _deckRowArt = new DeckRowArt { Name = "DeckRowArt" }; _deckRowScroll.AddChild(_deckRowArt, false, InternalMode.Back);
        _deckRowArt.Arrived += DressDeckRows;
        return _deckRowScroll;
    }

    private DeckRowArt? _deckRowArt;

    private void DressDeckRows()
    {
        if (_deckRowArt is null) return;
        foreach (var row in _deckRows)
            if (GodotObject.IsInstanceValid(row) && !row.IsQueuedForDeletion()) row.Art = _deckRowArt.Of(ArtworkGameId, row.Definition);
    }

    /// <summary>
    /// The deck's cards with their copies; the leader is marked, not left out. A printing whose copies have
    /// different finishes is one entry per finish, so two foil copies beside two ordinary ones are two rows.
    /// </summary>
    private List<DeckSections.Entry> DeckEntries(IReadOnlyDictionary<string, CardDefinition> definitions)
    {
        var entries = new List<DeckSections.Entry>();
        foreach (var id in _builder.Cards)
        {
            var copies = _builder.CountOf(id);
            if (copies <= 0) continue;
            // A file can name a card this pool does not hold; it is listed by its id so it can be taken out.
            var card = definitions.GetValueOrDefault(id) ?? new CardDefinition { Id = id, Name = id };
            var leader = _builder.Leader?.Id == id;
            var finishes = _builder.FinishCopies(id);
            if (finishes.Count == 0) { entries.Add(new DeckSections.Entry(card, copies, leader)); continue; }
            foreach (var (finish, count) in finishes) entries.Add(new DeckSections.Entry(card, count, leader, finish));
        }
        return entries;
    }

    private void RefreshDeckRows(IReadOnlyDictionary<string, CardDefinition> definitions)
    {
        if (_deckRowList is null || _deckRowScroll is null) return;
        _deckEntries = DeckEntries(definitions);
        _countedCopies = DeckCardLimits.CountedCopies(_source, _deckEntries.Select(entry => (entry.Card, entry.Count)));
        var scroll = _deckRowScroll.ScrollVertical;
        // The rows are built anew after every edit; an edit made by key must not cost the keyboard its place.
        var focusedIndex = _deckRows.FindIndex(row => GodotObject.IsInstanceValid(row) && row.HasFocus());
        var focusedCard = focusedIndex >= 0 ? _deckRows[focusedIndex].Definition.Id : null;
        var focusedFinish = focusedIndex >= 0 ? _deckRows[focusedIndex].Finish : null;
        foreach (var child in _deckRowList.GetChildren()) { _deckRowList.RemoveChild(child); child.QueueFree(); }
        _deckRows.Clear();
        if (_deckEntries.Count == 0 && _builder.SideSize == 0)
        {
            var empty = FrontendStyle.Text("deck_workshop.deck_empty", 15, MatchStyle.Muted, true);
            empty.Name = "DeckRowsEmpty"; _deckRowList.AddChild(empty);
            return;
        }
        foreach (var section in DeckSections.Group(ArtworkGameId, _deckEntries))
        {
            var title = FrontendStyle.Text($"{UiLocalization.Text(DeckSections.TitleKey(section.Key)).ToUpperInvariant()} · {section.Copies}", 13, FrontendStyle.Brass);
            title.Name = "DeckSection_" + section.Key;
            title.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
            _deckRowList.AddChild(title);
            foreach (var entry in section.Entries)
            {
                var signature = false;
                var row = new DeckCardRow(ArtworkGameId, entry.Card, entry.Count, RowProblem(entry), steps: !entry.IsLeader && !signature)
                    { Name = "DeckRow_" + _deckRows.Count, Finish = entry.Finish };
                if (signature) row.TooltipText = UiLocalization.Text("deck_signature.marker") + " · " + row.TooltipText;
                row.Pressed += () => PressDeckRow(row);
                if (!entry.IsLeader && !signature) CarryRow(row, CarriedCard.Deck);
                // A row stands for the copies of one finish: its steps add and take copies of that finish.
                row.AddRequested += pressed => { if (RowIsLive(pressed)) AddCard(pressed.Definition.Id, pressed.Finish); };
                row.RemoveRequested += pressed => { if (RowIsLive(pressed)) RemoveCard(pressed.Definition.Id, pressed.Finish); };
                row.Plus.Disabled = LimitOf(entry.Card) is { } limit && _countedCopies(entry.Card) >= limit;
                _deckRowList.AddChild(row); _deckRows.Add(row);
            }
        }
        AddSideRows(definitions);
        DressDeckRows();
        // Rebuilding must not throw the player back to the top of a long list.
        _deckRowScroll.SetDeferred(ScrollContainer.PropertyName.ScrollVertical, scroll);
        // The row of the same card takes the keyboard back; when that card left the deck, the row now in its place.
        if (focusedIndex >= 0 && _deckRows.Count > 0)
            (_deckRows.FirstOrDefault(row => row.Definition.Id == focusedCard && row.Finish == focusedFinish)
                ?? _deckRows.FirstOrDefault(row => row.Definition.Id == focusedCard)
                ?? _deckRows[Math.Min(focusedIndex, _deckRows.Count - 1)]).GrabFocus();
    }

    /// <summary>Why the format does not take this row as it is, in the player's language; empty when it does.</summary>
    private string RowProblem(DeckSections.Entry entry)
    {
        // Two printings of one name share its limit, so a row is judged by the copies of the name.
        var counted = _countedCopies(entry.Card);
        if (LimitOf(entry.Card) is not { } limit || counted <= limit) return "";
        return limit == 0 ? $"{entry.Card.Name}: {NotAllowedText(entry.Card)}"
            : UiLocalization.Text("deck_workshop.row.too_many", entry.Card.Name, counted, limit);
    }

    private bool RowIsLive(DeckCardRow row) => CanAcceptDeckFileCallback() && GodotObject.IsInstanceValid(row)
        && !row.IsQueuedForDeletion() && row.GetParent() == _deckRowList && row.IsVisibleInTree();

    private void PressDeckRow(DeckCardRow row)
    {
        if (row.PressedOnStep || !RowIsLive(row)) { UpdateDeckRowSelection(); return; }
        var id = row.Definition.Id;
        _deck.DeselectAll();
        for (var index = 0; index < _deck.ItemCount; index++)
            if (_deck.GetItemMetadata(index).AsString() == id) { _deck.Select(index); break; }
        _previewSelectionOwner = _deck;
        InspectCatalogue(id);
    }

    /// <summary>A copy is taken out of the deck by carrying its row back to the catalogue.</summary>
    private void CarryRow(DeckCardRow row, string from) => CardCarry.Attach(row,
        () => RowIsLive(row) && CanEditDeck() ? new CarriedCard(row.Definition.Id, row.Finish, from) : null, () => CarriedPicture(row.Definition));

    /// <summary>Marks the row of the inspected card, wherever it was picked.</summary>
    private void UpdateDeckRowSelection()
    {
        var inspected = _catalogueInspectedDefinition?.Id;
        foreach (var row in _deckRows)
            if (GodotObject.IsInstanceValid(row)) row.SetPressedNoSignal(row.Definition.Id == inspected);
    }
}
