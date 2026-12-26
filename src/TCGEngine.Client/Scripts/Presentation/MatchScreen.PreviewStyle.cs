// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    /// <summary>
    /// The large card display reads top to bottom as: the card, its name, its rules. Reading aids and
    /// credits are a quiet footer instead of lines the player has to skip on every hover.
    /// </summary>
    /// <remarks>
    /// Presentation only. Every node keeps its name, its text and its visibility rules; only type size,
    /// colour and the order inside the details column change, so nothing that reads or drives the
    /// preview has to know about it.
    /// </remarks>
    private void StylePreviewPanel()
    {
        MatchStyle.AddCard(_previewPanel, new Color(MatchStyle.Gold, .5f), 18, 14);
        var details = _previewPanel.GetNode<VBoxContainer>("Content/Details");
        details.AddThemeConstantOverride("separation", 6);
        var heading = details.GetNode<Label>("Heading");
        heading.AddThemeFontSizeOverride("font_size", 24);
        heading.AddThemeColorOverride("font_color", MatchStyle.Text);
        // A foil or etched copy says so under its name: the foil look is kept quiet for readability, and it is off
        // where the player turned foil effects off.
        var finish = details.GetNode<Label>("FinishNotice");
        finish.AddThemeFontSizeOverride("font_size", 14);
        finish.AddThemeColorOverride("font_color", MatchStyle.Gold);
        var rules = details.GetNode<Label>("Scroll/Text");
        rules.AddThemeColorOverride("font_color", MatchStyle.Text);
        rules.AddThemeConstantOverride("line_spacing", 4);
        details.GetNode<Label>("TextSizeStatus").AddThemeColorOverride("font_color", MatchStyle.Danger);
        foreach (var name in new[] { "Pin", "CompactReading" })
        {
            var toggle = details.GetNode<CheckButton>(name);
            toggle.AddThemeFontSizeOverride("font_size", 13);
            toggle.AddThemeColorOverride("font_color", MatchStyle.Muted);
            toggle.AddThemeColorOverride("font_focus_color", MatchStyle.Text);
            toggle.AddThemeColorOverride("font_hover_color", MatchStyle.Text);
            toggle.AddThemeColorOverride("font_pressed_color", MatchStyle.Mint);
            toggle.AddThemeColorOverride("font_hover_pressed_color", MatchStyle.Mint);
        }
        // Last in the column: below the rules text, where they inform without interrupting.
        foreach (var name in new[] { "ArtworkNotice", "AltHint" })
        {
            var note = details.GetNode<Label>(name);
            note.AddThemeFontSizeOverride("font_size", 12);
            note.AddThemeColorOverride("font_color", MatchStyle.Muted);
            details.MoveChild(note, -1);
        }
    }
}
