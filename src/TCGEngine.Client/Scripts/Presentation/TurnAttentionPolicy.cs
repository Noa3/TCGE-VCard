// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Only new own-turn, priority or own-decision edges request attention; snapshots never repeat it.</summary>
public static class TurnAttentionPolicy
{
    public static bool ShouldNotify(PlayerView? before, PlayerView now)
    {
        if (before is null || before.Viewer != now.Viewer || now.Outcome is not null
            || now.TurnNumber < before.TurnNumber || before.Outcome is not null
            || before.CardDamage?.Epoch != now.CardDamage?.Epoch
            || !now.Players.Any(p => p.Id == now.Viewer && !p.HasLost)) return false;
        var newTurn = OwnTurnBegins(before, now);
        var newDecision = now.PendingDecisions.Any(d => !before.PendingDecisions.Any(old => old.Id == d.Id));
        var newPriority = now.PriorityPlayer == now.Viewer && before.PriorityPlayer != now.Viewer;
        return newTurn || newDecision || newPriority;
    }

    /// <summary>The viewer's own turn begins with this view.</summary>
    public static bool OwnTurnBegins(PlayerView? before, PlayerView now) => before is not null && now.ActivePlayer == now.Viewer
        && (before.ActivePlayer != now.Viewer || before.TurnNumber != now.TurnNumber);
}
