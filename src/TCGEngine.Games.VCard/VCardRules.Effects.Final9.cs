// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>[final9] What an entry carries for Artist Alley's question and for a window after a Crit inside an instruction.</summary>
public sealed partial class VCardPendingEffect
{
    /// <summary>
    /// [final9] On a paused instruction: the card whose discard waits for Artist Alley's question (0: none). On the question's own
    /// entry (<c>rules:artist-alley</c>): the card it asks about.
    /// </summary>
    public long Held9 { get; set; }

    /// <summary>[final9] How the held discard came out: 0 not yet, 1 discarded, 2 returned to its owner's deck instead.</summary>
    public int HeldOutcome9 { get; set; }

    /// <summary>[final9] On the question's entry: 0 not asked, 1 asked, 2 Crit flipped (its retry or its window may be open).</summary>
    public int HeldStage9 { get; set; }

    /// <summary>
    /// [final9] On the question's entry: it moves the card itself, because the discard it holds was the cost of a play (a Turn Action
    /// that cannot wait for an answer; the play goes on, and the cost counts as paid either way).
    /// </summary>
    public bool HeldMoves9 { get; set; }

    /// <summary>[final9] On a paused instruction that discards one card after another: how many it had done when the question came.</summary>
    public int HeldDone9 { get; set; }

    /// <summary>
    /// [final9] "For each VT you targeted this way, you may Crit: On success, X. On fail, Y.": the Crit result (1 success, 2 fail) of
    /// the VTuber whose X or Y waits for Artist Alley's question (Alluux: "discard the top card of your deck"); 0 none.
    /// </summary>
    public int TouchedResult9 { get; set; }

    /// <summary>[final9] The Crit flip site whose "After your Opp. Crits" window is open (Swagger's Helmet); 0 none.</summary>
    public int HelmetSite9 { get; set; }

    /// <summary>[final9] The result of that Crit, read when the window closes and nobody made it be attempted again.</summary>
    public bool HelmetResult9 { get; set; }
}

/// <summary>
/// [final9] Artist Alley (fp-241): "The first time each turn a player discards a card from their hand or deck, they may Crit: That
/// player returns the discarded card to their deck instead." - and Swagger's Helmet (aw-250) for every Crit inside an instruction.
/// </summary>
/// <remarks>
/// <para>
/// The lead's reading (r1226). A replacement: the question is answered and the coin flipped before the card counts as discarded. On a
/// success the card goes to its owner's deck, which is shuffled (8.2.11; as every "return ... to the deck" of this module, 8.3.6); no
/// discard watcher sees it and what reads "the discarded card" or counts discards does not count it. On a "no" or a fail it is
/// discarded as always. Either player, on anybody's turn (not After Combat: no turn, 7.1.0.2); the first discard of that player's
/// cards from their hand or deck this turn, also one made before the World came (as every "first time ... each turn"); used up once
/// the player was asked. A cost whose card goes back is still paid. Several cards at once: the first in the order the player chose
/// them (from the hand), the top one (from the deck).
/// </para>
/// <para>
/// The design: an instruction that discards calls <see cref="HoldDiscard9"/> before it moves the first card. When the World asks,
/// the question gets an entry of its own in front of the instruction's, the instruction waits and keeps the answer it read, and when
/// the question is settled it runs again to the same point and moves the cards through <see cref="Discard9"/>, which reads the
/// outcome. Without the World nothing of this runs: no question, no coin, no other order (a match without it plays as before).
/// </para>
/// </remarks>
public sealed partial class VCardRules
{
    private const string AlleyStep9 = RulesStepPrefix + "artist-alley";
    private const string AlleyAskedFact9 = "alley-asked";
    private const string HandDeckDiscardFact9 = "hand-deck-discards";
    private const int CritRetryAlley9 = 7;

    /// <summary>The DecisionId a paused instruction carries with the answer it read again (no question of its own is open).</summary>
    private const long ReplayDecision9 = -9;

    /// <summary>The Active World that carries Artist Alley's rule, or null.</summary>
    private CardInstance? AlleyWorld9(MatchState state) =>
        ActiveWorld(state).FirstOrDefault(world => HasRule5(world, VCardFinal9.DiscardReturn));

