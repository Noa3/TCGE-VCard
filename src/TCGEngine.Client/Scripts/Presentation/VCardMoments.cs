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

    /// <summary>The face-up Active VTuber of a seat as the viewer sees it, or null.</summary>
    private static CardView? Active(PlayerView view, PlayerId seat)
    {
        var spot = view.Zones.FirstOrDefault(zone => zone.Zone.Kind == ZoneKind.ActiveSpot && zone.Zone.Owner == seat);
        if (spot?.Cards.FirstOrDefault() is not { Revealed: true } reference) return null;
        var card = view.AllKnownCards.FirstOrDefault(known => known.Id == reference.Id);
        return card is null || VCardStageCues.IsFaceDown(card) ? null : card;
    }
}
