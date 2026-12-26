// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>
/// [final6] The rules of the last round of r1223 (VCardEffectReader.Final6.cs): each one read where the rules act - the offers, the
/// validation with a refusal of its own, and every effect it changes.
/// </summary>
public sealed partial class VCardRules
{
    // ------------------------------------------------------------------------------------------ "discard 1 card before playing a Boost"

    private const string BoostDiscardModePrefix6 = "vcard:boost-discard:";

    /// <summary>The <c>ChosenModes</c> entry that names the hand card a Boost's player discards before it is played.</summary>
    public static string BoostDiscardModeOf(CardInstanceId card) =>
        BoostDiscardModePrefix6 + card.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// The lead's reading (r1223): the Active World's "Players must discard 1 card from their hand before playing a Boost." binds both
    /// players - a cost of the play, paid with one OTHER card of the player's choice from their hand before the Boost goes to the
    /// Queue. True when a Boost is that card's play now.
    /// </summary>
    private bool BoostCostApplies6(MatchState state, VCardCard card) =>
        card.Kind == VCardCardKind.Support && EffectTypes.SubtypeOf(card) == VCardSupportSubtype.Boost
        && WorldCap5(state, VCardFinal6.BoostDiscard) is not null;

    /// <summary>The hand cards a Boost's player may discard for it: every card in their hand but the Boost.</summary>
    private static List<CardInstanceId> BoostCostCards6(MatchState state, PlayCardAction play) =>
        state.Zone(ZoneId.Of(ZoneKind.Hand, play.Player)).Order.Where(id => id != play.Card).ToList();

    /// <summary>The hand card a play names in its <c>ChosenModes</c> for the Boost's discard, or null.</summary>
    private static CardInstanceId? BoostCostChoice6(PlayCardAction play)
    {
        foreach (var mode in play.ChosenModes)
        {
            if (mode.StartsWith(BoostDiscardModePrefix6, StringComparison.Ordinal)
                && long.TryParse(mode[BoostDiscardModePrefix6.Length..], System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out var id))
                return new CardInstanceId(id);
        }

        return null;
    }

    /// <summary>[hook from <c>Validate</c>] Why the Boost's discard refuses this play, or null.</summary>
    private string? BoostCostRefusal6(MatchState state, VCardCard card, PlayCardAction play)
    {
        if (!BoostCostApplies6(state, card))
            return null;
        var others = BoostCostCards6(state, play);
        if (others.Count == 0)
            return $"{state.Player(play.Player).DisplayName} has no other card in hand to discard, and the Active World makes players discard 1 card before playing a Boost.";
        if (BoostCostChoice6(play) is not { } chosen || !others.Contains(chosen))
            return $"The Active World makes players discard 1 other card from their hand before playing a Boost: the play must name the card {state.Player(play.Player).DisplayName} discards.";
        return null;
    }

    /// <summary>[hook from <c>PlayOffers</c>] One offer per hand card the Boost's discard may take, or null when the rule does not apply.</summary>
    private List<LegalAction>? BoostCostOffers6(MatchState state, PlayerId player, CardInstanceId id, string name)
    {
        if (!BoostCostApplies6(state, _catalogue.Require(state.Cards.GetDefinition(id).Id)))
            return null;
        var offers = new List<LegalAction>();
        foreach (var other in BoostCostCards6(state, new PlayCardAction { Card = id, Player = player }))
        {
            var play = new PlayCardAction { Card = id, Player = player, ChosenModes = [BoostDiscardModeOf(other)] };
            if (Validate(state, play).Accepted)
                offers.Add(new LegalAction(play, $"Play {name}, discarding {state.Cards.GetDefinition(other).Name}", name));
        }

        return offers;
    }

