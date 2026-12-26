// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Verification;

/// <summary>Readiness for the opt-in played-table camera fixture, not gameplay or bot policy.</summary>
public static class TablePresentationPreparation
{
    /// <summary>
    /// The exact commands (each priority pass counts) the played-table preparation may submit before it gives up: a bound
    /// that ends the native check's journey (the result check, with its 180 s deadline) and the managed fixtures
    /// that mirror it, not a rule of the game. It was 1,800 while the combat phase had no beginning-of-combat, damage-step and
    /// end-of-combat priority windows. CR 507.2, 510.3 and 511.1 add those windows to every combat phase - one pass per seat
    /// each - and measured over 3-6 seats x seeds 0-32 (132 starter tables) every table becomes ready at exactly the same
    /// turn as before but with 1.21-1.32 times the commands. 1,800 x 1.316 = 2,368, so 2,400 keeps the budget unchanged in
    /// turns: every one of the 132 tables keeps its verdict (131 ready within it, six seats/seed 7 still not).
    /// </summary>
    public const int CommandBudget = 2400;

    public static bool CanBegin(PlayerView? view, int seats, int activeSeats, int prioritySeats,
        int distinctDefenders, bool eliminationWindow)
    {
        if (view is null || seats is < 3 or > 6 || view.Players.Count != seats
            || view.Players.Select(player => player.Id).Distinct().Count() != seats
            || view.Players.Any(player => player.HasLost)
            || activeSeats != seats || prioritySeats != seats || distinctDefenders < 2
            || view.TurnNumber < seats * 2 + 1 || !eliminationWindow) return false;

        return MissingBattlefieldSeats(view).Count == 0;
    }

    public static IReadOnlyList<int> MissingBattlefieldSeats(PlayerView view)
    {
        // Remembered details alone do not establish a current, inspectable battlefield card.
        var revealed = view.Zones.Where(zone => zone.Zone.Kind == ZoneKind.Battlefield)
            .SelectMany(zone => zone.Cards).Where(card => card.Revealed).Select(card => card.Id).ToHashSet();
        var controllers = view.AllKnownCards.Where(card => revealed.Contains(card.Id))
            .Select(card => card.Controller).ToHashSet();
        return view.Players.Where(player => !controllers.Contains(player.Id)).Select(player => player.Id.Value).ToArray();
    }
}
