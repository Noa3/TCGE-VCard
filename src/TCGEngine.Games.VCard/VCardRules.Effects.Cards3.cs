// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>
/// Round 4, engineer cards3: Cancel (8.3.4), Immediate copies (4.6.1), the Lock a Reinforcement stops, Mana that arrives
/// with the next turn, returning an Ally to the hand.
/// </summary>
public sealed partial class VCardRules
{
    /// <summary>
    /// Card tag of a card played as a copy of another (Doppelganger, "play this as a copy of it immediately"): the copied
    /// identity follows the prefix. Removed when the card leaves the board (<see cref="OnCardZoneChanged"/>).
    /// </summary>
    private const string CopyTagPrefix = "vcard:copy-of:";

    /// <summary>Turn history key: a VTuber whose Lock an effect stopped ("cannot be Locked this turn"), per card id.</summary>
    private const string LockBarredPrefix = "lock-barred:";

    /// <summary>Delayed kind of "Generate(X) at the start of your next turn": X Mana for that player then (8.1 Generate).</summary>
    private const string GenerateLaterKind = "vcard:generate-later";

    /// <summary>Turn history key: Shift D's "You cannot play another Reinforcement this turn".</summary>
    private const string NoReinforcementsFact = "no-reinforcements";

    // The effect events a window opens for while an effect resolves (4.6.3.1 "or Effect being triggered"): Queue item kinds.
    private const string EventMoveAttempt = "event:move-attempt";
    private const string EventSwap = "event:swap";
    private const string EventStatus = "event:status";
    private const string EventBuff = "event:buff";
    private const string EventReveal = "event:reveal";
    private const string EventSnapOrEcho = "event:snap-or-echo";
    private const string EventCrit = "event:crit";

    /// <summary>The effect-queue step that resolves the responses of a window opened while an effect resolves.</summary>
    private const string InterruptStep = "rules:interrupt";

    /// <summary>
    /// [cards3] 4.6.3.1: a Reinforcement answers an effect being triggered as well as a Turn Action. While an effect
    /// resolves and does something the other player holds an answering Reinforcement for (a swap, a status, a Buff, a reveal,
    /// a Snap or Echo triggering), the effect pauses at that point and that player gains priority in a window of its own
    /// (<see cref="VCardEffectContext.Interrupt"/>): the same Pass / Play offers as the Queue of a Turn Action, the same
    /// priority passing (4.6.4.5), responses to responses included. When it resolves, its Reinforcements resolve top down
    /// (4.6.3.2: on top of the Queue) and then the paused effect goes on. Nobody holds such a Reinforcement: no window, no
    /// stop (as for a Turn Action). One window at a time: an event inside a response's own effect opens none.
    /// </summary>
    private bool OpenEffectWindow(MatchState state, VCardPendingEffect entry, VCardQueueItem item)
    {
        if (item.Kind == EventSwap)
            RaiseWatch5(state, VCardWatchEvents.Swap, new PlayerId(item.Player), null); // [v1] the one place every swap passes
        if (Effects(state)?.Interrupt is not null)
            return false;
        var responder = OpponentOf(state, new PlayerId(item.Player));
        if (ResponsesTo(state, responder, [item]).Count == 0)
            return false;

        Queue(state); // the context that carries the window
        Effects(state)!.Interrupt = new VCardTiming { Items = [item], Priority = responder.Value };
        state.PriorityPlayer = responder;
        entry.Paused = true;
        return true;
    }

