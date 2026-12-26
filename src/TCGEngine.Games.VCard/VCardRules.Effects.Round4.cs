// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>Round 4 instructions of the effect engine (rules version 10).</summary>
public sealed partial class VCardRules
{
    /// <summary>The Allies attached to one player's VTubers (4.1.3.5a; in this module only the Active VTuber carries them).</summary>
    private List<CardInstance> AttachedAllies(MatchState state, PlayerId player) =>
        VtuberZones(player).SelectMany(zone => state.Zone(zone).Order).Select(state.Cards.Get)
            .SelectMany(vt => AlliesOn(state, vt)).ToList();

    /// <summary>
    /// "they discard down to 8 cards": the player chooses the cards to discard until their hand holds the amount;
    /// with that many or fewer nothing happens (and nothing is asked).
    /// </summary>
    private StepOutcome DiscardDownTo(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId player, string name)
    {
        var hand = state.Zone(ZoneId.Of(ZoneKind.Hand, player)).Order.Select(state.Cards.Get).ToList();
        var excess = hand.Count - step.Amount;
        if (entry.DecisionId != 0)
        {
            var answer = TakeAnswer(entry);
            var chosen = hand.Where(card => answer.Contains($"card:{card.Id.Value}")).Take(Math.Max(0, excess)).ToList();
            var batch = chosen.Concat(hand.Except(chosen).Take(Math.Max(0, excess - chosen.Count))).ToList();
            if (HoldDiscard9(state, entry, batch, answer)) // [final9] the World's discard question first
                return StepOutcome.Waiting;
            foreach (var card in batch)
                Discard9(state, entry, runtime, card); // a card returned to the deck instead leaves the hand too
            return StepOutcome.Done;
        }

        if (excess <= 0)
            return StepOutcome.Done;

        var options = hand.Select(card => new DecisionOption($"card:{card.Id.Value}", state.Cards.GetDefinition(card.Id).Name, card.Id)).ToList();
        var prompt = excess == 1
            ? $"{name}: choose a card to discard down to {step.Amount} cards in hand."
            : $"{name}: choose {excess} cards to discard down to {step.Amount} cards in hand.";
        return Ask(state, entry, runtime, player, DecisionKind.ChooseCard, prompt, options, excess, excess);
    }

    /// <summary>
    /// "Discard an Ally attached to one of your Opp's VT": one attached Ally of that side, the resolving player's pick.
    /// [cards3] "discard 1 Ally attached to your Opp's Active VT": only that VTuber's Allies (rules 11: Allies on any VTuber).
    /// </summary>
    private StepOutcome DiscardAttachedAlly(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, string name)
    {
        var owner = step.Side == VCardSide.Opponent ? OpponentOf(state, you) : you;
        var allies = step.Target is { Place: VCardPlace.Active } ? AlliesOn(state, ActiveInstance(state, owner)) : AttachedAllies(state, owner);
        return ChooseCards(state, entry, runtime, you, allies, 1, false, name, step.Text, chosen =>
        {
            foreach (var ally in chosen)
                runtime.MoveCard(ally.Id, ZoneId.Of(ZoneKind.Graveyard, ally.Owner));
        });
    }

    /// <summary>
    /// 8.1 Revive: the VTuber returns to its owner's deck, which is shuffled (8.3.6); what is attached to it is discarded -
    /// the Allies of an Active VTuber (4.1.3.5a) - and its tokens and counters leave with it. "this VT" needs no choice.
    /// </summary>
    private StepOutcome ReviveVts(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, string name)
    {
        void Revive(IReadOnlyList<CardInstance> chosen)
        {
            foreach (var vt in chosen)
            {
                if (vt.Zone is { Kind: ZoneKind.ActiveSpot, Owner: { } owner })
                {
                    foreach (var attached in state.Zone(AttachedZone(owner)).Order.ToList())
                        runtime.MoveCard(attached, ZoneId.Of(ZoneKind.Graveyard, state.Cards.Get(attached).Owner));
                }

                vt.Counters.Clear();
                vt.IsTapped = false;
                var left = vt.Zone;
                runtime.MoveCard(vt.Id, ZoneId.Of(ZoneKind.Library, vt.Owner));
                runtime.Shuffle(ZoneId.Of(ZoneKind.Library, vt.Owner));
                BumpTurn(state, you, "revive");
                RaiseWatch5(state, VCardWatchEvents.Revived, vt.Controller, vt, leftFrom: left); // [v1] "When a VT you control is Revived"
            }
        }

        if (step.Target!.Place == VCardPlace.This)
        {
            if (ThisVt(state, state.Cards.TryGet(new CardInstanceId(entry.Source))) is not { } self)
                return StepOutcome.Stop;
            Revive([self]);
            return StepOutcome.Done;
        }

        var candidates = Candidates(state, entry, step, you);
        return ChooseCards(state, entry, runtime, you, candidates, 1, false, name, step.Text, Revive);
    }

