// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Server;

/// <summary>
/// The lobby fields that only some games carry, read the same way in every edition.
/// </summary>
internal static class LobbyViewFields
{
    /// <summary>True when every seat plays a deck led by a leader card named in its header.</summary>
    public static bool LeaderCardRoom(this LobbyView view) =>
        false;
}