    /// <summary>
    /// [hook from <c>OnCardZoneChanged</c>] A card went from its owner's hand or deck to their discard pile during a turn: that
    /// player has discarded from their hand or deck this turn ("the first time each turn"), whether or not the World is there.
    /// </summary>
    private void CountDiscard9(MatchState state, CardInstance card, ZoneId from, ZoneId to)
    {
        if (to.Kind != ZoneKind.Graveyard || from.Kind is not (ZoneKind.Hand or ZoneKind.Library) || state.Phase == PhaseSetup || AfterCombat7(state))
            return;
        if (AlleyWorld9(state) is not null && TurnCount(state, card.Owner, HandDeckDiscardFact9) == 0 && TurnCount(state, card.Owner, AlleyAskedFact9) == 0)
            UnaskedDiscards9++; // a discard the World should have asked about went past its question: a gap in this file's hooks
        BumpTurn(state, card.Owner, HandDeckDiscardFact9);
    }

    /// <summary>
    /// [final9] For the tests: discards from a hand or deck that Artist Alley should have asked about and did not (every place that
    /// discards from a hand or deck calls <see cref="HoldDiscard9"/> or <see cref="HoldCost9"/> first). Stays 0.
    /// </summary>
    internal int UnaskedDiscards9 { get; private set; }

    /// <summary>Whether Artist Alley asks about this card's discard now (see the class remarks).</summary>
    private bool AlleyAsks9(MatchState state, CardInstance card) =>
        card.Zone.Kind is ZoneKind.Hand or ZoneKind.Library
        && state.Phase != PhaseSetup
        && AlleyWorld9(state) is not null
        && !AfterCombat7(state)
        && TurnCount(state, card.Owner, HandDeckDiscardFact9) == 0
        && TurnCount(state, card.Owner, AlleyAskedFact9) == 0;

    /// <summary>
    /// [hook at a discard from a hand or deck, before the first card moves] True when Artist Alley holds the discard of
    /// <paramref name="batch"/>'s first card (the first in <paramref name="replay"/>'s order when the player chose them): the
    /// question's entry goes in front of <paramref name="entry"/>, which waits (the caller returns its Waiting) and gets
    /// <paramref name="replay"/> back as its answer, so that it reaches the same cards when it runs again. False when nothing is
    /// held, or the held card's outcome is known (the moves read it, <see cref="Discard9"/>).
    /// </summary>
    private bool HoldDiscard9(MatchState state, VCardPendingEffect entry, IReadOnlyList<CardInstance> batch, IReadOnlyList<string>? replay = null)
    {
        if (batch.Count == 0 || AlleyWorld9(state) is not { } world)
            return false;
        if (batch.Any(card => card.Id.Value == entry.Held9) && entry.HeldOutcome9 != 0)
            return false;
        var first = replay?.Select(id => batch.FirstOrDefault(card => $"card:{card.Id.Value}" == id)).FirstOrDefault(card => card is not null)
                    ?? batch[0];
        if (!AlleyAsks9(state, first))
            return false;

        entry.Held9 = first.Id.Value;
        entry.HeldOutcome9 = 0;
        if (replay is not null)
        {
            entry.DecisionId = ReplayDecision9;
            entry.Answer = replay.ToList();
        }

        var queue = Queue(state);
        queue.Insert(Math.Max(0, queue.IndexOf(entry)), AlleyEntry9(world, first));
        return true;
    }

    /// <summary>
    /// [hook from the Boost's discard, a cost paid inside the play action] The play cannot wait: when Artist Alley asks, the card
    /// stays in the hand, the question's entry goes to the front of the queue and moves the card itself once it is settled. True
    /// when it took the card over.
    /// </summary>
    private bool HoldCost9(MatchState state, CardInstance card, CardInstance boost)
    {
        if (AlleyWorld9(state) is not { } world || !AlleyAsks9(state, card))
            return false;
        var alley = AlleyEntry9(world, card);
        alley.HeldMoves9 = true;
        alley.Answered = boost.Id.Value; // named when the card is discarded
        Queue(state).Insert(0, alley);
        return true;
    }

    private static VCardPendingEffect AlleyEntry9(CardInstance world, CardInstance card) => new()
    {
        Kind = AlleyStep9, Controller = card.Owner.Value, Held9 = card.Id.Value, Source = world.Id.Value, CardId = world.DefinitionId,
    };

