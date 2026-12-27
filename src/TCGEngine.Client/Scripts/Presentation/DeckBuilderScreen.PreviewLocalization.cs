// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class DeckBuilderScreen
{
    private CardDefinition? _catalogueInspectedDefinition;
    private bool _catalogueSelectionStarted;
    private bool _cataloguePreviewLanguageReady;

    public override void _Notification(int what)
    {
        if (what == NotificationTranslationChanged && _workshopTitle is not null)
            CallDeferred(nameof(RefreshWorkshopLanguage));
        if (what == NotificationTranslationChanged && _cataloguePreviewLanguageReady)
            CallDeferred(nameof(RefreshCataloguePreviewLanguage));
        if (what == NotificationTranslationChanged && _deckStatisticsLanguageReady)
            CallDeferred(nameof(RefreshDeckStatisticsLanguage));
        if (what == NotificationTranslationChanged && _catalogueFiltersLanguageReady)
            CallDeferred(nameof(RefreshCatalogueFiltersLanguage));
        if (what == NotificationTranslationChanged && _displayedValidation is not null)
            CallDeferred(nameof(RefreshDeckValidationLanguage));
        if (what == NotificationTranslationChanged && Modern && _statusPill is not null)
            CallDeferred(nameof(RefreshModernLanguage));
    }

    private void RefreshCataloguePreviewLanguage()
    {
        if (!_cataloguePreviewLanguageReady || !CanAcceptDeckFileCallback()) return;
        RefreshModernInspector();
        // Translate presentation only: do not resolve/select a card again or rebuild its face.
        if (_catalogueInspectedDefinition is not { } definition)
        {
            _catalogueDetails.Text = UiLocalization.Text(_catalogueSelectionStarted
                ? "deck_catalogue.preview_empty" : "deck_catalogue.preview_help");
            return;
        }
        var lines = new List<string> { definition.Name, DeckSections.IsVCard(ArtworkGameId)
            ? VCardWorkshopText.TileLine(definition, (key, args) => UiLocalization.Text(key, args))
                + (VCardWorkshopText.Stats(definition) is { } level ? " · " + level : "")
            : CardTypeWords.Line(ArtworkGameId, definition.Types) };
        var unknown = UiLocalization.Text("deck_catalogue.printing_unknown");
        lines.Add(UiLocalization.Text("deck_catalogue.printing", string.IsNullOrEmpty(definition.SetCode) ? unknown : definition.SetCode,
            string.IsNullOrEmpty(definition.CollectorNumber) ? unknown : definition.CollectorNumber));
        _catalogueDetails.Text = string.Join('\n', lines) + "\n\n" + (DeckSections.IsVCard(ArtworkGameId) ? VCardCardText.Words(definition.OracleText, UiCatalogue.NormalizeLocale(TranslationServer.GetLocale()), UiLocalization.Text) : definition.OracleText);
    }
}
