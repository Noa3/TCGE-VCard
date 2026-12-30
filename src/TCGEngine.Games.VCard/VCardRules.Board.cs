// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>
/// Rules version 11 (round 4, second pass): where a card goes on the board - evolving any VTuber a player controls
/// (6.2.2.2h), Allies on any VTuber that follow it when it moves (4.1.3.5a, 4.1.1.3e), and the lower forms of an evolution
/// staying under it (4.1.1.3, 8.2.11.2).
/// </summary>
public sealed partial class VCardRules
{
    /// <summary>
    /// The VTubers a player controls that an Evolution may be played onto (4.1.1.3b, 6.2.2.2h): face up, in the Active Spot
    /// or on the Backstage, printed as the Evolution's lower form (the catalogue's evolution link, which encodes 4.1.1.3c
    /// and 4.1.1.3h) - the Active one first, then the Backstage left to right.
    /// </summary>
    private List<CardInstance> EvolutionBases(MatchState state, PlayerId player, VCardCard evolution) =>
        BoardVtZones(player)
            .SelectMany(zone => state.Zone(zone).Order)
            .Select(state.Cards.Get)
            .Where(card => !card.IsFaceDown
                           && string.Equals(state.Cards.GetDefinition(card.Id).Id, evolution.EvolvesFrom, StringComparison.Ordinal)
                           && !EvolveBarred5(state, card)) // [choices5] an effect's evolve bar
            .ToList();

    /// <summary>The VTuber an Evolution is played onto: the target the action names, else the first base (the Active one).</summary>
    private CardInstance? EvolutionBase(MatchState state, PlayerId player, VCardCard evolution, IReadOnlyList<CardInstanceId> targets)
    {
        var bases = EvolutionBases(state, player, evolution);
        return targets.Count > 0 ? bases.FirstOrDefault(card => card.Id == targets[0]) : bases.FirstOrDefault();
    }

    /// <summary>
    /// The attachment zone of a VTuber spot (4.1.3.5a): slot 0 holds what is attached to the Active VTuber, slot 1 + k what
    /// is attached to the VTuber on Backstage Spot k (rules version 11; earlier versions attached to the Active VTuber only).
    /// </summary>
    private static ZoneId AttachmentsOf(ZoneId spot) => ZoneId.OfSlot(ZoneKind.AttachedSupport,
        spot.Owner ?? throw new InvalidOperationException($"The spot {spot} has no owner."),
        spot.Kind == ZoneKind.Backstage ? spot.Slot + 1 : ActiveSpotSlot);

    /// <summary>Every attachment zone of a player that exists (see <see cref="EnsureZone"/>): the Active VTuber's, then Backstage 1 to 4.</summary>
    private static IEnumerable<ZoneId> AttachmentZones(MatchState state, PlayerId player) =>
        BoardVtZones(player).Select(AttachmentsOf).Where(zone => state.TryGetZone(zone, out _));

    /// <summary>
    /// Registers a zone on first use. The attachment zones of the Backstage Spots are created only when a card goes there:
    /// the client's stage places AttachedSupport slot 0 only and keeps the generic table for any other registered one, so
    /// a match without an Ally on a Backstage VTuber looks as before (client contract: the stage should place slot 1 + k
    /// under Backstage Spot k).
    /// </summary>
    private static ZoneId EnsureZone(MatchState state, ZoneId zone)
    {
        if (!state.TryGetZone(zone, out _))
            state.RegisterZone(zone);
        return zone;
    }

    /// <summary>The cards of a zone, none for a zone that was never registered.</summary>
    private static IReadOnlyList<CardInstanceId> ZoneCards(MatchState state, ZoneId zone) =>
        state.TryGetZone(zone, out var found) ? found.Order.ToList() : [];

