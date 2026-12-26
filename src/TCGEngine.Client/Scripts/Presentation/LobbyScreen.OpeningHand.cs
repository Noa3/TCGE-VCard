// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class LobbyScreen
{
    private FrontendToggle _openingHandAssist = null!;

    /// <summary>
    /// Builds the switch and wires its visibility to the chosen game format. Called from
    /// <c>BuildForm</c> right after the mulligan field, which is the client's other "how the
    /// opening hand is dealt" control. The tooltip is set per game in
    /// <see cref="RefreshOpeningHandAssistChoice"/>, not here, because it differs by game.
    /// </summary>
    private void BuildOpeningHandAssistField(VBoxContainer fields)
    {
        _openingHandAssist = FrontendStyle.Toggle("CreateOpeningHandAssist", "lobby.opening_hand_assist.toggle");
        fields.AddChild(_openingHandAssist);
        _game.ItemSelected += _ => RefreshOpeningHandAssistChoice();
    }

    /// <summary>
    /// Shows the switch only for a game whose rules module reads it; hides it and
    /// forces it off for every other game, so an unrelated format can never submit it as true.
    /// The tooltip names what the switch does for the currently chosen game.
    /// </summary>
    private void RefreshOpeningHandAssistChoice()
    {
        if (_openingHandAssist is null) return;
        var format = SelectedId(_game);
        var supported = OpeningHandAssistPresentation.IsSupported(null, format);
        _openingHandAssist.Visible = supported;
        if (!supported) { _openingHandAssist.SetPressedNoSignal(false); _openingHandAssist.TooltipText = ""; return; }
        _openingHandAssist.TooltipText = UiLocalization.Text(OpeningHandAssistPresentation.HelpKey(null, format));
    }
}
