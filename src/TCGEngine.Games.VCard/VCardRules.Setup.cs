// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>
/// The Setup Phase of 6.1.1 (Starting Player, Hand Setup, Board Setup), the Reveal Phase of 6.1.1.6 with its
/// face-down VTubers, and the rules steps the effect queue runs for them (rules version 10).
/// </summary>
/// <remarks>
/// <para>
/// <b>Why the setup runs through the effect queue.</b> Board Setup asks each player which PL8 VTubers they place face
/// down (6.1.1.5a), and an answer reaches the rules through the question at the head of the effect queue
/// (<see cref="VCardEffectContext"/>). So every step a player can be asked in is a queue entry with a <c>rules:</c> kind
/// (<see cref="AdvanceRulesStep"/>): a snapshot or a replay resumes in the middle of a setup exactly as it resumes in
/// the middle of an effect.
/// </para>
/// <para>
/// <b>Face down is <see cref="CardInstance.IsFaceDown"/>.</b> A face-down VTuber lies in its board spot; its owner sees
/// it (the view carries the keyword <see cref="FaceDownTag"/>), the opponent sees a card without a name
/// (<see cref="CanSeeCard"/>). Until it is revealed it gives no information to effects: its own effects do not trigger
/// and its static effects do not apply (it has not been played yet, 6.1.1.6b), and an opponent's effect may target it
/// only where no further information is required (6.1.1.6e) - <see cref="HidesFrom"/>.
/// </para>
/// </remarks>
public sealed partial class VCardRules
{
    /// <summary>
    /// Option: the agreed Starting Player as a seat index (<c>"0"</c>, <c>"1"</c>). Without it the Starting Player is
    /// decided by a coin flip from the match's random source (6.1.1.2 lets the players agree on any method).
    /// </summary>
    /// <remarks>Set by the lesson (the learner goes first) and by unit fixtures; a room sends only its format.</remarks>
    public const string StartingPlayerKey = "vcard-starting-player";

    /// <summary>
    /// Room option: <c>"true"</c> deals every opening hand with one Power Level 8 VTuber chosen at random from the
    /// library instead of the reveal-and-redraw loop of 6.1.1.4b. Anything else, or absent, is the official rule.
    /// </summary>
    /// <remarks>
    /// Not a rule of the rulebook but a room's choice (the owner's request): the lobby offers it, the server puts
    /// <c>"true"</c> into a VCard room's options when it is on. A stacked library (<see cref="StackedLibraryKey"/>)
    /// ignores it. 6.1.1.4c is unchanged: nobody may shuffle a hand back voluntarily.
    /// </remarks>
    public const string OpeningHandAssistKey = "opening-hand-assist";

    /// <summary>
    /// Option <c>"true"</c>: card instance ids are dealt in an order that does not follow the deck list, so a
    /// face-down card's id says nothing about the card. A room sets it for every new match; a recording made
    /// without it is played with the old order.
    /// </summary>
    public const string OpaqueCardIdsKey = "vcard-opaque-card-ids";

    /// <summary>
    /// Fixture option: <c>"true"</c> starts the match the way rules version 9 did - seven cards without the redraw, no
    /// Board Setup, no Reveal Phase, the opening hands' Erupts at the end of setup, the first turn in Start of Turn.
    /// </summary>
    /// <remarks>
    /// <b>Not a rule, a unit fixture's prop</b>, like <see cref="StackedLibraryKey"/>. Engine tests that pin one later
    /// rule (an effect family, combat, the Power Level terms) would otherwise find the board filled with their own
    /// cards by the setup. No room, lesson, bot match, soak or two-person test sets it: the server passes only the
    /// format (and the opening-hand assist), and every path a player meets runs the real setup.
    /// </remarks>
    public const string OpenStartKey = "vcard-open-start";

    /// <summary>6.1.1: the Setup Phase. Published in <see cref="PlayerView.Phase"/> while Board Setup asks.</summary>
    public const string PhaseSetup = "Setup";

    /// <summary>6.1.1.6: the Reveal Phase at the start of each player's first turn, before its Draw Phase.</summary>
    public const string PhaseReveal = "Reveal";