    /// <summary>
    /// The window's responses resolve one at a time, top down, each before the next (4.6.4.7) and all before the paused
    /// effect: the step resolves the top one with the effect queue's rest set aside, then comes back behind its effects.
    /// The event item itself is not resolved - it is the paused effect, which goes on when the window is gone.
    /// </summary>
    private bool ResolveInterrupt(MatchState state, VCardPendingEffect step, IEffectRuntime runtime)
    {
        var context = Effects(state)!;
        if (context.Interrupt is not { } window)
            return true;

        var queue = context.Queue;
        var next = window.Items.LastOrDefault(item => !item.Kind.StartsWith("event:", StringComparison.Ordinal));
        if (next is null)
        {
            context.Interrupt = null;
            state.PriorityPlayer = state.ActivePlayer;
            if (queue.FirstOrDefault(pending => pending.Paused) is { } paused)
            {
                paused.Paused = false;
                paused.Stopped = window.Stopped;
                paused.Recrit = window.Recrit;
            }

            return true;
        }

        window.Items.Remove(next);
        var index = queue.IndexOf(step);
        var rest = queue.Skip(index + 1).ToList();
        queue.RemoveRange(index + 1, rest.Count);
        var before = queue.Count;
        ResolveItem(state, next, runtime);

        // What the event showed the response: the revealed cards ("discard 1 of the revealed cards"), the status to move,
        // the effect to copy.
        var answeredEvent = window.Items.FirstOrDefault(item => item.Kind.StartsWith("event:", StringComparison.Ordinal));
        foreach (var effect in queue.Skip(before).Where(pending => pending.Source == next.Card && pending.Kind == "ability"))
        {
            if (answeredEvent is null)
                break;
            effect.Revealed = answeredEvent.Revealed.ToList();
            effect.RevealedOwner = answeredEvent.RevealedOwner;
            effect.EventToken = answeredEvent.Token;
            effect.EventTokenCount = answeredEvent.TokenCount;
            effect.EventSpot = answeredEvent.Spot;
            effect.EventProgram = answeredEvent.ProgramId;
            effect.EventAbility = answeredEvent.Ability;
            if (answeredEvent.Subject != 0)
                effect.Subject = answeredEvent.Subject;
        }

        queue.Add(new VCardPendingEffect { Kind = InterruptStep });
        queue.AddRange(rest);
        return true;
    }

    /// <summary>The event item of an effect for the player who resolves it.</summary>
    private static VCardQueueItem EffectEvent(string kind, VCardPendingEffect entry, PlayerId actor, long subject = 0) =>
        new() { Kind = kind, Card = entry.Source, Player = actor.Value, Subject = subject };

    /// <summary>The identity a card is a copy of, or null (<see cref="CopyTagPrefix"/>).</summary>
    private static string? CopiedId(CardInstance card) =>
        card.Tags.FirstOrDefault(tag => tag.StartsWith(CopyTagPrefix, StringComparison.Ordinal)) is { } tag ? tag[CopyTagPrefix.Length..] : null;

    /// <summary>Whether an effect stopped this card's Lock this turn (Green Gang: "that VT ... cannot be Locked this turn").</summary>
    private bool LockBarred(MatchState state, PlayerId player, CardInstance card) =>
        TurnCount(state, player, LockBarredPrefix + card.Id.Value) > 0 || LockBarred5(state, player, card); // [v1]

