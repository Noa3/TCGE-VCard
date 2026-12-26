// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Client.Localization;
using TCGEngine.Client.Ui;
using TCGEngine.Server;

namespace TCGEngine.Client;

public partial class App
{
    private void ShowRoomClosureNotice(LobbyStateMessage message)
    {
        if (message.ClosedLobbyId is null) return;
        var key = message.CloseReason == LobbyStateMessage.ServerFaultCloseReason
            ? "lobby.closed.server_fault" : "lobby.closed.generic";
        _model.Apply(new ErrorMessage { Reason = UiLocalization.Text(key) });
        _lobbyScreen?.Notice(key, true);
        Zeile(UiLocalization.Text(key), ArenaTheme.Danger);
    }
}