    /// <summary>Keyword on the owner's view of a face-down VTuber (client contract; the opponent sees no name).</summary>
    public const string FaceDownTag = "vcard:face-down";

    /// <summary>Card tag: drawn during the Setup Phase, its Erupt waits for the end of its owner's Reveal Phase (8.1).</summary>
    private const string SetupDrawnTag = "vcard:setup-drawn";

    /// <summary>Delayed marker on a player: their first turn begins with the Reveal Phase (6.1.1.6a).</summary>
    private const string RevealDueKind = "vcard:reveal-due";

    /// <summary>Turn history key: a Turn Action of 6.2.2.2 was taken this turn (6.2.2.2a needs none).</summary>
    private const string TurnActionKey = "turn-action";

    /// <summary>Safety bound of the 6.1.1.4b loop; a legal deck (5.1.0.2) ends it long before.</summary>
    private const int MaxRedraws = 500;

    private const string RulesStepPrefix = "rules:";
    private const string BoardSetupStep = "rules:board-setup";
    private const string SetupEndStep = "rules:setup-end";
    private const string RevealStep = "rules:reveal";
    private const string MoveUpStep = "rules:move-up";
    private const string EvolveDrawStep = "rules:evolve-draw";
    private const string DiscardThreeStep = "rules:discard-three";

    private static bool OptionIsTrue(MatchConfig config, string key) =>
        config.Options.TryGetValue(key, out var value) && string.Equals(value?.Trim(), "true", StringComparison.OrdinalIgnoreCase);

    // ------------------------------------------------------------------------------------------ 6.1.1.2

    /// <summary>
    /// Rule 6.1.1.2: the players agree on who goes first by any method. The agreed seat when the match says so
    /// (<see cref="StartingPlayerKey"/>), otherwise a coin flip from the match's random source - deterministic per
    /// seed, so a replay starts with the same player.
    /// </summary>
    private static PlayerId ChooseStartingPlayer(MatchState state, MatchConfig config, IRandomSource rng, IEffectRuntime runtime,
        bool openStart)
    {
        if (config.Options.TryGetValue(StartingPlayerKey, out var agreed) && int.TryParse(agreed, out var seat)
            && seat >= 0 && seat < state.Players.Count)
        {
            var chosen = state.Players[seat];
            runtime.Log($"{chosen.DisplayName} goes first.");
            return chosen.Id;
        }

        // A fixture's open start (OpenStartKey) is rules version 9's start, where the first seat always began.
        if (openStart)
            return state.Players[0].Id;

        var starter = state.Players[rng.NextInt(state.Players.Count)];
        runtime.Log($"{starter.DisplayName} wins the coin flip and goes first.");
        return starter.Id;
    }

    // ------------------------------------------------------------------------------------------ 6.1.1.4

    private bool IsPowerLevel8Vt(MatchState state, CardInstanceId id) =>
        _catalogue.Find(state.Cards.Get(id).DefinitionId) is { Kind: VCardCardKind.Vt, PowerLevel: 8 };

    private bool HoldsPowerLevel8(MatchState state, ZoneId zone) => state.Zone(zone).Order.Any(id => IsPowerLevel8Vt(state, id));

    /// <summary>Draws up to <paramref name="count"/> cards, never more than the library holds (no empty-deck rule in setup).</summary>
    private static void DealFromLibrary(MatchState state, PlayerId player, IEffectRuntime runtime, int count)
    {
        var library = ZoneId.Of(ZoneKind.Library, player);
        for (var i = 0; i < count && state.Zone(library).Count > 0; i++)
            runtime.DrawCard(player);
    }