    /// <summary>
    /// The VTuber an attached card is attached to: the one it names (<see cref="CardInstance.AttachedTo"/>, set when it is
    /// attached), else the VTuber in the spot its attachment zone belongs to.
    /// </summary>
    private static CardInstance? HostOf(MatchState state, CardInstance attached)
    {
        if (attached.AttachedTo is { } host && state.Cards.TryGet(host) is { } named && IsVtSpot(named.Zone))
            return named;
        if (attached.Zone is not { Kind: ZoneKind.AttachedSupport, Owner: { } owner })
            return null;
        var spot = attached.Zone.Slot == ActiveSpotSlot ? ActiveSpot(owner) : BackstageSlot(owner, attached.Zone.Slot - 1);
        return state.Zone(spot).Order.Select(state.Cards.Get).FirstOrDefault();
    }

    /// <summary>
    /// [hook from <c>OnCardZoneChanged</c>] A VTuber's attached cards go where it goes (4.1.3.5a): with it to another spot
    /// (a swap or a move, 8.2.2), into the discard pile when it leaves the board (7.4.1.1, 8.2.11.2, Revive). An
    /// evolution keeps them (4.1.1.3e): the lower form's move is skipped and the new form takes them over.
    /// </summary>
    private void FollowHost(MatchState state, CardInstance card, ZoneId from, ZoneId to, IEffectRuntime runtime)
    {
        if (_evolving || from.Kind is not (ZoneKind.ActiveSpot or ZoneKind.Backstage) || from.Owner is null)
            return;
        var stays = to.Kind is ZoneKind.ActiveSpot or ZoneKind.Backstage;
        var attached = ZoneCards(state, AttachmentsOf(from)).Select(state.Cards.Get)
            .Where(candidate => candidate.AttachedTo is null || candidate.AttachedTo == card.Id)
            .ToList();
        foreach (var each in attached)
        {
            each.AttachedTo = stays ? card.Id : null;
            runtime.MoveCard(each.Id, stays ? EnsureZone(state, AttachmentsOf(to)) : ZoneId.Of(ZoneKind.Graveyard, each.Owner));
        }

        // G15: the lower forms go with it, or into the discard pile (8.2.11.2, 7.4.1.1). They are not discarded VTubers of
        // their own: the VTuber was discarded once, as its top card (no second "when discarded" trigger).
        var stack = ZoneCards(state, StackOf(from)).Select(state.Cards.Get)
            .Where(candidate => candidate.AttachedTo is null || candidate.AttachedTo == card.Id)
            .ToList();
        foreach (var each in stack)
        {
            each.AttachedTo = stays ? card.Id : null;
            _evolving = true;
            try
            {
                runtime.MoveCard(each.Id, stays ? StackOf(to) : ZoneId.Of(ZoneKind.Graveyard, each.Owner));
            }
            finally
            {
                _evolving = false;
            }
        }
    }

    /// <summary>
    /// "Return only the top form" (the lead's reading, r1223: "only the PL10 is returned"): the VTuber's top card goes to its
    /// owner's deck, shuffled (8.3.6), and the form directly below it takes the spot back - the same VTuber one level lower, as
    /// 4.1.1.3e is for an evolution read backwards. It keeps the attached cards, the lower forms under it, the counters and
    /// modifiers, the Locked state and with them a Paired Mascot; it is not played, not evolved and does not leave the board,
    /// so no Snap, Bloom, evolution draw or "leaves the board" event (the moves run as an evolution's do, without FollowHost).
    /// A PL10 on a PL9 leaves the PL9. Returns the form now on the spot, or null when the VTuber has no lower form.
    /// </summary>
    private CardInstance? ReturnTopForm(MatchState state, CardInstance top, IEffectRuntime runtime)
    {
        if (!IsVtSpot(top.Zone))
            return null;
        var spot = top.Zone;
        var below = ZoneCards(state, StackOf(spot)).Select(state.Cards.Get)
            .Where(candidate => candidate.AttachedTo is null || candidate.AttachedTo == top.Id)
            .OrderByDescending(candidate => _catalogue.Require(state.Cards.GetDefinition(candidate.Id).Id).PowerLevel ?? 0)
            .FirstOrDefault();
        if (below is null)
            return null;

        var carried = top.Counters.Select(counter => counter.Clone()).ToList();
        var modifiers = top.StatModifiers.ToList();
        var locked = top.IsTapped;
        var library = ZoneId.Of(ZoneKind.Library, top.Owner);
        _evolving = true;
        try
        {
            runtime.MoveCard(below.Id, spot);
            runtime.MoveCard(top.Id, library);
        }
        finally
        {
            _evolving = false;
        }

        foreach (var each in ZoneCards(state, AttachmentsOf(spot)).Concat(ZoneCards(state, StackOf(spot))).Select(state.Cards.Get))
        {
            if (each.AttachedTo == top.Id)
                each.AttachedTo = below.Id;
        }

        below.AttachedTo = null;
        below.Counters.Clear(); // what the lower form held when it evolved was carried up (4.1.1.3e); the top form's is current
        below.Counters.AddRange(carried);
        below.StatModifiers.Clear();
        below.StatModifiers.AddRange(modifiers);
        below.IsTapped = locked;
        top.Counters.Clear();
        top.StatModifiers.Clear();
        top.IsTapped = false;
        top.AttachedTo = null;
        SameVt5(state, top.Id, below.Id);
        TurnFactsFollow5(state, top.Id, below.Id);
        runtime.Shuffle(library);
        return below;
    }

