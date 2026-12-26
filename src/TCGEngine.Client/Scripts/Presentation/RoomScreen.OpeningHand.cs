// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class RoomScreen
{
    private Label _openingHandAssist = null!;

    private void CreateOpeningHandAssistFeedback(VBoxContainer parent)
    {
        _openingHandAssist = Wrapped("", 16, Colors.White);
        _openingHandAssist.Name = "RoomOpeningHandAssist";
        _openingHandAssist.MouseFilter = MouseFilterEnum.Pass;
        parent.AddChild(_openingHandAssist);
    }

    /// <summary>
    /// The house-rule summary a joining player sees before readying up, the same way the mulligan
    /// summary works: visible only for a game whose rules module reads the option.
    /// </summary>
    private void RefreshOpeningHandAssistFeedback()
    {
        if (!IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion() || _openingHandAssist is null) return;
        _openingHandAssist.Visible = OpeningHandAssistPresentation.IsSupported(_room.GameId, _room.GameFormat);
        if (!_openingHandAssist.Visible)
        {
            _openingHandAssist.Text = ""; _openingHandAssist.TooltipText = ""; return;
        }
        _openingHandAssist.Text = UiLocalization.Text(_room.OpeningHandAssist
            ? "room.opening_hand_assist.summary_on" : "room.opening_hand_assist.summary_off");
        _openingHandAssist.TooltipText = UiLocalization.Text(OpeningHandAssistPresentation.HelpKey(_room.GameId, _room.GameFormat));
        _openingHandAssist.Modulate = _room.OpeningHandAssist ? MatchStyle.Gold : MatchStyle.Muted;
    }
}