    /// <summary>
    /// Rule 6.1.1.4: one player's opening hand. 4a seven cards; 4b a hand without a PL8 VTuber is revealed, shuffled
    /// back and drawn again until it holds one; or, with the room's opening-hand assist, one PL8 VTuber of the library
    /// chosen at random and the rest drawn.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Neither path loops or throws without a PL8 VTuber.</b> A legal deck holds one (5.1.0.2), but a fixture or an
    /// uploaded edge case can bypass the validator: before every redraw the hand and the library are checked for a PL8
    /// at all, and without one the hand stands, with a log line. The Board Setup then places nothing for that player.
    /// </para>
    /// <para>
    /// <b>The assist reorders, then draws.</b> The chosen PL8 is put on top of the shuffled library and the hand is
    /// drawn as usual, so it is the same set as "move it to the hand, then draw six" while every card still arrives
    /// through the ordinary draw (its Erupt waits like any opening-hand card's, 8.1).
    /// </para>
    /// </remarks>
    private void DealOpeningHand(MatchState state, PlayerId player, IEffectRuntime runtime, IRandomSource rng, bool assist, bool stacked)
    {
        var library = ZoneId.Of(ZoneKind.Library, player);
        var hand = ZoneId.Of(ZoneKind.Hand, player);
        var size = _format.StartingHandSize;
        var name = state.Player(player).DisplayName;

        if (assist && !stacked)
        {
            var candidates = state.Zone(library).Order.Where(id => IsPowerLevel8Vt(state, id)).ToList();
            if (candidates.Count == 0)
            {
                runtime.Log($"{name} has no Power Level 8 VTuber in their deck; the opening hand stands.");
                DealFromLibrary(state, player, runtime, size);
                return;
            }

            var chosen = candidates[rng.NextInt(candidates.Count)];
            state.Zone(library).Remove(chosen);
            state.Zone(library).InsertAtTop(chosen);
            DealFromLibrary(state, player, runtime, size);
            return;
        }

        DealFromLibrary(state, player, runtime, size);
        if (!_format.MulliganUntilPowerLevel8)
            return;

        for (var redraws = 0; !HoldsPowerLevel8(state, hand); redraws++)
        {
            // The hand holds none (the loop's condition), so hand and library together hold one only in the library.
            if (!HoldsPowerLevel8(state, library))
            {
                runtime.Log($"{name} has no Power Level 8 VTuber in their deck; the opening hand stands.");
                return;
            }

            if (redraws >= MaxRedraws)
            {
                runtime.Log($"{name} still has no Power Level 8 VTuber after {MaxRedraws} redraws; the opening hand stands.");
                return;
            }

            // 6.1.1.4b: the hand is revealed (8.3.13.1: shown to the opponent - the log line is public), shuffled into
            // the deck, and the starting hand is drawn again.
            var shown = state.Zone(hand).Order.Select(id => state.Cards.GetDefinition(id).Name).ToList();
            runtime.Log($"{name} reveals an opening hand without a Power Level 8 VTuber: {string.Join(", ", shown)}.");
            foreach (var id in state.Zone(hand).Order.ToList())
                runtime.MoveCard(id, library);
            runtime.Shuffle(library);
            DealFromLibrary(state, player, runtime, size);
        }
    }

    // ------------------------------------------------------------------------------------------ 6.1.1.5

    /// <summary>The PL8 VTubers in a hand, best first: one whose evolution is in the same hand first, then hand order.</summary>
    private List<CardInstance> PowerLevel8InHand(MatchState state, PlayerId player)
    {
        var hand = state.Zone(ZoneId.Of(ZoneKind.Hand, player)).Order.Select(state.Cards.Get).ToList();
        var evolutions = hand.Select(card => _catalogue.Find(card.DefinitionId)?.EvolvesFrom).OfType<string>()
            .ToHashSet(StringComparer.Ordinal);
        return hand.Where(card => IsPowerLevel8Vt(state, card.Id))
            .OrderBy(card => evolutions.Contains(card.DefinitionId) ? 0 : 1)
            .ToList();
    }

    /// <summary>Puts a hand card face down onto a board spot (6.1.1.5a).</summary>
    private static void PlaceFaceDown(IEffectRuntime runtime, CardInstance card, ZoneId spot)
    {
        runtime.MoveCard(card.Id, spot);
        card.IsFaceDown = true;
        card.Tags.Remove(SetupDrawnTag); // revealed "as if drawn and played" (6.1.1.6b): its Erupt comes with the flip
    }

