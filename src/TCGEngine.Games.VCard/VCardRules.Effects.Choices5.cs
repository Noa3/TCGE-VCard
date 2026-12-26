// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>
/// Round r1223 (choices5): the instructions of <see cref="VCardEffectReader"/>'s Choices5 vocabulary - each player doing the
/// same, cards returned to the top of a deck, tokens and Status Effects removed from one VTuber, Undertow of a named VTuber,
/// "choose two", Surge's X (8.1) and the counted Crit. Questions go to the player who decides; options come best-first for
/// that player, which is what the stock bot answers.
/// </summary>
public sealed partial class VCardRules
{
    /// <summary>[choices5] <see cref="VCardInstruction.Fact"/> of "status effects attached to a VT": the VTuber's own tokens, not its spot's.</summary>
    internal const string AttachedStatusFact = "attached";

    /// <summary>[hook from <c>PerformCards3</c>] The instructions of this file; Stop for a kind no engine code knows.</summary>
    private StepOutcome PerformChoices5(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, string name)
    {
        var opponent = OpponentOf(state, you);
        switch (step.Kind)
        {
            case VCardInstructionKind.EachPlayer:
                return EachPlayer(state, entry, step, runtime, you, opponent, name);

            case VCardInstructionKind.TopDiscardToDeck:
            {
                // The top card of the discard pile is the one discarded last (Core keeps a pile's newest card first).
                var pile = ZoneId.Of(ZoneKind.Graveyard, you);
                if (state.Zone(pile).IsEmpty)
                    return StepOutcome.Stop;
                var top = state.Zone(pile).Top();
                runtime.MoveCard(top, ZoneId.Of(ZoneKind.Library, you));
                runtime.Shuffle(ZoneId.Of(ZoneKind.Library, you)); // 8.3.6
                runtime.Log($"{state.Player(you).DisplayName} shuffles {state.Cards.GetDefinition(top).Name} from their discard pile into their deck.");
                return StepOutcome.Done;
            }

            case VCardInstructionKind.ReturnMascotToHand:
            {
                var mascots = state.Zone(MascotSpot(you)).Order.ToList();
                if (mascots.Count == 0)
                    return StepOutcome.Stop;
                foreach (var id in mascots)
                {
                    entry.ThatCard5 = id.Value; // [v1] "That Mascot cannot be played this turn"
                    runtime.MoveCard(id, ZoneId.Of(ZoneKind.Hand, state.Cards.Get(id).Owner)); // 8.2.11.1
                }
                return StepOutcome.Done;
            }

            case VCardInstructionKind.DiscardPileToDeckTop:
            {
                var pile = DiscardCandidates(state, you, step.Filter!, entry)
                    .GroupBy(card => card.DefinitionId, StringComparer.Ordinal).Select(group => group.First()).ToList();
                return ChooseCards(state, entry, runtime, you, pile, 1, false, name, step.Text, chosen =>
                {
                    foreach (var card in chosen)
                    {
                        // Revealed (8.3.13), then on top of its owner's deck: no shuffle, the effect names the place.
                        runtime.Log($"{state.Player(you).DisplayName} reveals {state.Cards.GetDefinition(card.Id).Name} and puts it on top of their deck.");
                        PutOnTop(state, runtime, card);
                    }
                });
            }

            case VCardInstructionKind.AllyToDeckTop:
                return ChooseCards(state, entry, runtime, you, AttachedAllies(state, opponent), 1, false, name, step.Text, chosen =>
                {
                    foreach (var ally in chosen)
                        PutOnTop(state, runtime, ally); // 8.2.11.1: returned to its owner's deck, on top
                });

            case VCardInstructionKind.RemoveToken:
                return RemoveToken(state, entry, step, runtime, you, name);

            case VCardInstructionKind.RemoveStatuses:
                return RemoveStatuses(state, entry, step, runtime, you, name);

            case VCardInstructionKind.RemoveOwnStatus:
                return RemoveOwnStatus(state, entry, step, runtime, you, name);

            case VCardInstructionKind.ChooseTwo:
                return ChooseTwo(state, entry, step, runtime, you, name);

            case VCardInstructionKind.DiscardAnyFromHand:
            {
                var hand = HandCandidates(state, entry, step, you);
                if (entry.DecisionId == 0)
                {
                    entry.Tally = 0;
                    if (hand.Count == 0)
                        return StepOutcome.Done;
                    return Ask(state, entry, runtime, you, DecisionKind.ChooseCard,
                        $"{name}: choose any number of cards to discard from your hand (\"{step.Text}\").",
                        hand.Select(card => new DecisionOption($"card:{card.Id.Value}", state.Cards.GetDefinition(card.Id).Name, card.Id)).ToList(),
                        0, hand.Count);
                }

                var answer = TakeAnswer(entry);
                var chosen = hand.Where(card => answer.Contains($"card:{card.Id.Value}")).ToList();
                if (HoldDiscard9(state, entry, chosen, answer)) // [final9] the World's discard question first
                    return StepOutcome.Waiting;
                entry.Tally = 0;
                foreach (var card in chosen)
                {
                    if (Discard9(state, entry, runtime, card))
                        entry.Tally++; // a card returned to the deck instead was not discarded
                }

                return StepOutcome.Done;
            }

            case VCardInstructionKind.ChooseVt:
            {
                // Best-first: for "-2 PL" on one's own VTuber the least needed one (Backstage, lowest PL); for "+1 PL" to any VT
                // one's own Active, then one's own others. The step's Optional ("may") was asked by EachPlayer already.
                var harmful = ReadingOf(entry.CardId).Program!.Abilities[entry.Ability].Lines.SelectMany(line => line.Steps)
                    .Any(later => later.Target?.Place == VCardPlace.Chosen && later.Kind == VCardInstructionKind.PowerLevel && later.Amount < 0);
                var pool = Candidates(state, entry, step, you);
                pool = harmful
                    ? pool.OrderBy(vt => vt.Zone.Kind == ZoneKind.ActiveSpot ? 1 : 0).ThenBy(vt => LevelOf(state, vt)).ToList()
                    : pool.OrderBy(vt => vt.Controller == you ? 0 : 1).ThenBy(vt => vt.Zone.Kind == ZoneKind.ActiveSpot ? 0 : 1).ToList();
                return ChooseCards(state, entry, runtime, you, pool, 1, false, name, step.Text, chosen =>
                {
                    foreach (var vt in chosen)
                        entry.Chosen.Add(vt.Id.Value);
                });
            }

            case VCardInstructionKind.DrawFromDiscardTop:
            {
                // The lead's reading (8.2.1.3): the cards are drawn - a draw cap binds them as it binds a draw from the deck.
                var pile = ZoneId.Of(ZoneKind.Graveyard, you);
                var capped = Restricted(state, you, VCardRestrictions.DrawCap);
                for (var drawn = 0; drawn < step.Amount && !state.Zone(pile).IsEmpty; drawn++)
                {
                    if (capped && TurnCount(state, you, DrawnFact) >= TurnCount(state, you, VCardRestrictions.DrawCap))
                    {
                        runtime.Log($"{state.Player(you).DisplayName} cannot draw more cards this turn.");
                        break;
                    }

                    var top = state.Zone(pile).Top(); // the pile's newest card is its top (Core keeps it first)
                    runtime.MoveCard(top, ZoneId.Of(ZoneKind.Hand, you));
                    if (capped)
                        BumpTurn(state, you, DrawnFact);
                    runtime.Log($"{state.Player(you).DisplayName} draws {state.Cards.GetDefinition(top).Name} from their discard pile.");
                }

                return StepOutcome.Done;
            }

            case VCardInstructionKind.RandomHandToDeck or VCardInstructionKind.DiscardRandomFromHand:
            {
                // A hidden hand: the card is the match RNG's pick, not anybody's choice.
                var owner = step.Side == VCardSide.Opponent ? opponent : you;
                var hand = state.Zone(ZoneId.Of(ZoneKind.Hand, owner)).Order.ToList();
                if (hand.Count == 0)
                    return StepOutcome.Stop;
                // [final9] Back from the World's discard question: the card picked before it, not a new pick.
                var card = step.Kind == VCardInstructionKind.DiscardRandomFromHand && entry.Held9 != 0 && hand.Contains(new CardInstanceId(entry.Held9))
                    ? new CardInstanceId(entry.Held9)
                    : hand[runtime.Rng.NextInt(hand.Count)];
                if (step.Kind == VCardInstructionKind.DiscardRandomFromHand)
                {
                    if (HoldDiscard9(state, entry, [state.Cards.Get(card)]))
                        return StepOutcome.Waiting;
                    if (!Discard9(state, entry, runtime, state.Cards.Get(card)))
                        return StepOutcome.Done; // returned to the deck instead: not discarded, not shown
                    runtime.Log($"{state.Cards.GetDefinition(card).Name} is discarded at random from {state.Player(owner).DisplayName}'s hand.");
                    DiscardedFromOpp5(state, you, card); // [v1]
                    return StepOutcome.Done;
                }

                runtime.MoveCard(card, ZoneId.Of(ZoneKind.Library, owner));
                runtime.Shuffle(ZoneId.Of(ZoneKind.Library, owner)); // 8.3.6
                runtime.Log($"A random card from {state.Player(owner).DisplayName}'s hand is shuffled into their deck.");
                return StepOutcome.Done;
            }

            case VCardInstructionKind.ReturnVtToHand:
                return ChooseCards(state, entry, runtime, you, Filtered5(state, entry, step, OwnVts(state, you), you), 1, false, name, step.Text,
                    chosen => ReturnVtToHand(state, runtime, chosen[0], you)); // [v1] Filtered5: "that triggered Chain this turn"

            case VCardInstructionKind.MoveItToEmptySpot:
                return state.Cards.TryGet(new CardInstanceId(entry.Subject)) is { } it && IsVtSpot(it.Zone) && it.Controller == you
                    ? MoveToOwnSpot(state, entry, step, runtime, you, name, it, EmptyOwnSpots(state, you, backstageOnly: false))
                    : StepOutcome.Stop;

            case VCardInstructionKind.MoveActiveToBackstage:
            {
                // Nothing moved: "that VT" names nobody (the subject is cleared), and the Active Spot stays occupied.
                if (entry.DecisionId == 0)
                    entry.Subject = 0;
                return ActiveInstance(state, you) is { } active
                    ? MoveToOwnSpot(state, entry, step, runtime, you, name, active, EmptyOwnSpots(state, you, backstageOnly: true))
                    : StepOutcome.Stop;
            }

            case VCardInstructionKind.MoveToActive:
            {
                // 8.2.2.2: only into an empty Active Spot; the card's own sentence fills it before 1.1.0.5 would (1.1.0.1).
                if (!state.Zone(ActiveSpot(you)).IsEmpty)
                    return StepOutcome.Stop;
                var backstage = OwnVts(state, you).Where(vt => vt.Zone.Kind == ZoneKind.Backstage)
                    .OrderByDescending(vt => LevelOf(state, vt)).ToList();
                return ChooseCards(state, entry, runtime, you, backstage, 1, false, name, step.Text, chosen =>
                {
                    MoveVt(state, runtime, chosen[0], ActiveSpot(you));
                    runtime.Log($"{state.Cards.GetDefinition(chosen[0].Id).Name} moves to {state.Player(you).DisplayName}'s Active Spot.");
                });
            }

            case VCardInstructionKind.ReturnLastDiscarded:
            {
                var pile = state.Zone(ZoneId.Of(ZoneKind.Graveyard, you)).Order.Select(state.Cards.Get).ToList();
                var last = pile.FirstOrDefault(card => Matches(_catalogue.Require(card.DefinitionId), step.Filter!, entry, state));
                if (last is null)
                    return StepOutcome.Stop;
                runtime.MoveCard(last.Id, ZoneId.Of(ZoneKind.Hand, you));
                entry.ThatCard5 = last.Id.Value; // "The returned Ally"
                runtime.Log($"{state.Player(you).DisplayName} returns {state.Cards.GetDefinition(last.Id).Name} from their discard pile to their hand.");
                return StepOutcome.Done;
            }

            case VCardInstructionKind.NoPlayUntilCombat:
            {
                if (entry.ThatCard5 <= 0 || state.Cards.TryGet(new CardInstanceId(entry.ThatCard5)) is null)
                    return StepOutcome.Done;
                Queue(state);
                Effects(state)!.NoPlayUntilCombat.Add(entry.ThatCard5);
                runtime.Log($"{name}: \"{step.Text}\".");
                return StepOutcome.Done;
            }

            case VCardInstructionKind.ChooseSubject:
            {
                var chooser = step.Chooser == VCardSide.Opponent ? opponent : you;
                var pool = Candidates(state, entry, step with { Kind = VCardInstructionKind.ChooseVt }, you);
                if (entry.DecisionId == 0)
                    entry.Subject = 0; // a player without a VTuber the phrase names: "that VT" names nobody
                return ChooseCards(state, entry, runtime, chooser, pool, 1, false, name, step.Text, chosen => entry.Subject = chosen[0].Id.Value);
            }

            case VCardInstructionKind.DiscardToRemove:
            {
                // The discard sets the subject to the discarded card; "that VT" stays the chosen VTuber.
                var subject = entry.Subject;
                var paid = DiscardFromHand(state, entry, step with { Kind = VCardInstructionKind.DiscardFromHand, Optional = false }, runtime, you, name);
                entry.Subject = subject;
                if (paid != StepOutcome.Done)
                    return paid;
                if (state.Cards.TryGet(new CardInstanceId(subject)) is not { } vt || vt.CounterTotal(step.Token!) <= 0)
                    return StepOutcome.Stop;
                AddToken(vt, step.Token!, -1); // 8.2.7.7: one token
                vt.Counters.RemoveAll(counter => counter.Type == step.Token && counter.Amount <= 0);
                runtime.Log($"{name} removes {step.Fact} from {state.Cards.GetDefinition(vt.Id).Name}.");
                return StepOutcome.Done;
            }

            case VCardInstructionKind.AdjacentPair:
                return AdjacentPair(state, entry, step, runtime, you, name);

            case VCardInstructionKind.CritForEach:
            {
                // One coin per VTuber, flipped in board order, each shown under the card's name; a success hits that VTuber.
                var counted = Candidates(state, entry, step with { Kind = VCardInstructionKind.PowerLevel }, you);
                if (counted.Count == 0)
                    return StepOutcome.Stop;
                foreach (var vt in counted.Skip(CritsDone7(entry, CritRetryForEach7, counted)))
                {
                    if (CritFor7(state, entry, runtime, you, CritRetryForEach7, vt, name, step.Text) is not { } success)
                        return StepOutcome.Waiting;
                    if (success && !CancelledByBolster(state, runtime, vt, you, step.Text))
                        AddPowerLevel(vt, step.Amount);
                }

                return StepOutcome.Done;
            }

            case VCardInstructionKind.SwapStatuses:
                return SwapStatuses(state, entry, step, runtime, you, name);

            case VCardInstructionKind.TriggerLabelled:
            {
                var chain = entry.TriggeredBy.Append(entry.Source).ToHashSet();
                var labelled = LabelledOthers(state, entry, you, step.Fact!).Where(card => !chain.Contains(card.Id.Value)).ToList();
                return ChooseCards(state, entry, runtime, you, labelled, 1, false, name, step.Text, chosen =>
                {
                    var programId = ProgramIdOf(chosen[0]);
                    var program = ReadingOf(programId).Program!;
                    var ability = program.Abilities.ToList().FindIndex(each => each.Trigger == VCardTrigger.OnPlay);
                    Queue(state).Add(new VCardPendingEffect
                    {
                        Source = chosen[0].Id.Value, CardId = programId, Controller = you.Value, Ability = ability, TriggerOffered = true,
                        TriggeredBy = chain.ToList(),
                    });
                    runtime.Log($"{name} triggers the {step.Fact} effect of {state.Cards.GetDefinition(chosen[0].Id).Name}.");
                });
            }

            case VCardInstructionKind.RevealedRestTopOrBottom:
            {
                var rest = WaitingRevealed(state, entry);
                var library = ZoneId.Of(ZoneKind.Library, new PlayerId(entry.RevealedOwner));
                var owner = state.Player(new PlayerId(entry.RevealedOwner)).DisplayName;
                if (entry.DecisionId != 0)
                {
                    var bottom = TakeAnswer(entry).Contains("bottom");
                    foreach (var card in rest) // in revealed order, top first: the first one stays above the second
                    {
                        entry.Revealed.Remove(card.Id.Value);
                        if (!bottom)
                            continue;
                        state.Zone(library).Remove(card.Id);
                        state.Zone(library).InsertAtBottom(card.Id);
                    }

                    LogRevealedPlaced5(state, entry, runtime, you, bottom);
                    return StepOutcome.Done;
                }

                if (rest.Count == 0)
                    return StepOutcome.Done;
                return Ask(state, entry, runtime, you, DecisionKind.ChooseOne, $"{name}: the revealed cards left - \"{step.Text}\".",
                    [new DecisionOption("top", "Top of the deck"), new DecisionOption("bottom", "Bottom of the deck")], 1, 1);
            }

            case VCardInstructionKind.StoreCoinsUpTo:
            {
                if (entry.ForcedGate != StoreCoinsGate5)
                {
                    // The Lock: remembered on this VTuber; the amount is asked in its After Combat step.
                    if (ThisVt(state, state.Cards.TryGet(new CardInstanceId(entry.Source))) is { } own)
                    {
                        Queue(state);
                        Effects(state)!.StoreCoins5.Add($"{entry.Controller}:{entry.CardId}:{entry.Ability}:{entry.Line}:{own.Id.Value}");
                    }

                    return StepOutcome.Done;
                }

                var coins = state.Player(you).Resources[VCardTokens.Coins];
                var most = Math.Min(step.Amount, coins - state.Player(you).Resources[StoredCoinsKey5]);
                if (entry.DecisionId == 0)
                {
                    if (most <= 0)
                        return StepOutcome.Done;
                    // Most first: the stock answer keeps all the effect allows.
                    return Ask(state, entry, runtime, you, DecisionKind.ChooseAmount, $"{name}: how many Coins do you store for after combat?",
                        Enumerable.Range(0, most + 1).Reverse().Select(n => new DecisionOption($"store:{n}", n == 0 ? "None" : n == 1 ? "1 Coin" : $"{n} Coins", Amount: n)).ToList(), 1, 1);
                }

                var answer = TakeAnswer(entry).FirstOrDefault();
                var stored = answer is not null && answer.StartsWith("store:", StringComparison.Ordinal) && int.TryParse(answer[6..], out var n) ? Math.Clamp(n, 0, Math.Max(0, most)) : 0;
                state.Player(you).Resources.Set(StoredCoinsKey5, state.Player(you).Resources[StoredCoinsKey5] + stored);
                runtime.Log(stored switch
                {
                    0 => $"{state.Player(you).DisplayName} stores no Coins.",
                    1 => $"{state.Player(you).DisplayName} stores 1 Coin for after combat.",
                    _ => $"{state.Player(you).DisplayName} stores {stored} Coins for after combat.",
                });
                return StepOutcome.Done;
            }

            case VCardInstructionKind.ChoicePerTrigger:
            {
                // RunStep multiplied Amount by the Greed triggers: one choice per trigger, one after the other.
                var alternatives = step.Alternatives!;
                while (entry.Triggers5 < step.Amount)
                {
                    if (entry.Alternative < 0)
                    {
                        if (entry.DecisionId == 0)
                        {
                            var possible = Enumerable.Range(0, alternatives.Count).Where(index => alternatives[index].All(each => each.Kind == VCardInstructionKind.RemoveStatusOn
                                ? StatusesOn5(state, entry, each, you).Count > 0 : Candidates(state, entry, each, you).Count > 0)).ToList();
                            if (possible.Count == 0)
                            {
                                entry.Triggers5++;
                                continue;
                            }

                            if (possible.Count > 1)
                                return Ask(state, entry, runtime, you, DecisionKind.ChooseOne, $"{name}: choose one for \"{step.Text}\".",
                                    possible.Select(index => new DecisionOption($"choice:{index}", string.Join(", ", alternatives[index].Select(each => each.Text)))).ToList(), 1, 1);
                            entry.Alternative = possible[0];
                        }
                        else
                        {
                            var answer = TakeAnswer(entry);
                            entry.Alternative = answer.Count > 0 && answer[0].StartsWith("choice:", StringComparison.Ordinal)
                                                && int.TryParse(answer[0][7..], out var picked) && picked >= 0 && picked < alternatives.Count ? picked : 0;
                        }

                        entry.AlternativeStep = 0;
                        runtime.Log($"{state.Player(you).DisplayName} chooses: {string.Join(", ", alternatives[entry.Alternative].Select(each => each.Text))}.");
                    }

                    var chosen = alternatives[entry.Alternative];
                    while (entry.AlternativeStep < chosen.Count)
                    {
                        var outcome = Perform(state, entry, chosen[entry.AlternativeStep], runtime, you, name, []);
                        if (outcome == StepOutcome.Waiting)
                            return outcome;
                        entry.AlternativeStep++;
                        entry.EventStage = 0;
                    }

                    entry.Alternative = -1;
                    entry.AlternativeStep = 0;
                    entry.Triggers5++;
                }

                entry.Triggers5 = 0;
                return StepOutcome.Done;
            }

            case VCardInstructionKind.AllyReturnAfterCombat:
            {
                if (ThisVt(state, state.Cards.TryGet(new CardInstanceId(entry.Source))) is not { } own)
                    return StepOutcome.Done;
                Queue(state);
                if (!Effects(state)!.AllyReturn5.Contains($"{own.Controller.Value}:{own.Id.Value}"))
                    Effects(state)!.AllyReturn5.Add($"{own.Controller.Value}:{own.Id.Value}");
                return StepOutcome.Done;
            }

            case VCardInstructionKind.SubmergedMoveWatch:
            {
                if (entry.ForcedGate != SubmergedMovedGate5)
                {
                    // Remembered now: "that VT" is the one this effect Submerged.
                    if (state.Cards.TryGet(new CardInstanceId(entry.Subject)) is { } submerged && submerged.CounterTotal(VCardTokens.Submerge) > 0)
                    {
                        Queue(state);
                        Effects(state)!.SubmergeWatch5.Add($"{entry.Controller}:{entry.Source}:{entry.CardId}:{entry.Ability}:{entry.Line}:{submerged.Id.Value}");
                    }

                    return StepOutcome.Done;
                }

                var steps = step.Alternatives![0];
                while (entry.AlternativeStep < steps.Count)
                {
                    var outcome = Perform(state, entry, steps[entry.AlternativeStep], runtime, you, name, []);
                    if (outcome == StepOutcome.Waiting)
                        return outcome;
                    entry.AlternativeStep++;
                    entry.Done = 0;
                    if (outcome == StepOutcome.Stop)
                        break;
                }

                return StepOutcome.Done;
            }

            case VCardInstructionKind.EvolveWithFound:
            {
                if (state.Cards.TryGet(new CardInstanceId(entry.Found)) is not { } found || found.Zone != ZoneId.Of(ZoneKind.Hand, you)
                    || _catalogue.Require(found.DefinitionId) is not { EvolvesFrom: { } lower } evolution)
                    return StepOutcome.Done;
                var bases = OwnVts(state, you)
                    .Where(vt => string.Equals(state.Cards.GetDefinition(vt.Id).Id, lower, StringComparison.Ordinal)
                                 && _catalogue.Require(vt.DefinitionId).PowerLevel == step.Target!.Level
                                 && !vt.IsFaceDown && !EvolveBarred5(state, vt)
                                 && (TurnCount(state, you, CardPlayedPrefix5 + vt.Id.Value) > 0 || TurnCount(state, you, EvolvedCardPrefix5 + vt.Id.Value) > 0))
                    .ToList();
                return ChooseCards(state, entry, runtime, you, bases, 1, true, name, step.Text, chosen =>
                {
                    var current = chosen[0];
                    var spot = current.Zone;
                    var fromLevel = _catalogue.Require(current.DefinitionId).PowerLevel ?? 0;
                    var carried = current.Counters.Select(counter => counter.Clone()).ToList();
                    var modifiers = current.StatModifiers.ToList();
                    var locked = current.IsTapped;
                    _evolving = true;
                    try
                    {
                        runtime.MoveCard(current.Id, StackOf(spot));
                    }
                    finally
                    {
                        _evolving = false;
                    }

                    runtime.MoveCard(found.Id, spot);
                    HandOverAttachments(state, spot, current.Id, found.Id);
                    found.Counters.AddRange(carried);
                    found.StatModifiers.AddRange(modifiers);
                    found.IsTapped = locked;
                    runtime.Log($"{state.Player(you).DisplayName} evolves {state.Cards.GetDefinition(current.Id).Name} into {evolution.Name} by an effect.");
                    // 4.6.6.2: the "When" evolve effects, then the evolution's draw - only step.Amount cards - then the "After" ones.
                    QueueEvolveTriggers(state, found, evolution, before: true);
                    if (fromLevel is 8 or 9 && step.Amount > 0)
                        Queue(state).Add(new VCardPendingEffect { Kind = EvolveDrawStep, Controller = you.Value, Tally = step.Amount, Subject = found.Id.Value }); // [final8] Subject
                    QueueEvolveTriggers(state, found, evolution, before: false);
                });
            }

            case VCardInstructionKind.SearchDifferentSubtypes or VCardInstructionKind.OpponentSearchOtherSubtype:
            {
                var opponents = step.Kind == VCardInstructionKind.OpponentSearchOtherSubtype;
                var searcher = opponents ? OpponentOf(state, you) : you;
                var library = ZoneId.Of(ZoneKind.Library, searcher);
                if (!opponents && entry.DecisionId == 0 && entry.TouchedDone5 == 0)
                    entry.Touched5.Clear();
                var taken = entry.Touched5.Select(id => state.Cards.TryGet(new CardInstanceId(id))).OfType<CardInstance>()
                    .Select(card => EffectTypes.SubtypeOf(_catalogue.Require(card.DefinitionId))).ToHashSet();
                List<CardInstance> Candidates5() => SearchCandidates(state, searcher, new VCardCardFilter([VCardCardKind.Support]), entry)
                    .Where(card => !taken.Contains(EffectTypes.SubtypeOf(_catalogue.Require(card.DefinitionId))))
                    .GroupBy(card => card.DefinitionId, StringComparer.Ordinal).Select(group => group.First()).ToList();
                void Take(CardInstance card)
                {
                    runtime.MoveCard(card.Id, ZoneId.Of(ZoneKind.Hand, searcher));
                    runtime.Log($"{state.Player(searcher).DisplayName} reveals {state.Cards.GetDefinition(card.Id).Name} from their deck.");
                    if (!opponents)
                    {
                        entry.Touched5.Add(card.Id.Value);
                        taken.Add(EffectTypes.SubtypeOf(_catalogue.Require(card.DefinitionId)));
                    }
                }

                if (entry.DecisionId != 0)
                {
                    var answer = TakeAnswer(entry).FirstOrDefault();
                    if (Candidates5().FirstOrDefault(card => answer == $"card:{card.Id.Value}") is { } picked)
                        Take(picked);
                    else if (opponents || answer == "none")
                    {
                        entry.TouchedDone5 = 0;
                        runtime.Shuffle(library);
                        return StepOutcome.Done;
                    }
                }

                if (!opponents)
                {
                    entry.TouchedDone5 = 1; // the search is under way: what it took stays remembered
                    if (entry.Touched5.Count < step.Amount && Candidates5() is { Count: > 0 } more)
                        return Ask(state, entry, runtime, you, DecisionKind.ChooseCard,
                            $"{name}: choose a Support to take from your deck ({entry.Touched5.Count + 1} of {step.Amount}, a subtype not taken yet).",
                            more.Select(card => new DecisionOption($"card:{card.Id.Value}", state.Cards.GetDefinition(card.Id).Name, card.Id)).ToList(), 1, 1);
                    entry.TouchedDone5 = 0;
                    runtime.Shuffle(library); // 8.3.6
                    return entry.Touched5.Count > 0 ? StepOutcome.Done : StepOutcome.Stop;
                }

                if (Candidates5() is { Count: > 0 } offered)
                {
                    var options = offered.Select(card => new DecisionOption($"card:{card.Id.Value}", state.Cards.GetDefinition(card.Id).Name, card.Id)).ToList();
                    options.Add(new DecisionOption("none", "Do not search"));
                    return Ask(state, entry, runtime, searcher, DecisionKind.ChooseCard,
                        $"{name}: you may take a Support of a subtype {state.Player(you).DisplayName} did not search for from your deck.", options, 1, 1);
                }

                runtime.Shuffle(library);
                return StepOutcome.Done;
            }

            case VCardInstructionKind.RevealBothTop:
            {
                entry.Touched5.Clear();
                foreach (var player in new[] { you, OpponentOf(state, you) })
                {
                    var top = state.Zone(ZoneId.Of(ZoneKind.Library, player)).Order.Take(step.Amount).ToList();
                    entry.Touched5.AddRange(top.Select(id => id.Value));
                    if (top.Count > 0)
                        runtime.Log($"{state.Player(you).DisplayName} reveals the top {top.Count} card(s) of {state.Player(player).DisplayName}'s deck: {string.Join(", ", top.Select(id => state.Cards.GetDefinition(id).Name))}.");
                }

                return entry.Touched5.Count > 0 ? StepOutcome.Done : StepOutcome.Stop;
            }

            case VCardInstructionKind.DiscardTheirsOrDrawMine:
            {
                var opponentSide = OpponentOf(state, you);
                var revealed = entry.Touched5.Select(id => state.Cards.TryGet(new CardInstanceId(id))).OfType<CardInstance>()
                    .Where(card => card.Zone.Kind == ZoneKind.Library).ToList();
                var options = revealed.Where(card => card.Owner == opponentSide)
                    .Select(card => new DecisionOption($"discard:{card.Id.Value}", $"Discard {state.Cards.GetDefinition(card.Id).Name}", card.Id))
                    .Concat(revealed.Where(card => card.Owner == you)
                        .Select(card => new DecisionOption($"draw:{card.Id.Value}", $"Draw {state.Cards.GetDefinition(card.Id).Name}", card.Id)))
                    .ToList();
                if (entry.DecisionId != 0)
                {
                    var taken = TakeAnswer(entry);
                    var answer = taken.FirstOrDefault() ?? "none";
                    if (revealed.FirstOrDefault(card => answer == $"discard:{card.Id.Value}" || answer == $"draw:{card.Id.Value}") is { } picked)
                    {
                        var draw = answer.StartsWith("draw:", StringComparison.Ordinal);
                        if (!draw && HoldDiscard9(state, entry, [picked], taken)) // [final9] the World asks the deck's owner
                            return StepOutcome.Waiting;
                        if (draw)
                            runtime.MoveCard(picked.Id, ZoneId.Of(ZoneKind.Hand, you));
                        else if (!Discard9(state, entry, runtime, picked))
                            return StepOutcome.Done;
                        runtime.Log(draw
                            ? $"{state.Player(you).DisplayName} draws the revealed {state.Cards.GetDefinition(picked.Id).Name}."
                            : $"{state.Player(you).DisplayName} discards the revealed {state.Cards.GetDefinition(picked.Id).Name} from {state.Player(picked.Owner).DisplayName}'s deck.");
                    }

                    return StepOutcome.Done;
                }

                if (options.Count == 0)
                    return StepOutcome.Done;
                options.Add(new DecisionOption("none", "Nothing"));
                return Ask(state, entry, runtime, you, DecisionKind.ChooseOne, $"{name}: \"{step.Text}\".", options, 1, 1);
            }

            case VCardInstructionKind.ShuffleBothDecks:
            {
                if (entry.Touched5.Count == 0)
                    return StepOutcome.Done;
                runtime.Shuffle(ZoneId.Of(ZoneKind.Library, you)); // 8.3.6
                runtime.Shuffle(ZoneId.Of(ZoneKind.Library, OpponentOf(state, you)));
                entry.Touched5.Clear();
                return StepOutcome.Done;
            }

            case VCardInstructionKind.SwapAttachedAllies:
            {
                var allies = AttachedAllies(state, you).Select(ally => (Ally: ally, Host: HostOf(state, ally))).Where(each => each.Host is not null).ToList();
                var pairs = allies.SelectMany((first, index) => allies.Skip(index + 1).Where(second => second.Host!.Id != first.Host!.Id)
                    .Select(second => (First: first, Second: second)))
                    .Where(pair => AlliesMayTrade6(state, pair.First.Ally, pair.First.Host!, pair.Second.Ally, pair.Second.Host!)).ToList(); // [final6]
                string Id(((CardInstance Ally, CardInstance? Host) First, (CardInstance Ally, CardInstance? Host) Second) pair) =>
                    $"pair:{pair.First.Ally.Id.Value}:{pair.Second.Ally.Id.Value}";
                void Swap(((CardInstance Ally, CardInstance? Host) First, (CardInstance Ally, CardInstance? Host) Second) pair)
                {
                    var (a, b) = (pair.First, pair.Second);
                    var (zoneA, zoneB) = (a.Ally.Zone, b.Ally.Zone);
                    runtime.MoveCard(a.Ally.Id, zoneB);
                    a.Ally.AttachedTo = b.Host!.Id;
                    runtime.MoveCard(b.Ally.Id, zoneA);
                    b.Ally.AttachedTo = a.Host!.Id;
                    runtime.Log($"{state.Player(you).DisplayName} swaps {state.Cards.GetDefinition(a.Ally.Id).Name} on {state.Cards.GetDefinition(a.Host.Id).Name} and {state.Cards.GetDefinition(b.Ally.Id).Name} on {state.Cards.GetDefinition(b.Host.Id).Name}.");
                    Attached5(state, runtime, you, b.Host, a.Ally); // 8.2.3.3: each Ally is attached to its new host
                    Attached5(state, runtime, you, a.Host, b.Ally);
                }

                if (entry.DecisionId != 0)
                {
                    var answer = TakeAnswer(entry).FirstOrDefault();
                    if (pairs.Where(pair => Id(pair) == answer).ToList() is [var picked])
                        Swap(picked);
                    return StepOutcome.Done;
                }

                if (pairs.Count == 0)
                    return StepOutcome.Stop;
                if (pairs.Count == 1)
                {
                    Swap(pairs[0]);
                    return StepOutcome.Done;
                }

                return Ask(state, entry, runtime, you, DecisionKind.ChooseTarget, $"{name}: choose the two Allies to swap for \"{step.Text}\".",
                    pairs.Select(pair => new DecisionOption(Id(pair),
                        $"{CardLabel(state, pair.First.Ally)} on {CardLabel(state, pair.First.Host!)} and {CardLabel(state, pair.Second.Ally)} on {CardLabel(state, pair.Second.Host!)}")).ToList(), 1, 1);
            }

            case VCardInstructionKind.DiscardAlliesUpTo:
            {
                var allies = AttachedAllies(state, you);
                return ChooseCards(state, entry, runtime, you, allies, step.Amount, true, name, step.Text, chosen =>
                {
                    entry.Touched5.Clear();
                    foreach (var ally in chosen)
                    {
                        if (HostOf(state, ally) is { } host && !entry.Touched5.Contains(host.Id.Value))
                            entry.Touched5.Add(host.Id.Value); // each such VT once (the lead's reading)
                        runtime.MoveCard(ally.Id, ZoneId.Of(ZoneKind.Graveyard, ally.Owner));
                    }

                    var player = state.Player(you).DisplayName;
                    var names = chosen.Select(ally => state.Cards.GetDefinition(ally.Id).Name).ToList();
                    runtime.Log(names.Count switch
                    {
                        1 => $"{player} discards the attached {names[0]}.",
                        2 => $"{player} discards the attached {names[0]} and {names[1]}.",
                        _ => $"{player} discards the attached {names[0]}, {names[1]} and {names[2]}.",
                    });
                });
            }

            case VCardInstructionKind.PowerLevelToTouched:
            {
                foreach (var vt in entry.Touched5.Select(id => state.Cards.TryGet(new CardInstanceId(id))).OfType<CardInstance>().Where(vt => IsVtSpot(vt.Zone)))
                    AddPowerLevel(vt, step.Amount);
                return StepOutcome.Done;
            }

            case VCardInstructionKind.RemoveExaltUpTo:
            {
                var opponentSide = OpponentOf(state, you);
                var tokens = OwnVts(state, opponentSide)
                    .SelectMany(vt => Enumerable.Range(0, Math.Max(0, vt.CounterTotal(VCardTokens.Exalt))).Select(index => (Vt: vt, Index: index)))
                    .ToList();
                string Id((CardInstance Vt, int Index) token) => $"exalt:{token.Vt.Id.Value}:{token.Index}";
                if (entry.DecisionId != 0)
                {
                    var answer = TakeAnswer(entry);
                    var picked = tokens.Where(token => answer.Contains(Id(token))).Take(step.Amount).ToList();
                    entry.Touched5.Clear();
                    foreach (var (vt, _) in picked)
                    {
                        AddToken(vt, VCardTokens.Exalt, -1);
                        entry.Touched5.Add(vt.Id.Value);
                    }

                    foreach (var vt in picked.Select(token => token.Vt).Distinct())
                        vt.Counters.RemoveAll(counter => counter.Type == VCardTokens.Exalt && counter.Amount <= 0);
                    var player = state.Player(you).DisplayName;
                    var from = picked.Select(token => token.Vt).Distinct().Select(vt => state.Cards.GetDefinition(vt.Id).Name).ToList();
                    if (picked.Count > 0)
                        runtime.Log((picked.Count, from.Count) switch
                        {
                            (1, _) => $"{player} removes an Exalt token from {from[0]}.",
                            (_, 1) => $"{player} removes {picked.Count} Exalt tokens from {from[0]}.",
                            _ => $"{player} removes an Exalt token from {from[0]} and one from {from[1]}.",
                        });
                    return StepOutcome.Done;
                }

                if (tokens.Count == 0)
                    return StepOutcome.Done;
                return Ask(state, entry, runtime, you, DecisionKind.ChooseCard, $"{name}: choose up to {step.Amount} Exalt tokens to remove (\"{step.Text}\").",
                    tokens.Select(token => new DecisionOption(Id(token), $"{CardLabel(state, token.Vt)}: Exalt", token.Vt.Id)).ToList(), 0, Math.Min(step.Amount, tokens.Count));
            }

            case VCardInstructionKind.ExaltPayback:
            {
                foreach (var vt in entry.Touched5.Select(id => state.Cards.TryGet(new CardInstanceId(id))).OfType<CardInstance>().ToList())
                {
                    if (IsVtSpot(vt.Zone) && !CancelledByBolster(state, runtime, vt, you, step.Text))
                        AddPowerLevel(vt, -step.Amount);
                    Perform(state, entry, new VCardInstruction(VCardInstructionKind.Generate, step.Text, int.Parse(step.Fact!, System.Globalization.CultureInfo.InvariantCulture)),
                        runtime, you, name, []);
                }

                return StepOutcome.Done;
            }

            case VCardInstructionKind.TargetAllOwn:
            {
                entry.Touched5 = OwnVts(state, you).Select(vt => vt.Id.Value).ToList();
                entry.TouchedDone5 = 0;
                return entry.Touched5.Count > 0 ? StepOutcome.Done : StepOutcome.Stop;
            }

            case VCardInstructionKind.MayCritEachTouched:
            {
                while (entry.TouchedDone5 < entry.Touched5.Count)
                {
                    var vt = state.Cards.TryGet(new CardInstanceId(entry.Touched5[entry.TouchedDone5]));
                    if (vt is null || !IsVtSpot(vt.Zone))
                    {
                        entry.TouchedDone5++;
                        continue;
                    }

                    if (entry.CritRetrySite7 != CritRetryTouched7 && entry.HelmetSite9 != CritRetryTouched7 && entry.TouchedResult9 == 0) // [final7] else the answer is the retry's (or [final9] the window's), about this VTuber's Crit
                    {
                        if (entry.DecisionId == 0)
                            return Ask(state, entry, runtime, you, DecisionKind.YesNo, $"{name}: Crit for {CardLabel(state, vt)}? (\"{step.Text}\")",
                                [new DecisionOption("yes", "Yes"), new DecisionOption("no", "No")], 1, 1);
                        if (TakeAnswer(entry).FirstOrDefault() != "yes")
                        {
                            entry.TouchedDone5++;
                            continue;
                        }
                    }

                    bool success;
                    if (entry.TouchedResult9 != 0) // [final9] back from the World's discard question about the card Y discards
                    {
                        success = entry.TouchedResult9 == 1;
                        entry.TouchedResult9 = 0;
                    }
                    else if (CritFor7(state, entry, runtime, you, CritRetryTouched7, vt, name, step.Text) is { } flipped)
                        success = flipped;
                    else
                        return StepOutcome.Waiting;

                    entry.Subject = vt.Id.Value; // "that VT"
                    foreach (var inner in step.Alternatives![success ? 0 : 1])
                    {
                        if (Perform(state, entry, inner, runtime, you, name, []) == StepOutcome.Waiting)
                        {
                            entry.TouchedResult9 = success ? 1 : 2; // [final9] only the World's discard question waits here
                            return StepOutcome.Waiting;
                        }
                    }

                    entry.TouchedDone5++;
                }

                return StepOutcome.Done;
            }

            case VCardInstructionKind.OrCrit:
            {
                // [final7] Back from WIP's retry question about the Crit option's flip; [final9] or from the window after it.
                if (CritOpen9(entry, CritRetryOr7))
                {
                    if (Crit9(state, entry, runtime, you, CritRetryOr7, () => TossCoin7(state, entry, runtime, name, you, step.Text)) is not { } retried)
                        return StepOutcome.Waiting;
                    if (retried)
                    {
                        foreach (var inner in step.Alternatives![1])
                            Perform(state, entry, inner, runtime, you, name, []);
                    }

                    return StepOutcome.Done;
                }

                var (first, second) = (step.Alternatives![0], step.Alternatives[1]);
                var player = state.Player(you).DisplayName;
                var options = new List<(string Id, string Label, Func<StepOutcome> Apply)>();
                if (first is [{ Kind: VCardInstructionKind.RemoveStatusOn } removing])
                {
                    foreach (var (vt, token) in StatusesOn5(state, entry, removing, you))
                        options.Add(($"status:{vt.Id.Value}:{token}", $"Remove {token["vcard:".Length..]} from {CardLabel(state, vt)}", () =>
                        {
                            RemoveOneStatus5(state, vt, token, you);
                            runtime.Log($"{player} removes {token["vcard:".Length..]} from {state.Cards.GetDefinition(vt.Id).Name}.");
                            return StepOutcome.Done;
                        }));
                }
                else
                {
                    options.Add(("choice:0", string.Join(", ", first.Select(instruction => instruction.Text)), () =>
                    {
                        runtime.Log($"{player} chooses: {string.Join(", ", first.Select(instruction => instruction.Text))}.");
                        foreach (var inner in first)
                            Perform(state, entry, inner, runtime, you, name, []);
                        return StepOutcome.Done;
                    }));
                }

                options.Add(("crit", $"Crit: {string.Join(", ", second.Select(instruction => instruction.Text))}", () =>
                {
                    runtime.Log($"{player} chooses to Crit.");
                    if (Crit9(state, entry, runtime, you, CritRetryOr7, () => TossCoin7(state, entry, runtime, name, you, step.Text)) is not { } success)
                        return StepOutcome.Waiting; // [final7] WIP's retry, [final9] the window after the Crit
                    if (!success)
                        return StepOutcome.Done;
                    foreach (var inner in second)
                        Perform(state, entry, inner, runtime, you, name, []);
                    return StepOutcome.Done;
                }));
                if (step.Optional)
                    options.Add(("none", "Nothing", () =>
                    {
                        runtime.Log($"{player} chooses nothing.");
                        return StepOutcome.Done;
                    }));

                if (entry.DecisionId != 0)
                {
                    var answer = TakeAnswer(entry).FirstOrDefault();
                    return options.FirstOrDefault(option => option.Id == answer).Apply?.Invoke() ?? StepOutcome.Done;
                }

                if (options.Count == 1)
                    return options[0].Apply();
                return Ask(state, entry, runtime, you, DecisionKind.ChooseOne, $"{name}: choose one for \"{step.Text}\".",
                    options.Select(option => new DecisionOption(option.Id, option.Label)).ToList(), 1, 1);
            }

            case VCardInstructionKind.RemoveStatusOn:
            {
                var statuses = StatusesOn5(state, entry, step, you);
                void Remove((CardInstance Vt, string Token) chosen)
                {
                    RemoveOneStatus5(state, chosen.Vt, chosen.Token, you);
                    runtime.Log($"{state.Player(you).DisplayName} removes {chosen.Token["vcard:".Length..]} from {state.Cards.GetDefinition(chosen.Vt.Id).Name}.");
                }

                if (entry.DecisionId != 0)
                {
                    var answer = TakeAnswer(entry).FirstOrDefault();
                    if (statuses.FirstOrDefault(each => $"status:{each.Vt.Id.Value}:{each.Token}" == answer) is { Vt: not null } picked)
                        Remove(picked);
                    return StepOutcome.Done;
                }

                if (statuses.Count == 0)
                    return StepOutcome.Stop;
                if (statuses.Count == 1)
                {
                    Remove(statuses[0]);
                    return StepOutcome.Done;
                }

                return Ask(state, entry, runtime, you, DecisionKind.ChooseOne, $"{name}: choose the status effect to remove for \"{step.Text}\".",
                    statuses.Select(each => new DecisionOption($"status:{each.Vt.Id.Value}:{each.Token}",
                        $"{CardLabel(state, each.Vt)}: {each.Token["vcard:".Length..]}")).ToList(), 1, 1);
            }

            case VCardInstructionKind.ReturnTopForm or VCardInstructionKind.ReturnEvolvedLastTurn:
            {
                var opponentSide = OpponentOf(state, you);
                var last = Effects(state)?.LastTurn;
                var candidates = (step.Kind == VCardInstructionKind.ReturnTopForm
                        ? Candidates(state, entry, step, you)
                        : BoardVtZones(opponentSide).SelectMany(zone => state.Zone(zone).Order).Select(state.Cards.Get)
                            .Where(vt => last?.ContainsKey($"{opponentSide.Value}:{EvolvedCardPrefix5}{vt.Id.Value}") == true).ToList())
                    .Where(vt => HasLowerForm5(state, vt)).ToList();
                return ChooseCards(state, entry, runtime, you, candidates, 1, false, name, step.Text, chosen =>
                {
                    var top = chosen[0];
                    var (topName, owner) = (state.Cards.GetDefinition(top.Id).Name, top.Owner);
                    if (ReturnTopForm(state, top, runtime) is not { } below)
                        return;
                    That5(entry, below);
                    entry.Subject = below.Id.Value;
                    var belowName = state.Cards.GetDefinition(below.Id).Name;
                    runtime.Log(owner == you
                        ? $"{state.Player(you).DisplayName} returns {topName} to their deck; {belowName} stays in its spot."
                        : $"{state.Player(you).DisplayName} returns {topName} to {state.Player(owner).DisplayName}'s deck; {belowName} stays in its spot.");
                });
            }

            case VCardInstructionKind.NoEvolveUntilMascotOrCombat:
            {
                if (entry.ThatCard5 <= 0 || state.Cards.TryGet(new CardInstanceId(entry.ThatCard5)) is not { } barred || !IsVtSpot(barred.Zone))
                    return StepOutcome.Done;
                Queue(state);
                Effects(state)!.NoEvolve5.Add($"{you.Value}:{barred.Id.Value}");
                runtime.Log($"{state.Cards.GetDefinition(barred.Id).Name} cannot evolve until {state.Player(OpponentOf(state, you)).DisplayName} plays a Mascot or until after combat.");
                return StepOutcome.Done;
            }

            case VCardInstructionKind.RevealedOrderTop:
            {
                var rest = WaitingRevealed(state, entry);
                var library = ZoneId.Of(ZoneKind.Library, new PlayerId(entry.RevealedOwner));
                if (entry.DecisionId != 0)
                {
                    var answer = TakeAnswer(entry);
                    var ordered = answer.Select(id => rest.FirstOrDefault(card => $"card:{card.Id.Value}" == id)).OfType<CardInstance>().ToList();
                    if (ordered.Count != rest.Count)
                        ordered = rest;
                    PutOnTop5(state, library, ordered);
                    entry.Revealed.Clear();
                    runtime.Log(entry.RevealedOwner == you.Value
                        ? $"{state.Player(you).DisplayName} puts {ordered.Count} cards back on top of their deck in an order of their choice."
                        : $"{state.Player(you).DisplayName} puts {ordered.Count} cards back on top of {state.Player(new PlayerId(entry.RevealedOwner)).DisplayName}'s deck in an order of their choice.");
                    return StepOutcome.Done;
                }

                if (rest.Count <= 1)
                {
                    entry.Revealed.Clear(); // one card or none: on top already, no order to choose
                    return StepOutcome.Done;
                }

                return AskOrder5(state, entry, runtime, you, $"{name}: put the cards back on top of the deck in any order, the first one on top.",
                    rest.Select(card => new DecisionOption($"card:{card.Id.Value}", state.Cards.GetDefinition(card.Id).Name, card.Id)).ToList());
            }

            case VCardInstructionKind.RevealedPlaceAndOrder:
            {
                var rest = WaitingRevealed(state, entry).Take(2).ToList();
                var owner = new PlayerId(entry.RevealedOwner);
                var library = ZoneId.Of(ZoneKind.Library, owner);
                var orders = rest.Count == 2 ? new[] { rest, new List<CardInstance> { rest[1], rest[0] } } : new[] { rest };
                if (entry.DecisionId != 0)
                {
                    var answer = TakeAnswer(entry).FirstOrDefault() ?? "";
                    var bottom = answer.StartsWith("bottom:", StringComparison.Ordinal);
                    var ordered = orders.FirstOrDefault(order => answer == (bottom ? "bottom:" : "top:") + string.Join(":", order.Select(card => card.Id.Value))) ?? rest;
                    foreach (var card in ordered)
                        entry.Revealed.Remove(card.Id.Value);
                    if (bottom)
                    {
                        foreach (var card in ordered) // the first above the second
                        {
                            state.Zone(library).Remove(card.Id);
                            state.Zone(library).InsertAtBottom(card.Id);
                        }
                    }
                    else
                    {
                        PutOnTop5(state, library, ordered);
                    }

                    LogRevealedPlaced5(state, entry, runtime, you, bottom);
                    return StepOutcome.Done;
                }

                if (rest.Count == 0)
                    return StepOutcome.Done;
                string Named(CardInstance card) => state.Cards.GetDefinition(card.Id).Name;
                var top = orders.Select(order => new DecisionOption("top:" + string.Join(":", order.Select(card => card.Id.Value)),
                    order.Count == 1 ? $"On top: {Named(order[0])}" : $"On top: {Named(order[0])}, then {Named(order[1])}"));
                var under = orders.Select(order => new DecisionOption("bottom:" + string.Join(":", order.Select(card => card.Id.Value)),
                    order.Count == 1 ? $"At the bottom: {Named(order[0])}" : $"At the bottom: {Named(order[0])}, then {Named(order[1])}"));
                // Best first: the opponent's cards go to the bottom first, the player's own stay on top first.
                var options = (owner == you ? top.Concat(under) : under.Concat(top)).ToList();
                return Ask(state, entry, runtime, you, DecisionKind.ChooseOne, $"{name}: where the revealed cards go, and their order - \"{step.Text}\".", options, 1, 1);
            }

            case VCardInstructionKind.GenerateEach:
            {
                // Fact is "<mana per Generate>:<most Generates>"; RunStep has already multiplied Amount by the count, so it is not read.
                var parts = step.Fact!.Split(':');
                var times = Math.Min(CountValue(state, entry, step.Count!, you), int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture));
                var each = int.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture);
                entry.Tally = 0;
                for (var i = 0; i < times; i++)
                {
                    Perform(state, entry, step with { Kind = VCardInstructionKind.Generate, Count = null, Amount = each }, runtime, you, name, []);
                    entry.Tally++;
                }

                return times > 0 ? StepOutcome.Done : StepOutcome.Stop;
            }

