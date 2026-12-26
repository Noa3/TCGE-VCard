// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>
/// [final8] Round r1226: Chibidoki's "adjacent to a VT of the same element", D.A.D.'s coin flips for a chosen Backstage VT,
/// Sweet Doughmain's replaced evolution draw, Chat's change of Pairing and the Food of Doki's True Form.
/// </summary>
public sealed partial class VCardRules
{
    /// <summary>[hook from <c>RunStep</c>] The instructions of round r1226.</summary>
    private StepOutcome PerformFinal8(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime, string name) =>
        step.Kind switch
        {
            VCardInstructionKind.FlipForChosen8 => FlipForChosen8(state, entry, step, runtime, name),
            _ => StepOutcome.Done,
        };

    /// <summary>
    /// D.A.D.: the active player, then the other one, chooses a face-up Backstage VT they control (no question with one, nothing chosen
    /// with none) - kept in <see cref="VCardPendingEffect.Chosen"/> in that order, 0 for none, so a snapshot between the two questions
    /// resumes; then each player who chose flips one coin, the active player first, and heads gives that VT +N PL. The flips are not a
    /// Crit: no Crit watcher, retry or "fail their next Crit" reacts.
    /// </summary>
    private StepOutcome FlipForChosen8(MatchState state, VCardPendingEffect entry, VCardInstruction step, IEffectRuntime runtime, string name)
    {
        var order = new[] { state.ActivePlayer, OpponentOf(state, state.ActivePlayer) };
        List<CardInstance> Backstage(PlayerId player) =>
            Enumerable.Range(0, BackstageSlots).SelectMany(slot => state.Zone(BackstageSlot(player, slot)).Order)
                .Select(state.Cards.Get).Where(vt => !vt.IsFaceDown).ToList();

        while (entry.Chosen.Count < order.Length)
        {
            var player = order[entry.Chosen.Count];
            var candidates = Backstage(player);
            if (entry.DecisionId != 0)
            {
                var answer = TakeAnswer(entry);
                entry.Chosen.Add((candidates.FirstOrDefault(vt => answer.Contains($"card:{vt.Id.Value}")) ?? candidates.FirstOrDefault())?.Id.Value ?? 0);
                continue;
            }

            if (candidates.Count <= 1)
            {
                entry.Chosen.Add(candidates.FirstOrDefault()?.Id.Value ?? 0);
                continue;
            }

            var options = candidates.Select(vt => new DecisionOption($"card:{vt.Id.Value}", CardLabel(state, vt), vt.Id)).ToList();
            return Ask(state, entry, runtime, player, DecisionKind.ChooseTarget,
                $"{name}: choose a Backstage VT you control; you flip a coin for it, and heads gives it +{step.Amount} PL.", options, 1, 1);
        }

        for (var index = 0; index < order.Length; index++)
        {
            if (entry.Chosen[index] == 0)
                continue;
            var player = order[index];
            var heads = new CoinTosser(runtime) { Caption = name }.Toss(player, step.Text).Face == CoinFace.Heads;
            runtime.Log($"{state.Player(player).DisplayName} flipped {(heads ? "heads" : "tails")} for {name}.");
            if (!heads || state.Cards.TryGet(new CardInstanceId(entry.Chosen[index])) is not { } vt || !IsVtSpot(vt.Zone) || vt.Controller != player)
                continue;
            AddPowerLevel(vt, step.Amount);
        }

        entry.Chosen.Clear();
        return StepOutcome.Done;
    }

    // ------------------------------------------------------------------------------------------ Sweet Doughmain

    /// <summary>The Active World that replaces the evolution's draw, with its amount per card; null without one.</summary>
    private (CardInstance World, int Amount)? EvolveDrawRule8(MatchState state)
    {
        foreach (var world in ActiveWorld(state))
        {
            if (ReadingOf(ProgramIdOf(world)).Program is not { } program)
                continue;
            var rule = program.With(VCardTrigger.Static).SelectMany(ability => ability.Lines).SelectMany(line => line.Steps)
                .FirstOrDefault(step => step is { Kind: VCardInstructionKind.Standing, Token: VCardStanding.Rule, Fact: VCardFinal8.EvolveDrawToPl });
            if (rule is not null)
                return (world, rule.Amount);
        }

        return null;
    }