    /// <summary>
    /// Rule 6.1.1.5a for one player: exactly one PL8 VTuber from hand face down onto the Active Spot, then up to four
    /// more face down onto the Backstage (left-most free spot first, in the order chosen).
    /// </summary>
    /// <remarks>
    /// <b>A player without a PL8 VTuber in hand places nothing</b> (only possible for a deck that bypassed 5.1.0.2): the
    /// rule's "must" cannot be met, so the setup goes on, the log says so, and the empty Active Spot is filled by the
    /// first PL8 that player plays (<see cref="PlayFromHand"/>).
    /// </remarks>
    private bool BoardSetup(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime)
    {
        var player = new PlayerId(entry.Controller);
        var name = state.Player(player).DisplayName;

        // The player doing their Board Setup is the one who acts (a room's bot driver and the lesson read priority).
        state.PriorityPlayer = player;

        if (entry.Step == 0)
        {
            var candidates = PowerLevel8InHand(state, player);
            if (candidates.Count == 0)
            {
                runtime.Log($"{name} has no Power Level 8 VTuber in hand and places no VTuber.");
                return true;
            }

            CardInstance? active = null;
            if (entry.DecisionId != 0)
            {
                var answer = TakeAnswer(entry);
                active = candidates.FirstOrDefault(card => answer.Contains($"card:{card.Id.Value}")) ?? candidates[0];
            }
            else if (candidates.Count == 1)
            {
                active = candidates[0];
            }
            else
            {
                AskSetup(state, entry, runtime, player, candidates,
                    "Board Setup: choose the Power Level 8 VTuber you place face down in your Active Spot.", 1, 1);
                return false;
            }

            PlaceFaceDown(runtime, active, ActiveSpot(player));
            runtime.Log($"{name} places a VTuber face down in their Active Spot.");
            entry.Step = 1;
        }

        // 6.1.1.5a: "up to 4 additional PL8 VTubers from their hand to any of their Backstage Spots" - one VTuber at a time
        // (Step 1), then the Backstage Spot it goes to (Step 2, rules version 11: any free spot, G16; asked only when more than
        // one is free), until the player places none or has no PL8 VTuber or free spot left. Done counts the placed ones.
        while (true)
        {
            var free = Enumerable.Range(0, BackstageSlots).Where(slot => state.Zone(BackstageSlot(player, slot)).IsEmpty).ToList();
            if (entry.Step == 2)
            {
                var waiting = state.Cards.TryGet(new CardInstanceId(entry.Subject));
                var answer = TakeAnswer(entry);
                var slot = free.FirstOrDefault(candidate => answer.Contains(BackstageOptionId(candidate)), free.FirstOrDefault(-1));
                if (waiting is { Zone.Kind: ZoneKind.Hand } && slot >= 0)
                {
                    PlaceFaceDown(runtime, waiting, BackstageSlot(player, slot));
                    entry.Done++;
                }

                entry.Subject = 0;
                entry.Step = 1;
                continue;
            }

            var candidates = PowerLevel8InHand(state, player);
            if (candidates.Count == 0 || free.Count == 0)
                break;

            if (entry.DecisionId == 0)
            {
                AskSetup(state, entry, runtime, player, candidates,
                    "Board Setup: choose a Power Level 8 VTuber to place face down on your Backstage, or none to finish.", 0, 1);
                return false;
            }

            var picks = TakeAnswer(entry);
            var card = candidates.FirstOrDefault(candidate => picks.Contains($"card:{candidate.Id.Value}"));
            if (card is null)
                break;

            if (free.Count == 1)
            {
                PlaceFaceDown(runtime, card, BackstageSlot(player, free[0]));
                entry.Done++;
                continue;
            }

            entry.Subject = card.Id.Value;
            entry.Step = 2;
            Ask(state, entry, runtime, player, DecisionKind.ChooseOne,
                "Board Setup: choose the Backstage Spot for this VTuber.",
                free.Select(slot => new DecisionOption(BackstageOptionId(slot), $"Backstage Spot {slot + 1}")).ToList(), 1, 1);
            return false;
        }

        if (entry.Done == 1)
            runtime.Log($"{name} places a VTuber face down on their Backstage.");
        else if (entry.Done > 1)
            runtime.Log($"{name} places {entry.Done} VTubers face down on their Backstage.");
        return true;
    }

    /// <summary>
    /// The option id of one of the asker's own Backstage Spots (G16). Not <c>spot:</c>: the client maps those to the
    /// opponent's spots (statuses, 8.2.7.1), so an own spot is answered from the side list by its label.
    /// </summary>
    private static string BackstageOptionId(int slot) => $"backstage:{slot}";