    /// <summary>The instructions of this file; Stop for a kind no engine code knows (the reader must not admit it).</summary>
    private StepOutcome PerformCards3(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, string name)
    {
        switch (step.Kind)
        {
            case VCardInstructionKind.CancelAnswered:
                return CancelAnswered(state, entry, runtime) ? StepOutcome.Done : StepOutcome.Stop;

            case VCardInstructionKind.CopyAnswered:
                return CopyAnswered(state, entry, runtime, you);

            case VCardInstructionKind.CancelLock:
            {
                // Green Gang, on a failed Crit: the Lock it answers is undone - the card Unlocks, its Lock effect never triggers -
                // and the card cannot be Locked again this turn (its controller's history, cleared when a turn starts).
                if (state.Cards.TryGet(new CardInstanceId(entry.Subject)) is not { } locked || !CancelQueued(state, runtime, locked.Id.Value))
                    return StepOutcome.Stop;
                BumpTurn(state, locked.Controller, LockBarredPrefix + locked.Id.Value);
                runtime.Log($"{state.Cards.GetDefinition(locked.Id).Name} does not Lock.");
                return StepOutcome.Done;
            }

            case VCardInstructionKind.GenerateNextTurn:
                // 8.1 Generate: the Mana is given when the effect triggers - at the start of this player's next turn.
                state.Player(you).Delayed.Add(new DelayedEffect(PhaseStartOfTurn, null, GenerateLaterKind, step.Amount,
                    state.TurnNumber.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                return StepOutcome.Done;

            case VCardInstructionKind.ReturnAllyToHand:
                // 8.2.11.1: an Ally attached to one of your VTubers goes back to its owner's hand.
                return ChooseCards(state, entry, runtime, you, AttachedAllies(state, you), 1, false, name, step.Text, chosen =>
                {
                    foreach (var ally in chosen)
                        runtime.MoveCard(ally.Id, ZoneId.Of(ZoneKind.Hand, ally.Owner));
                });

            case VCardInstructionKind.DiscardThisAlly:
            {
                if (state.Cards.TryGet(new CardInstanceId(entry.Source)) is not { Zone.Kind: ZoneKind.AttachedSupport } ally)
                    return StepOutcome.Stop;
                entry.Host = HostOf(state, ally)?.Id.Value ?? 0; // "this VT" afterwards: the VTuber it was attached to
                runtime.MoveCard(ally.Id, ZoneId.Of(ZoneKind.Graveyard, ally.Owner));
                return StepOutcome.Done;
            }

            case VCardInstructionKind.StopEvent:
                // Restraining Order: the window it answered was opened before the move; the paused effect skips it.
                if (Effects(state)?.Interrupt is not { } window)
                    return StepOutcome.Stop;
                window.Stopped = true;
                runtime.Log($"{name} stops the move.");
                return StepOutcome.Done;

            case VCardInstructionKind.MoveStatus:
                return MoveStatus(state, entry, step, runtime, you, name);

            case VCardInstructionKind.RepeatCrit:
                // Swagger's Helmet: the coins the window answered are flipped again when the paused effect goes on.
                if (Effects(state)?.Interrupt is not { } crit)
                    return StepOutcome.Stop;
                crit.Recrit = true;
                return StepOutcome.Done;

            case VCardInstructionKind.CopyTriggered:
            {
                // Shift D (4.6.1, Immediate): the triggered Snap or Echo, copied for this player, resolves right behind this
                // line - before the original, which waits behind the window. The copy has no card of its own: "this VT"
                // in it names nothing.
                if (entry.EventProgram is not { } program || ReadingOf(program).Program is not { } copied || entry.EventAbility >= copied.Abilities.Count)
                    return StepOutcome.Stop;
                var queue = Queue(state);
                queue.Insert(Math.Min(queue.IndexOf(entry) + 1, queue.Count), new VCardPendingEffect
                {
                    CardId = program, Controller = you.Value, Ability = entry.EventAbility, TriggerOffered = true,
                });
                runtime.Log($"{state.Player(you).DisplayName} copies the effect of {_catalogue.Require(program).Name}.");
                return StepOutcome.Done;
            }

            case VCardInstructionKind.NoMoreReinforcements:
                BumpTurn(state, you, NoReinforcementsFact);
                return StepOutcome.Done;

            default:
                return PerformTriggers5(state, entry, step, runtime, you, name); // [v1] VCardRules.Effects.Triggers5.cs, then [choices5]
        }
    }

    // ------------------------------------------------------------------------------------------ effect-event windows

    /// <summary>
    /// 8.1 Crit: the flipping player flips (Crit(X): X coins); Heads is a success, Tails a fail. [cards3] "After your Opp.
    /// Crits" (Swagger's Helmet): the other player may answer the flip before it is read - the line waits in a window and
    /// comes back to <see cref="AfterCritWindow"/>.
    /// </summary>
    private LineVerdict TossCrit(MatchState state, VCardPendingEffect entry, VCardLine line, IEffectRuntime runtime, PlayerId flipper, int crit)
    {
        FlipCrit7(state, entry, line, runtime, flipper, crit); // [final7] VCardRules.Effects.Final7.cs
        if ((entry.Successes == 0 || (SeparateCrits7(line) && entry.Fails > 0))
            && StartRetry7(state, entry, runtime, flipper, CritRetryGate7)) // [final7] WIP's retry
            return LineVerdict.Wait;
        return FinishCrit7(state, entry, line, runtime, flipper, crit);
    }

    /// <summary>What the flipped coins make of the line: its instructions, its "On fail" ones, or nothing.</summary>
    private static LineVerdict CritVerdict(VCardPendingEffect entry, VCardLine line, int crit)
    {
        if (crit > 1)
            return entry.Successes > 0 || line.Steps.Any(step => step.Count is { Kind: VCardCountKind.FlipBelow }) // [choices5] "Crit(2): If both fail, X."
                ? LineVerdict.Run : LineVerdict.Skip;
        if (entry.Successes == 1)
            return line.Steps.Count > 0 ? LineVerdict.Run : LineVerdict.Skip;
        return line.OnFail is { Count: > 0 } ? LineVerdict.RunFail : LineVerdict.Skip;
    }

    /// <summary>
    /// Back from the window after a Crit: the coins are read as they lie, or - "they must attempt that Crit again" - flipped
    /// again by the same player (the gates, the condition and the costs are not looked at again: the effect already
    /// triggered; the new flip is the Crit that counts, and it can be answered in its turn).
    /// </summary>
    private LineVerdict AfterCritWindow(MatchState state, VCardPendingEffect entry, VCardLine line, IEffectRuntime runtime, PlayerId you)
    {
        entry.CritStage = 0;
        var gate = line.Gates.First(gate => gate.Kind == VCardGateKind.Crit);
        var crit = gate.Count is null ? Math.Max(1, gate.Amount) : entry.CritCoins; // [choices5] a counted Crit's coins
        if (!entry.Recrit)
            return CritVerdict(entry, line, crit);

        entry.Recrit = false;
        var flipper = gate.Who == VCardSide.Opponent ? OpponentOf(state, you) : you;
        runtime.Log($"{state.Player(flipper).DisplayName} attempts the Crit again.");
        return TossCrit(state, entry, line, runtime, flipper, crit);
    }

    /// <summary>A Snap or Echo effect triggering (4.4.3.1, 4.4.4.1-2): the ability on play or at the end of the After Combat Phase.</summary>
    private bool IsSnapOrEchoTrigger(VCardPendingEffect entry, VCardAbility ability) =>
        entry.Source != 0 && ability.Trigger is VCardTrigger.OnPlay or VCardTrigger.EndOfAfterCombat
        && _catalogue.Find(entry.CardId) is { Kind: VCardCardKind.Vt or VCardCardKind.Mascot } card
        && EffectTypes.EffectTypeOf(card) is VCardEffectType.Snap or VCardEffectType.Echo;

    /// <summary>
    /// A swap of the resolving player's own VTubers: "When your Opp. attempts to move or swap ..." before it (and a response
    /// may stop it: then it did not happen, and what the comma ties to it does not either, 4.5.2.2), "After your Opp. swaps
    /// the position of VT's they control" after it.
    /// </summary>
    private StepOutcome SwapWithWindows(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, string name)
    {
        var self = ThisVt(state, state.Cards.TryGet(new CardInstanceId(entry.Source)));
        if (entry.EventStage == 0 && (Restricted(state, you, VCardStanding.NoSwaps) || NoSwapUntilCombat5(state, you))) // [choices5]
            return StepOutcome.Stop; // [v1] "Your Opp. cannot swap the positions of their VT's next turn"
        if (entry.EventStage == 0)
        {
            entry.EventStage = 1;
            var possible = MovableCount6(state, you) >= 2 && (step.Kind == VCardInstructionKind.Swap || (self is not null && !Anchored6(state, self))); // [final6]
            if (possible && OpenEffectWindow(state, entry, EffectEvent(EventMoveAttempt, entry, you)))
                return StepOutcome.Waiting;
        }

        if (entry.Stopped)
        {
            entry.Stopped = false;
            return StepOutcome.Stop;
        }

        if (entry.EventStage == 1)
        {
            StepOutcome outcome;
            if (step.Kind == VCardInstructionKind.Swap)
            {
                outcome = SwapVts(state, entry, step, runtime, you, name);
            }
            else if (self is null || (entry.DecisionId == 0 ? Movable6(state, runtime, [self]).Count == 0 : Anchored6(state, self))) // [final6]
            {
                outcome = StepOutcome.Stop;
            }
            else
            {
                var others = OwnVts(state, you).Where(card => card.Id != self.Id && !Anchored6(state, card)).ToList(); // [final6]
                outcome = ChooseCards(state, entry, runtime, you, others, 1, false, name, step.Text, chosen =>
                {
                    var other = chosen[0];
                    var (mine, theirs) = (self.Zone, other.Zone);
                    MoveVt(state, runtime, self, theirs);
                    MoveVt(state, runtime, other, mine);
                });
            }

            if (outcome != StepOutcome.Done)
                return outcome;
            entry.EventStage = 2;
        }

        if (entry.EventStage == 2)
        {
            entry.EventStage = 3;
            if (OpenEffectWindow(state, entry, EffectEvent(EventSwap, entry, you)))
                return StepOutcome.Waiting;
        }

        return StepOutcome.Done;
    }

    /// <summary>A token put on VTubers: a Buff on one's own ("After your Opp. Buffs a VT they control") or a status on the other
    /// player's ("When your Opp. applies a status effect") opens a window once it is there.</summary>
    private StepOutcome TokenWithWindow(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, string name)
    {
        var token = step.Token!;
        var buff = token is VCardTokens.Food or VCardTokens.Bless or VCardTokens.Bolster;

        if (entry.EventStage == 0)
        {
            entry.EventStage = 1;
            entry.EventHits = entry.Hits;
        }

        if (entry.EventStage == 1)
        {
            var outcome = Targeted(state, entry, step, runtime, you, name);
            if (outcome != StepOutcome.Done)
                return outcome;
            entry.EventStage = 2;
        }

        if (entry.EventStage == 2)
        {
            entry.EventStage = 3;
            if (!buff && VCardTokens.VtStatuses.Contains(token) && entry.Hits > entry.EventHits)
                BumpTurn(state, you, StatusAppliedFact); // "If you applied a status effect this turn" (Goro)
            if (entry.Hits > entry.EventHits && state.Cards.TryGet(new CardInstanceId(entry.Subject)) is { } hit && hit.CounterTotal(token) > 0
                && (buff ? hit.Controller == you : hit.Controller != you && VCardTokens.VtStatuses.Contains(token)))
            {
                var item = EffectEvent(buff ? EventBuff : EventStatus, entry, you, hit.Id.Value);
                item.Token = token;
                item.TokenCount = Math.Max(1, step.Amount);
                if (OpenEffectWindow(state, entry, item))
                    return StepOutcome.Waiting;
            }
        }

        return StepOutcome.Done;
    }

    /// <summary>A Burn or Fracture put on the other player's spot ("When your Opp. applies a status effect").</summary>
    private StepOutcome SpotStatusWithWindow(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, PlayerId opponent, string name)
    {
        if (entry.EventStage < 2)
        {
            entry.EventStage = 1;
            entry.EventSpot = null;
            var outcome = SpotStatus(state, entry, step, runtime, you, opponent, name);
            if (outcome != StepOutcome.Done)
                return outcome;
            entry.EventStage = 2;
        }

        if (entry.EventStage == 2)
        {
            entry.EventStage = 3;
            if (entry.EventSpot is not null)
                BumpTurn(state, you, StatusAppliedFact); // "If you applied a status effect this turn" (Goro)
            if (entry.EventSpot is { } spot)
            {
                var item = EffectEvent(EventStatus, entry, you);
                item.Token = step.Token;
                item.Spot = spot;
                if (OpenEffectWindow(state, entry, item))
                    return StepOutcome.Waiting;
            }
        }

        return StepOutcome.Done;
    }

    /// <summary>"Reveal the top N cards of your deck" (public, 8.3.13): "After your Opp. reveals 1 or more cards from their deck" answers while they wait for a place.</summary>
    private StepOutcome RevealTopWithWindow(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, PlayerId opponent, string name, IReadOnlyList<VCardLine> lines)
    {
        if (entry.EventStage < 2)
        {
            entry.EventStage = 1;
            var outcome = RevealTop(state, entry, step, runtime, you, opponent, name, lines);
            if (outcome != StepOutcome.Done)
                return outcome;
            entry.EventStage = 2;
        }

        if (entry.EventStage == 2)
        {
            entry.EventStage = 3;
            if (!step.Private && step.Side == VCardSide.You && entry.Revealed.Count > 0)
            {
                var item = EffectEvent(EventReveal, entry, you);
                item.Revealed = entry.Revealed.ToList();
                item.RevealedOwner = entry.RevealedOwner;
                if (OpenEffectWindow(state, entry, item))
                    return StepOutcome.Waiting;
            }
        }

        return StepOutcome.Done;
    }

    /// <summary>
    /// Let's Play: "you may move it to a different spot or VT you control" - the status the other player just applied to one
    /// of this player's VTubers or spots goes to another of theirs that may hold it (8.2.7.4/8.2.7.5, Burn and Submerge do not
    /// stack). "It" is what that application put there: its tokens (8.2.7.6; "Decay ... by 2" is two), as many as are still
    /// there. A status applied to several VTubers at once is answered for the last one.
    /// </summary>
    private StepOutcome MoveStatus(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime, PlayerId you,
        string name)
    {
        if (entry.EventToken is not { } token)
            return StepOutcome.Stop;

        if (entry.EventSpot is { } spotKey)
        {
            var pool = state.Player(you).Resources;
            if (pool[spotKey] <= 0)
                return StepOutcome.Stop;
            var spots = VtuberZones(you).Where(spot => VCardTokens.SpotKey(token, spot) != spotKey)
                .Where(spot => VCardTokens.SpotStatuses.All(other => other == token || pool[VCardTokens.SpotKey(other, spot)] == 0))
                .Where(spot => token != VCardTokens.Burn || pool[VCardTokens.SpotKey(token, spot)] == 0)
                .ToList();

            void MoveTo(ZoneId spot)
            {
                pool.Add(spotKey, -1);
                pool.Add(VCardTokens.SpotKey(token, spot), 1);
            }

            if (entry.DecisionId != 0)
            {
                var answer = TakeAnswer(entry);
                var chosen = spots.FirstOrDefault(spot => answer.Contains(OwnSpotOptionId(spot)));
                if (chosen == default)
                    return StepOutcome.Stop;
                MoveTo(chosen);
                return StepOutcome.Done;
            }

            if (spots.Count == 0)
                return StepOutcome.Stop;
            if (spots.Count == 1)
            {
                MoveTo(spots[0]);
                return StepOutcome.Done;
            }

            var options = spots.Select(spot => new DecisionOption(OwnSpotOptionId(spot), OwnSpotLabel(state, spot))).ToList();
            return Ask(state, entry, runtime, you, DecisionKind.ChooseTarget, $"{name}: choose the spot for \"{step.Text}\".", options, 1, 1);
        }

        if (state.Cards.TryGet(new CardInstanceId(entry.Subject)) is not { } holder || holder.CounterTotal(token) <= 0)
            return StepOutcome.Stop;
        var candidates = OwnVts(state, you).Where(vt => vt.Id != holder.Id && TokenAllowed(vt, token, you, self: null, ownStatus: true)
            && !BuffBarred5(state, vt, token)).ToList(); // [v1]
        var moved = Math.Min(holder.CounterTotal(token), Math.Max(1, entry.EventTokenCount));
        return ChooseCards(state, entry, runtime, you, candidates, 1, false, name, step.Text, chosen =>
        {
            AddToken(holder, token, -moved);
            holder.Counters.RemoveAll(counter => counter.Type == token && counter.Amount <= 0);
            AddToken(chosen[0], token, moved);
            if (token == VCardTokens.Submerge)
            {
                // 8.1 Submerge: the newly Submerged VTuber's Allies go.
                foreach (var ally in AlliesOn(state, chosen[0]))
                    runtime.MoveCard(ally.Id, ZoneId.Of(ZoneKind.Graveyard, ally.Owner));
            }
        });
    }

    /// <summary>An option naming one of the asked player's own spots (not <c>spot:</c>, which the client reads as the opponent's).</summary>
    private static string OwnSpotOptionId(ZoneId spot) => spot.Kind == ZoneKind.ActiveSpot ? "own-spot:active" : $"own-spot:backstage:{spot.Slot}";

    /// <summary>The label of one of the asked player's own spots: a whole literal per case (for the translators).</summary>
    private string OwnSpotLabel(MatchState state, ZoneId spot)
    {
        var occupant = state.Zone(spot).Order.Select(id => state.Cards.GetDefinition(id).Name).FirstOrDefault();
        var number = spot.Slot + 1;
        if (spot.Kind == ZoneKind.ActiveSpot)
            return occupant is null ? "Your Active Spot (empty)" : $"Your Active Spot ({occupant})";
        return occupant is null ? $"Your Backstage Spot {number} (empty)" : $"Your Backstage Spot {number} ({occupant})";
    }

    /// <summary>
    /// 8.3.4.1: the card whose play the effect answers is cancelled - discarded without triggering its effect. On the Queue
    /// its item is marked (it still counts as played when it resolves, 8.3.4.2); already resolving (a play Passive's "When
    /// your Opp. plays a Support" runs before the card's own effect), its waiting effects are removed and it is discarded.
    /// </summary>
    private bool CancelAnswered(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime)
    {
        if (entry.Answered == 0 || state.Cards.TryGet(new CardInstanceId(entry.Answered)) is not { } card)
            return false;
        if (CancelQueued(state, runtime, card.Id.Value))
            return true;

        // Resolving now: its own effects wait behind this one in the effect queue (the played card's program, its source).
        var queue = Queue(state);
        var programId = ProgramIdOf(card);
        var removed = queue.RemoveAll(pending => pending != entry && pending.Source == card.Id.Value
                                                 && (pending.Kind == "ability" && pending.CardId == programId || pending.Kind == "discard-boost"));
        if (removed == 0 && !IsBoardZone(card.Zone))
            return false;
        if (card.Zone.Kind != ZoneKind.Graveyard)
            runtime.MoveCard(card.Id, ZoneId.Of(ZoneKind.Graveyard, card.Owner));
        runtime.Log($"{state.Cards.GetDefinition(card.Id).Name} is cancelled.");
        return true;
    }

    /// <summary>
    /// Doppelganger (4.6.1, Immediate): "play this as a copy of it immediately". The source card becomes a copy of the
    /// answered Support and its effect triggers now for the source's controller: a Boost's effect runs at once (before
    /// anything else waiting), an Ally stays attached to that player's Active VTuber as the Ally. A copied Reinforcement's
    /// own condition names its player's opponent's event, which the copying player did not see - by the card's
    /// clarification ("If the copied card has a requirement ... not met, the copied effect will not trigger") nothing
    /// happens.
    /// </summary>
    private StepOutcome CopyAnswered(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime, PlayerId you)
    {
        if (state.Cards.TryGet(new CardInstanceId(entry.Source)) is not { Zone.Kind: ZoneKind.AttachedSupport } self
            || state.Cards.TryGet(new CardInstanceId(entry.Answered)) is not { } original
            || _catalogue.Find(original.DefinitionId) is not { Kind: VCardCardKind.Support } copied)
            return StepOutcome.Stop;

        var subtype = EffectTypes.SubtypeOf(copied);
        if (subtype == VCardSupportSubtype.Reinforcement || !ReadingOf(copied.Id).Supported)
            return StepOutcome.Done;

        if (subtype == VCardSupportSubtype.Ally)
        {
            // An Ally is attached to a VTuber its player controls (4.1.3.5c): the Active one, as a played Ally without a target.
            if (ActiveInstance(state, you) is not { } host || host.CounterTotal(VCardTokens.Submerge) > 0
                || AllyAttachRefusal(state, copied, host, you) is not null) // a Shield's host rule, a Havoc restriction
                return StepOutcome.Stop;
            self.Tags.Add(CopyTagPrefix + copied.Id);
            if (self.Zone != AttachmentsOf(host.Zone))
                runtime.MoveCard(self.Id, EnsureZone(state, AttachmentsOf(host.Zone)));
            self.AttachedTo = host.Id;
            runtime.Log($"{state.Cards.GetDefinition(self.Id).Name} becomes a copy of {copied.Name}.");
            return StepOutcome.Done;
        }

        // A Boost: its effect triggers now, for this player - right behind this line, before anything else that waits.
        self.Tags.Add(CopyTagPrefix + copied.Id);
        runtime.Log($"{state.Cards.GetDefinition(self.Id).Name} becomes a copy of {copied.Name}.");
        var queue = Queue(state);
        var before = queue.Count;
        Enqueue(state, self, VCardTrigger.OnPlay, you, firstPlayed: false, programId: copied.Id, answered: entry.Answered);
        var copies = queue.Skip(before).ToList();
        queue.RemoveRange(before, copies.Count);
        queue.InsertRange(Math.Min(queue.IndexOf(entry) + 1, queue.Count), copies);
        return StepOutcome.Done;
    }
}
