// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The cards a deck keeps beside it (<see cref="DeckBuildRules.MaxSideSize"/>): their own section under the deck's
/// rows, and two buttons under the inspected card. Shown only for a format that keeps such cards.
/// </summary>
public partial class DeckBuilderScreen
{
    private HBoxContainer? _sideActions;
    private Button? _inspectSideAdd, _inspectSideRemove;

    private Control BuildInspectorSide()
    {
        _sideActions = FrontendStyle.Row(8); _sideActions.Name = "InspectorSide";
        _inspectSideAdd = FrontendStyle.Action("deck_workshop.inspect.side_add"); _inspectSideAdd.Name = "InspectorSideAdd";
        _inspectSideRemove = FrontendStyle.Action("deck_workshop.inspect.side_remove"); _inspectSideRemove.Name = "InspectorSideRemove";
        foreach (var action in new[] { _inspectSideAdd, _inspectSideRemove })
        {
            action.SizeFlagsHorizontal = SizeFlags.ExpandFill; action.CustomMinimumSize = new Vector2(0, 34);
            action.AddThemeFontSizeOverride("font_size", 14); _sideActions.AddChild(action);
        }
        var add = _inspectSideAdd; var remove = _inspectSideRemove;
        add.Pressed += () => { if (CanUseWorkshopFileButton(add) && _catalogueInspectedDefinition is { } card) AddSideCard(card.Id); };
        remove.Pressed += () => { if (CanUseWorkshopFileButton(remove) && _catalogueInspectedDefinition is { } card) RemoveSideCard(card.Id); };
        return _sideActions;
    }

    /// <summary>Keeps one more copy beside the deck; the refusal is worded here, from the format's numbers.</summary>
    private void AddSideCard(string id)
    {
        if (!CanEditDeck() || !_builder.OffersSide) return;
        var rules = _source.Rules;
        if (_builder.SideSize >= rules.MaxSideSize) { SetzeStatus(UiLocalization.Text("deck_workshop.side_full", rules.MaxSideSize!.Value), true); return; }
        if (_source.Find(id) is { } card && rules.MaxCopiesPerCard is { } cap && _builder.AllCopiesOf(card.Id) >= cap)
        { SetzeStatus(UiLocalization.Text("deck_workshop.side_copies", cap, card.Name), true); return; }
        if (_builder.AddSide(id) is { } refusal) { SetzeStatus(RulesText(refusal), true); return; }
        NeuZeichnen();
    }

    private void RemoveSideCard(string id)
    {
        if (!CanEditDeck() || _builder.SideCountOf(id) <= 0) return;
        _builder.RemoveSide(id);
        NeuZeichnen();
    }

    private void RefreshInspectorSide()
    {
        if (_sideActions is null || _inspectSideAdd is null || _inspectSideRemove is null) return;
        _sideActions.Visible = _builder.OffersSide;
        var card = _catalogueInspectedDefinition;
        _inspectSideAdd.Disabled = card is null || _builder.SideSize >= _source.Rules.MaxSideSize
            || _source.Rules.MaxCopiesPerCard is { } cap && _builder.AllCopiesOf(card.Id) >= cap;
        _inspectSideRemove.Disabled = card is null || _builder.SideCountOf(card.Id) <= 0;
    }

    /// <summary>The section of cards kept beside the deck, below the deck's own sections.</summary>
    private void AddSideRows(IReadOnlyDictionary<string, CardDefinition> definitions)
    {
        if (_deckRowList is null || !_builder.OffersSide || _builder.SideSize == 0) return;
        var title = FrontendStyle.Text($"{UiLocalization.Text("deck_sections.side").ToUpperInvariant()} · {_builder.SideSize}", 13, FrontendStyle.Brass);
        title.Name = "DeckSection_side"; title.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        _deckRowList.AddChild(title);
        var full = _builder.SideSize >= _source.Rules.MaxSideSize;
        foreach (var id in _builder.SideCards.OrderBy(id => definitions.GetValueOrDefault(id)?.Name ?? id, StringComparer.Ordinal))
        {
            var card = definitions.GetValueOrDefault(id) ?? new CardDefinition { Id = id, Name = id };
            var row = new DeckCardRow(ArtworkGameId, card, _builder.SideCountOf(id), "", steps: true) { Name = "DeckSideRow_" + _deckRows.Count };
            row.Pressed += () => PressDeckRow(row); CarryRow(row, CarriedCard.Side);
            row.AddRequested += pressed => { if (RowIsLive(pressed)) AddSideCard(pressed.Definition.Id); };
            row.RemoveRequested += pressed => { if (RowIsLive(pressed)) RemoveSideCard(pressed.Definition.Id); };
            row.Plus.Disabled = full || _source.Rules.MaxCopiesPerCard is { } cap && _builder.AllCopiesOf(id) >= cap;
            _deckRowList.AddChild(row); _deckRows.Add(row);
        }
    }
}