    private void AskSetup(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime, PlayerId player,
        IReadOnlyList<CardInstance> candidates, string prompt, int min, int max) =>
        Ask(state, entry, runtime, player, DecisionKind.ChooseCard, prompt,
            candidates.Select(card => new DecisionOption($"card:{card.Id.Value}", state.Cards.GetDefinition(card.Id).Name, card.Id)).ToList(),
            min, max);

    /// <summary>6.1.1.5b: every player finished their Board Setup; the Starting Player's first turn begins with its Reveal Phase.</summary>
    private void EndSetup(MatchState state, PlayerId starter)
    {
        state.ActivePlayer = starter;
        state.PriorityPlayer = starter;
        state.Phase = PhaseReveal;
        TakeRevealDue(state, starter);
        Queue(state).Add(new VCardPendingEffect { Kind = RevealStep, Controller = starter.Value });
    }

    // ------------------------------------------------------------------------------------------ 6.1.1.6

    /// <summary>Whether a player's first turn is still to come (6.1.1.6a); consumes the marker when it is.</summary>
    private static bool TakeRevealDue(MatchState state, PlayerId player)
    {
        var delayed = state.Player(player).Delayed;
        var index = delayed.FindIndex(entry => entry.Kind == RevealDueKind);
        if (index < 0)
            return false;
        delayed.RemoveAt(index);
        return true;
    }

    /// <summary>The next VTuber 6.1.1.6b/c flips: the Active one, then the left-most face-down Backstage VTuber.</summary>
    private static CardInstance? NextFaceDown(MatchState state, PlayerId player) =>
        VtuberZones(player).SelectMany(zone => state.Zone(zone).Order).Select(state.Cards.Get).FirstOrDefault(card => card.IsFaceDown);

    /// <summary>
    /// One step of the Reveal Phase: flip the next face-down VTuber and trigger its effects as if it had been drawn and
    /// then played (6.1.1.6b/c), or - with none left - trigger the Erupts the setup held in hand (8.1) and end.
    /// </summary>
    /// <remarks>
    /// Everything the previous flip triggered resolves before the next flip (6.1.1.6c "After resolving the effects of
    /// their Active VTuber, ..."): while other entries wait in the queue, this step moves behind them.
    /// </remarks>
    private bool RevealNext(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime)
    {
        var player = new PlayerId(entry.Controller);
        var queue = Queue(state);
        if (queue.Count > 1)
        {
            queue.Add(new VCardPendingEffect { Kind = RevealStep, Controller = entry.Controller });
            return true;
        }

        if (NextFaceDown(state, player) is not { } card)
        {
            // 8.1 Erupt: "Once all VTubers have resolved their Effects during the Reveal Phase any Erupt Effects in hand
            // trigger" - the cards this player drew during the Setup Phase and still holds.
            foreach (var held in state.Zone(ZoneId.Of(ZoneKind.Hand, player)).Order.Select(state.Cards.Get).ToList())
            {
                if (held.Tags.Remove(SetupDrawnTag))
                    Enqueue(state, held, VCardTrigger.OnDraw, player, firstPlayed: false, programId: held.DefinitionId);
            }

            return true;
        }

        card.IsFaceDown = false;
        var name = state.Player(player).DisplayName;
        var cardName = state.Cards.GetDefinition(card.Id).Name;
        if (card.Zone.Kind == ZoneKind.ActiveSpot)
            runtime.Log($"{name} reveals {cardName} in their Active Spot.");
        else
            runtime.Log($"{name} reveals {cardName} on Backstage Spot {card.Zone.Slot + 1}.");

        // "as if that VTuber was drawn from their deck" - its Erupt (8.1) - "and then played from that Player's hand to
        // their Board": its Snap or Echo, and the play Passives of both sides (4.6.6), exactly as a play.
        Enqueue(state, card, VCardTrigger.OnDraw, player, firstPlayed: false, programId: card.DefinitionId);
        OnCardPlayed(state, card, _catalogue.Require(card.DefinitionId), runtime, evolved: false, by: player);
        queue.Add(new VCardPendingEffect { Kind = RevealStep, Controller = entry.Controller });
        return true;
    }

