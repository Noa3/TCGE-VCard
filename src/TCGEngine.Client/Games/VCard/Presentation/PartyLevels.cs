// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Reads from the views the screen receives how far the party has come: the only place where the match becomes a
/// <see cref="PartyLevel"/> and a <see cref="PartyCue"/>. The music itself is given nothing else.
/// </summary>
/// <remarks>
/// <para>
/// <b>Public facts only:</b> the phase, the points, the turns taken in this round and the result. No card, no hand, no
/// question and no offer is read, so nothing that one seat knows alone can be heard, and both seats hear the same level.
/// </para>
/// <para>
/// <b>Combat.</b> The rules resolve a combat inside the last Turn End of a round (7.1.0.1): the client receives the turn
/// before it and then its result, never a view in the middle. The build-up therefore belongs to the round's last turn,
/// from its Main Phase on, with every response window in it, and the view that brings the result releases it.
/// </para>
/// </remarks>
public static class PartyLevels
{
    private const string TurnsTakenKey = "vcard:turns-taken";

    /// <summary>The moment a view stands for. <paramref name="before"/> is null when nothing may be celebrated: the first view, a rejoin, a jump.</summary>
    public static PartyMoment Read(PlayerView? before, PlayerView view, int? pointsToWin, int? turnsPerRound) =>
        new(Level(view, pointsToWin, turnsPerRound), Cue(before, view));

    public static PartyLevel Level(PlayerView view, int? pointsToWin, int? turnsPerRound)
    {
        if (view.Outcome is not null) return PartyLevel.Finale;
        var best = view.Players.Where(player => player.ScoreIsPublic).Select(player => player.Score).DefaultIfEmpty(0).Max();
        // The second seat reveals after a full turn of the first: the party is running then and is not sent back to its warm-up.
        var opening = view.Phase == "Setup" || view.Phase == "Reveal" && !view.Players.Any(player => Taken(player) > 0);
        if (pointsToWin is > 1 && best >= pointsToWin - 1) return PartyLevel.MatchPoint;
        if (pointsToWin == 1 && best <= 0) return opening ? PartyLevel.Warmup : OnePointMatch(view, turnsPerRound);
        if (CombatIsNext(view, turnsPerRound)) return PartyLevel.Combat;
        return best > 0 ? PartyLevel.Show : opening ? PartyLevel.Warmup : PartyLevel.Groove;
    }

    /// <summary>
    /// A match for one point is at match point from its first turn, so the points cannot tell its beginning from its end. There
    /// the round's turns do: a third of it each for Groove, Show and MatchPoint, which then lasts through the deciding combat.
    /// </summary>
    private static PartyLevel OnePointMatch(PlayerView view, int? turnsPerRound)
    {
        if (turnsPerRound is not > 0 || view.Players.Count == 0) return PartyLevel.MatchPoint;
        var played = view.Players.Sum(Taken) / (float)(view.Players.Count * turnsPerRound.Value);
        return played < 1 / 3f ? PartyLevel.Groove : played < 2 / 3f ? PartyLevel.Show : PartyLevel.MatchPoint;
    }

    /// <summary>True in the last turn of a round, from its Main Phase until the combat has been decided.</summary>
    public static bool CombatIsNext(PlayerView view, int? turnsPerRound)
    {
        if (turnsPerRound is not > 0 || view.Outcome is not null || view.Phase is not ("Main" or "Turn End") || view.Players.Count < 2) return false;
        return view.Players.All(player => Taken(player) >= (player.Id == view.ActivePlayer ? turnsPerRound - 1 : turnsPerRound));
    }

    private static int Taken(PlayerViewEntry player) => player.Resources.TryGetValue(TurnsTakenKey, out var value) ? value : 0;

    /// <summary>What happened between two views of the same match; the end of the match outranks the point that decided it.</summary>
    public static PartyCue Cue(PlayerView? before, PlayerView view)
    {
        if (before is null || before.Outcome is not null || before.Viewer != view.Viewer
            || !before.Players.Select(player => player.Id).SequenceEqual(view.Players.Select(player => player.Id))) return PartyCue.None;
        var seated = view.Players.Any(player => player.Id == view.Viewer);
        if (view.Outcome is { } outcome)
            return outcome == MatchOutcome.Draw ? PartyCue.None : !seated || Won(view, outcome) ? PartyCue.Victory : PartyCue.Defeat;
        var risen = view.Players.Where(player => player.ScoreIsPublic && before.Players.First(old => old.Id == player.Id) is { ScoreIsPublic: true } old
            && player.Score > old.Score).Select(player => player.Id).ToArray();
        return risen.Length == 0 ? PartyCue.None : !seated || risen.Contains(view.Viewer) ? PartyCue.PointWon : PartyCue.PointLost;
    }

    /// <summary>The result names the first or the second seat (<see cref="MatchOutcome"/>); the seats are numbered in the order they sit.</summary>
    private static bool Won(PlayerView view, MatchOutcome outcome)
    {
        var seats = view.Players.Select(player => player.Id).OrderBy(id => id.Value).ToArray();
        var index = outcome == MatchOutcome.PlayerAWin ? 0 : 1;
        return index < seats.Length && seats[index] == view.Viewer;
    }
}
