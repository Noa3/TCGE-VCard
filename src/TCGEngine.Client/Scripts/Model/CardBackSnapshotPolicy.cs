// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Server;

namespace TCGEngine.Client.Model;

/// <summary>Client-side content identity checks before assets enter the model or native renderer.</summary>
internal static class CardBackSnapshotPolicy
{
    internal const int MaximumPlayers = 6;

    internal static bool IsValid(CardBackView? back) =>
        back is not null
        && back.Player.Value is >= 0 and < MaximumPlayers
        && back.Hash is { Length: 64 }
        && CardBackPixels.IsValid(back.Rgb)
        && string.Equals(back.Hash, CardBackPixels.Hash(back.Rgb), StringComparison.Ordinal);
}