    /// <summary>
    /// 8.1 Greed[X]: the player chooses any number of cards from their hand to discard; the effect triggers once for every
    /// X of them (<see cref="VCardPendingEffect.Greed"/>). Fewer than X in hand: it cannot trigger and nothing is asked.
    /// </summary>
    private LineVerdict PayGreed(MatchState state, VCardPendingEffect entry, VCardLine line, IEffectRuntime runtime, PlayerId you, int amount)
    {
        if (entry.CostStage == 3)
            return LineVerdict.Run;

        var hand = state.Zone(ZoneId.Of(ZoneKind.Hand, you)).Order.Select(state.Cards.Get).ToList();
        var per = Math.Max(1, amount);
        if (entry.CostStage == 0)
        {
            if (hand.Count < per)
                return LineVerdict.Skip;
            entry.CostStage = 1;
            var name = _catalogue.Require(entry.CardId).Name;
            Ask(state, entry, runtime, you, DecisionKind.ChooseCard,
                $"{name}: choose the cards to discard for Greed({per}); every {per} cards trigger \"{line.Text}\" once.",
                hand.Select(card => new DecisionOption($"card:{card.Id.Value}", state.Cards.GetDefinition(card.Id).Name, card.Id)).ToList(),
                0, hand.Count);
            return LineVerdict.Wait;
        }

        var answer = TakeAnswer(entry);
        var chosen = hand.Where(card => answer.Contains($"card:{card.Id.Value}")).ToList();
        if (HoldDiscard9(state, entry, chosen, answer)) // [final9] the World's discard question first
            return LineVerdict.Wait;
        var discarded = 0;
        foreach (var card in chosen)
        {
            if (!Discard9(state, entry, runtime, card))
                continue; // [final9] returned to the deck instead: Greed counts the cards discarded (8.1)
            discarded++;
            BumpTurn(state, you, "greed-discarded");
        }

        entry.Greed = discarded / per;
        if (entry.Greed == 0)
            return LineVerdict.Skip;
        entry.CostStage = 3;
        return LineVerdict.Run;
    }

    /// <summary>The VTubers a "trigger ..." instruction may name: its target, printing the keyword as a head.</summary>
    private List<CardInstance> KeywordCandidates(MatchState state, VCardPendingEffect entry, VCardInstruction step, PlayerId you) =>
        Candidates(state, entry, step, you).Where(vt => PrintsKeyword(vt, step.Token!)).ToList();

    /// <summary>
    /// "Trigger Jolt on a VT you control": the chosen VTuber's lines behind that keyword are queued, each run as if the
    /// keyword's condition held (its other gates, its condition and its costs still apply), after this effect.
    /// </summary>
    private StepOutcome TriggerKeyword(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime,
        PlayerId you, string name)
    {
        var kind = Enum.Parse<VCardGateKind>(step.Token!);
        var candidates = KeywordCandidates(state, entry, step, you);

        void Fire(IReadOnlyList<CardInstance> chosen)
        {
            foreach (var vt in chosen)
            {
                var programId = ProgramIdOf(vt);
                if (ReadingOf(programId).Program is not { } program)
                    continue;
                for (var ability = 0; ability < program.Abilities.Count; ability++)
                {
                    for (var line = 0; line < program.Abilities[ability].Lines.Count; line++)
                    {
                        if (!program.Abilities[ability].Lines[line].Gates.Any(gate => gate.Kind == kind))
                            continue;
                        Queue(state).Add(new VCardPendingEffect
                        {
                            Source = vt.Id.Value, CardId = programId, Controller = vt.Controller.Value, Ability = ability, Line = line,
                            SingleLine = true, ForcedGate = kind.ToString(),
                        });
                    }
                }
            }
        }

        if (step.Target is { Place: VCardPlace.Active or VCardPlace.This } or { All: true }) // [v1] "on all VT's you control with Jolt"
        {
            if (candidates.Count == 0)
                return StepOutcome.Stop;
            Fire(candidates);
            return StepOutcome.Done;
        }

        return ChooseCards(state, entry, runtime, you, candidates, 1, false, name, step.Text, Fire);
    }