            case VCardInstructionKind.ShuffleUpToFromDiscard:
            {
                var pile = DiscardCandidates(state, you, step.Filter!, entry);
                return ChooseCards(state, entry, runtime, you, pile, step.Amount, true, name, step.Text, chosen =>
                {
                    foreach (var card in chosen)
                        runtime.MoveCard(card.Id, ZoneId.Of(ZoneKind.Library, card.Owner));
                    runtime.Shuffle(ZoneId.Of(ZoneKind.Library, you)); // 8.3.6
                    runtime.Log(chosen.Count == 1
                        ? $"{state.Player(you).DisplayName} shuffles {state.Cards.GetDefinition(chosen[0].Id).Name} from their discard pile into their deck."
                        : $"{state.Player(you).DisplayName} shuffles {state.Cards.GetDefinition(chosen[0].Id).Name} and {state.Cards.GetDefinition(chosen[1].Id).Name} from their discard pile into their deck.");
                });
            }

            case VCardInstructionKind.SwapPair or VCardInstructionKind.SwapEachOnce:
                return SwapPairs5(state, entry, step, runtime, you, name);

            case VCardInstructionKind.NoSwapUntilCombat:
                Queue(state);
                if (!Effects(state)!.NoSwapUntilCombat.Contains(you.Value))
                    Effects(state)!.NoSwapUntilCombat.Add(you.Value);
                runtime.Log($"{state.Player(you).DisplayName} cannot swap their VTubers until after combat.");
                return StepOutcome.Done;

