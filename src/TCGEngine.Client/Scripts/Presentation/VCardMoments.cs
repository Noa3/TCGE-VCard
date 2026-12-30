// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>A VTuber that has just come onto a live stage, face up.</summary>
/// <param name="Near">On the viewer's stage.</param>
/// <param name="Owner">The seat's display name.</param>
/// <param name="Level">The Power Level the table shows for the card.</param>
public sealed record VCardEntrance(CardInstanceId Card, bool Near, string Name, string Owner, int Level, string? Element);

/// <summary>A round's combat, as it was decided: both Active VTubers with the Power Levels that were compared.</summary>
/// <param name="Near">The viewer's Active VTuber as the table showed it last.</param>
/// <param name="Far">The opponent's.</param>
/// <param name="Winner">+1 the viewer, -1 the opponent, 0 a complete tie.</param>
public sealed record VCardDuel(CardView Near, string NearOwner, CardView Far, string FarOwner, int Winner)
{
    public int NearLevel => Near.Power;
    public int FarLevel => Far.Power;

    /// <summary>The Active VTubers were level and the Backstage decided (7.3.1.1).</summary>
    public bool ByBackstage => NearLevel == FarLevel && Winner != 0;
}

/// <summary>The end of a match as the viewer sees it.</summary>
/// <param name="Winner">+1 the viewer, -1 the opponent, 0 a draw.</param>
/// <param name="ByCombat">A combat's point ended it; otherwise a concession, a lost connection or a timeout did.</param>
/// <param name="WinnerName">The winning seat's display name, empty after a draw.</param>
public sealed record VCardFinale(int Winner, bool ByCombat, string WinnerName);

/// <summary>
/// Reads out of the received views which moments of a match deserve a show: a VTuber's entrance and a combat.
/// </summary>
/// <remarks>
/// Pure (no Godot types). Only cards the table shows face up to the viewer are named, and only what the views say: the
/// combat is resolved inside the rules' Turn End, so its two Power Levels are those of the last view before it.
/// </remarks>
public static class VCardMoments
{
    /// <summary>
    /// The VTubers that enter with this view, the viewer's last: those that lay face down on a live stage and now lie face
    /// up, and in a match's first view those that lie there already, so nobody is met by a table where all has happened.
    /// </summary>
    public static IReadOnlyList<VCardEntrance> Entrances(PlayerView? before, PlayerView now)
    {
        if (now.Outcome is not null || before is null && now.TurnNumber > 1 || before is not null && before.Viewer != now.Viewer)
            return Array.Empty<VCardEntrance>();
        var hidden = before is null ? null : VCardStageCues.FaceDown(before);
        var entrances = new List<VCardEntrance>();
        foreach (var player in now.Players.OrderBy(player => player.Id == now.Viewer))
            if (Active(now, player.Id) is { } card && (hidden is null || hidden.ContainsKey(card.Id)))
                entrances.Add(new(card.Id, player.Id == now.Viewer, card.Name, player.DisplayName, card.Power, VCardElements.ElementOf(card)));
        return entrances;
    }

    /// <summary>The combat decided between two views, or null when there was none or a side had nobody to show.</summary>
    public static VCardDuel? Duel(PlayerView? before, PlayerView now)
    {
        var (near, far) = VCardStageCues.Combat(before, now);
        if (before is null || !near && !far) return null;
        var me = before.Players.FirstOrDefault(player => player.Id == before.Viewer);
        var them = before.Players.FirstOrDefault(player => player.Id != before.Viewer);
        if (me is null || them is null || Active(before, me.Id) is not { } mine || Active(before, them.Id) is not { } theirs) return null;
        var winner = near == far ? 0 : near ? 1 : -1;
        // Something inside the Turn End changed a level after the last view: no picture is better than one that says 9 beats 10.
        if (mine.Power != theirs.Power && Math.Sign(mine.Power - theirs.Power) != winner) return null;
        return new(mine, me.DisplayName, theirs, them.DisplayName, winner);
    }

    /// <summary>
    /// The sides that need only one more point to win, while the match runs: near the viewer, far the opponent. A format
    /// whose first point wins (goal 1) has no match point to tell: every point is the last one there.
    /// </summary>
    public static (bool Near, bool Far) MatchPoint(PlayerView view, int? goal)
    {
        if (goal is not > 1 || view.Outcome is not null and not MatchOutcome.InProgress) return (false, false);
        var me = view.Players.FirstOrDefault(player => player.Id == view.Viewer);
        var them = view.Players.FirstOrDefault(player => player.Id != view.Viewer);
        bool At(PlayerViewEntry? player) => player is { ScoreIsPublic: true } && player.Score == goal - 1;
        return (At(me), At(them));
    }

    /// <summary>The sides that stand at match point with this view and did not with the one before; none for a first view.</summary>
    public static (bool Near, bool Far) MatchPointReached(PlayerView? before, PlayerView now, int? goal)
    {
        if (before is null || before.Viewer != now.Viewer || now.TurnNumber < before.TurnNumber) return (false, false);
        var (wasNear, wasFar) = MatchPoint(before, goal); var (near, far) = MatchPoint(now, goal);
        return (near && !wasNear, far && !wasFar);
    }

    /// <summary>
    /// The end of the match, with the view that brings it: who won as the viewer sees it and whether a combat decided it (or a
    /// concession, a lost connection, a timeout). Null for a first view or a rejoin of a finished match.
    /// </summary>
    public static VCardFinale? Finale(PlayerView? before, PlayerView now)
    {
        if (before is null || before.Viewer != now.Viewer || before.Outcome is not (null or MatchOutcome.InProgress)
            || now.Outcome is null or MatchOutcome.InProgress) return null;
        var winner = VCardStageCues.WinnerSide(now);
        var name = winner == 0 ? "" : now.Players.FirstOrDefault(player => winner > 0 == (player.Id == now.Viewer))?.DisplayName ?? "";
        return new(winner, VCardStageCues.Combat(before, now) != (false, false), name);
    }

    /// <summary>The face-up Active VTuber of a seat as the viewer sees it, or null.</summary>
    private static CardView? Active(PlayerView view, PlayerId seat)
    {
        var spot = view.Zones.FirstOrDefault(zone => zone.Zone.Kind == ZoneKind.ActiveSpot && zone.Zone.Owner == seat);
        if (spot?.Cards.FirstOrDefault() is not { Revealed: true } reference) return null;
        var card = view.AllKnownCards.FirstOrDefault(known => known.Id == reference.Id);
        return card is null || VCardStageCues.IsFaceDown(card) ? null : card;
    }
}
