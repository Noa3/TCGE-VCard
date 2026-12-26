// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class DeckBuilderScreen
{
    private bool _catalogueFiltersLanguageReady;
    private int _catalogueMatchCount;
    private static readonly (string Key, string Value)[] CatalogueColors =
    [
        ("deck_filters.color.white", "W"), ("deck_filters.color.blue", "U"),
        ("deck_filters.color.black", "B"), ("deck_filters.color.red", "R"),
        ("deck_filters.color.green", "G"), ("deck_filters.color.colorless", "colorless"),
        ("deck_filters.color.multicolor", "multicolor"),
    ];

    private void RefreshCatalogueFiltersLanguage()
    {
        if (!_catalogueFiltersLanguageReady || !CanAcceptDeckFileCallback()) return;
        // Change labels only: selection indices and canonical option metadata remain untouched.
        _typeFilter.SetItemText(0, UiLocalization.Text("deck_filters.any_type"));
        _colorFilter.SetItemText(0, UiLocalization.Text("deck_filters.any_color"));
        _setFilter.SetItemText(0, UiLocalization.Text("deck_filters.any_set"));
        for (var i = 0; i < CatalogueColors.Length; i++)
            _colorFilter.SetItemText(i + 1, UiLocalization.Text(CatalogueColors[i].Key));
        _typeFilter.TooltipText = UiLocalization.Text("deck_filters.type_help");
        _setFilter.TooltipText = UiLocalization.Text("deck_filters.set_help");
        RefreshVCardFiltersLanguage();
        RefreshCatalogueResultCaption();
    }

    private void RefreshCatalogueResultCaption()
    {
        _resultCount.Text = _searchDue != 0 ? UiLocalization.Text("deck_filters.searching")
            : _catalogueMatchCount == 0
            ? UiLocalization.Text("deck_filters.results_empty")
            : _catalogueMatchCount > _catalogueCards.Count ? UiLocalization.Text("deck_filters.results_limited", _catalogueCards.Count)
            : UiLocalization.Text("deck_filters.results", _catalogueMatchCount);
        RefreshCatalogueFilterDisclosure();
        RefreshManaCurveFilterSelection();
    }
}
