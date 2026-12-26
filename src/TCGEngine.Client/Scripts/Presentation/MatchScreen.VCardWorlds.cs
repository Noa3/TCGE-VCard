// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>The match screen's side of the Worlds' looks: the stage is told the view and whether it is a fresh start.</summary>
/// <remarks>
/// A view that starts over - joining, reconnecting, a replay seek (<c>_eventBaselinePending</c>) - shows the World's look
/// at once; every other view lets the stage play the change as an event. The stage reads the World's picture from the
/// same picture folder the cards use.
/// </remarks>
public partial class MatchScreen
{
    private void ApplyVCardWorld(PlayerView view)
    {
        if (_world.VCardStage is not { } stage) return;
        stage.PictureGame = _artworkGameId;
        stage.ApplyWorld(view, instant: _eventBaselinePending);
    }
}
