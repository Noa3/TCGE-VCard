// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Client.Model;
using TCGEngine.Client.Ui;

namespace TCGEngine.Client;

public partial class App
{
    private long _deckOfferRefreshVersion;

    private async Task RefreshTimedOutImportOffersAsync()
    {
        var connection = _connection;
        var room = _model.Room;
        if (room.RequiresDeckAssignments)
        {
            await RequestPrivateDeckInventoryAsync(force: true);
            // Continue: the own server's private inventory carries ids, and the public detail endpoint
            // carries the cards the picture dialog needs. A bridged server has no private inventory
            // endpoint at all - its imported decks exist only in the details endpoint.
        }
    }
}