    /// <summary>
    /// Sweet Doughmain (the lead's reading, r1226): "instead of drawing" replaces the evolution's draw of either player (4.6.6.2: it
    /// sits between the "When" and the "After" effects). The number is what that player would really have drawn there: the
    /// evolution's cards (an effect's "only draw 1 card" included), Havoc's extra cards, cut by a draw cap to what the cap still
    /// allows. An empty deck does not lower it: 8.2.10.1 shuffles the discard pile back and the draw goes on, and with no cards at all
    /// the -1 PL of 8.2.10.1 is a penalty, not a smaller draw - and nothing touches the deck here, so 8.2.10.1 does not apply.
    /// The evolving player chooses ONE other face-up VT on either board (the module's reading of an unqualified "a VT") and it gets
    /// N times the amount; none: nothing happens, and the draw stays replaced. No card is drawn and no draw event is raised.
    /// </summary>
    private bool ReplaceEvolveDraw8(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime, CardInstance world, int amount)
    {
        var evolver = new PlayerId(entry.Controller);
        var cards = entry.Tally + TurnCount(state, evolver, VCardRestrictions.EvolveExtraDraw);
        if (Restricted(state, evolver, VCardRestrictions.DrawCap))
            cards = Math.Min(cards, Math.Max(0, TurnCount(state, evolver, VCardRestrictions.DrawCap) - TurnCount(state, evolver, DrawnFact)));
        var name = _catalogue.Require(world.DefinitionId).Name;
        var gain = cards * amount;
        if (gain <= 0)
        {
            runtime.Log($"{state.Player(evolver).DisplayName} draws nothing for the evolution ({name}).");
            return true;
        }

        var candidates = new[] { evolver, OpponentOf(state, evolver) }.SelectMany(player => OwnVts(state, player))
            .Where(vt => !vt.IsFaceDown && vt.Id.Value != entry.Subject).ToList();
        CardInstance? chosen;
        if (entry.DecisionId != 0)
        {
            var answer = TakeAnswer(entry);
            chosen = candidates.FirstOrDefault(vt => answer.Contains($"card:{vt.Id.Value}")) ?? candidates.FirstOrDefault();
        }
        else if (candidates.Count <= 1)
        {
            chosen = candidates.FirstOrDefault();
        }
        else
        {
            var options = candidates.Select(vt => new DecisionOption($"card:{vt.Id.Value}", CardLabel(state, vt), vt.Id)).ToList();
            Ask(state, entry, runtime, evolver, DecisionKind.ChooseTarget,
                $"{name}: instead of drawing for the evolution, choose a different VT that gets +{gain} PL.", options, 1, 1);
            return false;
        }

        if (chosen is null)
        {
            runtime.Log($"{state.Player(evolver).DisplayName} draws nothing for the evolution ({name}), and there is no other VT.");
            return true;
        }

        if (!CancelledByBolster(state, runtime, chosen, evolver, $"+{gain} PL to a different VT"))
            AddPowerLevel(chosen, gain);
        runtime.Log($"{state.Player(evolver).DisplayName} draws nothing for the evolution ({name}): +{gain} PL to {state.Cards.GetDefinition(chosen.Id).Name}.");
        return true;
    }

    /// <summary>What round r1226 compares between steps: Chat's Pairing, then the marked Food. True when a trigger was queued.</summary>
    private bool Compared8(MatchState state)
    {
        var paired = PairingCompared8(state);
        return FoodCompared8(state) | paired;
    }

    // ------------------------------------------------------------------------------------------ Doki's True Form

    /// <summary>
    /// A Feed of Doki's True Form placed <paramref name="amount"/> Food on <paramref name="vt"/>: one entry per token in
    /// <see cref="VCardEffectContext.FoodMarks8"/>, <c>{seat}|{source}|{program}:{vt}</c> (the token is an ordinary Food token for every
    /// purpose - count, display, Power Level; the entry is what makes it "this Food"; the VTuber keeps it through evolutions, SameVt5).
    /// </summary>
    private static void FoodMarked8(MatchState state, VCardPendingEffect entry, CardInstance vt, int amount)
    {
        Queue(state);
        for (var index = 0; index < amount; index++)
            Effects(state)!.FoodMarks8.Add($"{entry.Controller}|{entry.Source}|{entry.CardId}:{vt.Id.Value}");
    }