    /// <summary>
    /// [hook from the Support play, before the Boost is attached and goes to the Queue] The Boost's discard is paid: the named card goes
    /// to its owner's discard pile (a discard from the hand: the discard watchers see it).
    /// </summary>
    private void PayBoostCost6(MatchState state, IEffectRuntime runtime, PlayCardAction play, VCardCard card)
    {
        if (!BoostCostApplies6(state, card) || BoostCostChoice6(play) is not { } chosen)
            return;
        if (HoldCost9(state, state.Cards.Get(chosen), state.Cards.Get(play.Card)))
            return; // [final9] the World asks first; its entry discards the card (or returns it), the cost counts as paid
        runtime.MoveCard(chosen, ZoneId.Of(ZoneKind.Graveyard, state.Cards.Get(chosen).Owner));
        runtime.Log($"{state.Player(play.Player).DisplayName} discards {state.Cards.GetDefinition(chosen).Name} from their hand to play {card.Name}.");
    }

    // ------------------------------------------------------------------------------------------ "While attached to your Active VT, it cannot move or swap."

    /// <summary>The Ally attached to this VTuber whose rule anchors it, while it is its controller's Active VT; null otherwise.</summary>
    private CardInstance? Anchor6(MatchState state, CardInstance vt) =>
        vt.Zone.Kind != ZoneKind.ActiveSpot ? null
        : AlliesOn(state, vt).FirstOrDefault(ally => ally.Controller == vt.Controller && HasRule5(ally, VCardFinal6.AnchorsActive));

    /// <summary>
    /// The lead's reading (r1223): an Active VT with that Ally attached cannot move or swap - for both players' effects, so every move
    /// and swap of a VTuber between spots leaves it out of its choices (8.2.2). Discarding it after combat is no move.
    /// </summary>
    private bool Anchored6(MatchState state, CardInstance vt) => Anchor6(state, vt) is not null;

    /// <summary>[hook from the moves and swaps] The VTubers that may move, the anchored one logged (once per effect step) as left out.</summary>
    private List<CardInstance> Movable6(MatchState state, IEffectRuntime runtime, IEnumerable<CardInstance> vts)
    {
        var movable = new List<CardInstance>();
        foreach (var vt in vts)
        {
            if (Anchor6(state, vt) is { } anchor)
                runtime.Log($"{state.Cards.GetDefinition(vt.Id).Name} cannot move or swap while {state.Cards.GetDefinition(anchor.Id).Name} is attached to it.");
            else
                movable.Add(vt);
        }

        return movable;
    }

    // ------------------------------------------------------------------------------------------ "it must be this VT"

    /// <summary>
    /// The Lock's "If your Opp. targets a VT you control with a Boost next turn, it must be this VT.": remembered as
    /// "{bound}:{turn}:{vt}" (the VTuber follows its top card, SameVt5); the standing fact "{fact}@{turn}" binds the opponent's next turn
    /// (Standing5's next-turn delay), so the entry holds exactly while that fact does.
    /// </summary>
    private StepOutcome BoostOnlyThis6(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime, PlayerId you, string name)
    {
        if (ThisVt(state, state.Cards.TryGet(new CardInstanceId(entry.Source))) is not { } self)
            return StepOutcome.Stop;
        var turn = state.TurnNumber.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Queue(state);
        Effects(state)!.BoostOnly6.Add($"{OpponentOf(state, you).Value}:{turn}:{self.Id.Value}");
        return Standing5(state, step with { Fact = $"{VCardFinal6.BoostOnlyThis}@{turn}" }, runtime, you, name);
    }