            case VCardInstructionKind.SwapAllyFromHand:
                return SwapAllyFromHand5(state, entry, step, runtime, you, name);

            case VCardInstructionKind.MoveTokens:
                return MoveTokens(state, entry, step, runtime, you, opponent, name);

            case VCardInstructionKind.RemoveSpotToken:
                return RemoveSpotToken(state, entry, step, runtime, you, name);

            case VCardInstructionKind.MillUpTo:
            {
                var library = ZoneId.Of(ZoneKind.Library, you);
                var max = Math.Min(step.Amount, state.Zone(library).Count);
                if (entry.DecisionId != 0)
                {
                    var answer = TakeAnswer(entry);
                    var chosen = answer.Select(id => int.TryParse(id.StartsWith("mill:", StringComparison.Ordinal) ? id[5..] : id, out var n) ? n : 0)
                        .FirstOrDefault();
                    chosen = Math.Clamp(chosen, 0, max);
                    entry.Did = chosen > 0;
                    for (var i = 0; i < chosen && !state.Zone(library).IsEmpty; i++)
                    {
                        var top = state.Zone(library).Top();
                        if (HoldDiscard9(state, entry, [state.Cards.Get(top)], answer)) // [final9] only the first card can be asked about
                            return StepOutcome.Waiting;
                        if (!Discard9(state, entry, runtime, state.Cards.Get(top)))
                            continue; // returned to the deck instead (shuffled): the next card is the new top
                        entry.Subject = top.Value;
                        entry.Milled.Add(top.Value);
                    }

                    return StepOutcome.Done;
                }

                if (max <= 0)
                {
                    entry.Did = false;
                    return StepOutcome.Done;
                }

                // Most first: the stock answer takes all the effect allows.
                var options = Enumerable.Range(0, max + 1).Reverse()
                    .Select(n => new DecisionOption($"mill:{n}", n == 0 ? "None" : n == 1 ? "1 card" : $"{n} cards", Amount: n)).ToList();
                return Ask(state, entry, runtime, you, DecisionKind.ChooseAmount,
                    $"{name}: how many cards do you discard from the top of your deck for \"{step.Text}\"?", options, 1, 1);
            }

