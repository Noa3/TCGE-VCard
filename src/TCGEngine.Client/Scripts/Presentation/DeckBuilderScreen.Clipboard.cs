// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Server;

namespace TCGEngine.Client.Presentation;

public partial class DeckBuilderScreen
{
    /// <summary>Read only on the player's explicit import action, never during polling or startup.</summary>
    public Func<string> ClipboardTextReader { get; set; } = DisplayServer.ClipboardGet;

    private Button BuildClipboardImportButton()
    {
        var button = MatchStyle.Button("deck_clipboard.import");
        button.Name = "DeckPasteClipboard";
        UiActionGlyphs.Apply(button, UiActionGlyph.Import);
        button.TooltipText = "deck_clipboard.help";
        button.Pressed += ImportClipboardDeck;
        return button;
    }

    private void ImportClipboardDeck()
    {
        if (!CanAcceptDeckFileCallback() || _closeConfirmation is not null || _loadConfirmation is not null) return;
        string text;
        try { text = ClipboardTextReader(); }
        catch (Exception)
        {
            // Clipboard-provider diagnostics may themselves contain private clipboard data.
            SetzeStatus(UiLocalization.Text("deck_clipboard.read_failed"), true);
            return;
        }
        if (string.IsNullOrWhiteSpace(text))
        {
            SetzeStatus(UiLocalization.Text("deck_clipboard.empty"), true);
            return;
        }
        if (text.Length > UserDeckStore.MaxDeckChars)
        {
            SetzeStatus(UiLocalization.Text("deck_clipboard.too_large", UserDeckStore.MaxDeckChars), true);
            return;
        }
        // A newer explicit input wins over an older background disk read.
        _deckFileLoad?.Cancel();
        LoadDeckCandidate(text, UiLocalization.Text("deck_clipboard.source"), markAsSaved: false, otherTools: Modern);
    }
}
