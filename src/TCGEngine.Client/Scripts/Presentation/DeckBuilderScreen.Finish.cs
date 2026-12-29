// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The finish of the shown printing's copies in the deck - ordinary, foil or etched - picked in the players'
/// arrangement, under the shown card.
/// </summary>
/// <remarks>
/// <para>
/// <b>Offered is what exists.</b> The choice lists the finishes the rules module says this printing was offered in
/// (from the game's table of real printings); the server
/// checks the same table again before anyone sees the copy. A printing with one finish shows it without a choice.
/// </para>
/// <para>
/// <b>All copies, or some.</b> The choice gives every copy of the shown printing that finish. Below it, a printing that
/// exists both as an ordinary copy and in foil (or etched) has a line per finish that moves copies between them, so a
/// deck can hold two foil and two ordinary copies of one printing. Copies of different finishes are one deck row each;
/// the choice then says how they are split. A copy of another printing of the same card keeps its own.
/// </para>
/// </remarks>
public partial class DeckBuilderScreen
{
    private VBoxContainer? _finishBox;
    private HBoxContainer? _finishRow;
    private OptionButton? _inspectFinish;
    private Label? _finishLabel;
    private VBoxContainer? _finishSplit;
    // One entry per item of the choice: a finish, or null for the item that says how the copies are split.
    private string?[] _finishChoices = Array.Empty<string?>();

    private Control BuildFinishChoice()
    {
        // Hidden while it shows nothing, so the inspector column keeps no gap for it.
        var box = FrontendStyle.Column(4); box.Name = "InspectorFinishBox"; box.Visible = false;
        var row = FrontendStyle.Row(8); row.Name = "InspectorFinishRow"; row.Visible = false;
        var label = FrontendStyle.Text("deck_finish.label", 14, FrontendStyle.Sage);
        var choice = FrontendStyle.Choice("InspectorFinish");
        choice.CustomMinimumSize = new Vector2(0, 34);
        choice.AddThemeFontSizeOverride("font_size", 15);
        choice.TooltipText = "deck_finish.help";
        choice.ItemSelected += index => ChooseFinish((int)index);
        row.AddChild(label); row.AddChild(choice);
        var split = FrontendStyle.Column(2); split.Name = "InspectorFinishSplit"; split.Visible = false;
        box.AddChild(row); box.AddChild(split);
        _finishBox = box; _finishLabel = label; _finishRow = row; _inspectFinish = choice; _finishSplit = split;
        return box;
    }

    /// <summary>Shows the choice for a printing the deck holds, with the finishes that printing exists in.</summary>
    private void RefreshFinishChoice()
    {
        if (_finishRow is null || _inspectFinish is null) return;
        var card = _catalogueInspectedDefinition;
        var offered = card is not null && _builder.CountOf(card.Id) > 0 ? _builder.FinishesOffered(card.Id) : Array.Empty<string>();
        if (_finishLabel is not null) _finishLabel.Text = VCardSource is null ? "deck_finish.label" : "vcard.version.label";
        _inspectFinish.TooltipText = VCardSource is null ? "deck_finish.help" : "vcard.version.help";
        _finishRow.Visible = offered.Count > 1 || (offered.Count == 1 && offered[0] != CardFinish.None);
        if (!_finishRow.Visible) { _finishChoices = Array.Empty<string?>(); RefreshFinishSplit(null, offered); return; }
        var copies = _builder.FinishCopies(card!.Id);
        // Copies of more than one finish: the first item says how they are split, and picking a finish gives it to all.
        var offeredChoices = offered.Select(finish => (string?)finish);
        _finishChoices = copies.Count > 1 ? offeredChoices.Prepend(null).ToArray() : offeredChoices.ToArray();
        _inspectFinish.Clear();
        foreach (var finish in _finishChoices)
            _inspectFinish.AddItem(finish is null ? UiLocalization.Text("deck_finish.mixed", SplitSummary(copies, card.Id)) : CopyName(finish, card.Id));
        _inspectFinish.Select(copies.Count > 1 ? 0 : Math.Max(0, Array.IndexOf(_finishChoices, _builder.FinishOf(card.Id))));
        // A question that is open (replace or close the deck) is modal; a choice that still arrives is refused below.
        _inspectFinish.Disabled = _finishChoices.Length < 2;
        RefreshFinishSplit(card, offered);
    }

    private string SplitSummary(IReadOnlyList<(string Finish, int Count)> copies, string cardId) =>
        string.Join(", ", copies.Select(copy => UiLocalization.Text("deck_finish.mixed_part", copy.Count, CopyName(copy.Finish, cardId))));

