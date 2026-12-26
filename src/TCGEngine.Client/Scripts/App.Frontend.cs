// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Client.Presentation;
using TCGEngine.Server;

namespace TCGEngine.Client;

public partial class App
{
    private LoginScreen? _loginScreen;
    private LobbyScreen? _lobbyScreen;

    private async Task SendLobbyCommandAsync(ClientMessage command)
    {
        var screen=_lobbyScreen;
        try
        {
            if (_connection is null || !_connection.IsConnected) throw new InvalidOperationException(Localization.UiLocalization.Text("common.not_connected"));
            await _connection.SendAsync(command);
        }
        catch(Exception ex)
        { if (screen is not null && IsInstanceValid(screen) && screen.IsInsideTree()) screen.Reject(command.RequestId,ex.Message); }
    }

}