            case VCardInstructionKind.DrawIfHandBelow:
                if (state.Zone(ZoneId.Of(ZoneKind.Hand, you)).Count < int.Parse(step.Fact!, System.Globalization.CultureInfo.InvariantCulture))
                    DrawCards(state, runtime, you, step.Amount);
                return StepOutcome.Done;

            case VCardInstructionKind.TriggerEffect:
                return TriggerEffect(state, entry, step, runtime, you, name);

            case VCardInstructionKind.ChooseEmptySpot:
            {
                var owner = step.Side == VCardSide.Opponent ? opponent : you;
                var empty = Enumerable.Range(0, BackstageSlots).Select(slot => BackstageSlot(owner, slot)).Where(spot => state.Zone(spot).IsEmpty).ToList();
                if (entry.DecisionId != 0)
                {
                    var answer = TakeAnswer(entry);
                    var picked = empty.FirstOrDefault(spot => answer.Contains(SpotOptionId(spot)));
                    if (picked == default)
                        return StepOutcome.Stop;
                    entry.ChosenSpot = picked.Slot;
                    return StepOutcome.Done;
                }

                entry.ChosenSpot = -1;
                if (empty.Count == 0)
                    return StepOutcome.Stop;
                if (empty.Count == 1)
                {
                    entry.ChosenSpot = empty[0].Slot;
                    return StepOutcome.Done;
                }

                // Best-first for the picker: the empty spot with the most of the opponent's VTubers beside it.
                int Neighbours(ZoneId spot) => new[] { spot.Slot - 1, spot.Slot + 1 }
                    .Count(slot => slot >= 0 && slot < BackstageSlots && !state.Zone(BackstageSlot(owner, slot)).IsEmpty);
                var options = empty.OrderByDescending(Neighbours).ThenBy(spot => spot.Slot)
                    .Select(spot => new DecisionOption(SpotOptionId(spot), SpotLabel(state, spot))).ToList();
                return Ask(state, entry, runtime, you, DecisionKind.ChooseTarget, $"{name}: choose an empty Backstage Spot for \"{step.Text}\".", options, 1, 1);
            }

            case VCardInstructionKind.DiscardVtsCounted:
            {
                var candidates = Candidates(state, entry, step, you).OrderBy(vt => LevelOf(state, vt)).ToList(); // the weakest first

                // "up to": first whether at all - "No" first, a VTuber is worth more than what one discard pays.
                if (entry.EventStage == 0)
                {
                    entry.Tally = 0;
                    if (candidates.Count == 0)
                        return StepOutcome.Done;
                    if (entry.DecisionId == 0)
                        return Ask(state, entry, runtime, you, DecisionKind.YesNo, $"{name}: use the effect \"{step.Text}\"?",
                            [new DecisionOption("no", "No"), new DecisionOption("yes", "Yes")], 1, 1);
                    if (TakeAnswer(entry) is not ["yes", ..])
                        return StepOutcome.Done;
                    entry.EventStage = 1;
                }

                var outcome = ChooseCards(state, entry, runtime, you, candidates, step.Target!.Count, true, name, step.Text, chosen =>
                {
                    foreach (var vt in chosen.Where(vt => !CancelledByBolster(state, runtime, vt, you, step.Text)))
                    {
                        DiscardFromBoard(state, runtime, vt);
                        entry.Tally++;
                    }
                });
                if (outcome != StepOutcome.Waiting)
                    entry.EventStage = 0;
                return outcome;
            }

