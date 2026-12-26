// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class DeckBuilderScreen
{
    private Button _catalogueFilterDisclosure = null!;
    private VBoxContainer _catalogueAdvancedFilters = null!;
    private bool _catalogueFilterVisibilityChosen;

    private void ApplyCatalogueFilterViewDefault(bool cardsMode)
    {
        if (_catalogueFilterVisibilityChosen) return;
        // A phone's list has room for a few names only: the filters start folded there too.
        var shown = !cardsMode && !DeviceUi.IsMobile;
        _catalogueAdvancedFilters.Visible = shown;
        _catalogueFilterDisclosure.SetPressedNoSignal(shown);
        RefreshCatalogueFilterDisclosure();
    }

    private void RefreshCatalogueFilterDisclosure()
    {
        if (_catalogueFilterDisclosure is null) return;
        // Count the advanced criteria, not the separately visible search field.
        // Child Visible flags retain game applicability even when this parent is folded.
        var filter = CurrentCatalogueFilter();
        var count = (string.IsNullOrWhiteSpace(filter.Type) ? 0 : 1)
            + (string.IsNullOrWhiteSpace(filter.Color) ? 0 : 1)
            + (string.IsNullOrWhiteSpace(filter.SetCode) ? 0 : 1)
            + (filter.MinimumValue.HasValue || filter.MaximumValue.HasValue ? 1 : 0)
            + (string.IsNullOrWhiteSpace(filter.Element) ? 0 : 1) + (filter.PowerLevel.HasValue ? 1 : 0)
            + (filter.SearchRulesText ? 1 : 0) + (filter.InDeckOnly ? 1 : 0)
            + (filter.Legality == DeckCatalogueLegality.Any ? 0 : 1)
            // Every printing listed is a setting of the folded part too, and one a refusal can send the player to.
            + (_printingsFilter is { ButtonPressed: true } ? 1 : 0);
        _catalogueFilterDisclosure.Text = UiLocalization.Text(_catalogueAdvancedFilters.Visible
            ? "deck_filters.hide_advanced" : "deck_filters.show_advanced", count);
        SyncChips();
    }
}