    /// <summary>The Reveal Phase of a player's first turn begins (6.1.1.6a), after the start-of-turn triggers.</summary>
    private void BeginReveal(MatchState state, PlayerId player, IEffectRuntime runtime)
    {
        Queue(state).Add(new VCardPendingEffect { Kind = RevealStep, Controller = player.Value });
        Pump(state, runtime);
    }

    /// <summary>
    /// Rule 6.1.1.6e: an opponent's face-down VTuber may be targeted only when no further information is required -
    /// a target phrase that names a level, an element, another element or a keyword passes over it.
    /// </summary>
    private static bool HidesFrom(CardInstance card, PlayerId you, VCardTarget target) =>
        card.IsFaceDown && card.Controller != you
        && (target.Level is not null || target.Levels is not null || target.Element is not null || target.NotElement is not null
            || target.DifferentElement || target.Keyword is not null);

    // ------------------------------------------------------------------------------------------ 1.1.0.5

    /// <summary>
    /// Rule 1.1.0.5: outside of combat, a player whose Active Spot is empty and who controls a Backstage VTuber must move
    /// one into the Active Spot. Checked whenever nothing else waits (no effect, no open Queue, not in setup or after
    /// combat, whose own step 7.4.1.2 does it).
    /// </summary>
    private void SettleActiveSpots(MatchState state, IEffectRuntime runtime)
    {
        if (EffectsPending(state) || Timing(state) is not null || state.Phase == PhaseSetup || GetOutcome(state) is not null)
            return;

        foreach (var player in state.TurnOrder)
        {
            if (state.Zone(ActiveSpot(player)).IsEmpty
                && Enumerable.Range(0, BackstageSlots).Any(slot => state.Zone(BackstageSlot(player, slot)).Count > 0))
                Queue(state).Add(new VCardPendingEffect { Kind = MoveUpStep, Controller = player.Value });
        }

        if (EffectsPending(state))
            Pump(state, runtime);
    }

    private bool MoveUpForEmptyActiveSpot(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime)
    {
        var player = new PlayerId(entry.Controller);
        if (state.Zone(ActiveSpot(player)).Count > 0)
            return true;

        var backstage = Enumerable.Range(0, BackstageSlots)
            .SelectMany(slot => state.Zone(BackstageSlot(player, slot)).Order).Select(state.Cards.Get)
            .OrderByDescending(card => BackstagePowerLevelOf(state, ActiveMascot(state, player), card))
            .ThenBy(card => card.Zone.Slot)
            .ToList();
        if (backstage.Count == 0)
            return true;

        CardInstance chosen;
        if (entry.DecisionId != 0)
        {
            var answer = TakeAnswer(entry);
            chosen = backstage.FirstOrDefault(card => answer.Contains($"card:{card.Id.Value}")) ?? backstage[0];
        }
        else if (backstage.Count == 1)
        {
            chosen = backstage[0];
        }
        else
        {
            var options = backstage.Select(card => new DecisionOption($"card:{card.Id.Value}", CardLabel(state, card), card.Id)).ToList();
            Ask(state, entry, runtime, player, DecisionKind.ChooseTarget,
                "Your Active Spot is empty: choose the Backstage VT that moves to your Active Spot (1.1.0.5).", options, 1, 1);
            return false;
        }

        MoveVt(state, runtime, chosen, ActiveSpot(player));
        return true;
    }

    // ------------------------------------------------------------------------------------------ 4.1.1.5b / 4.1.1.6b

    /// <summary>
    /// Queues the evolution's draw - one card for PL8 to PL9 (4.1.1.5b), two for PL9 to PL10 (4.1.1.6b) - between the
    /// "When" and the "After" effects of the evolution (4.6.6.2: a "When" effect resolves before the evolution has
    /// finished, the rulebook's own example draws its two cards after the Burn).
    /// </summary>
    private static void QueueEvolutionDraw(MatchState state, PlayerId player, int fromLevel, long evolved = 0)
    {
        var cards = fromLevel switch { 8 => 1, 9 => 2, _ => 0 };
        if (cards > 0) // [final8] Subject: the evolved VTuber, for Sweet Doughmain's "a different VT"
            Queue(state).Add(new VCardPendingEffect { Kind = EvolveDrawStep, Controller = player.Value, Tally = cards, Subject = evolved });
    }

