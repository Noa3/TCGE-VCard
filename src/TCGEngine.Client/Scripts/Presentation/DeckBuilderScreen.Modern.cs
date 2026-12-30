// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The workshop as a player gets it: the catalogue as the wide area, the deck as a grouped list beside it, one
/// inspected card with its actions, and a status that stays in view.
/// </summary>
/// <remarks>
/// <para>
/// <b>The same controls, placed differently.</b> Every control the earlier arrangement has is built by the same
/// builder methods and keeps its name, its signals and its behaviour; this file only decides where it stands
/// and adds what was missing: tiles, grouped deck rows, quick filters and the status. The earlier arrangement
/// of three equal columns stays the default of the class, because the check scenes construct the screen
/// directly and verify that arrangement.
/// </para>
/// <para>
/// <b>Nothing here decides legality.</b> Counts, limits and the status are read from the deck builder and the
/// deck source the earlier arrangement uses; an edit is the builder's <c>Add</c> or <c>Remove</c> and its answer
/// is shown as it comes.
/// </para>
/// </remarks>
public partial class DeckBuilderScreen
{
    /// <summary>
    /// The arrangement for players. Off by default: check scenes construct the screen directly and drive the
    /// three equal columns.
    /// </summary>
    public bool Modern { get; init; }

    private Control? _workshopLayout, _workshopHeading;
    private PanelContainer? _statusPill;
    private Label? _statusCount, _statusState, _deckCount, _inspectorCount;
    private Button? _inspectAdd, _inspectRemove;
    private HFlowContainer? _chipFlow;
    private HBoxContainer? _colorChips;
    private CheckBox? _printingsFilter;
    private readonly List<(Button Chip, OptionButton Filter, string Value)> _chips = new();
    private Button[] _viewButtons = Array.Empty<Button>();
    private bool _syncingChips, _modernAssets;
    private IDeckSource? _limitSource;
    private readonly Dictionary<string, int?> _limits = new(StringComparer.Ordinal);

    private void BuildModernLayout()
    {
        ManaSymbolAssets.Acquire(); _modernAssets = true;
        var content = FrontendStyle.Column(10); AddChild(content);
        var header = BuildWorkshopHeader();
        var catalogue = (VBoxContainer)BauKarteLinks();
        var deck = (VBoxContainer)BauRechteSpalte();
        var inspector = (VBoxContainer)BuildCataloguePreview();
        var footer = (HFlowContainer)BauFussleiste();
        ArrangeHeader();
        content.AddChild(header);
        var body = FrontendStyle.Row(10); body.SizeFlagsVertical = SizeFlags.ExpandFill; content.AddChild(body);
        var cards = ModernSection(ArrangeCatalogue(catalogue), 1.85f); cards.AddChild(CatalogueDropZone()); body.AddChild(cards);
        var held = ModernSection(ArrangeDeck(deck), 1f); held.AddChild(DeckDropZone()); body.AddChild(held);
        body.AddChild(ModernSection(ArrangeInspector(inspector), 0));
        var bar = FrontendStyle.Surface(8); bar.AddChild(ArrangeFooter(footer)); content.AddChild(bar);
        content.AddChild(BuildRoomUploadFeedback());
    }

    private static PanelContainer ModernSection(Control column, float ratio)
    {
        var section = FrontendStyle.Surface(12);
        if (ratio > 0) { section.SizeFlagsHorizontal = SizeFlags.ExpandFill; section.SizeFlagsStretchRatio = ratio; }
        section.AddChild(column);
        return section;
    }

    // ---------------------------------------------------------------- placing