    /// <summary>"remove all Decay": every such token leaves every VTuber on the board; a status removed enters the history.</summary>
    private StepOutcome RemoveAllTokens(MatchState state, VCardInstruction step, PlayerId you)
    {
        var removed = 0;
        foreach (var vt in state.Players.SelectMany(player => OwnVts(state, player.Id)))
        {
            var fromThis = vt.Counters.RemoveAll(counter => counter.Type == step.Token);
            removed += fromThis;
            if (fromThis > 0 && VCardTokens.VtStatuses.Contains(step.Token!))
                StatusDiscarded5(state, you, vt); // [final]
        }
        if (removed > 0 && step.Token == VCardTokens.Food)
            RaiseWatch5(state, VCardWatchEvents.FoodDiscarded, you, null); // [v1] "After you discard Food": one event per effect
        if (removed > 0 && VCardTokens.VtStatuses.Contains(step.Token!))
            BumpTurn(state, you, "removed-status");
        return StepOutcome.Done;
    }

    // ------------------------------------------------------------------------------------------ history and conditions

    /// <summary>History keys this engine writes (see <see cref="VCardEffectContext.Turn"/>).</summary>
    internal const string BuffFact = "buff";
    internal const string BuffedFactPrefix = "buffed:";
    internal const string LockedVtFactPrefix = "locked-vt:";
    internal const string LockedAllyOrMascotFact = "locked-ally-or-mascot";
    internal const string EvolvedActiveFact = "evolved-active";
    internal const string EvolvedAnyFact = "evolved";

    /// <summary>
    /// The count of one fact in a turn's history; a key ending in ':' counts the distinct facts under it ("buffed:"
    /// holds one key per VTuber Buffed, so "Buffed 2 or more VT's" counts VTubers, not tokens).
    /// </summary>
    private static int TurnFacts(Dictionary<string, int>? turn, PlayerId player, string key)
    {
        if (turn is null)
            return 0;
        var name = $"{player.Value}:{key}";
        return key.EndsWith(':')
            ? turn.Keys.Count(fact => fact.StartsWith(name, StringComparison.Ordinal))
            : turn.GetValueOrDefault(name);
    }

    /// <summary>A Lock (4.4.2.3) enters the history: VTubers one key each, Allies and Mascots one fact.</summary>
    private static void RecordLock(MatchState state, PlayerId player, CardInstance card)
    {
        if (IsVtSpot(card.Zone))
            BumpTurn(state, player, LockedVtFactPrefix + card.Id.Value);
        else if (card.Zone.Kind is ZoneKind.AttachedSupport or ZoneKind.MascotSlot)
            BumpTurn(state, player, LockedAllyOrMascotFact);
    }

    /// <summary>A token placed by an effect enters the history: a Buff (8.2.6) once, and once more per VTuber Buffed.</summary>
    private static void RecordToken(MatchState state, PlayerId player, CardInstance card, string token)
    {
        if (token is not (VCardTokens.Food or VCardTokens.Bless or VCardTokens.Bolster))
            return;
        BumpTurn(state, player, BuffFact);
        BumpTurn(state, player, BuffedFactPrefix + card.Id.Value);
    }

    /// <summary>The Element of a VTuber matches the Active World's (a Neutral World matches none).</summary>
    private bool MatchesWorld(MatchState state, CardInstance? vt) =>
        vt is not null && ActiveWorld(state).Select(card => _catalogue.Require(card.DefinitionId)).FirstOrDefault() is { } world
                       && _catalogue.Require(vt.DefinitionId).Element is { } element
                       && !string.Equals(element, VCardDeckValidator.NeutralElement, StringComparison.OrdinalIgnoreCase)
                       && WorldElementIs(world, element);

    /// <summary>A side's Mascot is Paired with that side's Active VTuber (4.1.2.4).</summary>
    private bool ActivePaired(MatchState state, PlayerId player) =>
        ActiveInstance(state, player) is { } active && PairedWith(state, player, active); // [cards3] a Corrupted VTuber is the Paired one