    // ------------------------------------------------------------------------------------------ 6.2.2.2a

    /// <summary>Permission id of the turn action "discard three cards, draw two" (6.2.2.2a).</summary>
    public const string DiscardThreeDrawTwoId = "vcard:discard-three-draw-two";

    /// <summary>
    /// Rule 6.2.2.2a, after the action was taken: the player discards three cards from hand (chosen when there is a
    /// choice), draws two, and the Turn End Phase begins at once.
    /// </summary>
    private bool DiscardThreeDrawTwo(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime)
    {
        var player = new PlayerId(entry.Controller);
        var hand = state.Zone(ZoneId.Of(ZoneKind.Hand, player)).Order.Select(state.Cards.Get).ToList();
        List<CardInstance> discarded;
        List<string>? replay = null;
        if (entry.DecisionId != 0)
        {
            var answer = TakeAnswer(entry);
            replay = answer;
            discarded = hand.Where(card => answer.Contains($"card:{card.Id.Value}")).Take(3).ToList();
            discarded.AddRange(hand.Except(discarded).Take(3 - discarded.Count));
        }
        else if (hand.Count <= 3)
        {
            discarded = hand;
        }
        else
        {
            var options = hand.Select(card => new DecisionOption($"card:{card.Id.Value}", state.Cards.GetDefinition(card.Id).Name, card.Id)).ToList();
            Ask(state, entry, runtime, player, DecisionKind.ChooseCard, "Choose three cards to discard; then you draw two (6.2.2.2a).",
                options, 3, 3);
            return false;
        }

        if (HoldDiscard9(state, entry, discarded, replay)) // [final9] the World's discard question first
            return false;
        foreach (var card in discarded)
            Discard9(state, entry, runtime, card); // a card returned to the deck instead: the Turn Action was still taken
        DrawCards(state, runtime, player, 2); // [cards3] a Havoc draw cap binds it too

        // "When this Turn Action is taken, it automatically begins a Player's Turn End Phase."
        state.Phase = PhaseTurnEnd;
        OnTurnEndBegins(state, runtime);
        return true;
    }

    // ------------------------------------------------------------------------------------------ dispatch

    /// <summary>Whether a queue entry is one of this file's rules steps (the effect queue hands those over here).</summary>
    private static bool IsRulesStep(VCardPendingEffect entry) => entry.Kind.StartsWith(RulesStepPrefix, StringComparison.Ordinal);

    /// <summary>Runs one rules step. True when it is finished, false while it waits for an answer.</summary>
    private bool AdvanceRulesStep(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime)
    {
        switch (entry.Kind)
        {
            case BoardSetupStep:
                return BoardSetup(state, entry, runtime);

            case SetupEndStep:
                EndSetup(state, new PlayerId(entry.Controller));
                return true;

            case RevealStep:
                return RevealNext(state, entry, runtime);

            case MoveUpStep:
                return MoveUpForEmptyActiveSpot(state, entry, runtime);

            case EvolveDrawStep when EvolveDrawRule8(state) is { } replaced:
                return ReplaceEvolveDraw8(state, entry, runtime, replaced.World, replaced.Amount); // [final8] Sweet Doughmain

            case EvolveDrawStep:
            {
                // [cards3] Havoc: "Your Opp. draws 1 extra card when evolving VT's this turn"; a draw cap binds it too.
                var evolver = new PlayerId(entry.Controller);
                DrawCards(state, runtime, evolver, entry.Tally + TurnCount(state, evolver, VCardRestrictions.EvolveExtraDraw));
                return true;
            }

            case DiscardThreeStep:
                return DiscardThreeDrawTwo(state, entry, runtime);

            case InterruptStep:
                return ResolveInterrupt(state, entry, runtime); // [cards3] VCardRules.Effects.Cards3.cs

            case AlleyStep9:
                return ArtistAlley9(state, entry, runtime); // [final9] VCardRules.Effects.Final9.cs

            default:
                return true;
        }
    }
}