    /// <summary>
    /// Doki's True Form (the lead's reading, r1226): "When this Food is discarded" triggers once per marked Food that is gone, by
    /// whatever cause - spent by an effect, the end of the After Combat Phase (8.1 Feed), its VT discarded or leaving the board -
    /// for the controller of the card that fed it, also when that card has left the board (queued directly, so no "Passives do not
    /// trigger" restriction applies: it is the card's Lock effect). Food is removed by count, never by token, so when a VT holds
    /// ordinary and marked Food the ordinary Food goes first: a mark is lost only when the VT's Food falls below its marks. No card
    /// chooses single Food tokens, so the "whoever chooses the token" case does not arise. Then the controller chooses between
    /// +1 PL to a VT and drawing 1 card (the card's own "X or Y").
    /// </summary>
    private bool FoodCompared8(MatchState state)
    {
        if (Effects(state) is not { FoodMarks8.Count: > 0 } context)
            return false;
        var queued = false;
        foreach (var group in context.FoodMarks8.ToList().GroupBy(mark => mark[(mark.LastIndexOf(':') + 1)..]))
        {
            var vt = state.Cards.TryGet(new CardInstanceId(long.Parse(group.Key, System.Globalization.CultureInfo.InvariantCulture)));
            var food = vt is not null && IsVtSpot(vt.Zone) ? vt.CounterTotal(VCardTokens.Food) : 0;
            var marks = group.ToList();
            for (var lost = marks.Count - Math.Max(0, food); lost > 0; lost--)
            {
                var mark = marks[^lost];
                context.FoodMarks8.Remove(mark);
                var parts = mark[..mark.LastIndexOf(':')].Split('|', 3);
                var (seat, source, program) = (int.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture),
                    long.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture), parts[2]);
                if (ReadingOf(program).Program is not { } reading)
                    continue;
                var ability = reading.Abilities.ToList().FindIndex(each => each.Trigger == VCardTrigger.FoodDiscarded8);
                if (ability < 0)
                    continue;
                Queue(state).Add(new VCardPendingEffect { Source = source, CardId = program, Controller = seat, Ability = ability });
                queued = true;
            }
        }

        return queued;
    }

    // ------------------------------------------------------------------------------------------ Chat

    /// <summary>
    /// Chat (the lead's reading, r1226): for each player whose Active Mascot has a "When this Mascot changes which VT it is Paired
    /// with" Passive, the VTs it is Paired with now and the Corrupted VT (4.1.2.6, 8.1 Corrupt) are compared with the last check, in
    /// <see cref="VCardEffectContext.Pairing8"/> (<c>P{seat}:{mascot}:{vt}</c>, <c>C{seat}:{mascot}:{vt or 0}</c>; a VTuber keeps its
    /// entries through its top cards, SameVt5). It triggers when the Corrupted VT changed - a Corrupt token given, moved or lost - and
    /// the Mascot is now Paired with a VT it was not Paired with before: from its own VT to the Corrupted one, from one Corrupted VT to
    /// another, from none to the Corrupted one, back to its printed Pairing when the token goes and such a VT is there. Not: playing
    /// the Mascot (no entry yet, or another Mascot's), playing or evolving a matching VT (no Corrupt change), Corrupting the VT it is
    /// already Paired with, the Pairing ending with no VT left. Called before every effect step and after every action; true when a
    /// trigger was queued.
    /// </summary>
    private bool PairingCompared8(MatchState state)
    {
        if (state.Phase == PhaseSetup)
            return false;
        var known = Effects(state)?.Pairing8;
        var now = new List<string>();
        var queued = false;
        foreach (var player in state.Players.Select(each => each.Id))
        {
            if (state.Zone(MascotSpot(player)).Order.Select(state.Cards.Get).FirstOrDefault(card => !card.IsFaceDown) is not { } mascot
                || ReadingOf(ProgramIdOf(mascot)).Program is not { } program
                || !program.Abilities.Any(ability => ability.Trigger == VCardTrigger.PairingChanged8))
                continue;

            var paired = OwnVts(state, player).Where(vt => !vt.IsFaceDown && PairedWith(state, player, vt)).Select(vt => vt.Id.Value).ToList();
            var corrupted = CorruptedVt(state, player)?.Id.Value ?? 0;
            var prefix = $"{player.Value}:{mascot.Id.Value}:";
            var before = known?.FirstOrDefault(entry => entry.StartsWith("C" + prefix, StringComparison.Ordinal));
            var wasPaired = known?.Where(entry => entry.StartsWith("P" + prefix, StringComparison.Ordinal))
                .Select(entry => long.Parse(entry[(1 + prefix.Length)..], System.Globalization.CultureInfo.InvariantCulture)).ToHashSet() ?? [];
            if (before is not null && before != $"C{prefix}{corrupted}" && paired.Any(id => !wasPaired.Contains(id)))
            {
                Enqueue(state, mascot, VCardTrigger.PairingChanged8, mascot.Controller, firstPlayed: false);
                queued = true;
            }

            now.Add($"C{prefix}{corrupted}");
            now.AddRange(paired.Select(id => $"P{prefix}{id}"));
        }

        if (known is null && now.Count == 0)
            return queued;
        Queue(state); // creates the context when there is none
        var ledger = Effects(state)!.Pairing8;
        ledger.Clear();
        ledger.AddRange(now);
        return queued;
    }

    /// <summary>[hook from <c>HasStateChoices5</c>] The states of round r1226.</summary>
    private bool HasStateFinal8(MatchState state, CardInstance vt, VCardVtState required) => required switch
    {
        // 8.3.5.1: Backstage neighbours of the same player; the Element is the VTuber's top card's (no card changes one). A face-down
        // VTuber shows no Element yet (6.1.1.5a) and is neither hit nor counted as a neighbour.
        VCardVtState.AdjacentSameElement8 => !vt.IsFaceDown && _catalogue.Require(vt.DefinitionId).Element is { } element
            && AdjacentVts(state, vt).Any(near => !near.IsFaceDown
                && string.Equals(_catalogue.Require(near.DefinitionId).Element, element, StringComparison.OrdinalIgnoreCase)),
        _ => false,
    };
}

/// <summary>[final8] What the rules of round r1226 remember between steps.</summary>
public sealed partial class VCardEffectContext
{
    /// <summary>Chat: the Pairings last seen of an Active Mascot that watches them (<c>VCardRules.PairingCompared8</c>).</summary>
    public List<string> Pairing8 { get; set; } = [];

    /// <summary>Doki's True Form: one entry per Food token its Feed placed, <c>{seat}|{source}|{program}:{vt}</c> (<c>VCardRules.FoodCompared8</c>).</summary>
    public List<string> FoodMarks8 { get; set; } = [];
}