    /// <summary>The round 4 conditions; false for a kind no engine code knows (the reader then must not admit it).</summary>
    private bool MoreConditionHolds(MatchState state, VCardCondition condition, PlayerId you, CardInstance? source, VCardPendingEffect entry)
    {
        var opponent = OpponentOf(state, you);
        var context = Effects(state);
        switch (condition.Kind)
        {
            case VCardConditionKind.DidThisTurn:
                return TurnFacts(context?.Turn, you, condition.Value!) >= Math.Max(1, condition.Amount);
            case VCardConditionKind.OpponentDidLastTurn:
            {
                // [v1] The opponent's own last turn (the ledger, VCardRules.Effects.Triggers5.cs): the previous turn is the reader's own
                // when the combat winner takes two turns in a row (7.4.3.1).
                var last = TurnOf5(state, opponent.Value);
                return condition.Value == EvolvedAnyFact
                    ? TurnFacts(last, opponent, EvolvedPrefix + 9) + TurnFacts(last, opponent, EvolvedPrefix + 10) > 0
                    : TurnFacts(last, opponent, condition.Value!) > 0;
            }
            case VCardConditionKind.SameSubtypeSupportsThisTurn:
                return Enum.GetValues<VCardSupportSubtype>().Any(subtype => TurnCount(state, you, PlayedKindPrefix + subtype) >= 2);
            case VCardConditionKind.FirstOfKindThisTurn:
                return TurnCount(state, you, PlayedKindPrefix + condition.CardKind) == 1;
            case VCardConditionKind.OpponentHandAtMost:
                return state.Zone(ZoneId.Of(ZoneKind.Hand, opponent)).Count <= condition.Amount;
            case VCardConditionKind.CoinsAtLeast:
                return state.Player(you).Resources[VCardTokens.Coins] >= condition.Amount;
            case VCardConditionKind.OpponentBurnsAtLeast:
                return VtuberZones(opponent).Sum(spot => state.Player(opponent).Resources[VCardTokens.SpotKey(VCardTokens.Burn, spot)])
                       >= Math.Max(1, condition.Amount);
            case VCardConditionKind.ActiveMatchesWorld:
                return MatchesWorld(state, ActiveInstance(state, you));
            case VCardConditionKind.ThisMatchesWorld:
                return MatchesWorld(state, ThisVt(state, source));
            case VCardConditionKind.MascotPairedWithActive:
                return ActivePaired(state, you);
            case VCardConditionKind.OpponentActivePaired:
                return ActivePaired(state, opponent);
            case VCardConditionKind.AffectedAtLeast:
                return entry.Hits >= condition.Amount;
            case VCardConditionKind.OpponentActiveHigher:
                return ActiveInstance(state, you) is { } mine && ActiveInstance(state, opponent) is { } theirs
                                                              && LevelOf(state, theirs) > LevelOf(state, mine);
            case VCardConditionKind.CombinedActivesAtLeast:
                return (ActiveInstance(state, you) is { } own ? LevelOf(state, own) : 0)
                       + (ActiveInstance(state, opponent) is { } other ? LevelOf(state, other) : 0) >= condition.Amount;
            case VCardConditionKind.MoreAlliesThanOpponent:
                return AttachedAllies(state, you).Count > AttachedAllies(state, opponent).Count;
            case VCardConditionKind.SourceMatchesWorld:
                return MatchesWorld(state, source);
            case VCardConditionKind.WorldNotPlayedThisTurn:
                return ActiveWorld(state).Any()
                       && state.Players.All(player => TurnCount(state, player.Id, PlayedKindPrefix + VCardCardKind.World) == 0);
            case VCardConditionKind.AllyNamedAttached:
                return AlliesOn(state, ThisVt(state, source))
                    .Any(ally => string.Equals(_catalogue.Require(ally.DefinitionId).Name, condition.Value, StringComparison.OrdinalIgnoreCase));
            case VCardConditionKind.ThisVtHasEffectType:
                return ThisVt(state, source) is { } vt && Enum.TryParse<VCardEffectType>(condition.Value, out var type)
                                                       && EffectTypes.EffectTypeOf(_catalogue.Require(ProgramIdOf(vt))) == type;
            case VCardConditionKind.WorldPlayedByYou:
                return ActiveWorld(state).FirstOrDefault() is { } ownWorld && ownWorld.Owner == you;
            case VCardConditionKind.WorldPlayedByOpponent:
                return ActiveWorld(state).FirstOrDefault() is { } played && played.Owner == opponent;
            default:
                // [v1] [choices5] Each answers false for a kind that is not its own.
                return Triggers5ConditionHolds(state, condition, you, source, entry) || ConditionHoldsChoices5(state, condition, you, entry);
        }
    }
}