            default:
                return PerformFinal5(state, entry, step, runtime, you, name); // [final] VCardRules.Effects.Final5.cs
        }
    }

    /// <summary>[hook from <c>RunStep</c>] An optional instruction that costs the asked player: one of their own VTubers leaves
    /// the board ("You may return a VT you control with Lock to your deck") - the stock bot keeps it.</summary>
    private static bool DeclineFirst(VCardInstruction step) => step is { Kind: VCardInstructionKind.ReturnToDeck, Target.Side: VCardSide.You }
        || step.Kind is VCardInstructionKind.ReturnVtToHand or VCardInstructionKind.DiscardToRemove;

    /// <summary>
    /// "Trigger a VT's High Tide effect": the chosen card's lines behind that head - of its first ability that has them, so an
    /// Echo's second copy does not run twice - are queued after this effect, each run as if the head's condition held. A
    /// triggered effect never triggers a card already in its chain (every card that triggered it, itself included), so two
    /// cards cannot trigger each other without end; the first effect of a chain may trigger its own card's other head.
    /// </summary>
    private StepOutcome TriggerEffect(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, string name)
    {
        if (step.Token == "Bloom")
            return TriggerBloom5(state, entry, step, runtime, you, name); // "Trigger a Bloom you control": a section, not a gate
        var kind = Enum.Parse<VCardGateKind>(step.Token!);
        var chain = entry.TriggeredBy.ToHashSet();

        int AbilityWith(CardInstance card) => ReadingOf(ProgramIdOf(card)).Program is { } program
            ? program.Abilities.ToList().FindIndex(ability => ability.Lines.Any(line => line.Gates.Any(gate => gate.Kind == kind)))
            : -1;

        var pool = step.Any ? BoardInOrder(state, you).ToList() : Candidates(state, entry, step, you);
        var candidates = pool.Where(card => !chain.Contains(card.Id.Value) && PrintsKeyword(card, step.Fact!) && AbilityWith(card) >= 0)
            .OrderBy(card => card.Controller == you ? 0 : 1).ToList();

        void Fire(IReadOnlyList<CardInstance> chosen)
        {
            foreach (var card in chosen)
            {
                var programId = ProgramIdOf(card);
                var ability = AbilityWith(card);
                var lines = ReadingOf(programId).Program!.Abilities[ability].Lines;
                for (var line = 0; line < lines.Count; line++)
                {
                    if (!lines[line].Gates.Any(gate => gate.Kind == kind))
                        continue;
                    Queue(state).Add(new VCardPendingEffect
                    {
                        Source = card.Id.Value, CardId = programId, Controller = card.Controller.Value, Ability = ability, Line = line,
                        SingleLine = true, ForcedGate = kind.ToString(), TriggeredBy = chain.Append(entry.Source).Distinct().ToList(),
                        SurgePoints = step.Amount,
                    });
                }
            }
        }

        if (candidates.Count == 0)
            return StepOutcome.Stop;
        var count = step.Target?.Count ?? 1;
        return ChooseCards(state, entry, runtime, you, candidates, count, step.Target?.UpTo ?? false, name, step.Text, Fire);
    }

    private bool ReceivesToken(CardInstance vt, CardInstance from, string token, PlayerId you) =>
        vt.Id != from.Id && vt.Zone.Kind == ZoneKind.Backstage && TokenAllowed(vt, token, you, self: null); // 8.2.7.1, 8.2.7.4

    /// <summary>The opposing VTubers holding the token that one of their other Backstage VTubers may receive; the most tokens first.</summary>
    private List<CardInstance> TokenSources(MatchState state, string token, PlayerId you)
    {
        var theirs = OwnVts(state, OpponentOf(state, you)).ToList();
        return theirs.Where(vt => vt.CounterTotal(token) > 0 && theirs.Any(other => ReceivesToken(other, vt, token, you)))
            .OrderByDescending(vt => vt.CounterTotal(token)).ToList();
    }

    /// <summary>
    /// "Move all Decay tokens on one of your Opp's VT's to one on their Backstage" - the lead's reading: the player picks the
    /// opposing VTuber the tokens leave, then a different one on that player's Backstage that may hold them (8.2.7.4).
    /// </summary>
    private StepOutcome MoveTokens(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, PlayerId opponent, string name)
    {
        var token = step.Token!;
        if (entry.MoveFrom == 0)
        {
            var first = ChooseCards(state, entry, runtime, you, TokenSources(state, token, you), 1, false, name, step.Text,
                chosen => entry.MoveFrom = chosen[0].Id.Value);
            if (first != StepOutcome.Done || entry.MoveFrom == 0)
                return first;
        }

        var source = state.Cards.Get(new CardInstanceId(entry.MoveFrom));
        var receivers = OwnVts(state, opponent).Where(vt => ReceivesToken(vt, source, token, you)).OrderBy(vt => LevelOf(state, vt)).ToList();
        var outcome = ChooseCards(state, entry, runtime, you, receivers, 1, false, name, step.Text, chosen =>
        {
            var moved = source.CounterTotal(token);
            AddToken(source, token, -moved);
            source.Counters.RemoveAll(counter => counter.Type == token && counter.Amount <= 0);
            AddToken(chosen[0], token, moved);
            var (from, to) = (state.Cards.GetDefinition(source.Id).Name, state.Cards.GetDefinition(chosen[0].Id).Name);
            runtime.Log(moved == 1
                ? $"{name} moves 1 {step.Fact} token from {from} to {to}."
                : $"{name} moves {moved} {step.Fact} tokens from {from} to {to}.");
        });
        if (outcome != StepOutcome.Waiting)
            entry.MoveFrom = 0;
        return outcome;
    }

    /// <summary>Every VTuber spot of both boards holding the spot token; best-first for the asking player: their own empty spots,
    /// then the opponent's occupied ones, their own occupied ones, the opponent's empty ones.</summary>
    private List<(PlayerId Owner, ZoneId Spot)> TokenSpots(MatchState state, string token, PlayerId you) =>
        state.Players.Select(player => player.Id)
            .SelectMany(owner => new[] { ActiveSpot(owner) }.Concat(Enumerable.Range(0, BackstageSlots).Select(slot => BackstageSlot(owner, slot)))
                .Select(spot => (Owner: owner, Spot: spot)))
            .Where(pair => state.Player(pair.Owner).Resources[VCardTokens.SpotKey(token, pair.Spot)] > 0)
            .OrderBy(pair => (pair.Owner == you, state.Zone(pair.Spot).IsEmpty) switch { (true, true) => 0, (false, false) => 1, (true, false) => 2, _ => 3 })
            .ToList();

    private static string TokenSpotId(PlayerId you, PlayerId owner, ZoneId spot) =>
        (owner == you, spot.Kind == ZoneKind.ActiveSpot) switch
        {
            (true, true) => "token-spot:own:active",
            (true, false) => $"token-spot:own:backstage:{spot.Slot}",
            (false, true) => "token-spot:opp:active",
            _ => $"token-spot:opp:backstage:{spot.Slot}",
        };

    /// <summary>"remove a Burn from a spot": one token (8.2.7.7) from a spot of either board; "the VT on that spot" reads it after.</summary>
    private StepOutcome RemoveSpotToken(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, string name)
    {
        var spots = TokenSpots(state, step.Token!, you);

        StepOutcome Remove((PlayerId Owner, ZoneId Spot) pair)
        {
            state.Player(pair.Owner).Resources.Add(VCardTokens.SpotKey(step.Token!, pair.Spot), -1);
            if (VCardTokens.SpotStatuses.Contains(step.Token!))
                StatusDiscarded5(state, you, pair.Spot); // [final]
            entry.TokenSpot = pair.Spot.Kind == ZoneKind.ActiveSpot ? $"{pair.Owner.Value}:active" : $"{pair.Owner.Value}:backstage:{pair.Spot.Slot}";
            entry.Did = true;
            // Both players read the log: the spot is named by its owner, never as "Your" or "Opponent's".
            runtime.Log(pair.Spot.Kind == ZoneKind.ActiveSpot
                ? $"{name} removes a {step.Fact} token from {state.Player(pair.Owner).DisplayName}'s Active Spot."
                : $"{name} removes a {step.Fact} token from {state.Player(pair.Owner).DisplayName}'s Backstage Spot {pair.Spot.Slot + 1}.");
            return StepOutcome.Done;
        }

        if (entry.DecisionId != 0)
        {
            var answer = TakeAnswer(entry);
            var chosen = spots.Where(pair => answer.Contains(TokenSpotId(you, pair.Owner, pair.Spot))).ToList();
            return chosen.Count == 0 ? StepOutcome.Stop : Remove(chosen[0]);
        }

        if (spots.Count == 0)
            return StepOutcome.Stop;
        if (spots.Count == 1)
            return Remove(spots[0]);
        var options = spots.Select(pair => new DecisionOption(TokenSpotId(you, pair.Owner, pair.Spot),
            pair.Owner == you ? OwnSpotLabel(state, pair.Spot) : SpotLabel(state, pair.Spot))).ToList();
        return Ask(state, entry, runtime, you, DecisionKind.ChooseTarget, $"{name}: choose the spot for \"{step.Text}\".", options, 1, 1);
    }

    /// <summary>
    /// "return a VT you control to your hand" - its card clarification: only the lowest form (the PL8, 4.1.1.5a) goes to the hand;
    /// the forms above it, its attached Allies and its status effects are discarded (8.2.11.2). The lowest form leaves the stack
    /// first, so the top card's move to the discard pile takes only the rest along (G15).
    /// </summary>
    private void ReturnVtToHand(MatchState state, IEffectRuntime runtime, CardInstance vt, PlayerId you)
    {
        var forms = ZoneCards(state, StackOf(vt.Zone)).Select(state.Cards.Get).Append(vt).ToList();
        var lowest = forms.OrderBy(form => _catalogue.Require(form.DefinitionId).PowerLevel ?? 0).First();
        var hand = ZoneId.Of(ZoneKind.Hand, lowest.Owner);
        if (lowest.Id != vt.Id)
        {
            lowest.AttachedTo = null;
            runtime.MoveCard(lowest.Id, hand);
            runtime.MoveCard(vt.Id, ZoneId.Of(ZoneKind.Graveyard, vt.Owner));
        }
        else
        {
            runtime.MoveCard(vt.Id, hand);
        }

        lowest.Counters.Clear();
        lowest.StatModifiers.Clear();
        lowest.IsTapped = false;
        runtime.Log($"{state.Player(you).DisplayName} returns {state.Cards.GetDefinition(lowest.Id).Name} to their hand.");
    }

    /// <summary>The player's empty VTuber spots, the Backstage ones first (an empty Active Spot is filled by 1.1.0.5 anyway).</summary>
    private static List<ZoneId> EmptyOwnSpots(MatchState state, PlayerId you, bool backstageOnly) =>
        Enumerable.Range(0, BackstageSlots).Select(slot => BackstageSlot(you, slot))
            .Concat(backstageOnly ? [] : [ActiveSpot(you)])
            .Where(spot => state.Zone(spot).IsEmpty).ToList();

    /// <summary>A move to an empty spot of its own board (8.2.2.2): asked when there are two or more; none: nothing moves. The
    /// VTuber keeps its tokens and Allies; Exalt costs it (8.1). It is the effect's subject afterwards ("that VT").</summary>
    private StepOutcome MoveToOwnSpot(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, string name, CardInstance vt, List<ZoneId> spots)
    {
        if (entry.DecisionId == 0 && Movable6(state, runtime, [vt]).Count == 0) // [final6] an anchored Active VT stays
            return StepOutcome.Stop;
        StepOutcome Move(ZoneId to)
        {
            MoveVt(state, runtime, vt, to);
            entry.Subject = vt.Id.Value;
            runtime.Log(to.Kind == ZoneKind.ActiveSpot
                ? $"{state.Cards.GetDefinition(vt.Id).Name} moves to {state.Player(you).DisplayName}'s Active Spot."
                : $"{state.Cards.GetDefinition(vt.Id).Name} moves to {state.Player(you).DisplayName}'s Backstage Spot {to.Slot + 1}.");
            return StepOutcome.Done;
        }

        if (entry.DecisionId != 0)
        {
            var answer = TakeAnswer(entry);
            var chosen = spots.Where(spot => answer.Contains(OwnSpotOptionId(spot))).ToList();
            return chosen.Count == 0 ? StepOutcome.Stop : Move(chosen[0]);
        }

        if (spots.Count == 0)
            return StepOutcome.Stop;
        if (spots.Count == 1)
            return Move(spots[0]);
        return Ask(state, entry, runtime, you, DecisionKind.ChooseTarget,
            $"{name}: choose the empty spot {state.Cards.GetDefinition(vt.Id).Name} moves to.",
            spots.Select(spot => new DecisionOption(OwnSpotOptionId(spot), OwnSpotLabel(state, spot))).ToList(), 1, 1);
    }

    /// <summary>The other cards the player controls on the board whose printed label is <paramref name="label"/> and that have that effect.</summary>
    private List<CardInstance> LabelledOthers(MatchState state, VCardPendingEffect entry, PlayerId you, string label) =>
        BoardInOrder(state, you)
            .Where(card => card.Id.Value != entry.Source && !card.IsFaceDown
                && EffectTypes.EffectTypeOf(_catalogue.Require(card.DefinitionId))?.ToString() == label
                && ReadingOf(ProgramIdOf(card)).Program?.Abilities.Any(ability => ability.Trigger == VCardTrigger.OnPlay) == true)
            .ToList();

    /// <summary>
    /// "-1 PL to 2 VT's your Opp. controls that are adjacent and the same element": every pair of face-up VTubers on neighbouring
    /// Backstage Spots (8.3.5) of one Element is one option (<c>pair:{left}:{right}</c>), so a pair the rule does not allow is never
    /// offered nor accepted; one pair: no question; none: nothing.
    /// </summary>
    private StepOutcome AdjacentPair(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime, PlayerId you, string name)
    {
        var owner = step.Side == VCardSide.Opponent ? OpponentOf(state, you) : you;
        var pairs = new List<(CardInstance Left, CardInstance Right)>();
        for (var slot = 0; slot + 1 < BackstageSlots; slot++)
        {
            if (state.Zone(BackstageSlot(owner, slot)).Order.Select(state.Cards.Get).FirstOrDefault() is not { IsFaceDown: false } left
                || state.Zone(BackstageSlot(owner, slot + 1)).Order.Select(state.Cards.Get).FirstOrDefault() is not { IsFaceDown: false } right)
                continue;
            if (_catalogue.Require(left.DefinitionId).Element is { } element
                && string.Equals(element, _catalogue.Require(right.DefinitionId).Element, StringComparison.OrdinalIgnoreCase))
                pairs.Add((left, right));
        }

        StepOutcome Hit((CardInstance Left, CardInstance Right) pair)
        {
            foreach (var vt in new[] { pair.Left, pair.Right }.Where(vt => !CancelledByBolster(state, runtime, vt, you, step.Text)))
                AddPowerLevel(vt, step.Amount);
            entry.Hits += 2;
            return StepOutcome.Done;
        }

        string Id((CardInstance Left, CardInstance Right) pair) => $"pair:{pair.Left.Id.Value}:{pair.Right.Id.Value}";
        if (entry.DecisionId != 0)
        {
            var answer = TakeAnswer(entry);
            var chosen = pairs.Where(pair => answer.Contains(Id(pair))).ToList();
            return chosen.Count == 0 ? StepOutcome.Stop : Hit(chosen[0]);
        }

        if (pairs.Count == 0)
            return StepOutcome.Stop;
        if (pairs.Count == 1)
            return Hit(pairs[0]);
        var options = pairs.OrderByDescending(pair => LevelOf(state, pair.Left) + LevelOf(state, pair.Right))
            .Select(pair => new DecisionOption(Id(pair), $"{CardLabel(state, pair.Left)} and {CardLabel(state, pair.Right)}")).ToList();
        return Ask(state, entry, runtime, you, DecisionKind.ChooseTarget, $"{name}: choose the two VTubers for \"{step.Text}\".", options, 1, 1);
    }

    /// <summary>Every VTuber on the board with a status token of its own, the resolving player's first (best-first: theirs go).</summary>
    private List<CardInstance> StatusHolders(MatchState state) =>
        state.Players.SelectMany(player => OwnVts(state, player.Id))
            .Where(vt => VCardTokens.VtStatuses.Any(token => vt.CounterTotal(token) > 0)).ToList();

    /// <summary>
    /// "Swap all status effects affecting 2 VT's" - the lead's reading: any two VTubers on the board, at least one with a status
    /// effect (1.1.0.1 puts the card above 8.2.7.1); their own status tokens change places, a spot's tokens stay on the spot. The
    /// first is one with a status effect, the second any other VTuber. A VTuber newly Submerged loses its Allies (8.1).
    /// </summary>
    private StepOutcome SwapStatuses(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime, PlayerId you, string name)
    {
        if (entry.MoveFrom == 0)
        {
            var holders = StatusHolders(state).OrderBy(vt => vt.Controller == you ? 0 : 1).ToList();
            var first = ChooseCards(state, entry, runtime, you, holders, 1, false, name, step.Text, chosen => entry.MoveFrom = chosen[0].Id.Value);
            if (first != StepOutcome.Done || entry.MoveFrom == 0)
                return first;
        }

        var one = state.Cards.Get(new CardInstanceId(entry.MoveFrom));
        bool Clean(CardInstance vt) => VCardTokens.VtStatuses.All(token => vt.CounterTotal(token) <= 0);
        var others = state.Players.SelectMany(player => OwnVts(state, player.Id)).Where(vt => vt.Id != one.Id)
            .OrderBy(vt => (vt.Controller == one.Controller ? 1 : 0, Clean(vt) ? 0 : 1)).ToList();
        var outcome = ChooseCards(state, entry, runtime, you, others, 1, false, name, step.Text, chosen =>
        {
            var two = chosen[0];
            var wasSubmerged = (one.CounterTotal(VCardTokens.Submerge) > 0, two.CounterTotal(VCardTokens.Submerge) > 0);
            foreach (var token in VCardTokens.VtStatuses)
            {
                var (a, b) = (one.CounterTotal(token), two.CounterTotal(token));
                one.Counters.RemoveAll(counter => counter.Type == token);
                two.Counters.RemoveAll(counter => counter.Type == token);
                if (b > 0)
                    one.Counters.Add(new Counter(token, b));
                if (a > 0)
                    two.Counters.Add(new Counter(token, a));
            }

            foreach (var (vt, before) in new[] { (one, wasSubmerged.Item1), (two, wasSubmerged.Item2) })
            {
                if (!before && vt.CounterTotal(VCardTokens.Submerge) > 0)
                {
                    foreach (var ally in AlliesOn(state, vt))
                        runtime.MoveCard(ally.Id, ZoneId.Of(ZoneKind.Graveyard, ally.Owner));
                }
            }

            runtime.Log($"{name}: {state.Cards.GetDefinition(one.Id).Name} and {state.Cards.GetDefinition(two.Id).Name} swap their status effects.");
        });
        if (outcome != StepOutcome.Waiting)
            entry.MoveFrom = 0;
        return outcome;
    }

    private static bool NoSwapUntilCombat5(MatchState state, PlayerId player) =>
        Effects(state)?.NoSwapUntilCombat.Contains(player.Value) == true;

    /// <summary>The pairs of the player's face-up VTubers a swap of <paramref name="step"/> may take, strongest pair first.</summary>
    private List<(CardInstance First, CardInstance Second)> SwapPairsOf(MatchState state, VCardPendingEffect entry, VCardInstruction step, PlayerId you)
    {
        var vts = OwnVts(state, you).Where(vt => !vt.IsFaceDown && !entry.SwappedOnce.Contains(vt.Id.Value) && !Anchored6(state, vt)).ToList(); // [final6]
        var pairs = new List<(CardInstance First, CardInstance Second)>();
        for (var i = 0; i < vts.Count; i++)
        {
            for (var j = i + 1; j < vts.Count; j++)
            {
                var (a, b) = (_catalogue.Require(vts[i].DefinitionId).Element, _catalogue.Require(vts[j].DefinitionId).Element);
                if (step.Kind == VCardInstructionKind.SwapPair && (a is null || b is null || string.Equals(a, b, StringComparison.OrdinalIgnoreCase)))
                    continue;
                pairs.Add((vts[i], vts[j]));
            }
        }

        return pairs.OrderByDescending(pair => LevelOf(state, pair.First) + LevelOf(state, pair.Second)).ToList();
    }

    /// <summary>
    /// The "swap 2 of your VT's that are different elements" and "swap all VT's you control once" swaps (the lead's reading): the pair is chosen first, then - one per swap - "When your Opp. attempts to
    /// move or swap" may answer (a stop: that swap and the rest do not happen, 4.5.2.2), the two change places (8.2.2.1, Exalt costs
    /// its PL), and "After your Opp. swaps" may answer. "all VT's you control once" asks again, the VTubers already swapped left out,
    /// with "done" first (a swap only ends in the bar of the next sentence), until "done" or no pair is left.
    /// </summary>
    private StepOutcome SwapPairs5(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime, PlayerId you, string name)
    {
        var each = step.Kind == VCardInstructionKind.SwapEachOnce;
        while (true)
        {
            if (entry.EventStage == 0)
            {
                if (Restricted(state, you, VCardStanding.NoSwaps) || NoSwapUntilCombat5(state, you) || entry.SwapFinished)
                    return Finish();
                var pairs = SwapPairsOf(state, entry, step, you);
                string Id((CardInstance First, CardInstance Second) pair) => $"pair:{pair.First.Id.Value}:{pair.Second.Id.Value}";
                if (entry.DecisionId != 0)
                {
                    var answer = TakeAnswer(entry);
                    var chosen = pairs.Where(pair => answer.Contains(Id(pair))).ToList();
                    if (chosen.Count == 0)
                        return Finish(); // "done", or nothing valid
                    entry.SwapPair = [chosen[0].First.Id.Value, chosen[0].Second.Id.Value];
                }
                else if (pairs.Count == 0)
                {
                    return Finish();
                }
                else if (pairs.Count == 1 && !each)
                {
                    entry.SwapPair = [pairs[0].First.Id.Value, pairs[0].Second.Id.Value];
                }
                else
                {
                    var options = pairs.Select(pair => new DecisionOption(Id(pair), $"{CardLabel(state, pair.First)} and {CardLabel(state, pair.Second)}")).ToList();
                    if (each)
                        options.Insert(0, new DecisionOption("swap:done", "Done"));
                    return Ask(state, entry, runtime, you, DecisionKind.ChooseTarget, $"{name}: choose the two VTubers to swap for \"{step.Text}\".",
                        options, 1, 1);
                }

                entry.EventStage = 1;
                if (OpenEffectWindow(state, entry, EffectEvent(EventMoveAttempt, entry, you)))
                    return StepOutcome.Waiting;
            }

            if (entry.EventStage == 1)
            {
                if (entry.Stopped)
                {
                    entry.Stopped = false;
                    entry.SwapPair = [];
                    entry.SwapFinished = true;
                    return Finish();
                }

                var (first, second) = (state.Cards.Get(new CardInstanceId(entry.SwapPair[0])), state.Cards.Get(new CardInstanceId(entry.SwapPair[1])));
                var (firstSpot, secondSpot) = (first.Zone, second.Zone);
                MoveVt(state, runtime, first, secondSpot);
                MoveVt(state, runtime, second, firstSpot);
                entry.Moved.AddRange([first.Id.Value, second.Id.Value]);
                entry.SwappedOnce.AddRange([first.Id.Value, second.Id.Value]);
                entry.SwapPair = [];
                runtime.Log($"{state.Player(you).DisplayName} swaps {state.Cards.GetDefinition(first.Id).Name} and {state.Cards.GetDefinition(second.Id).Name}.");
                entry.EventStage = 2;
                if (OpenEffectWindow(state, entry, EffectEvent(EventSwap, entry, you)))
                    return StepOutcome.Waiting;
            }

            entry.EventStage = 0;
            if (!each)
                return Finish();
        }

        StepOutcome Finish()
        {
            entry.EventStage = 0;
            var any = entry.SwappedOnce.Count > 0;
            entry.SwappedOnce = [];
            entry.SwapFinished = false;
            entry.Did = any;
            return any || each ? StepOutcome.Done : StepOutcome.Stop;
        }
    }

    /// <summary>
    /// "Swap an attached Ally you control with a different Ally from your hand" - the lead's reading: any other Ally card of the hand
    /// (a copy too); swapped, not played (no Support Limit, no play event, no on-play effect); it arrives Unlocked and attached to the
    /// same VTuber (8.2.3.3: the attach event is raised). "The returned Ally" is the one that went to the hand.
    /// </summary>
    private StepOutcome SwapAllyFromHand5(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime, PlayerId you, string name)
    {
        var inHand = state.Zone(ZoneId.Of(ZoneKind.Hand, you)).Order.Select(state.Cards.Get)
            .Where(card => _catalogue.Require(card.DefinitionId) is { Kind: VCardCardKind.Support } support
                && EffectTypes.SubtypeOf(support) == VCardSupportSubtype.Ally).ToList();
        if (entry.MoveFrom == 0)
        {
            if (inHand.Count == 0)
                return StepOutcome.Stop;
            var first = ChooseCards(state, entry, runtime, you, AttachedAllies(state, you).Where(ally => AllyMayLeaveFor6(state, ally)).ToList(), 1, false, name, step.Text, // [final6]
                chosen => entry.MoveFrom = chosen[0].Id.Value);
            if (first != StepOutcome.Done || entry.MoveFrom == 0)
                return first;
        }

        var attached = state.Cards.Get(new CardInstanceId(entry.MoveFrom));
        var outcome = ChooseCards(state, entry, runtime, you, inHand, 1, false, name, step.Text, chosen =>
        {
            var incoming = chosen[0];
            var (zone, host) = (attached.Zone, attached.AttachedTo);
            attached.AttachedTo = null;
            runtime.MoveCard(attached.Id, ZoneId.Of(ZoneKind.Hand, attached.Owner));
            runtime.MoveCard(incoming.Id, zone);
            incoming.AttachedTo = host;
            incoming.IsTapped = false;
            entry.ThatCard5 = attached.Id.Value; // "The returned Ally"
            runtime.Log($"{state.Player(you).DisplayName} swaps {state.Cards.GetDefinition(attached.Id).Name} for {state.Cards.GetDefinition(incoming.Id).Name} from their hand.");
            if (host is { } hostId && state.Cards.TryGet(hostId) is { } hostCard)
                Attached5(state, runtime, you, hostCard, incoming);
        });
        if (outcome != StepOutcome.Waiting)
            entry.MoveFrom = 0;
        return outcome;
    }

    /// <summary>[hook from <c>Matches</c>] The filter conditions of this file.</summary>
    private bool MatchesChoices5(VCardCard card, VCardCardFilter filter, VCardPendingEffect? entry, MatchState? state)
    {
        if (filter.Label is { } label && EffectTypes.EffectTypeOf(card)?.ToString() != label)
            return false;
        if (!(filter.SameElementAsActive || filter.SameKindAsSubject || filter.SameKindAsOwnMilled || filter.SameSubtypeAsFound))
            return true;
        if (entry is null || state is null)
            return false;
        VCardCard? Of(long id) => state.Cards.TryGet(new CardInstanceId(id)) is { } instance ? _catalogue.Require(instance.DefinitionId) : null;

        if (filter.SameElementAsActive
            && !(ActiveVt(state, new PlayerId(entry.Controller))?.Element is { } element && string.Equals(card.Element, element, StringComparison.OrdinalIgnoreCase)))
            return false;
        if (filter.SameKindAsSubject && Of(entry.Subject)?.Kind != card.Kind)
            return false;
        if (filter.SameKindAsOwnMilled
            && Of(entry.Milled.LastOrDefault(id => state.Cards.TryGet(new CardInstanceId(id))?.Owner.Value == entry.Controller))?.Kind != card.Kind)
            return false;
        if (filter.SameSubtypeAsFound
            && !(Of(entry.Found) is { Kind: VCardCardKind.Support } found && card.Kind == VCardCardKind.Support && EffectTypes.SubtypeOf(found) == EffectTypes.SubtypeOf(card)))
            return false;
        return true;
    }

    private static void PutOnTop(MatchState state, IEffectRuntime runtime, CardInstance card)
    {
        var library = ZoneId.Of(ZoneKind.Library, card.Owner);
        runtime.MoveCard(card.Id, library);
        state.Zone(library).Remove(card.Id);
        state.Zone(library).InsertAtTop(card.Id);
    }

    /// <summary>[hook from <c>CanRun</c>] Whether an optional instruction of this file could do anything at all.</summary>
    private bool CanRunChoices5(MatchState state, VCardPendingEffect entry, VCardInstruction step, PlayerId you) => step.Kind switch
    {
        VCardInstructionKind.ReturnMascotToHand => state.Zone(MascotSpot(you)).Count > 0,
        VCardInstructionKind.DiscardToRemove => HandCandidates(state, entry, step, you).Count > 0
            && state.Cards.TryGet(new CardInstanceId(entry.Subject)) is { } held && held.CounterTotal(step.Token!) > 0,
        VCardInstructionKind.SwapStatuses => StatusHolders(state).Count > 0 && state.Players.Sum(player => OwnVts(state, player.Id).Count) >= 2,
        VCardInstructionKind.RemoveSpotToken => TokenSpots(state, step.Token!, you).Count > 0,
        VCardInstructionKind.MoveTokens => TokenSources(state, step.Token!, you).Count > 0,
        VCardInstructionKind.DiscardPileToDeckTop => DiscardCandidates(state, you, step.Filter!, entry).Count > 0,
        VCardInstructionKind.AllyToDeckTop => AttachedAllies(state, OpponentOf(state, you)).Count > 0,
        VCardInstructionKind.RemoveToken => TokenHolders(state, entry, step, you).Count > 0,
        VCardInstructionKind.Swap => MovableCount6(state, you) >= 2, // [final6]
        VCardInstructionKind.ChooseVt => Candidates(state, entry, step, you).Count > 0,
        VCardInstructionKind.ShuffleFromDiscard => DiscardCandidates(state, you, step.Filter!, entry).Count > 0,
        _ => true,
    };

    // ------------------------------------------------------------------------------------------ each player

    /// <summary>
    /// "You and your Opp. Unlock a card", "you and your Opp. may search your deck for a Mascot": the resolving player first,
    /// then the opponent, each resolving the instruction as "you" (their cards, their deck, their choice) and each asked when
    /// it is a "may" (4.5.2.7). One player who cannot does not stop the other (a card clarification says so).
    /// </summary>
    /// <remarks><see cref="VCardPendingEffect.AlternativeStep"/>: 0/1 the resolving player (asking / resolving), 2/3 the opponent.</remarks>
    private StepOutcome EachPlayer(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, PlayerId opponent, string name)
    {
        var inner = step.Alternatives![0][0];
        var lines = ReadingOf(entry.CardId).Program!.Abilities[entry.Ability].Lines;
        var players = new[] { you, opponent };
        if (step.Side == VCardSide.Opponent && entry.AlternativeStep < 2)
            entry.AlternativeStep = 2; // "Your Opp. may ...": the opponent alone
        while (entry.AlternativeStep < 4)
        {
            var player = players[entry.AlternativeStep / 2];
            if (entry.AlternativeStep % 2 == 0)
            {
                if (inner.Optional)
                {
                    if (entry.DecisionId == 0)
                    {
                        if (!CanRun(state, entry, inner, player))
                        {
                            entry.AlternativeStep += 2;
                            continue;
                        }

                        // Best-first: a search only helps; a swap of one's own VTubers can cost (moving reads Exalt), so "No" first.
                        DecisionOption[] options = inner.Kind == VCardInstructionKind.Swap
                            ? [new DecisionOption("no", "No"), new DecisionOption("yes", "Yes")]
                            : [new DecisionOption("yes", "Yes"), new DecisionOption("no", "No")];
                        return Ask(state, entry, runtime, player, DecisionKind.YesNo, $"{name}: use the effect \"{inner.Text}\"?", options, 1, 1);
                    }

                    var answer = TakeAnswer(entry);
                    if (answer.Count == 0 || answer[0] != "yes")
                    {
                        entry.AlternativeStep += 2;
                        continue;
                    }
                }

                entry.AlternativeStep++;
            }

            var outcome = Perform(state, entry, inner, runtime, player, name, lines);
            if (outcome == StepOutcome.Waiting)
                return outcome;
            entry.EventStage = 0; // entry.Done stays: it counts the repetitions of the whole sentence (Greed)
            entry.AlternativeStep++;
        }

        entry.AlternativeStep = 0; // a repetition (Greed) starts again with the resolving player
        return StepOutcome.Done;
    }

    // ------------------------------------------------------------------------------------------ tokens and statuses

    /// <summary>The VTubers a "Remove ... from/on a VT" can name: the ones the target phrase names that carry the token.</summary>
    /// <remarks>
    /// Best-first for the remover: a token they want gone (a Status Effect on their own VTuber, a Buff on the opponent's)
    /// before one they would rather keep, the most tokens first.
    /// </remarks>
    private List<CardInstance> TokenHolders(MatchState state, VCardPendingEffect entry, VCardInstruction step, PlayerId you)
    {
        var buff = step.Token is VCardTokens.Food or VCardTokens.Bless or VCardTokens.Bolster;
        return Candidates(state, entry, step, you)
            .Where(vt => vt.CounterTotal(step.Token!) > 0)
            .OrderBy(vt => (vt.Controller == you) == buff ? 1 : 0)
            .ThenByDescending(vt => vt.CounterTotal(step.Token!))
            .ToList();
    }

    /// <summary>
    /// "Remove 1 Decay token from an Opp's VT", "Remove a Bolster on a VT you control", "Remove all Food from a VT": the
    /// tokens leave the chosen VTuber, which becomes "that VT"; the number removed is the tally ("for every two Food
    /// removed"). On an opponent's Bolstered VTuber the removal is an effect on it that Bolster cancels (8.1).
    /// </summary>
    private StepOutcome RemoveToken(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, string name)
    {
        var holders = TokenHolders(state, entry, step, you);
        return ChooseCards(state, entry, runtime, you, holders, 1, false, name, step.Text, chosen =>
        {
            foreach (var vt in chosen)
            {
                entry.Subject = vt.Id.Value;
                entry.Tally = 0;
                if (CancelledByBolster(state, runtime, vt, you, step.Text))
                    continue;
                var removed = Math.Min(step.Amount, vt.CounterTotal(step.Token!));
                AddToken(vt, step.Token!, -removed);
                vt.Counters.RemoveAll(counter => counter.Type == step.Token && counter.Amount <= 0);
                if (step.Token == VCardTokens.Bolster && removed > 0)
                    RaiseWatch5(state, VCardWatchEvents.BolsterDiscarded, vt.Controller, vt); // [v1] "When a Bolster token is discarded"
                if (step.Token == VCardTokens.Food && removed > 0)
                    RaiseWatch5(state, VCardWatchEvents.FoodDiscarded, you, vt); // [v1] "After you discard Food": the resolving player
                entry.Tally = removed;
                entry.Hits++;
                if (VCardTokens.VtStatuses.Contains(step.Token!))
                {
                    BumpTurn(state, you, "removed-status");
                    StatusDiscarded5(state, you, vt); // [final]
                    if (vt.Controller != you)
                        entry.RemovedOpponentStatus = true;
                }
            }
        });
    }

    /// <summary>The Status Effect tokens affecting one VTuber (8.2.7): its own, and - unless only "attached" ones count - its spot's.</summary>
    private List<(string Id, string Label, Action Remove)> StatusesOf(MatchState state, CardInstance vt, bool attachedOnly)
    {
        var options = new List<(string Id, string Label, Action Remove)>();
        foreach (var token in VCardTokens.VtStatuses.Where(token => vt.CounterTotal(token) > 0))
        {
            for (var copy = 0; copy < vt.CounterTotal(token); copy++)
            {
                var card = vt;
                options.Add(($"status:{card.Id.Value}:{token}", $"{CardLabel(state, card)}: {token["vcard:".Length..]}", () =>
                {
                    AddToken(card, token, -1);
                    card.Counters.RemoveAll(counter => counter.Type == token && counter.Amount <= 0);
                }));
            }
        }

        if (!attachedOnly && vt.Zone.Owner is { } owner && IsVtSpot(vt.Zone))
        {
            foreach (var token in VCardTokens.SpotStatuses)
            {
                var key = VCardTokens.SpotKey(token, vt.Zone);
                for (var copy = 0; copy < state.Player(owner).Resources[key]; copy++)
                {
                    var label = vt.Zone.Kind == ZoneKind.ActiveSpot
                        ? $"{state.Player(owner).DisplayName}'s Active Spot: {token["vcard:".Length..]}"
                        : $"{state.Player(owner).DisplayName}'s Backstage Spot {vt.Zone.Slot + 1}: {token["vcard:".Length..]}";
                    options.Add(($"spot:{owner.Value}:{key}", label, () => state.Player(owner).Resources.Add(key, -1)));
                }
            }
        }

        return options;
    }

    /// <summary>
    /// Status Effects leave one VTuber (8.2.7.7: one token each unless the effect says more): "remove a status effect
    /// affecting that VT" one, "Remove all status effects affecting a VT you control" all of them, its spot's included,
    /// "Remove up to 2 status effects attached to a VT" the chosen VTuber's own tokens, as many as the player wants up to 2.
    /// </summary>
    /// <remarks><see cref="VCardPendingEffect.EventStage"/>: 0 the VTuber, 1 how many, 2 which token.</remarks>
    private StepOutcome RemoveStatuses(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, string name)
    {
        var attachedOnly = step.Fact == AttachedStatusFact;
        var subject = state.Cards.TryGet(new CardInstanceId(entry.Subject));

        void Record(CardInstance vt, int removed)
        {
            if (removed <= 0)
                return;
            BumpTurn(state, you, "removed-status");
            if (vt.Controller != you)
                entry.RemovedOpponentStatus = true;
        }

        // The VTuber: "that VT" is named; otherwise the player picks one with a Status Effect, their own first.
        if (entry.EventStage == 0)
        {
            var holders = step.Target is { Place: VCardPlace.Subject }
                ? subject is not null && IsVtSpot(subject.Zone) ? [subject] : []
                : Candidates(state, entry, step, you).Where(vt => StatusesOf(state, vt, attachedOnly).Count > 0)
                    .OrderBy(vt => vt.Controller == you ? 0 : 1).ToList();
            var outcome = ChooseCards(state, entry, runtime, you, holders, 1, false, name, step.Text, chosen => entry.Subject = chosen[0].Id.Value);
            if (outcome != StepOutcome.Done)
                return step.Target is { Place: VCardPlace.Subject } && outcome == StepOutcome.Stop ? StepOutcome.Done : outcome;
            subject = state.Cards.Get(new CardInstanceId(entry.Subject));
            if (subject.Controller != you && CancelledByBolster(state, runtime, subject, you, step.Text))
                return StepOutcome.Done;
            entry.EventStage = 1;
            entry.Tally = step.Any ? 0 : step.Amount;
        }

        var vt = subject!;
        var statuses = StatusesOf(state, vt, attachedOnly);

        // "up to 2": how many - the most first on the player's own VTuber, none first on the opponent's.
        if (entry.EventStage == 1 && step.Any)
        {
            var most = Math.Min(step.Amount, statuses.Count);
            if (entry.DecisionId == 0)
            {
                var counts = Enumerable.Range(0, most + 1).ToList();
                if (vt.Controller == you)
                    counts.Reverse();
                return Ask(state, entry, runtime, you, DecisionKind.ChooseAmount, $"{name}: how many status effects do you remove for \"{step.Text}\"?",
                    counts.Select(n => new DecisionOption($"statuses:{n}", n == 1 ? "1 status effect" : $"{n} status effects", Amount: n)).ToList(), 1, 1);
            }

            var answer = TakeAnswer(entry);
            entry.Tally = answer.Select(id => id.StartsWith("statuses:", StringComparison.Ordinal) && int.TryParse(id[9..], out var n) ? n : 0)
                .FirstOrDefault();
            entry.Tally = Math.Clamp(entry.Tally, 0, most);
        }

        entry.EventStage = 2;

        // Which token, one at a time: a question only when the tokens differ (Decay on the VTuber, a Burn under it).
        while (entry.Tally > 0)
        {
            statuses = StatusesOf(state, vt, attachedOnly);
            if (statuses.Count == 0)
                break;
            var distinct = statuses.GroupBy(option => option.Id).Select(group => group.First()).ToList();
            string? pick = null;
            if (distinct.Count == 1 || entry.Tally >= statuses.Count)
            {
                pick = distinct[0].Id;
            }
            else if (entry.DecisionId != 0)
            {
                var answer = TakeAnswer(entry);
                pick = distinct.Select(option => option.Id).FirstOrDefault(answer.Contains) ?? distinct[0].Id;
            }
            else
            {
                return Ask(state, entry, runtime, you, DecisionKind.ChooseTarget, $"{name}: choose the status effect for \"{step.Text}\".",
                    distinct.Select(option => new DecisionOption(option.Id, option.Label)).ToList(), 1, 1);
            }

            statuses.First(option => option.Id == pick).Remove();
            Record(vt, 1);
            StatusOptionDiscarded5(state, you, pick); // [final]
            entry.Tally--;
        }

        entry.EventStage = 0;
        return StepOutcome.Done;
    }

    /// <summary>"Remove X status effects from your VT's or your board spots": one of the player's own per repetition.</summary>
    private StepOutcome RemoveOwnStatus(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, string name)
    {
        // The player's VTubers' own tokens, then the tokens on the player's board spots (occupied or not).
        var options = OwnVts(state, you).SelectMany(vt => StatusesOf(state, vt, attachedOnly: true)).ToList();
        foreach (var spot in VtuberZones(you))
        {
            foreach (var token in VCardTokens.SpotStatuses.Where(token => state.Player(you).Resources[VCardTokens.SpotKey(token, spot)] > 0))
            {
                var key = VCardTokens.SpotKey(token, spot);
                var label = spot.Kind == ZoneKind.ActiveSpot
                    ? $"{state.Player(you).DisplayName}'s Active Spot: {token["vcard:".Length..]}"
                    : $"{state.Player(you).DisplayName}'s Backstage Spot {spot.Slot + 1}: {token["vcard:".Length..]}";
                options.Add(($"spot:{you.Value}:{key}", label, () => state.Player(you).Resources.Add(key, -1)));
            }
        }

        options = options.GroupBy(option => option.Id).Select(group => group.First()).ToList();

        void Remove(string id)
        {
            options.First(option => option.Id == id).Remove();
            BumpTurn(state, you, "removed-status");
            StatusOptionDiscarded5(state, you, id); // [final]
        }

        if (entry.DecisionId != 0)
        {
            var answer = TakeAnswer(entry);
            var chosen = options.Select(option => option.Id).FirstOrDefault(answer.Contains);
            if (chosen is null)
                return StepOutcome.Stop;
            Remove(chosen);
            return StepOutcome.Done;
        }

        if (options.Count == 0)
            return StepOutcome.Stop;
        if (options.Count == 1)
        {
            Remove(options[0].Id);
            return StepOutcome.Done;
        }

        return Ask(state, entry, runtime, you, DecisionKind.ChooseTarget, $"{name}: choose the status effect for \"{step.Text}\".",
            options.Select(option => new DecisionOption(option.Id, option.Label)).ToList(), 1, 1);
    }

    // ------------------------------------------------------------------------------------------ choose two

    /// <summary>
    /// "choose two: A, B, or C": the resolving player picks two different alternatives (one question, two selections), and
    /// they run in printed order; one that cannot happen does not stop the other (they are separate choices).
    /// </summary>
    /// <remarks><see cref="VCardPendingEffect.Picked"/>: the picks; <see cref="VCardPendingEffect.Alternative"/>: the one running.</remarks>
    /// <summary>
    /// How an alternative of "choose two" serves its chooser: 0 when it costs them (their own cards discarded or milled, their
    /// VTuber weakened or debuffed, the opponent's strengthened or buffed), 1 when it names a target nobody has, else 2.
    /// </summary>
    private int AlternativeValue(MatchState state, VCardPendingEffect entry, IReadOnlyList<VCardInstruction> alternative, PlayerId you)
    {
        static bool Buff(string? token) => token is VCardTokens.Food or VCardTokens.Bless or VCardTokens.Bolster;

        foreach (var step in alternative)
        {
            var side = step.Target?.Side;
            var costs = step.Kind switch
            {
                VCardInstructionKind.DiscardFromHand or VCardInstructionKind.DiscardVt or VCardInstructionKind.DiscardAttachedAlly => step.Side != VCardSide.Opponent,
                VCardInstructionKind.Mill => step.Side != VCardSide.Opponent,
                VCardInstructionKind.PowerLevel => (step.Amount < 0 && side == VCardSide.You) || (step.Amount > 0 && side == VCardSide.Opponent),
                VCardInstructionKind.Token => (Buff(step.Token) && side == VCardSide.Opponent) || (!Buff(step.Token) && side == VCardSide.You),
                _ => false,
            };
            if (costs)
                return 0;
        }

        return alternative.Any(step => step.Target is { Place: not (VCardPlace.This or VCardPlace.Subject) } && Candidates(state, entry, step, you).Count == 0) ? 1 : 2;
    }

    private StepOutcome ChooseTwo(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, string name)
    {
        var alternatives = step.Alternatives!;
        var lines = ReadingOf(entry.CardId).Program!.Abilities[entry.Ability].Lines;
        if (entry.Picked.Count == 0)
        {
            if (entry.DecisionId == 0)
            {
                // Best-first for the chooser (the stock bot takes the first two): what helps, then what cannot happen, then what costs.
                var options = alternatives.Select((alternative, index) => (Option: new DecisionOption($"choice:{index}",
                        string.Join(", ", alternative.Select(instruction => instruction.Text))), Value: AlternativeValue(state, entry, alternative, you)))
                    .OrderByDescending(option => option.Value).Select(option => option.Option).ToList();
                return Ask(state, entry, runtime, you, DecisionKind.ChooseMode, $"{name}: choose two for \"{step.Text}\".", options, 2, 2);
            }

            var answer = TakeAnswer(entry);
            var picked = answer.Select(id => id.StartsWith("choice:", StringComparison.Ordinal) && int.TryParse(id[7..], out var n) ? n : -1)
                .Where(n => n >= 0 && n < alternatives.Count).Distinct().ToList();
            picked.AddRange(Enumerable.Range(0, alternatives.Count).Where(n => !picked.Contains(n)));
            entry.Picked = picked.Take(step.Amount).OrderBy(n => n).ToList();
            entry.Alternative = 0;
            entry.AlternativeStep = 0;
            runtime.Log($"{state.Player(you).DisplayName} chooses: {string.Join("; ", entry.Picked.Select(n => string.Join(", ", alternatives[n].Select(i => i.Text))))}.");
        }

        while (entry.Alternative < entry.Picked.Count)
        {
            var chosen = alternatives[entry.Picked[entry.Alternative]];
            while (entry.AlternativeStep < chosen.Count)
            {
                var outcome = Perform(state, entry, chosen[entry.AlternativeStep], runtime, you, name, lines);
                if (outcome == StepOutcome.Waiting)
                    return outcome;
                entry.AlternativeStep++;
                entry.Done = 0;
                entry.EventStage = 0;
                if (outcome == StepOutcome.Stop)
                    break;
            }

            entry.Alternative++;
            entry.AlternativeStep = 0;
        }

        entry.Picked = new();
        return StepOutcome.Done;
    }

    // ------------------------------------------------------------------------------------------ Undertow, counts, gates

    /// <summary>
    /// "Undertow 1 Opp's Backstage VT", "Undertow that VT" (8.1): only an Unlocked card with Lock can be Undertowed; the
    /// Undertowed VTuber becomes "that VT", and "When you Undertow an Opp's VT" watches it as for the plain Undertow.
    /// </summary>
    private StepOutcome UndertowTargeted(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, string name)
    {
        var candidates = Candidates(state, entry, step, you)
            .Where(card => card.Controller != you && !card.IsTapped && !card.IsFaceDown && HasLock(card)).ToList();
        return ChooseCards(state, entry, runtime, you, candidates, 1, false, name, step.Text, chosen =>
        {
            foreach (var card in chosen)
            {
                entry.Subject = card.Id.Value;
                if (CancelledByBolster(state, runtime, card, you, step.Text))
                    continue;
                card.IsTapped = true;
                foreach (var watcher in BoardInOrder(state, you).ToList())
                    Enqueue(state, watcher, VCardTrigger.YouUndertow, you, firstPlayed: false, subject: card.Id.Value);
            }
        });
    }

    /// <summary>[hook from <c>CountValue</c>] The counts of this file.</summary>
    private int CountChoices5(MatchState state, VCardPendingEffect entry, VCardCount count, PlayerId you) => count.Kind switch
    {
        VCardCountKind.OpponentPoints => entry.SurgePoints > 0 ? entry.SurgePoints : _scoreSystem.ScoreOf(state, OpponentOf(state, you)),
        VCardCountKind.MilledMatching => entry.Milled.Select(id => state.Cards.TryGet(new CardInstanceId(id)))
            .Count(card => card is not null && Matches(_catalogue.Require(card.DefinitionId), count.Cards!)),
        VCardCountKind.RevealedMatching => WaitingRevealed(state, entry).Count(card => Matches(_catalogue.Require(card.DefinitionId), count.Cards!)),
        VCardCountKind.FlipAtLeast => entry.CritCoins > 0 && entry.Successes >= count.Threshold ? 1 : 0,
        VCardCountKind.FlipBelow => entry.CritCoins > 0 && entry.Successes < count.Threshold ? 1 : 0,
        VCardCountKind.AttachedAllies => StaticTargets(state, count.Vts!, you, state.Cards.TryGet(new CardInstanceId(entry.Source)))
            .Sum(vt => AlliesOn(state, vt).Count),
        _ => 0,
    };

    /// <summary>[hook from <c>Choose</c>] An alternative's Surge X: the amount times the opponent's Points.</summary>
    private VCardInstruction CountedAlternative(MatchState state, VCardPendingEffect entry, VCardInstruction inner, PlayerId you) =>
        inner.Count is { Kind: VCardCountKind.OpponentPoints } count
            ? inner with { Amount = inner.Amount * CountChoices5(state, entry, count, you) }
            : inner;

    /// <summary>[hook from <c>GateHolds</c>] 8.1 Surge: it triggers only while the opponent has Points.</summary>
    private bool GateHoldsChoices5(MatchState state, VCardGate gate, PlayerId you) =>
        gate.Kind == VCardGateKind.Surge && _scoreSystem.ScoreOf(state, OpponentOf(state, you)) > 0;

    /// <summary>[hook from <c>HasState</c>] The states of this file.</summary>
    private bool HasStateChoices5(MatchState state, CardInstance vt, VCardVtState required) => required switch
    {
        VCardVtState.SameElementAsOwnMascot => ActiveMascot(state, vt.Controller)?.Element is { } element
            && string.Equals(_catalogue.Require(vt.DefinitionId).Element, element, StringComparison.OrdinalIgnoreCase),
        VCardVtState.WithPassive => !vt.IsFaceDown && EffectTypes.EffectTypeOf(_catalogue.Require(vt.DefinitionId)) is VCardEffectType.Passive,
        VCardVtState.LockOrPassive => !vt.IsFaceDown
            && EffectTypes.EffectTypeOf(_catalogue.Require(vt.DefinitionId)) is VCardEffectType.Lock or VCardEffectType.Passive,
        VCardVtState.MatchesWorld => MatchesWorld(state, vt),
        // 8.3.5: only Backstage spots are adjacent - a Backstage VTuber with an empty Backstage Spot beside it.
        VCardVtState.NextToEmptySpot => vt.Zone is { Kind: ZoneKind.Backstage, Owner: { } owner }
                                        && new[] { vt.Zone.Slot - 1, vt.Zone.Slot + 1 }.Any(slot => slot >= 0 && slot < BackstageSlots
                                            && state.Zone(BackstageSlot(owner, slot)).IsEmpty),
        VCardVtState.MostAttachedAllies => AlliesOn(state, vt).Count == OwnVts(state, vt.Controller).Max(other => AlliesOn(state, other).Count),
        VCardVtState.WithLock => HasLock(vt),
        _ => HasStateFinal8(state, vt, required), // [final8] VCardRules.Effects.Final8.cs
    };

    /// <summary>[hook from the Lock offers, the Lock check, Undertow and Unlock] The zones of cards a player controls (8.3.2.1):
    /// the spots and every VTuber's attachments, Backstage ones included (4.4.2.5: "any number of Unlocked cards they control").</summary>
    private static IEnumerable<ZoneId> ControlledZones(MatchState state, PlayerId player) =>
        BoardZones(player).Concat(AttachmentZones(state, player)).Distinct();

    /// <summary>[hook from <c>Candidates</c>] The VTubers the last swap moved, or the Backstage neighbours of "that VT".</summary>
    private List<CardInstance> Choices5Pool(MatchState state, VCardPendingEffect entry, VCardTarget target)
    {
        if (target.Place == VCardPlace.SpotAdjacent)
        {
            var controller = new PlayerId(entry.Controller);
            var owner = target.Side == VCardSide.Opponent ? OpponentOf(state, controller) : controller;
            return entry.ChosenSpot < 0
                ? []
                : new[] { entry.ChosenSpot - 1, entry.ChosenSpot + 1 }.Where(slot => slot >= 0 && slot < BackstageSlots)
                    .SelectMany(slot => state.Zone(BackstageSlot(owner, slot)).Order).Select(state.Cards.Get).ToList();
        }

        if (target.Place == VCardPlace.SpotOccupant)
        {
            if (entry.TokenSpot?.Split(':') is not [var seat, var kind, .. var rest] || !int.TryParse(seat, out var owner))
                return [];
            var spot = kind == "active" ? ActiveSpot(new PlayerId(owner)) : BackstageSlot(new PlayerId(owner), int.Parse(rest[0]));
            return state.Zone(spot).Order.Select(state.Cards.Get).Take(1).ToList();
        }

        if (target.Place == VCardPlace.Chosen)
            return entry.Chosen.Select(id => state.Cards.TryGet(new CardInstanceId(id))).Where(card => card is not null && IsVtSpot(card.Zone))
                .Select(card => card!).ToList();
        if (target.Place == VCardPlace.Moved)
            return entry.Moved.Select(id => state.Cards.TryGet(new CardInstanceId(id))).Where(card => card is not null && IsVtSpot(card.Zone))
                .Select(card => card!).ToList();
        return state.Cards.TryGet(new CardInstanceId(EventVt5(state, entry))) is { } subject && IsVtSpot(subject.Zone) // [v1]
            ? AdjacentVts(state, subject).OrderBy(vt => LevelOf(state, vt)).ToList() // a discard: the weakest first
            : [];
    }

    /// <summary>[hook from <c>MoreConditionHolds</c>] The conditions of this file.</summary>
    private bool ConditionHoldsChoices5(MatchState state, VCardCondition condition, PlayerId you, VCardPendingEffect entry) => condition.Kind switch
    {
        // Read with the sentence before (VCardEffectReader.ResolveFlips): its condition's "no".
        VCardConditionKind.Otherwise => !entry.ConditionHeld,
        VCardConditionKind.MovedThisWay => entry.Moved.Count > 0,
        VCardConditionKind.GeneratedAtLeast => entry.Tally >= condition.Amount,
        VCardConditionKind.ControlsOtherLabelled => LabelledOthers(state, entry, you, condition.Value!).Count > 0,
        VCardConditionKind.HandAndDiscard => state.Zone(ZoneId.Of(ZoneKind.Hand, you)).Count > 0
            && state.Zone(ZoneId.Of(ZoneKind.Graveyard, you)).Count > 0,
        VCardConditionKind.MoreOfLevelThanOpponent =>
            OwnVts(state, you).Count(vt => LevelOf(state, vt) == condition.Amount) > OwnVts(state, OpponentOf(state, you)).Count(vt => LevelOf(state, vt) == condition.Amount),
        VCardConditionKind.ActiveHasElementalAdvantage => ElementalAdvantage(state, you) > 0, // 4.3.1.2, as the Power Level counts it
        VCardConditionKind.EruptOnOpponentsTurn => ReadingOf(entry.CardId).Program!.Abilities[entry.Ability].Trigger == VCardTrigger.OnDraw
            && state.ActivePlayer != you,
        VCardConditionKind.DiscardedWorldElement => state.Cards.TryGet(new CardInstanceId(entry.DiscardedWorld)) is { } discarded
            && string.Equals(_catalogue.Require(discarded.DefinitionId).Element, condition.Value, StringComparison.OrdinalIgnoreCase) == (condition.Amount == 0),
        VCardConditionKind.ThatCardElement => entry.ThatCard5 != 0 && state.Cards.TryGet(new CardInstanceId(entry.ThatCard5)) is { } that
            && string.Equals(_catalogue.Require(that.DefinitionId).Element, condition.Value, StringComparison.OrdinalIgnoreCase),
        VCardConditionKind.DiscardedWorldOpponents => state.Cards.TryGet(new CardInstanceId(entry.DiscardedWorld)) is { } world
            && world.Owner == OpponentOf(state, you),
        VCardConditionKind.FoundSameElementAsActive => state.Cards.TryGet(new CardInstanceId(entry.Found)) is { } found
            && ActiveVt(state, you)?.Element is { } active
            && string.Equals(_catalogue.Require(found.DefinitionId).Element, active, StringComparison.OrdinalIgnoreCase),
        VCardConditionKind.OpponentEmptyBackstageSpot => Enumerable.Range(0, BackstageSlots)
            .Any(slot => state.Zone(BackstageSlot(OpponentOf(state, you), slot)).IsEmpty),
        VCardConditionKind.SameElementBackstage => Enumerable.Range(0, BackstageSlots)
            .SelectMany(slot => state.Zone(BackstageSlot(you, slot)).Order)
            .Select(id => _catalogue.Require(state.Cards.Get(id).DefinitionId).Element)
            .Where(element => element is not null)
            .GroupBy(element => element, StringComparer.OrdinalIgnoreCase)
            .Any(group => group.Count() >= condition.Amount),
        _ => false,
    };

    /// <summary>
    /// [hook from <c>OpenLine</c>] "For each ..., Crit": as many coins as the count when they are flipped - after the line's
    /// costs; none: no Crit, the line does not trigger (and nothing after it reads an old flip). Null: not a counted Crit.
    /// </summary>
    private int? CountedCritCoins(MatchState state, VCardPendingEffect entry, VCardLine line, PlayerId you)
    {
        if (line.Gates.FirstOrDefault(gate => gate is { Kind: VCardGateKind.Crit, Count: not null }) is not { Count: { } count })
            return null;
        var coins = CountValue(state, entry, count, you);
        if (coins <= 0)
        {
            entry.ScopeOpen = false;
            entry.CritCoins = 0;
            entry.Successes = 0;
            entry.Fails = 0;
        }

        return Math.Max(0, coins);
    }

    /// <summary>
    /// [hook from <c>PlaceRevealed</c>] The opponent places the resolving player's revealed cards ("Your Opp. chooses one to
    /// discard"): best-first for the opponent - the most valuable card first to discard, the least valuable first to add to
    /// the hand. The player's own choices keep the deck order.
    /// </summary>
    private List<CardInstance> OrderRevealedFor(MatchState state, List<CardInstance> cards, PlayerId chooser, PlayerId owner, VCardInstruction step)
    {
        // The opponent placing their own looked-at cards ("Your Opp. looks at ..., discards one"): the least valuable first to discard.
        if (chooser == owner)
            return step.Chooser == VCardSide.Opponent && step.Kind == VCardInstructionKind.RevealedDiscard ? cards.OrderBy(Value).ToList() : cards;

        int Value(CardInstance card)
        {
            var printed = _catalogue.Require(card.DefinitionId);
            return printed.Kind switch
            {
                VCardCardKind.Vt => 50 + (printed.PowerLevel ?? 0),
                VCardCardKind.Mascot => 30,
                VCardCardKind.Support => 20,
                _ => 10,
            };
        }

        return step.Kind == VCardInstructionKind.RevealedToHand
            ? cards.OrderBy(Value).ToList()
            : cards.OrderByDescending(Value).ToList();
    }
}

