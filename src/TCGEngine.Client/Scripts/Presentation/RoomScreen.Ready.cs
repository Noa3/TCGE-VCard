// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class RoomScreen
{
    private bool CanSetReadiness(bool ready) => Mine is { Connected: true } mine
        && (!ready || !_room.RequiresDeckAssignments || !string.IsNullOrWhiteSpace(mine.DeckId));

    private void RefreshReadyFeedback()
    {
        _ready.Text = Busy<TCGEngine.Server.SetReadyMessage>() ? "room.ready.pending"
            : Mine?.Ready == true ? "room.ready.withdraw" : "room.ready.confirm";
        _ready.TooltipText = Busy<TCGEngine.Server.StartMatchMessage>() ? "room.start.pending"
            : Busy<TCGEngine.Server.ChooseDeckMessage>() ? "room.ready.wait_for_deck"
            : Busy<TCGEngine.Server.SetReadyMessage>() ? "room.ready.wait_for_server"
            : Mine?.Ready == true ? "room.ready.withdraw_help"
            : !CanSetReadiness(true) && Mine is { Connected: true } ? "room.ready.choose_deck_first"
            : "room.ready.confirm_help";
    }
}