    /// <summary>
    /// 4.1.1.3e: what was attached to the lower form is attached to the Evolution that took its spot - and the lower forms
    /// themselves lie under it (G15).
    /// </summary>
    private static void HandOverAttachments(MatchState state, ZoneId spot, CardInstanceId lower, CardInstanceId evolution)
    {
        foreach (var each in ZoneCards(state, AttachmentsOf(spot)).Concat(ZoneCards(state, StackOf(spot))).Select(state.Cards.Get))
        {
            if (each.AttachedTo is null || each.AttachedTo == lower || each.Id == lower)
                each.AttachedTo = evolution;
        }

        SameVt5(state, lower, evolution); // what an effect remembers about this VTuber goes on with it
    }

    /// <summary>
    /// The evolution stack under a VTuber spot (G15: 4.1.1.3, 8.2.11.2): the lower forms of the VTuber on it lie there, out
    /// of play - not on the board (no effect, no target, 4.1.1.3f) and not in the discard pile (Ash, "in your discard
    /// pile") - until the VTuber leaves the board; then they go to the discard pile. Slot 0 under the Active Spot, 1 + k
    /// under Backstage Spot k. <see cref="ZoneKind.OutsideTheGame"/>: no other zone kind is out of play and on no pile.
    /// </summary>
    private static ZoneId StackOf(ZoneId spot) => ZoneId.OfSlot(ZoneKind.OutsideTheGame,
        spot.Owner ?? throw new InvalidOperationException($"The spot {spot} has no owner."),
        spot.Kind == ZoneKind.Backstage ? spot.Slot + 1 : ActiveSpotSlot);

    /// <summary>Every evolution-stack zone of a player, the Active Spot's first.</summary>
    private static IEnumerable<ZoneId> StackZones(PlayerId player) => BoardVtZones(player).Select(StackOf);

    /// <summary>
    /// The VTubers an Ally may be attached to (4.1.3.5a/c): face up, controlled by the player, not Submerged (8.1) - the
    /// Active one first, then the Backstage left to right.
    /// </summary>
    private List<CardInstance> AllyHosts(MatchState state, PlayerId player) =>
        BoardVtZones(player)
            .SelectMany(zone => state.Zone(zone).Order)
            .Select(state.Cards.Get)
            .Where(card => !card.IsFaceDown && card.CounterTotal(VCardTokens.Submerge) <= 0)
            .ToList();

    /// <summary>A player's VTuber spots in the order 7.4.2.2 reads them: the Active Spot, then Backstage 1 to 4.</summary>
    private static IEnumerable<ZoneId> BoardVtZones(PlayerId player) =>
        new[] { ActiveSpot(player) }.Concat(Enumerable.Range(0, BackstageSlots).Select(slot => BackstageSlot(player, slot)));