    /// <summary>
    /// [hook from <c>Candidates</c>] The lead's reading (r1223): while the rule binds the resolving player, a Boost of theirs that names
    /// VTubers may name only the remembered VT among its controller's VTubers (the others are no legal targets: the question does not offer
    /// them, and an answer naming one is refused as any answer outside the question). Mass effects ("all VT's") do not target; a
    /// remembered VT that left the board takes the rule with it.
    /// </summary>
    private List<CardInstance> BoostOnly6(MatchState state, VCardPendingEffect entry, VCardInstruction step, List<CardInstance> list, PlayerId you)
    {
        if (Effects(state) is not { BoostOnly6.Count: > 0 } context || step.Target is not { All: false }
            || _catalogue.Find(entry.CardId) is not { Kind: VCardCardKind.Support } printed || EffectTypes.SubtypeOf(printed) != VCardSupportSubtype.Boost)
            return list;
        foreach (var remembered in context.BoostOnly6)
        {
            var parts = remembered.Split(':');
            if (parts[0] != you.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)
                || !Restricted(state, you, $"{VCardFinal6.BoostOnlyThis}@{parts[1]}")
                || state.Cards.TryGet(new CardInstanceId(long.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture))) is not { } only
                || !IsVtSpot(only.Zone) || only.Controller == you)
                continue;
            list = list.Where(card => card.Controller != only.Controller || card.Id == only.Id).ToList();
        }

        return list;
    }

    // ------------------------------------------------------------------------------------------ "they must Crit: On fail, they do not search"

    /// <summary>
    /// [hook from <c>RunStep</c>, after a "may" was answered yes] The lead's reading (r1223): the moment a deck search instruction of a
    /// player bound by "When your Opp. attempts to search their deck this turn, they must Crit" starts - before the deck is looked at - that
    /// player flips a Crit (a Crit like any: "fail their next Crit" makes it fail); on a fail the search finds nothing (8.2.1.2) and the deck
    /// is neither looked at nor shuffled. Every such search of that turn. Null when the search goes ahead (or the step is no deck search).
    /// </summary>
    private StepOutcome? SearchAttempt6(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime, PlayerId you)
    {
        var searcher = step.Kind switch
        {
            VCardInstructionKind.Search or VCardInstructionKind.SearchDifferentSubtypes => you,
            VCardInstructionKind.OpponentSearchOtherSubtype => OpponentOf(state, you),
            _ => (PlayerId?)null,
        };
        if (searcher is not { } player)
            return null;

        // [final7] Back from WIP's retry question about this search's Crit; [final9] or from the window after it.
        if (CritOpen9(entry, CritRetrySearch7))
        {
            var retryWhy = _catalogue.Find(entry.CardId)?.Name ?? "Search";
            if (Crit9(state, entry, runtime, player, CritRetrySearch7, () => TossSearchCrit7(state, runtime, entry, player, 1, retryWhy)) is not { } retried)
                return StepOutcome.Waiting;
            return SearchCritResult7(state, runtime, player, retried);
        }

        if (entry.DecisionId != 0 || entry.EventStage != 0 || entry.TouchedDone5 != 0)
            return null; // the search already started: its own questions are being answered
        if (!Restricted(state, player, VCardFinal6.SearchCrit))
            return null;
        var why = _catalogue.Find(entry.CardId)?.Name ?? "Search";
        if (Crit9(state, entry, runtime, player, CritRetrySearch7, () => TossSearchCrit7(state, runtime, entry, player, 1, why)) is not { } success)
            return StepOutcome.Waiting; // [final7] WIP's retry, [final9] the window after the Crit
        return SearchCritResult7(state, runtime, player, success);
    }

    // ------------------------------------------------------------------------------------------ "Additional Allies cannot be attached to this VT."

    /// <summary>The Ally on this VTuber that closes it to further Allies, <paramref name="leaving"/> left out (it is the one going), or null.</summary>
    private CardInstance? Closer6(MatchState state, CardInstance host, CardInstance? leaving = null) =>
        AlliesOn(state, host).FirstOrDefault(ally => ally.Id != leaving?.Id && HasRule5(ally, VCardFinal6.NoMoreAllies));

    /// <summary>[hook from <c>AllyAttachRefusal</c>] Why no Ally may be attached to this VTuber, or null. Allies already there stay.</summary>
    private string? ClosedRefusal6(MatchState state, CardInstance host) =>
        Closer6(state, host) is { } closer
            ? $"{state.Cards.GetDefinition(closer.Id).Name} is attached to {state.Cards.GetDefinition(host.Id).Name}: additional Allies cannot be attached to that VTuber."
            : null;

    /// <summary>[hook from the Ally swaps] Two Allies may change hosts: neither arrives on a VTuber another Ally closes.</summary>
    private bool AlliesMayTrade6(MatchState state, CardInstance first, CardInstance firstHost, CardInstance second, CardInstance secondHost) =>
        Closer6(state, firstHost, leaving: first) is null && Closer6(state, secondHost, leaving: second) is null;

    /// <summary>[hook from "Swap an attached Ally you control with a different Ally from your hand"] The Ally from the hand takes this one's host.</summary>
    private bool AllyMayLeaveFor6(MatchState state, CardInstance attached) =>
        HostOf(state, attached) is not { } host || Closer6(state, host, leaving: attached) is null;

    // ------------------------------------------------------------------------------------------ "+1 PL to this VT when you attach an Ally to a Backstage VT"

    /// <summary>The Power Level an attach bonus has given, counted on the Ally itself (it goes when the card leaves the board).</summary>
    private const string AttachBonusGiven6 = "final6-attach-bonus";

    /// <summary>
    /// [hook from <c>Attached5</c>] The lead's reading (r1223): an Ally attached to a Backstage VT of a player gives +1 PL to that player's
    /// Active VT for each of their Allies with the attach bonus on it, at most its "(Max: +3 PL)" in total from that card. The Power Level is
    /// on the VTuber, so it stays through its evolution (4.1.1.3e).
    /// </summary>
    private void AttachBonus6(MatchState state, IEffectRuntime runtime, PlayerId player, CardInstance host)
    {
        if (host.Zone.Kind != ZoneKind.Backstage || host.Controller != player || ActiveInstance(state, player) is not { } active)
            return;
        foreach (var bonus in AlliesOn(state, active).Where(ally => ally.Controller == player).ToList())
        {
            var most = ReadingOf(ProgramIdOf(bonus)).Program?.With(VCardTrigger.Static).SelectMany(ability => ability.Lines).SelectMany(line => line.Steps)
                .FirstOrDefault(step => step is { Kind: VCardInstructionKind.Standing, Token: VCardStanding.Rule, Fact: VCardFinal6.BackstageAttachPl })?.Amount ?? 0;
            if (most <= 0 || bonus.CounterTotal(AttachBonusGiven6) >= most)
                continue;
            AddToken(bonus, AttachBonusGiven6, 1);
            AddPowerLevel(active, 1);
            var gain = "+1"; // signed, as the cards print it
            runtime.Log($"{state.Cards.GetDefinition(bonus.Id).Name}: {state.Cards.GetDefinition(active.Id).Name} gets {gain} PL.");
        }
    }

    /// <summary>"discard another Ally attached to this VT": the Allies on the card's own host but the card itself.</summary>
    private List<CardInstance> SameVtAllies6(MatchState state, VCardPendingEffect entry)
    {
        var source = state.Cards.TryGet(new CardInstanceId(entry.Source));
        return source is null ? [] : AlliesOn(state, ThisVt(state, source)).Where(ally => ally.Id != source.Id).ToList();
    }

    /// <summary>[hook from the "can this effect do something" checks] How many of the player's VTubers may move or swap.</summary>
    private int MovableCount6(MatchState state, PlayerId player) => OwnVts(state, player).Count(vt => !Anchored6(state, vt));
}

/// <summary>[final6] What the rules of this round remember about a VTuber.</summary>
public sealed partial class VCardEffectContext
{
    /// <summary>"it must be this VT": "{bound seat}:{turn}:{vt}" (the VTuber through its top cards, SameVt5).</summary>
    public List<string> BoostOnly6 { get; set; } = [];
}
