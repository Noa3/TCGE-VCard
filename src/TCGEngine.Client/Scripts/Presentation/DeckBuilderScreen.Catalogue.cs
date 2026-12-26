// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class DeckBuilderScreen
{
    private OptionButton _typeFilter = null!, _colorFilter = null!, _setFilter = null!, _valueFilter = null!;
    private CheckBox _rulesFilter = null!, _inDeckFilter = null!;
    private Label _resultCount = null!, _statistics = null!;
    private bool _resettingFilters;

    private Control BuildCatalogueFilters()
    {
        var column = FrontendStyle.Column(6);
        _catalogueFilterDisclosure = MatchStyle.Button("");
        _catalogueFilterDisclosure.Name = "CatalogueFilterDisclosure";
        _catalogueFilterDisclosure.ToggleMode = true;
        _catalogueFilterDisclosure.SetPressedNoSignal(true);
        _catalogueFilterDisclosure.AddThemeFontSizeOverride("font_size", 14);
        column.AddChild(_catalogueFilterDisclosure);
        _catalogueAdvancedFilters = FrontendStyle.Column(6);
        _catalogueAdvancedFilters.Name = "CatalogueAdvancedFilters";
        column.AddChild(_catalogueAdvancedFilters);
        _catalogueFilterDisclosure.Toggled += visible =>
        {
            if (!CanAcceptDeckFileCallback()) return;
            _catalogueFilterVisibilityChosen = true;
            _catalogueAdvancedFilters.Visible = visible;
            RefreshCatalogueFilterDisclosure();
        };
        var grid = new GridContainer { Columns = 2 };
        _catalogueAdvancedFilters.AddChild(grid);
        _typeFilter = FrontendStyle.Choice("CatalogueType");
        _colorFilter = FrontendStyle.Choice("CatalogueColor");
        _setFilter = FrontendStyle.Choice("CatalogueSet");
        _valueFilter = FrontendStyle.Choice("CatalogueValue");
        foreach (var option in new[] { _typeFilter, _colorFilter, _setFilter, _valueFilter })
        {
            option.CustomMinimumSize = new Vector2(150, 34);
            grid.AddChild(option);
            option.ItemSelected += _ => { if (!_resettingFilters) SucheZeichnen(); };
        }
        BuildVCardFilters(grid);
        var toggles = new HFlowContainer(); _catalogueAdvancedFilters.AddChild(toggles);
        _rulesFilter = new CheckBox { Name = "CatalogueRulesText", Text = "deck_filters.rules", TooltipText = "deck_filters.rules_help" };
        _inDeckFilter = new CheckBox { Name = "CatalogueInDeck", Text = "deck_filters.in_deck" };
        toggles.AddChild(_rulesFilter); toggles.AddChild(_inDeckFilter);
        _rulesFilter.Toggled += _ => { if (!_resettingFilters) SucheZeichnen(); };
        _inDeckFilter.Toggled += _ => { if (!_resettingFilters) SucheZeichnen(); };
        var reset = MatchStyle.Button("deck_filters.reset"); reset.Name = "ResetCatalogueFilters";
        reset.AddThemeFontSizeOverride("font_size", 14);
        reset.Pressed += () => { ResetCatalogueFilters(); SucheZeichnen(); };
        toggles.AddChild(reset);
        _resultCount = FrontendStyle.Text("", 14, MatchStyle.Muted, true);
        _resultCount.Name = "CatalogueCount"; column.AddChild(_resultCount);
        ResetCatalogueFilters();
        _catalogueFiltersLanguageReady = true;
        RefreshCatalogueFiltersLanguage();
        return column;
    }

    private static void AddFilterOption(OptionButton option, string label, string value)
    { option.AddItem(label); option.SetItemMetadata(option.ItemCount - 1, value); }

    private void ResetCatalogueFilters()
    {
        _resettingFilters = true;
        _suche.Text = "";
        _typeFilter.Clear(); AddFilterOption(_typeFilter, UiLocalization.Text("deck_filters.any_type"), "");
        foreach (var type in _source.All.SelectMany(c => c.Types).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(t => t, StringComparer.OrdinalIgnoreCase))
            AddFilterOption(_typeFilter, type, type);
        _colorFilter.Clear(); AddFilterOption(_colorFilter, UiLocalization.Text("deck_filters.any_color"), "");
        foreach (var (key, value) in CatalogueColors)
            AddFilterOption(_colorFilter, UiLocalization.Text(key), value);
        _setFilter.Clear(); AddFilterOption(_setFilter, UiLocalization.Text("deck_filters.any_set"), "");
        foreach (var set in _source.All.Select(c => c.SetCode).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s, StringComparer.OrdinalIgnoreCase))
            AddFilterOption(_setFilter, set!, set!);
        // The value filter stays hidden; its entries keep the indices the filter reads.
        _valueFilter.Clear(); _valueFilter.AddItem("–");
        for (var i = 0; i <= 7; i++) _valueFilter.AddItem(i == 7 ? "7+" : i.ToString());
        foreach (var filter in new[] { _typeFilter, _colorFilter, _setFilter, _valueFilter }) filter.Select(0);
        _rulesFilter.SetPressedNoSignal(false); _inDeckFilter.SetPressedNoSignal(false);
        _printingsFilter?.SetPressedNoSignal(false);
        _legalityFilter?.Select(0);
        var colours = false;
        _colorFilter.Visible = colours; _valueFilter.Visible = colours;
        _setFilter.Visible = _setFilter.ItemCount > 1;
        ResetVCardFilters();
        _resettingFilters = false;
        RebuildChips();
    }

    private DeckCatalogueFilter CurrentCatalogueFilter() => DuelFilters(new()
    {
        Text = _suche.Text,
        Type = _typeFilter.GetSelectedMetadata().AsString(),
        Color = _colorFilter.Visible ? _colorFilter.GetSelectedMetadata().AsString() : "",
        SetCode = _setFilter.GetSelectedMetadata().AsString(),
        MinimumValue = _valueFilter.Visible && _valueFilter.Selected > 0 ? _valueFilter.Selected - 1 : null,
        MaximumValue = _valueFilter.Visible && _valueFilter.Selected is > 0 and < 8 ? _valueFilter.Selected - 1 : null,
        Element = CurrentElementFilter(),
        PowerLevel = CurrentPowerLevelFilter(),
        InDeckOnly = _inDeckFilter.ButtonPressed,
        SearchRulesText = _rulesFilter.ButtonPressed,
        // A name that stands for several cards (one game prints those) is listed card by card, so every card is listed on its own.
        OnePerName = Modern && _printingsFilter is { ButtonPressed: false } && VCardSource is null,
        Legality = CurrentLegality(),
    });

    private void UpdateDeckStatistics()
    {
        var stats = DeckCatalogueQuery.Summarize(_source, _builder);
        UpdateManaCurve(stats);
        var text = UiLocalization.Text("deck_workshop.statistics_summary", stats.TotalCards, stats.UniqueCards);
        text += string.Join(" · ", stats.Types.OrderByDescending(p => p.Value).Take(5).Select(p => $"{p.Key}: {p.Value}"));
        _statistics.Text = text;
        _statistics.TooltipText = string.Join(" · ", stats.Types.Select(p => $"{p.Key}: {p.Value}"));
    }

    /// <summary>The game's own filters on top of the shared ones (a monster's Attribute, Type, Level, ATK, DEF).</summary>
    private DeckCatalogueFilter DuelFilters(DeckCatalogueFilter filter)
    {
        return filter;
    }
}