    /// <summary>
    /// Moves one card of a discard: to its owner's discard pile, or - the card Artist Alley's Crit saved - to its owner's deck,
    /// shuffled. True when it was discarded.
    /// </summary>
    private bool Discard9(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime, CardInstance card)
    {
        if (entry.Held9 == card.Id.Value && entry.HeldOutcome9 != 0)
        {
            var returned = entry.HeldOutcome9 == 2;
            entry.Held9 = 0;
            entry.HeldOutcome9 = 0;
            if (returned)
            {
                ReturnToDeck9(state, runtime, card);
                return false;
            }
        }

        runtime.MoveCard(card.Id, ZoneId.Of(ZoneKind.Graveyard, card.Owner));
        return true;
    }

    /// <summary>
    /// [v1] GZ-MG0 Harbinger's "draw that card instead of discarding it" applies to this card (without using it up). It is checked
    /// before Artist Alley: both replace the same discard and both are the deck owner's, who gets the card that way rather than
    /// a coin for it; a card drawn is not discarded, so Artist Alley has nothing to replace.
    /// </summary>
    private static bool DrawsInstead9(MatchState state, PlayerId discarder, CardInstanceId card) =>
        state.Cards.Get(card).Owner is var owner && owner != discarder && Effects(state) is { DrawInstead.Count: > 0 } context
        && context.DrawInstead.Contains(owner.Value);

    /// <summary>How many of the next cards discarded from <paramref name="owner"/>'s deck by <paramref name="discarder"/> are drawn instead.</summary>
    private static int DrawsInsteadCount9(MatchState state, PlayerId discarder, PlayerId owner) =>
        owner == discarder || Effects(state) is not { } context ? 0 : context.DrawInstead.Count(value => value == owner.Value);

    /// <summary>The card goes to its owner's deck, which is shuffled; the log names the player, not the card (it was not shown).</summary>
    private void ReturnToDeck9(MatchState state, IEffectRuntime runtime, CardInstance card)
    {
        var library = ZoneId.Of(ZoneKind.Library, card.Owner);
        runtime.MoveCard(card.Id, library);
        runtime.Shuffle(library); // 8.3.6
        runtime.Log($"{state.Player(card.Owner).DisplayName} returns the card to their deck instead of discarding it.");
    }

    /// <summary>
    /// The question's entry: asks the card's owner, flips their Crit (a Crit like any: WIP's retry, Swagger's Helmet, "fail their
    /// next Crit" and "when you Crit successfully" see it) and hands the outcome to the waiting instruction. True when finished.
    /// </summary>
    private bool ArtistAlley9(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime)
    {
        var owner = new PlayerId(entry.Controller);
        var name = _catalogue.Find(entry.CardId)?.Name ?? "Artist Alley";
        if (state.Cards.TryGet(new CardInstanceId(entry.Held9)) is not { Zone.Kind: ZoneKind.Hand or ZoneKind.Library } card)
        {
            Settle9(state, entry, runtime, 1);
            return true;
        }

        switch (entry.HeldStage9)
        {
            case 0:
            {
                BumpTurn(state, owner, AlleyAskedFact9); // used up once asked, whatever the answer
                entry.HeldStage9 = 1;
                var prompt = card.Zone.Kind == ZoneKind.Hand
                    ? $"{name}: Crit to return {state.Cards.GetDefinition(card.Id).Name} to your deck instead of discarding it?"
                    : $"{name}: Crit to return the card from your deck to your deck instead of discarding it?";
                Ask(state, entry, runtime, owner, DecisionKind.YesNo, prompt,
                    [new DecisionOption("yes", "Yes"), new DecisionOption("no", "No")], 1, 1);
                return false;
            }

            case 1:
                if (TakeAnswer(entry).FirstOrDefault() != "yes")
                {
                    runtime.Log($"{state.Player(owner).DisplayName} does not Crit for {name}.");
                    Settle9(state, entry, runtime, 1);
                    return true;
                }

                entry.HeldStage9 = 2;
                runtime.Log($"{state.Player(owner).DisplayName} Crits for {name}.");
                goto default;

            default:
            {
                if (Crit9(state, entry, runtime, owner, CritRetryAlley9, () => TossAlleyCrit9(state, runtime, entry, owner, name)) is not { } success)
                    return false;
                Settle9(state, entry, runtime, success ? 2 : 1);
                return true;
            }
        }
    }