/// <summary>[choices5] Cards barred from being played until the next combat ends ("The taken card cannot be played until after combat").</summary>
public sealed partial class VCardEffectContext
{
    public List<long> NoPlayUntilCombat { get; set; } = [];

    /// <summary>"you may store up to 3 coins after combat": "{seat}:{program}:{ability}:{line}:{vt}" until after the next combat.</summary>
    public List<string> StoreCoins5 { get; set; } = [];

    /// <summary>"If this VT participates in combat, return an attached Ally to your hand": "{seat}:{vt}" until after the next combat.</summary>
    public List<string> AllyReturn5 { get; set; } = [];

    /// <summary>"While that VT is Submerged this way, ... when that VT moves": "{seat}:{source}:{program}:{ability}:{line}:{vt}".</summary>
    public List<string> SubmergeWatch5 { get; set; } = [];

    /// <summary>"cannot evolve until your Opp. plays a Mascot or until after combat": "{seat that set it}:{card}".</summary>
    public List<string> NoEvolve5 { get; set; } = [];

    /// <summary>Seats that may not swap their VTubers until the next combat ends.</summary>
    public List<int> NoSwapUntilCombat { get; set; } = [];
}

public sealed partial class VCardRules
{
    /// <summary>Puts <paramref name="ordered"/> on top of the deck, the first one on top.</summary>
    private static void PutOnTop5(MatchState state, ZoneId library, IReadOnlyList<CardInstance> ordered)
    {
        foreach (var card in ordered)
            state.Zone(library).Remove(card.Id);
        for (var index = ordered.Count - 1; index >= 0; index--)
            state.Zone(library).InsertAtTop(ordered[index].Id);
    }

