// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Server;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// What the create-table form asks, following the table sizes and format data the server offered: a game played by one
/// fixed number of people has no seating or seat count to choose, its formats read as match lengths where they take the
/// same decks, and the rarely changed options fold into one part.
/// </summary>
public partial class LobbyScreen
{
    private Button? _moreToggle;
    private VBoxContainer? _moreBox, _formFields;
    private bool _moreOpen, _compact;
    private (Control Node, Control Before)[] _foldable = [];

    /// <summary>A game's own words for a format read as a match length; empty keeps the format's name.</summary>
    partial void MatchLengthName(string format, ref string name);

    /// <summary>Notes where each rarely changed option stands now, to put it back when the form needs it in place again.</summary>
    private void RememberFoldableOptions(VBoxContainer fields)
    {
        _formFields = fields;
        Control[] nodes = [_openingHandAssist, _clockRow, _private, _passwordField];
        _foldable = nodes.Select(node => (node, fields.GetChild<Control>(node.GetIndex() - 1))).ToArray();
    }

    private void SetCompact(bool compact)
    {
        if (_formFields is null || compact == _compact) return;
        _compact = compact;
        if (compact)
        {
            _moreBox ??= FrontendStyle.Column(12);
            _moreBox.Name = "CreateMoreOptionsBox";
            if (_moreToggle is null)
            {
                _moreToggle = FrontendStyle.Action("lobby.form.more_options"); _moreToggle.Name = "CreateMoreOptions";
                FrontendStyle.StyleQuiet(_moreToggle);
                _moreToggle.Pressed += () => { _moreOpen = !_moreOpen; RefreshMoreOptions(); };
            }
            var at = _foldable[0].Node.GetIndex();
            foreach (var (node, _) in _foldable) { node.GetParent().RemoveChild(node); _moreBox.AddChild(node); }
            _formFields.AddChild(_moreToggle); _formFields.MoveChild(_moreToggle, at);
            _formFields.AddChild(_moreBox); _formFields.MoveChild(_moreBox, at + 1);
        }
        else
        {
            if (_moreToggle is not null && _moreToggle.GetParent() == _formFields) _formFields.RemoveChild(_moreToggle);
            if (_moreBox is not null && _moreBox.GetParent() == _formFields) _formFields.RemoveChild(_moreBox);
            foreach (var (node, before) in _foldable)
            {
                node.GetParent()?.RemoveChild(node); _formFields.AddChild(node); _formFields.MoveChild(node, before.GetIndex() + 1);
            }
        }
        RefreshMoreOptions();
    }

    private void RefreshMoreOptions()
    {
        if (_moreBox is null || _moreToggle is null) return;
        _moreBox.Visible = _moreOpen;
        _moreToggle.Text = _moreOpen ? "lobby.form.fewer_options" : "lobby.form.more_options";
    }

    /// <summary>Seating, seat count, format names and the deck door follow what the server offers for the chosen game.</summary>
    private void RefreshTableShape()
    {
        if (_gameField is null || _formFields is null || _model is null || _filter is null) return;
        var limits = TableShape.Of(_model.TableLimits, SelectedId(_game));
        var one = TableShape.OneArrangement(limits);
        _arrangementField.Visible = _seatsField.Visible = !one;
        if (one)
        {
            SelectId(_format, TableShape.Seating(limits!));
            for (var i = 0; i < _seats.ItemCount; i++) if (_seats.GetItemMetadata(i).AsInt32() == limits!.MinPlayers) { _seats.Select(i); break; }
            _seatingNotice.Visible = false;
        }
        var lengths = DeckRulesKeys.AllShare(_formats);
        ((Label)_gameField.GetChild(0)).Text = lengths ? "lobby.form.length_label" : "lobby.form.game_format_label";
        RefreshFormatItems(lengths);
        // Where every format takes the same decks, the list of decks and formats has nothing to tell.
        _browseDecks.Visible = _decks.Visible = !lengths;
        _footerNote.Text = one ? "lobby.form.footer_note_short" : "lobby.form.footer_note";
        SetCompact(one);
    }

    private void RefreshFormatItems(bool lengths)
    {
        foreach (var choice in new[] { _game, _filter })
            for (var i = 0; i < choice.ItemCount; i++)
            {
                var id = choice.GetItemMetadata(i).AsString();
                if (id.Length == 0) { choice.SetItemText(i, UiLocalization.Text(lengths ? "lobby.format.all_lengths" : "lobby.format.all")); continue; }
                var name = "";
                if (lengths) MatchLengthName(id, ref name);
                choice.SetItemText(i, name.Length > 0 ? name : FrontendStyle.FormatName(id));
            }
        RefreshFormatTooltips();
    }
}