    /// <summary>The Crit of Artist Alley: one coin under the World's name; a success raises CritSuccess.</summary>
    private bool TossAlleyCrit9(MatchState state, IEffectRuntime runtime, VCardPendingEffect entry, PlayerId owner, string name)
    {
        var tosses = ForcedCritFail5(state, runtime, entry, owner, 1)
                     ?? new CoinTosser(runtime) { Crit = true, Caption = name }.Toss(owner, "they may Crit: That player returns the discarded card to their deck instead", 1);
        var success = CoinTosser.CountOf(tosses, CoinFace.Heads) > 0;
        if (success)
            RaiseWatch5(state, VCardWatchEvents.CritSuccess, owner, null);
        runtime.Log(success ? "Crit: success." : "Crit: fail.");
        return success;
    }

    /// <summary>Hands the outcome (1 discarded, 2 returned) to the waiting instruction, or moves the card itself (a play's cost).</summary>
    private void Settle9(MatchState state, VCardPendingEffect alley, IEffectRuntime runtime, int outcome)
    {
        if (alley.HeldMoves9)
        {
            if (state.Cards.TryGet(new CardInstanceId(alley.Held9)) is not { Zone.Kind: ZoneKind.Hand } card)
                return;
            if (outcome == 2)
            {
                ReturnToDeck9(state, runtime, card);
                return;
            }

            runtime.MoveCard(card.Id, ZoneId.Of(ZoneKind.Graveyard, card.Owner));
            var boost = state.Cards.TryGet(new CardInstanceId(alley.Answered)) is { } played ? state.Cards.GetDefinition(played.Id).Name : "a Boost";
            runtime.Log($"{state.Player(card.Owner).DisplayName} discards {state.Cards.GetDefinition(card.Id).Name} from their hand to play {boost}.");
            return;
        }

        if (Queue(state).FirstOrDefault(waiting => waiting != alley && waiting.Kind != AlleyStep9 && waiting.Held9 == alley.Held9) is { } paused)
            paused.HeldOutcome9 = outcome;
    }

    // ------------------------------------------------------------------------------------------ a Crit inside an instruction

    /// <summary>
    /// One Crit inside an instruction (a coin per VTuber, the Crit option of a choice, the Crit before a search, Artist Alley's) with
    /// everything that answers it, in this order: WIP's retry of a failed Crit (Final7: the retry is that same Crit attempted again,
    /// so the Crit is finished only when its question is settled), then the "After your Opp. Crits" window of the other player
    /// (Swagger's Helmet: "they must attempt that Crit again" - the new flip is the Crit, and it may be retried or answered in its
    /// turn). Null while a question or the window is open (the caller waits and calls again with the same site); the final result
    /// otherwise.
    /// </summary>
    private bool? Crit9(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime, PlayerId flipper, int site, Func<bool> flip)
    {
        bool success;
        if (entry.CritRetrySite7 == site && entry.CritRetry7 != 0)
        {
            if (ResumeRetry7(state, entry, runtime, flipper, flip, out success))
                return null;
        }
        else
        {
            if (entry.HelmetSite9 == site)
            {
                entry.HelmetSite9 = 0;
                if (!entry.Recrit)
                    return entry.HelmetResult9;
                entry.Recrit = false;
                runtime.Log($"{state.Player(flipper).DisplayName} attempts the Crit again.");
            }

            success = flip();
            if (!success && StartRetry7(state, entry, runtime, flipper, site))
                return null;
        }

        if (OpenEffectWindow(state, entry, new VCardQueueItem { Kind = EventCrit, Card = entry.Source, Player = flipper.Value }))
        {
            entry.HelmetSite9 = site;
            entry.HelmetResult9 = success;
            return null;
        }

        return success;
    }

    /// <summary>A question or a window of <see cref="Crit9"/> waits at this site.</summary>
    private static bool CritOpen9(VCardPendingEffect entry, int site) =>
        (entry.CritRetrySite7 == site && entry.CritRetry7 != 0) || entry.HelmetSite9 == site;
}