    /// <summary>An ordering question (<see cref="DecisionRequest.RequiresOrdering"/>): every option, once, the first one on top.</summary>
    private static StepOutcome AskOrder5(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime, PlayerId chooser, string prompt,
        IReadOnlyList<DecisionOption> options)
    {
        var id = runtime.NewDecisionId();
        entry.DecisionId = id.Value;
        entry.Answer = null;
        state.AddPendingDecision(new DecisionRequest(id, chooser, DecisionKind.OrderCards, prompt, options, options.Count, options.Count,
            abilityId: "vcard:effect") { RequiresOrdering = true });
        return StepOutcome.Waiting;
    }

    /// <summary>The log line for revealed cards put back together; the cards were revealed, so where they went is public.</summary>
    private static void LogRevealedPlaced5(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime, PlayerId you, bool bottom)
    {
        var owner = state.Player(new PlayerId(entry.RevealedOwner)).DisplayName;
        runtime.Log((bottom, entry.RevealedOwner == you.Value) switch
        {
            (true, true) => $"{state.Player(you).DisplayName} puts the revealed cards at the bottom of their deck.",
            (true, false) => $"{state.Player(you).DisplayName} puts the revealed cards at the bottom of {owner}'s deck.",
            (false, true) => $"{state.Player(you).DisplayName} puts the revealed cards back on top of their deck.",
            _ => $"{state.Player(you).DisplayName} puts the revealed cards back on top of {owner}'s deck.",
        });
    }
}