    /// <summary>
    /// The offers for one hand card: one per VTuber an Evolution may be played onto (6.2.2.2h), each naming its target -
    /// the Active VTuber's under the plain caption, a Backstage VTuber's with its spot; every other card one offer.
    /// </summary>
    private IEnumerable<LegalAction> PlayOffers(MatchState state, PlayerId player, CardInstanceId id)
    {
        var name = state.Cards.GetDefinition(id).Name;
        var printed = _catalogue.Require(state.Cards.GetDefinition(id).Id);
        var ally = printed.Kind == VCardCardKind.Support && EffectTypes.SubtypeOf(printed) == VCardSupportSubtype.Ally;
        if ((printed is { Kind: VCardCardKind.Vt } && printed.PowerLevel != 8) || ally)
        {
            // An Evolution: one offer per lower form (6.2.2.2h). An Ally: one per VTuber it may be attached to (4.1.3.5a).
            // The offer the rules would resolve without a target carries none (an Ally's Active VTuber, an Evolution's first
            // lower form): the client plays a targeted offer only after a click on its target, and the plain one at once.
            var candidates = ally ? AllyHosts(state, player) : EvolutionBases(state, player, printed);
            var untargeted = ally ? ActiveInstance(state, player)?.Id : candidates.FirstOrDefault()?.Id;
            foreach (var target in candidates)
            {
                var play = target.Id == untargeted
                    ? new PlayCardAction { Card = id, Player = player }
                    : new PlayCardAction { Card = id, Player = player, Targets = [target.Id] };
                if (!Validate(state, play).Accepted)
                    continue;
                yield return target.Zone.Kind == ZoneKind.ActiveSpot
                    ? new LegalAction(play, $"Play {name}", name)
                    : new LegalAction(play, $"Play {name} onto Backstage Spot {target.Zone.Slot + 1}", name);
            }

            yield break;
        }

        if (BoostCostOffers6(state, player, id, name) is { } costed) // [final6] one offer per card the Boost's discard may take
        {
            foreach (var offer in costed)
                yield return offer;
            yield break;
        }

        var plain = new PlayCardAction { Card = id, Player = player };
        // [v1] A spot bar on the left-most free spot refuses only the plain offer; the other free spots stay offered.
        var plainResult = Validate(state, plain);
        if (!plainResult.Accepted && plainResult.Error != SpotBarRefusal5)
            yield break;
        if (plainResult.Accepted)
            yield return new LegalAction(plain, $"Play {name}", name);

        // G16 (3.1.3, 4.1.1.4a): a PL8 VTuber goes onto any empty Backstage Spot when the Active Spot is taken. The plain
        // offer takes the left-most free one; every other free spot is an offer of its own, the spot in ChosenModes.
        if (printed is { Kind: VCardCardKind.Vt, PowerLevel: 8 } && state.Zone(ActiveSpot(player)).Count > 0)
        {
            var free = FreeBackstageSlots(state, player);
            foreach (var slot in free.Skip(plainResult.Accepted ? 1 : 0))
            {
                var placed = new PlayCardAction { Card = id, Player = player, ChosenModes = [BackstageModeOf(slot)] };
                if (!Validate(state, placed).Accepted)
                    continue; // [v1] a barred spot, wherever it is: the plain offer only speaks for the left-most free one
                yield return new LegalAction(placed, $"Play {name} onto Backstage Spot {slot + 1}", name);
            }
        }
    }

    /// <summary>The free Backstage Spots of a player, left to right (slot numbers).</summary>
    private static List<int> FreeBackstageSlots(MatchState state, PlayerId player) =>
        Enumerable.Range(0, BackstageSlots).Where(slot => state.Zone(BackstageSlot(player, slot)).IsEmpty).ToList();

    private const string BackstageModePrefix = "vcard:backstage:";

    /// <summary>The <c>ChosenModes</c> entry that places a PL8 VTuber on one Backstage Spot (G16).</summary>
    public static string BackstageModeOf(int slot) => BackstageModePrefix + slot.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The Backstage slot a play names in its <c>ChosenModes</c>, or null for the left-most free one.</summary>
    private static int? ChosenBackstageSlot(PlayCardAction play)
    {
        foreach (var mode in play.ChosenModes)
        {
            if (mode.StartsWith(BackstageModePrefix, StringComparison.Ordinal)
                && int.TryParse(mode[BackstageModePrefix.Length..], System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out var slot))
                return slot;
        }

        return null;
    }
}
