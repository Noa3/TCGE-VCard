// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// What the VCard set shows of the game, read from the views the screen receives: whose turn lights a stage, which
/// Backstage lamps are on, which VTubers lie face down, and when a round's combat has just been decided.
/// </summary>
/// <remarks>
/// <para>
/// Pure (no Godot types), so the reading is tested on synthetic views. It decides nothing about the game: every
/// answer is a picture of what the view already says.
/// </para>
/// <para>
/// <b>Face down (the contract with the rules module).</b> A face-down VTuber lies in its board zone (the Active Spot
/// or a Backstage slot). Its owner receives the card with the keyword <see cref="FaceDownKeyword"/> (the identity is
/// the owner's to know); the opponent receives a reference with <c>Revealed = false</c> and no name. Both are shown
/// with the VCard back.
/// </para>
/// <para>
/// <b>The combat moment.</b> Combat is resolved inside the rules' Turn End (7.1.0.1) and offers no action, so the
/// client sees it only in its result: a point for the winner (7.3.0.2) and every seat's turn count back at zero.
/// A seat whose score rose while the counts went back is the winner; counts going back with no point is a complete
/// tie (7.3.1.8a), and both stages get the moment.
/// </para>
/// </remarks>
public static class VCardStageCues
{
    /// <summary>The keyword the rules put on a face-down VTuber's card in its owner's view.</summary>
    public const string FaceDownKeyword = "vcard:face-down";

    private const string TurnsTakenKey = "vcard:turns-taken";

    /// <summary>True when the owner's view of a card says it lies face down.</summary>
    public static bool IsFaceDown(CardView? card) =>
        card is not null && card.Keywords.Any(keyword => string.Equals(keyword, FaceDownKeyword, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The cards on the stage the viewer sees face down, with whether the viewer knows the card (its owner) or not.
    /// </summary>
    public static IReadOnlyDictionary<CardInstanceId, bool> FaceDown(PlayerView view)
    {
        var known = view.AllKnownCards.GroupBy(card => card.Id).ToDictionary(group => group.Key, group => group.First());
        var result = new Dictionary<CardInstanceId, bool>();
        foreach (var zone in view.Zones.Where(zone => zone.Zone.Kind is ZoneKind.ActiveSpot or ZoneKind.Backstage))
            foreach (var card in zone.Cards)
            {
                if (!card.Revealed) result[card.Id] = false;
                else if (known.TryGetValue(card.Id, out var data) && IsFaceDown(data)) result[card.Id] = true;
            }
        return result;
    }

    /// <summary>Which of a seat's Backstage slots hold a card, in slot order (the dressing-room lamps).</summary>
    public static bool[] BackstageTaken(PlayerView view, PlayerId owner)
    {
        var taken = new bool[VCardStageLayout.BackstageSlots];
        foreach (var zone in view.Zones)
            if (zone.Zone.Kind == ZoneKind.Backstage && zone.Zone.Owner == owner && zone.Zone.Slot is >= 0 and < VCardStageLayout.BackstageSlots)
                taken[zone.Zone.Slot] = zone.Cards.Count > 0 || zone.Count > 0;
        return taken;
    }

    /// <summary>True while it is the viewer's turn (the near stage is lit).</summary>
    public static bool NearTurn(PlayerView view) => view.ActivePlayer == view.Viewer;

    /// <summary>+1 when the viewer has won the match, -1 when the opponent has, 0 while it runs and after a draw.</summary>
    public static int WinnerSide(PlayerView view)
    {
        if (view.Outcome is null or MatchOutcome.InProgress or MatchOutcome.Draw) return 0;
        var standing = view.Players.Where(player => !player.HasLost).ToArray();
        if (standing.Length == 1) return standing[0].Id == view.Viewer ? 1 : -1;
        var best = view.Players.Max(player => player.Score);
        var ahead = view.Players.Where(player => player.Score == best).ToArray();
        return ahead.Length != 1 ? 0 : ahead[0].Id == view.Viewer ? 1 : -1;
    }

    /// <summary>
    /// The stages that get the combat moment between two views of the same match: the winner's, both on a complete
    /// tie, none when no combat was decided in between.
    /// </summary>
    public static (bool Near, bool Far) Combat(PlayerView? before, PlayerView after)
    {
        if (before is null || before.Viewer != after.Viewer || before.Players.Count != after.Players.Count) return (false, false);
        var risen = after.Players.Where(player => before.Players.FirstOrDefault(old => old.Id == player.Id) is { } old && player.Score > old.Score)
            .Select(player => player.Id).ToArray();
        int Taken(PlayerView view, PlayerId id) =>
            view.Players.FirstOrDefault(player => player.Id == id)?.Resources.TryGetValue(TurnsTakenKey, out var value) == true ? value : 0;
        var countedBefore = before.Players.Sum(player => Taken(before, player.Id));
        var reset = countedBefore > 0 && after.Players.All(player => Taken(after, player.Id) == 0);
        // A point without the reset is not combat (an effect can give points); the deciding point ends the match
        // before the counts are cleared, so a point together with the outcome counts too.
        if (risen.Length == 1 && (reset || after.Outcome is not null && before.Outcome is null))
            return (risen[0] == after.Viewer, risen[0] != after.Viewer);
        return reset && risen.Length == 0 ? (true, true) : (false, false);
    }
}