    /// <summary>
    /// One line per foil or etched finish of a printing that also exists as an ordinary copy, held in two copies or
    /// more: how many of its copies have that finish, and steps that move one copy to it or back to ordinary.
    /// </summary>
    private void RefreshFinishSplit(CardDefinition? card, IReadOnlyList<string> offered)
    {
        if (_finishSplit is null) return;
        foreach (var child in _finishSplit.GetChildren()) { _finishSplit.RemoveChild(child); child.QueueFree(); }
        var total = card is null ? 0 : _builder.CountOf(card.Id);
        _finishSplit.Visible = card is not null && total > 1 && offered.Contains(CardFinish.None) && offered.Count > 1;
        if (_finishBox is not null) _finishBox.Visible = _finishSplit.Visible || _finishRow?.Visible == true;
        if (!_finishSplit.Visible) return;
        var copies = _builder.FinishCopies(card!.Id);
        int Held(string finish) => copies.FirstOrDefault(copy => copy.Finish == finish).Count;
        foreach (var finish in offered.Where(finish => finish != CardFinish.None))
        {
            var line = FrontendStyle.Row(6); line.Name = "InspectorFinishSplit_" + finish;
            line.TooltipText = "deck_finish.split_help";
            var caption = FrontendStyle.Text(UiLocalization.Text("deck_finish.split", CopyName(finish, card.Id), Held(finish), total),
                14, FrontendStyle.Sage);
            caption.Name = "InspectorFinishCount_" + finish;
            caption.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
            caption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var less = DeckCardTile.StepButton("−", 26); less.Name = "InspectorFinishLess_" + finish;
            less.TooltipText = "deck_finish.split_help";
            less.Disabled = Held(finish) == 0;
            less.Pressed += () => MoveFinish(card.Id, finish, CardFinish.None, less);
            var more = DeckCardTile.StepButton("+", 26); more.Name = "InspectorFinishMore_" + finish;
            more.TooltipText = "deck_finish.split_help";
            more.Disabled = Held(CardFinish.None) == 0;
            more.Pressed += () => MoveFinish(card.Id, CardFinish.None, finish, more);
            line.AddChild(caption); line.AddChild(less); line.AddChild(more);
            _finishSplit.AddChild(line);
        }
    }

    /// <summary>The name of a finish as the choice, a row and a status say it: foil and etched, or a game's own version.</summary>
    internal static string FinishName(string finish) =>
        VCardHoloLooks.Name(finish, key => UiLocalization.Text(key)) is { Length: > 0 } version ? version :
        UiLocalization.Text(FinishKey(finish));

    /// <summary>The same for the shown deck: the ordinary copy of a card with versions says whether it has a foil.</summary>
    private string CopyName(string finish, string cardId) =>
        finish.Length == 0 && VCardSource is { } source
            ? UiLocalization.Text(TCGEngine.Games.VCard.VCardVersions.LookOfOrdinary(source.Card(cardId)) == TCGEngine.Games.VCard.VCardHoloLook.None ? "vcard.version.none" : "vcard.version.none_holo") :
        FinishName(finish);

    internal static string FinishKey(string finish) => finish switch
    {
        CardFinish.Foil => "deck_finish.foil",
        CardFinish.Etched => "deck_finish.etched",
        _ => "deck_finish.none",
    };

    private void ChooseFinish(int index)
    {
        if (!CanEditDeck() || _catalogueInspectedDefinition is not { } card || index < 0 || index >= _finishChoices.Length) return;
        // The item that says how the copies are split changes nothing.
        if (_finishChoices[index] is not { } finish) return;
        if (_builder.FinishOf(card.Id) == finish && _builder.FinishCopies(card.Id).Count < 2) return;
        var error = _builder.SetFinish(card.Id, finish);
        if (error is not null) { SetzeStatus(error, true); RefreshFinishChoice(); return; }
        NeuZeichnen();
        InspectCatalogue(card.Id);
        RefreshModernInspector();
        SetzeStatus(UiLocalization.Text("deck_finish.set", card.Name, CopyName(finish, card.Id)));
    }

    /// <summary>Moves one copy of the shown printing from one finish to the other; the number of copies stays.</summary>
    private void MoveFinish(string id, string from, string to, Button source)
    {
        if (!CanEditDeck() || !GodotObject.IsInstanceValid(source) || !source.IsVisibleInTree() || source.Disabled
            || _catalogueInspectedDefinition is not { } card || card.Id != id) return;
        var error = _builder.MoveFinish(id, from, to);
        if (error is not null) { SetzeStatus(error, true); RefreshFinishChoice(); return; }
        NeuZeichnen();
        InspectCatalogue(id);
        RefreshModernInspector();
        var finish = to == CardFinish.None ? from : to;
        var held = _builder.FinishCopies(id).FirstOrDefault(copy => copy.Finish == finish).Count;
        SetzeStatus(UiLocalization.Text("deck_finish.split_set", card.Name, held, _builder.CountOf(id), CopyName(finish, id)));
    }
}