    private void ArrangeHeader()
    {
        // The format stands in its selector; the title only names the place.
        _workshopTitle.Text = UiLocalization.Text("deck_workshop.title_short");
        _workshopTitle.AddThemeFontSizeOverride("font_size", 22);
        _workshopTitle.AutowrapMode = TextServer.AutowrapMode.Off;
        // The explanation stays one hover away instead of standing above every deck.
        _workshopHint.Visible = false;
        _workshopTitle.TooltipText = OneRuleSet ? "deck_workshop.hint_one_deck" : "deck_workshop.hint";
        _workshopTitle.MouseFilter = MouseFilterEnum.Stop;
        _workshopHeading!.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;

        _name.GetParent().RemoveChild(_name);
        _name.Name = "DeckNameField";
        _name.CustomMinimumSize = new Vector2(240, 42);
        _name.AddThemeFontSizeOverride("font_size", 18);
        var name = FrontendStyle.Field("deck_workshop.deck_name", _name);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _workshopLayout!.AddChild(name); _workshopLayout.MoveChild(name, 1);

        // The list a draft is built by stands with the game and the format it narrows.
        if (ListsOffered)
        {
            _gameChoice.CustomMinimumSize = new Vector2(160, 42);
            _formatChoice.CustomMinimumSize = new Vector2(300, 42);
            _formatChoice.GetParent().GetParent().AddChild(BuildListField());
        }

        _statusPill = new PanelContainer { Name = "DeckStatus", CustomMinimumSize = new Vector2(200, 0), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        FrontendStyle.SkinPill(_statusPill, MatchStyle.Muted);
        var lines = FrontendStyle.Column(0); _statusPill.AddChild(lines);
        _statusCount = FrontendStyle.Heading("", 20); _statusCount.Name = "DeckStatusCount";
        _statusCount.AutoTranslateMode = AutoTranslateModeEnum.Disabled; lines.AddChild(_statusCount);
        _statusState = FrontendStyle.Text("", 14, MatchStyle.Muted); _statusState.Name = "DeckStatusState";
        _statusState.AutoTranslateMode = AutoTranslateModeEnum.Disabled; lines.AddChild(_statusState);
        _workshopLayout.AddChild(_statusPill);
    }

    private Control ArrangeCatalogue(VBoxContainer column)
    {
        column.AddThemeConstantOverride("separation", 8);
        column.GetChild<Control>(0).Visible = false;        // the heading; the search field says what it is
        // Search, the colours and the door to the full filters share the first line.
        var top = FrontendStyle.Row(8);
        var index = _suche.GetIndex();
        column.RemoveChild(_suche); top.AddChild(_suche);
        _suche.SizeFlagsHorizontal = SizeFlags.ExpandFill; _suche.CustomMinimumSize = new Vector2(160, 40);
        _colorChips = FrontendStyle.Row(4); _colorChips.Name = "CatalogueColorChips"; top.AddChild(_colorChips);
        var filters = (Control)_catalogueFilterDisclosure.GetParent();
        filters.RemoveChild(_catalogueFilterDisclosure);
        _catalogueFilterDisclosure.CustomMinimumSize = new Vector2(0, 40);
        top.AddChild(_catalogueFilterDisclosure);
        column.AddChild(top); column.MoveChild(top, index);
        var chips = BuildChips(); column.AddChild(chips); column.MoveChild(chips, index + 1);
        _catalogueViewMode.Visible = false;
        // The quick filters carry the common cases, so the full set starts folded.
        _catalogueFilterVisibilityChosen = true;
        _catalogueAdvancedFilters.Visible = false;
        _catalogueFilterDisclosure.SetPressedNoSignal(false);
        // One entry per card name is what a player looks for; every printing is one tick away.
        _printingsFilter = new CheckBox { Name = "CataloguePrintings", Text = "deck_workshop.printings", TooltipText = "deck_workshop.printings_help" };
        _printingsFilter.Visible = VCardSource is null;
        var toggles = _rulesFilter.GetParent();
        toggles.AddChild(_printingsFilter); toggles.MoveChild(_printingsFilter, _inDeckFilter.GetIndex() + 1);
        _printingsFilter.Toggled += _ => { if (!_resettingFilters) SucheZeichnen(); };
        // What the format and the list in force accept narrows the catalogue like any other property of a card.
        _typeFilter.GetParent().AddChild(BuildLegalityFilter());
        // The count of matches and the choice of how to show them share one line above the results.
        var caption = FrontendStyle.Row(8);
        filters.RemoveChild(_resultCount); caption.AddChild(_resultCount);
        _resultCount.SizeFlagsHorizontal = SizeFlags.ExpandFill; _resultCount.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        caption.AddChild(BuildViewSwitch());
        column.AddChild(caption); column.MoveChild(caption, filters.GetIndex() + 1);
        var tiles = BuildCatalogueTiles(); column.AddChild(tiles); column.MoveChild(tiles, _treffer.GetIndex());
        // Adding and removing happen on the tiles, the rows and the inspected card.
        var classicSteps = _addDeckCard.GetParent();
        column.RemoveChild(classicSteps); classicSteps.Free();
        // The alphabet stands beside whichever of the three views is shown.
        var list = FrontendStyle.Row(6); list.Name = "CatalogueList"; list.SizeFlagsVertical = SizeFlags.ExpandFill;
        var views = FrontendStyle.Column(0); views.SizeFlagsHorizontal = SizeFlags.ExpandFill; list.AddChild(views);
        foreach (var view in new Control[] { tiles, _treffer, _catalogueGallery }) { column.RemoveChild(view); views.AddChild(view); }
        _letterRail = new LetterRail { Name = "CatalogueLetters" }; _letterRail.Chosen += ReachLetter; list.AddChild(_letterRail);
        CarryNames();
        _treffer.GetVScrollBar().ValueChanged += _ => { if (_treffer.Visible) SyncLetterRail(); };
        column.AddChild(list);
        return column;
    }

    private Control ArrangeDeck(VBoxContainer column)
    {
        column.AddThemeConstantOverride("separation", 8);
        column.CustomMinimumSize = new Vector2(380, 0);
        var heading = column.GetChild<Label>(0);
        var head = FrontendStyle.Row(8);
        column.RemoveChild(heading); head.AddChild(heading);
        heading.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _deckCount = FrontendStyle.Text("", 14, FrontendStyle.Sage); _deckCount.Name = "DeckPiles";
        // A deck of many elements has a long summary. It is cut rather than pushing the columns off the screen.
        _deckCount.SizeFlagsHorizontal = SizeFlags.ExpandFill; _deckCount.HorizontalAlignment = HorizontalAlignment.Right;
        _deckCount.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _deckCount.AutoTranslateMode = AutoTranslateModeEnum.Disabled; head.AddChild(_deckCount);
        column.AddChild(head); column.MoveChild(head, 0);
        var rows = BuildDeckRows(); column.AddChild(rows); column.MoveChild(rows, _deck.GetIndex());
        // The plain list stays the selection the earlier controls read; the rows are what is shown.
        _deck.Visible = false;
        // The list is what the column is for. The target moves into the status, the summary into the heading,
        // and the curve keeps its buckets at half the height.
        _formatRules.Visible = false;
        _statistics.Visible = false;
        foreach (var bar in _manaCurveBars) bar.CustomMinimumSize = new Vector2(22, 24);
        return column;
    }

    private Control ArrangeInspector(VBoxContainer column)
    {
        column.AddThemeConstantOverride("separation", 8);
        column.GetChild<Control>(0).Visible = false;        // the heading; the card says what the column is
        _inspectorCount = FrontendStyle.Text("", 14, FrontendStyle.Sage, true); _inspectorCount.Name = "InspectorCount";
        _inspectorCount.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        var actions = FrontendStyle.Row(8);
        _inspectAdd = FrontendStyle.Action("deck_workshop.inspect.add", primary: true); _inspectAdd.Name = "InspectorAdd";
        _inspectRemove = FrontendStyle.Action("deck_workshop.inspect.remove"); _inspectRemove.Name = "InspectorRemove";
        foreach (var action in new[] { _inspectAdd, _inspectRemove })
        {
            action.SizeFlagsHorizontal = SizeFlags.ExpandFill; action.CustomMinimumSize = new Vector2(0, 38);
            action.AddThemeFontSizeOverride("font_size", 15); actions.AddChild(action);
        }
        var add = _inspectAdd; var remove = _inspectRemove;
        add.Pressed += () => { if (CanUseWorkshopFileButton(add) && _catalogueInspectedDefinition is { } card) AddCard(card.Id); };
        remove.Pressed += () => { if (CanUseWorkshopFileButton(remove) && _catalogueInspectedDefinition is { } card) RemoveCard(card.Id); };
        column.AddChild(_inspectorCount); column.MoveChild(_inspectorCount, 2);
        column.AddChild(actions); column.MoveChild(actions, 4);
        var side = BuildInspectorSide(); column.AddChild(side); column.MoveChild(side, 5);
        var finish = BuildFinishChoice(); column.AddChild(finish); column.MoveChild(finish, 6);
        var level = BuildInspectorLevel(); column.AddChild(level); column.MoveChild(level, 7);
        var view = BuildCardViewButton(); column.AddChild(view); column.MoveChild(view, 2);
        return column;
    }

    // ---------------------------------------------------------------- view switch and quick filters

    private Control BuildViewSwitch()
    {
        var row = FrontendStyle.Row(0); row.Name = "CatalogueViewSwitch";
        var keys = new[] { "deck_workshop.view.tiles", "deck_workshop.view.cards", "deck_workshop.view.names" };
        _viewButtons = new Button[keys.Length];
        for (var i = 0; i < keys.Length; i++)
        {
            var view = i;
            var button = _viewButtons[i] = FrontendStyle.Chip(keys[i]);
            button.Name = "CatalogueView" + i; button.CustomMinimumSize = new Vector2(0, 30);
            button.TooltipText = "deck_workshop.view.help";
            button.Pressed += () => ChooseCatalogueView(view);
            row.AddChild(button);
        }
        return row;
    }

    /// <summary>0 = tiles, 1 = complete cards, 2 = names.</summary>
    private void ChooseCatalogueView(int view)
    {
        if (!CanAcceptDeckFileCallback()) return;
        if (_searchDue != 0) SucheZeichnen();
        var at = FirstCardInSight;
        _tilesChosen = view == 0;
        var mode = view == 1 ? 1 : 0;
        if (_catalogueViewMode.Selected != mode) _catalogueViewMode.Select(mode);
        if (mode == 1 && _treffer.GetSelectedItems() is { Length: > 0 } selected)
            _cataloguePage = selected[0] / CatalogueCardsPerPage;
        else if (mode == 1) _cataloguePage = at / CatalogueCardsPerPage;
        RefreshCatalogueGallery();
        if (mode == 0) ReachWhenLaidOut(at);
    }

    private void SyncViewButtons(bool cardsMode)
    {
        var active = cardsMode ? 1 : _tilesChosen ? 0 : 2;
        for (var i = 0; i < _viewButtons.Length; i++) _viewButtons[i].SetPressedNoSignal(i == active);
    }

    private Control BuildChips()
    {
        _chipFlow = new HFlowContainer { Name = "CatalogueChips" };
        _chipFlow.AddThemeConstantOverride("h_separation", 6);
        _chipFlow.AddThemeConstantOverride("v_separation", 6);
        RebuildChips();
        return _chipFlow;
    }

    /// <summary>
    /// One chip per common value of the type and colour filters of the current game. A chip only sets the
    /// filter the full set shows, so both always say the same.
    /// </summary>
    private void RebuildChips()
    {
        if (_chipFlow is null || _colorChips is null) return;
        foreach (var (chip, _, _) in _chips) { chip.GetParent().RemoveChild(chip); chip.QueueFree(); }
        _chips.Clear();
        var colours = false;
        _colorChips.Visible = colours;
        if (VCardSource is not null) { AddVCardChips(); SyncChips(); return; }
        // A type that heads a section of the deck list is called what that section is called.
        var types =
            Array.Empty<(string, string)>();
        foreach (var (type, section) in types)
            AddChip(_typeFilter, type, null, section.Length == 0 ? CardTypeWords.Word(ArtworkGameId, type) : UiLocalization.Text(DeckSections.TitleKey(section)));
        SyncChips();
    }

    private void AddChip(OptionButton filter, string value, Texture2D? icon, string? label = null)
    {
        var index = FilterIndex(filter, value);
        if (index < 0) return;
        var chip = FrontendStyle.Chip(icon is null ? label ?? filter.GetItemText(index) : "");
        chip.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        chip.Name = "Chip_" + value;
        if (icon is not null)
        {
            chip.Icon = icon; chip.ExpandIcon = true; chip.IconAlignment = HorizontalAlignment.Center;
            chip.CustomMinimumSize = new Vector2(38, 40); chip.TooltipText = filter.GetItemText(index);
        }
        chip.Toggled += on =>
        {
            if (_syncingChips || !CanAcceptDeckFileCallback()) return;
            var target = on ? FilterIndex(filter, value) : 0;
            if (target < 0) return;
            filter.Select(target);
            SucheZeichnen();
        };
        if (icon is null) _chipFlow!.AddChild(chip); else _colorChips!.AddChild(chip);
        _chips.Add((chip, filter, value));
    }

    private static int FilterIndex(OptionButton filter, string value)
    {
        for (var i = 0; i < filter.ItemCount; i++)
            if (string.Equals(filter.GetItemMetadata(i).AsString(), value, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    private void SyncChips()
    {
        if (_chips.Count == 0) return;
        _syncingChips = true;
        foreach (var (chip, filter, value) in _chips)
        {
            chip.SetPressedNoSignal(filter.Selected > 0
                && string.Equals(filter.GetSelectedMetadata().AsString(), value, StringComparison.OrdinalIgnoreCase));
            if (chip.Icon is not null) chip.TooltipText = filter.GetItemText(FilterIndex(filter, value));
        }
        _syncingChips = false;
    }

    // ---------------------------------------------------------------- edits

    private bool CanEditDeck() => CanAcceptDeckFileCallback() && _closeConfirmation is null && _loadConfirmation is null;

    /// <summary>
    /// With another deck, or the draft of another format, in the draft's place no card is shown any more. The
    /// buttons under the shown card act on that card, and it was picked while the draft that is gone was open.
    /// </summary>
    private void ForgetShownCard()
    {
        // The mark on a tile is the selection of the result list behind the tiles.
        if (Modern) _treffer.DeselectAll();
        InspectCatalogue(null);
    }

    /// <param name="finish">
    /// The finish of the row that asks, or null for the card itself: a copy added to a printing whose copies differ in
    /// finish takes the row's finish; otherwise it takes the finish all copies share.
    /// </param>
    private void AddCard(string id, string? finish = null)
    {
        if (!CanEditDeck()) return;
        var rowFinish = finish is not null && _builder.FinishCopies(id).Count > 1;
        var refusal = VCardAddRefusal(id) ?? RulesText(rowFinish ? _builder.Add(id, 1, finish!) : _builder.Add(id, 1));
        if (refusal is not null) { SetzeStatus(refusal, true); return; }
        NeuZeichnen();
    }

    /// <param name="finish">The finish of the row that asks, or null for the card itself: then an ordinary copy goes first.</param>
    private void RemoveCard(string id, string? finish = null)
    {
        if (!CanEditDeck() || _builder.CountOf(id) <= 0) return;
        if (finish is null) _builder.Remove(id, 1);
        else _builder.Remove(id, 1, finish);
        NeuZeichnen();
    }

    /// <summary>The most copies the current source accepts of a card; asked once per card and source.</summary>
    private int? LimitOf(CardDefinition card)
    {
        if (!ReferenceEquals(_limitSource, _source)) { _limitSource = _source; _limits.Clear(); }
        if (!_limits.TryGetValue(card.Id, out var limit))
            _limits[card.Id] = limit = DeckCardLimits.MaxCopies(_source, card);
        return limit;
    }

    private bool IsHeldBack(CardDefinition card) => DeckCardLimits.IsHeldBack(_source, LimitOf(card));

    // ---------------------------------------------------------------- status and inspected card

    /// <summary>Everything the arrangement shows beside the earlier controls, after the deck or the language changed.</summary>
    private void RefreshModern()
    {
        if (!Modern || !CanAcceptDeckFileCallback()) return;
        RefreshModernStatus();
        RefreshModernInspector();
        UpdateTileCounts();
        RefreshLibrarySave();
    }

    private void RefreshModernStatus()
    {
        if (_statusPill is null || _statusCount is null || _statusState is null) return;
        var rules = _source.Rules;
        // What the game sets aside at setup has a limit of its own; the target counts the cards it draws from.
        var size = _builder.DrawnSize.ToString(CultureInfo.InvariantCulture);
        _statusCount.Text = rules.MaximumSize is { } maximum
            ? maximum == rules.MinimumSize ? $"{size} / {maximum}" : $"{size} / {rules.MinimumSize}–{maximum}"
            : rules.MinimumSize > 0 ? $"{size} / {rules.MinimumSize}+" : size;
        var open = _displayedValidation?.Count ?? 0;
        _statusState.Text = open == 0 ? UiLocalization.Text("deck_workshop.status.ready")
            : UiLocalization.Text("deck_workshop.status.open", open);
        _statusState.AddThemeColorOverride("font_color", open == 0 ? MatchStyle.Mint : MatchStyle.Danger);
        FrontendStyle.SkinPill(_statusPill, open == 0 ? MatchStyle.Mint : MatchStyle.Danger);
        _statusPill.TooltipText = _formatRules.Text
            + (ActiveList is { } inForce ? "\n" + UiLocalization.Text("deck_lists.level.title", inForce.Name) : "")
            + "\n\n" + _legale.Text;
        if (_deckCount is null) return;
        if (VCardSource is not null) RefreshVCardSummary();
        else { _deckCount.Text = ""; _deckCount.TooltipText = ""; }
        _deckCount.MouseFilter = MouseFilterEnum.Stop;
    }

    /// <summary>The words this arrangement resolved itself, in the language that was just chosen.</summary>
    private void RefreshModernLanguage()
    {
        if (!Modern || !CanAcceptDeckFileCallback()) return;
        RebuildChips();
        foreach (var tile in _tiles) if (GodotObject.IsInstanceValid(tile)) tile.RefreshLanguage();
        RefreshDeckRows(_builder.CardNames());
        RefreshModern();
        SyncListChoice();
    }

    private void RefreshModernInspector()
    {
        if (_inspectorCount is null || _inspectAdd is null || _inspectRemove is null) return;
        RefreshInspectorSide();
        RefreshCardViewButton();
        if (_catalogueInspectedDefinition is not { } card)
        {
            _inspectorCount.Text = "";
            _inspectAdd.Disabled = _inspectRemove.Disabled = true;
            UpdateDeckRowSelection();
            RefreshListLevel();
            RefreshFinishChoice();
            return;
        }
        // Against the limit the copies of the name count; the remove button gives back this printing.
        var copies = _countedCopies(card);
        var limit = LimitOf(card);
        _inspectorCount.Text = limit == 0 ? NotAllowedText(card)
            : limit is { } cap ? UiLocalization.Text("deck_workshop.inspect.count_limit", copies, cap)
            : UiLocalization.Text("deck_workshop.inspect.count", copies);
        _inspectorCount.AddThemeColorOverride("font_color", IsHeldBack(card) ? MatchStyle.Danger : FrontendStyle.Sage);
        _inspectAdd.Disabled = limit is { } most && copies >= most;
        _inspectRemove.Disabled = _builder.CountOf(card.Id) <= 0;
        UpdateDeckRowSelection();
        RefreshListLevel();
        RefreshFinishChoice();
        // Taking the last copy out (or the first in) changes which copy the shown card stands for.
        if (Modern && _cataloguePreview.Card is { Finish: not null } shown && shown.Finish != ShownFinish(card))
            _cataloguePreview.SetCard(shown with { Finish = ShownFinish(card) });
    }

    private void ReleaseModernAssets()
    {
        if (!_modernAssets) return;
        _modernAssets = false;
        // No control may keep a glyph that the shared cache is about to dispose.
        foreach (var (chip, _, _) in _chips) chip.Icon = null;
        ManaSymbolAssets.Release();
    }

    public override void _EnterTree()
    {
        if (!Modern || _modernAssets || _chipFlow is null) return;
        ManaSymbolAssets.Acquire(); _modernAssets = true;
        RebuildChips();
    }
}