public sealed partial class VCardRules
{
    /// <summary>The turn-ledger key of a card that evolved this turn ("If your Opp. evolved a VT last turn, return that card").</summary>
    internal const string EvolvedCardPrefix5 = "evolved-card:";

    /// <summary>[hook from <c>QueueEvolution</c>] Records which card evolved, once per evolution.</summary>
    private static void EvolvedCard5(MatchState state, PlayerId player, CardInstance evolved, bool? before)
    {
        if (before != false)
            BumpTurn(state, player, EvolvedCardPrefix5 + evolved.Id.Value);
    }

    /// <summary>Whether a VTuber on a spot has a lower form under it (<see cref="ReturnTopForm"/> needs one).</summary>
    private static bool HasLowerForm5(MatchState state, CardInstance vt) =>
        IsVtSpot(vt.Zone) && ZoneCards(state, StackOf(vt.Zone)).Select(state.Cards.Get).Any(each => each.AttachedTo is null || each.AttachedTo == vt.Id);

    /// <summary>What an effect remembers about one VTuber by its top card's id, as "...:{id}" entries.</summary>
    private static void SameVt5(MatchState state, CardInstanceId was, CardInstanceId now)
    {
        // 4.1.1.3e: an evolved VTuber (and the form ReturnTopForm leaves) is the same VTuber under another top card.
        if (Effects(state) is not { } context)
            return;
        var (before, after) = ($":{was.Value}", $":{now.Value}");
        foreach (var later in context.Later.Where(later => later.Subject == was.Value))
            later.Subject = now.Value; // [v1] "Revive it at the end of that turn": the played VT through its evolutions
        foreach (var remembered in new[] { context.AllyReturn5, context.SubmergeWatch5, context.NoEvolve5, context.StoreCoins5, context.BoostOnly6, context.Pairing8, context.FoodMarks8 })
        {
            for (var index = 0; index < remembered.Count; index++)
            {
                if (remembered[index].EndsWith(before, StringComparison.Ordinal))
                    remembered[index] = remembered[index][..^before.Length] + after;
            }
        }
        StatusDiscardedSameVt5(context, before, after); // [final] the status discards an effect keeps until it has resolved
    }

    /// <summary>[hook from <c>EvolutionBases</c> and <c>PlayRefusal5</c>] A VTuber an effect stops from evolving.</summary>
    private static bool EvolveBarred5(MatchState state, CardInstance vt) =>
        Effects(state) is { NoEvolve5.Count: > 0 } context && context.NoEvolve5.Any(each => each.EndsWith($":{vt.Id.Value}", StringComparison.Ordinal));

    /// <summary>[hook from the Mascot play] "until your Opp. plays a Mascot": the bars set by the other seat end.</summary>
    private static void MascotPlayed5(MatchState state, PlayerId player) =>
        Effects(state)?.NoEvolve5.RemoveAll(each => !each.StartsWith($"{player.Value}:", StringComparison.Ordinal));
}

public sealed partial class VCardRules
{
    /// <summary>The status tokens on the VTubers a "remove a status effect" names: "this VT" (an Ally's host), or its target.</summary>
    private List<(CardInstance Vt, string Token)> StatusesOn5(MatchState state, VCardPendingEffect entry, VCardInstruction step, PlayerId you)
    {
        var vts = step.Target is { Place: VCardPlace.This }
            ? (ThisVt(state, state.Cards.TryGet(new CardInstanceId(entry.Source))) is { } own ? [own] : new List<CardInstance>())
            : Candidates(state, entry, step with { Kind = VCardInstructionKind.PowerLevel }, you);
        return vts.SelectMany(vt => VCardTokens.VtStatuses.Where(token => vt.CounterTotal(token) > 0).Select(token => (vt, token))).ToList();
    }

    /// <summary>8.2.7.7: one token of the status effect goes, as the plain "remove a status effect" does.</summary>
    private void RemoveOneStatus5(MatchState state, CardInstance vt, string token, PlayerId you)
    {
        AddToken(vt, token, -1);
        vt.Counters.RemoveAll(counter => VCardTokens.VtStatuses.Contains(counter.Type) && counter.Amount <= 0);
        BumpTurn(state, you, "removed-status");
        StatusDiscarded5(state, you, vt); // [final]
    }
}

public sealed partial class VCardRules
{
    /// <summary>The forced gate of a queued "when that VT moves" run (<see cref="VCardInstructionKind.SubmergedMoveWatch"/>).</summary>
    private const string SubmergedMovedGate5 = "choices5:submerged-moved";

    /// <summary>
    /// [hook from <c>Moved5</c>] A VTuber moved to another spot: each "while that VT is Submerged this way" it carries runs once for the
    /// player who resolved that card. A VTuber that is no longer Submerged, or left the board, drops the memory.
    /// </summary>
    private void SubmergedMoved5(MatchState state, CardInstance vt)
    {
        if (Effects(state) is not { SubmergeWatch5.Count: > 0 } context)
            return;
        context.SubmergeWatch5.RemoveAll(each => state.Cards.TryGet(new CardInstanceId(long.Parse(each[(each.LastIndexOf(':') + 1)..],
            System.Globalization.CultureInfo.InvariantCulture))) is not { } watched
            || !IsVtSpot(watched.Zone) || watched.CounterTotal(VCardTokens.Submerge) <= 0);
        foreach (var each in context.SubmergeWatch5.Where(each => each.EndsWith($":{vt.Id.Value}", StringComparison.Ordinal)).ToList())
        {
            var parts = each.Split(':');
            int Part(int index) => int.Parse(parts[index], System.Globalization.CultureInfo.InvariantCulture);
            Queue(state).Add(new VCardPendingEffect
            {
                Controller = Part(0),
                Source = long.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture),
                CardId = string.Join(":", parts[2..^3]),
                Ability = Part(parts.Length - 3),
                Line = Part(parts.Length - 2),
                SingleLine = true,
                ForcedGate = SubmergedMovedGate5,
                Subject = vt.Id.Value,
            });
        }
    }
}

public sealed partial class VCardRules
{
    /// <summary>
    /// [hook from the After Combat step "ac-discard-active"] 7.4.1.1 discards the Active VTuber and its Allies; one remembered "return an
    /// attached Ally to your hand instead" puts one of its Allies into the hand first - asked when it has several. The memories of this
    /// player end with this combat. False while the question waits.
    /// </summary>
    private bool AllyReturned5(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime, PlayerId player)
    {
        if (Effects(state) is not { AllyReturn5.Count: > 0 } context)
            return true;
        var active = ActiveInstance(state, player);
        var allies = active is not null && context.AllyReturn5.Contains($"{player.Value}:{active.Id.Value}") ? AlliesOn(state, active) : [];
        void Return(CardInstance ally)
        {
            ally.AttachedTo = null;
            runtime.MoveCard(ally.Id, ZoneId.Of(ZoneKind.Hand, ally.Owner));
            runtime.Log($"{state.Player(player).DisplayName} returns {state.Cards.GetDefinition(ally.Id).Name} to their hand instead of discarding it.");
        }

        if (entry.DecisionId != 0)
        {
            var answer = TakeAnswer(entry);
            Return(allies.FirstOrDefault(ally => answer.Contains($"card:{ally.Id.Value}")) ?? allies[0]);
        }
        else if (allies.Count == 1)
        {
            Return(allies[0]);
        }
        else if (allies.Count > 1)
        {
            Ask(state, entry, runtime, player, DecisionKind.ChooseCard, "After combat: choose the attached Ally to return to your hand instead of discarding it.",
                allies.Select(ally => new DecisionOption($"card:{ally.Id.Value}", CardLabel(state, ally), ally.Id)).ToList(), 1, 1);
            return false;
        }

        context.AllyReturn5.RemoveAll(each => each.StartsWith($"{player.Value}:", StringComparison.Ordinal));
        return true;
    }
}

public sealed partial class VCardRules
{
    /// <summary>The Coins "you may store up to 3 coins after combat" keeps for this After Combat Phase (a resource, so it is snapshotted).</summary>
    private const string StoredCoinsKey5 = "vcard:stored-coins";

    /// <summary>
    /// [hook from "after-combat-cleanup"] The Coins a player keeps through the After Combat discard: the standing "Store 1 Coin" ones
    /// (<c>StoredCoins5</c>) plus the ones stored by "store up to 3 coins" this After Combat Phase, never more than they have.
    /// </summary>
    private int KeptCoins5(MatchState state, PlayerState player)
    {
        var kept = Math.Min(player.Resources[VCardTokens.Coins], StoredCoins5(state, player.Id) + player.Resources[StoredCoinsKey5]);
        player.Resources.Set(StoredCoinsKey5, 0);
        Effects(state)?.StoreCoins5.RemoveAll(each => each.StartsWith($"{player.Id.Value}:", StringComparison.Ordinal)); // "after combat" is over
        return kept;
    }

    /// <summary>The forced gate of the After Combat run of "you may store up to 3 coins after combat".</summary>
    private const string StoreCoinsGate5 = "choices5:store-coins";

    /// <summary>
    /// [hook from the After Combat effects, in board order] A remembered "store up to 3 coins after combat" on this VTuber runs now, as
    /// this VTuber's own After Combat effect; its printed condition ("If this VT is on your Backstage") is judged again then.
    /// </summary>
    private void StoreCoinsStep5(MatchState state, CardInstance card)
    {
        if (Effects(state) is not { StoreCoins5.Count: > 0 } context)
            return;
        foreach (var each in context.StoreCoins5.Where(each => each.EndsWith($":{card.Id.Value}", StringComparison.Ordinal)).ToList())
        {
            var parts = each.Split(':');
            int Part(int index) => int.Parse(parts[index], System.Globalization.CultureInfo.InvariantCulture);
            context.StoreCoins5.Remove(each);
            Queue(state).Add(new VCardPendingEffect
            {
                Controller = Part(0),
                Source = card.Id.Value,
                CardId = string.Join(":", parts[1..^3]),
                Ability = Part(parts.Length - 3),
                Line = Part(parts.Length - 2),
                SingleLine = true,
                ForcedGate = StoreCoinsGate5,
            });
        }
    }
}

public sealed partial class VCardRules
{
    /// <summary>
    /// The ability of a card's Bloom section (8.1): the reader adds it last, as the card's last "when this VT evolves" ability, and only
    /// for a card that prints the head; -1 for any other card.
    /// </summary>
    private int BloomAbility5(CardInstance card) =>
        PrintsKeyword(card, "Bloom") && ReadingOf(ProgramIdOf(card)).Program is { } program
            ? program.Abilities.ToList().FindLastIndex(ability => ability.Trigger == VCardTrigger.OnEvolve)
            : -1;

    /// <summary>[hook from <c>Enqueue</c>] A Bloom was queued: the turn history of its controller records it ("If you triggered a Bloom this turn").</summary>
    private void BloomQueued5(MatchState state, CardInstance card, VCardTrigger trigger, int ability, PlayerId controller)
    {
        if (trigger == VCardTrigger.OnEvolve && ability == BloomAbility5(card))
            BumpTurn(state, controller, VCardEffectReader.TriggerKey("Bloom"));
    }

    /// <summary>
    /// "Trigger a Bloom you control": the player picks a card on their board that prints Bloom; its Bloom section is queued after this
    /// effect, with the card as its VTuber. As <c>TriggerEffect</c>: never a card already in this chain, so no two cards trigger each
    /// other without end.
    /// </summary>
    private StepOutcome TriggerBloom5(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime, PlayerId you, string name)
    {
        var chain = entry.TriggeredBy.ToHashSet();
        var candidates = BoardInOrder(state, you).Where(card => !chain.Contains(card.Id.Value) && BloomAbility5(card) >= 0).ToList();
        if (candidates.Count == 0)
            return StepOutcome.Stop;
        return ChooseCards(state, entry, runtime, you, candidates, 1, false, name, step.Text, chosen =>
        {
            var card = chosen[0];
            Queue(state).Add(new VCardPendingEffect
            {
                Source = card.Id.Value, CardId = ProgramIdOf(card), Controller = card.Controller.Value, Ability = BloomAbility5(card),
                Subject = card.Id.Value, EventSubject5 = card.Id.Value, TriggeredBy = chain.Append(entry.Source).Distinct().ToList(),
            });
            BumpTurn(state, you, VCardEffectReader.TriggerKey("Bloom"));
            runtime.Log($"{state.Player(you).DisplayName} triggers the Bloom of {state.Cards.GetDefinition(card.Id).Name}.");
        });
    }
}
