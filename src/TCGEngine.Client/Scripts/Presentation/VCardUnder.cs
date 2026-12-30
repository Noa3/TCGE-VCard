// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The cards that lie under a VTuber - the lower forms of an evolution, and the Allies attached to it - read out of a received
/// view. Pure: it names only cards the view shows face up, so a server that does not send them (an older one) or a face-down
/// VTuber gives nothing.
/// </summary>
/// <remarks>
/// The module keeps the lower forms of the VTuber on the Active Spot in the out-of-play zone with slot 0 and those of Backstage
/// Spot k in slot 1 + k; its attached Allies lie in the attachment zone with the same slots.
/// </remarks>
public static class VCardUnder
{
    /// <summary>The slot that carries the cards of a spot: 0 for the Active Spot, 1 + k for Backstage Spot k.</summary>
    private static int? SlotOf(ZoneId spot) => spot.Kind switch
    {
        ZoneKind.ActiveSpot => 0,
        ZoneKind.Backstage => spot.Slot + 1,
        _ => null,
    };

    /// <summary>Where the lower forms of the VTuber on this spot lie, or null when it is no VTuber spot.</summary>
    public static ZoneId? StackZone(ZoneId spot) =>
        SlotOf(spot) is { } slot && spot.Owner is { } owner ? ZoneId.OfSlot(ZoneKind.OutsideTheGame, owner, slot) : null;

    /// <summary>Where the Allies attached to the VTuber on this spot lie, or null.</summary>
    public static ZoneId? AttachmentZone(ZoneId spot) =>
        SlotOf(spot) is { } slot && spot.Owner is { } owner ? ZoneId.OfSlot(ZoneKind.AttachedSupport, owner, slot) : null;

    /// <summary>The own Power Level a card is read at: its second number (the first one is what it fights with).</summary>
    public static int LevelOf(CardView card) => card.Toughness;

    /// <summary>The spot a face-up card stands on, or null when it stands on none or is not shown.</summary>
    private static ZoneId? SpotOf(PlayerView view, CardInstanceId host) =>
        view.Zones.FirstOrDefault(zone => SlotOf(zone.Zone) is not null && zone.Cards.Any(card => card.Id == host && card.Revealed))?.Zone;

    private static IReadOnlyList<CardView> Known(PlayerView view, ZoneId? zone)
    {
        if (zone is null || view.Zones.FirstOrDefault(candidate => candidate.Zone == zone) is not { } pile) return [];
        var known = new List<CardView>();
        foreach (var reference in pile.Cards)
            if (reference.Revealed && view.AllKnownCards.FirstOrDefault(card => card.Id == reference.Id) is { } card) known.Add(card);
        return known;
    }

    /// <summary>
    /// The lower forms under a VTuber, the form just under it first: the pile holds them in the order they were put there, and a
    /// level read from a view may carry tokens, so it cannot be the order.
    /// </summary>
    public static IReadOnlyList<CardView> Below(PlayerView view, CardInstanceId host) =>
        SpotOf(view, host) is { } spot ? Known(view, StackZone(spot)).Reverse().ToArray() : [];

    /// <summary>The Allies attached to a VTuber, in the order the table lays them.</summary>
    public static IReadOnlyList<CardView> Attached(PlayerView view, CardInstanceId host) =>
        SpotOf(view, host) is { } spot ? Known(view, AttachmentZone(spot)) : [];

    /// <summary>How many cards lie under the VTuber of a spot, for the sign on the table; 0 when none or none is told.</summary>
    public static int CountUnder(PlayerView view, ZoneId spot) =>
        view.Zones.FirstOrDefault(zone => zone.Zone == spot) is { Cards: [{ Revealed: true }, ..] } stand
            ? Known(view, StackZone(spot)).Count + Known(view, AttachmentZone(spot)).Count : 0;

    /// <summary>
    /// The card underneath whose ability the VTuber still has: an evolved VTuber keeps the effect of its lowest form and prints
    /// none of its own, so what the player looks for is that text. Null when the VTuber is not evolved, when it prints an effect
    /// itself, or when no form under it has one.
    /// </summary>
    public static CardView? AbilityBelow(PlayerView view, CardView host)
    {
        if (VCardCardText.IsEffect(host.OracleText)) return null;
        // Only the lowest form prints an effect, so the card that has one is the one the evolved VTuber keeps; the lowest lies last.
        return Below(view, host.Id).LastOrDefault(card => VCardCardText.IsEffect(card.OracleText));
    }
}
