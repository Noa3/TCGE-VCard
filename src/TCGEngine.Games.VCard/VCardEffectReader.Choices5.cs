// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.RegularExpressions;

namespace TCGEngine.Games.VCard;

/// <summary>
/// Round r1223 vocabulary (choices5): what is chosen, moved or counted - cards placed from a reveal by the opponent, both
/// players doing the same, tokens and Status Effects removed from one VTuber, cards returned to the top of a deck, Surge's X
/// (8.1), "For each ..., Crit:", "Choose one: A OR B" and "choose two: A, B, or C", and counts over composed targets. Every
/// shape is one explicit regular expression; no card name or id appears here.
/// </summary>
public sealed partial class VCardEffectReader
{
    /// <summary>
    /// Surge's X (8.1) is read as one number: the sentence is read with X written as this sentinel, and every amount that
    /// comes out as the sentinel becomes 1 times <see cref="VCardCountKind.OpponentPoints"/> (the lead's reading: one
    /// resolution, X = the opponent's Points). No printed amount in the catalogue comes near it.
    /// </summary>
    private const int SurgeSentinel = 7919;

    private static readonly Regex SurgeHead = new(@"\bSurge\s*:", Options);
    private static readonly Regex SurgeX = new(@"\bX\b", RegexOptions.CultureInvariant);
    private static readonly Regex OrSentence = new(@"^OR\s+(?<rest>.+)$", RegexOptions.CultureInvariant);

    /// <summary>
    /// [hook from <c>Read</c>] Sentence-level preparation: "Choose one: A. OR B." is one sentence (the period before
    /// "OR" separates the alternatives, not two effects); a Surge sentence's X is written as the sentinel.
    /// </summary>
    private static IReadOnlyList<string> PrepareChoices5(IReadOnlyList<string> sentences)
    {
        var result = new List<string>(sentences.Count);
        foreach (var sentence in sentences)
        {
            if (OrSentence.Match(sentence) is { Success: true } or && result.Count > 0
                && Regex.IsMatch(result[^1], @"^Choose one:", Options))
            {
                result[^1] = $"{result[^1]} {sentence}";
                continue;
            }

            // 8.1 Fuel is always the player's choice (an attached Ally is discarded only if they say so): "you may Fuel:" is "Fuel:".
            if (Regex.Match(sentence, @"^(?<head>.*?)\b[Yy]ou may Fuel\s*:\s*(?<rest>.+)$", Options) is { Success: true } mayFuel
                && (mayFuel.Groups["head"].Length == 0 || mayFuel.Groups["head"].Value.EndsWith(", ", StringComparison.Ordinal)))
            {
                result.Add($"{mayFuel.Groups["head"].Value}Fuel: {mayFuel.Groups["rest"].Value}");
                continue;
            }

            // "Draw any Worlds and Boosts revealed": one placing per kind, in the printed order.
            if (Regex.Match(sentence, @"^(?<before>.*?)\b(?<draw>[Dd]raw) any (?<a>[A-Za-z]+s) and (?<b>[A-Za-z]+s) revealed(?<after>,.*|\.)$", Options) is { Success: true } two)
            {
                result.Add($"{two.Groups["before"].Value}{two.Groups["draw"].Value} any {two.Groups["a"].Value} revealed, draw any {two.Groups["b"].Value} revealed{two.Groups["after"].Value}");
                continue;
            }

            // "You may use it to evolve a PL9 VT you played this turn. If you do, only draw 1 card when evolving that VT.": one instruction.
            if (result.Count > 0 && Regex.IsMatch(result[^1], @"^You may use it to evolve a PL\d+ VT you played this turn\.$", Options)
                && Regex.IsMatch(sentence, @"^If you do, only draw \d+ cards? when evolving that VT\.?$", Options))
            {
                result[^1] = $"{result[^1]} {sentence}";
                continue;
            }

            // "For each VT you targeted this way, you may Crit: On success, X. On fail, Y.": one effect per VTuber, read together.
            if (result.Count > 0 && Regex.IsMatch(result[^1], @"^For each VT you targeted this way, you may Crit: On success, [^.]+\.$", Options)
                && Regex.IsMatch(sentence, @"^On fail, ", Options))
            {
                result[^1] = $"{result[^1]} {sentence}";
                continue;
            }

            // "If the discarded World was not Water, Low Tide: A. High Tide: B.": the condition is printed once for both Tide halves.
            if (result.Count > 0 && Regex.Match(result[^1], @"^(?<cond>If [^,]+, )Low Tide\s*:", Options) is { Success: true } tideCondition
                && Regex.IsMatch(sentence, @"^High Tide\s*:", Options))
            {
                result.Add(tideCondition.Groups["cond"].Value + sentence);
                continue;
            }

            // "..., Crit: On success, X. On fail, Y." printed after an instruction: one sentence pair, read together.
            // A trigger head before the Crit ("After you Decay an Opp's VT, Crit: ...") is read by the existing readers sentence by sentence.
            if (result.Count > 0 && Regex.IsMatch(result[^1], @"^(?!(?:After|When|Whenever|At|If|Once|Each|For|While|The first time|The next time)\b).+, Crit: On success, [^.]+\.$", Options) && Regex.IsMatch(sentence, @"^On fail, ", Options))
            {
                result[^1] = $"{result[^1]} {sentence}";
                continue;
            }

            // "For each Unlocked VT you control, Crit. For each success, X." is one effect: a counted Crit whose X happens once per
            // success. "Each player chooses ... and Crits: On success, X. On fail, Y.": one sentence pair, read together.
            if (result.Count > 0 && ((Regex.IsMatch(result[^1], @"^For (?:each|every) [^,]+, Crit\.$", Options) && Regex.IsMatch(sentence, @"^For each success, ", Options))
                || (Regex.IsMatch(result[^1], @"^Each player chooses a VT they control and Crits: On success, ", Options) && Regex.IsMatch(sentence, @"^On fail, ", Options))))
            {
                result[^1] = $"{result[^1]} {sentence}";
                continue;
            }

            result.Add(SurgeHead.IsMatch(sentence) ? SurgeX.Replace(sentence, SurgeSentinel.ToString(System.Globalization.CultureInfo.InvariantCulture)) : sentence);
        }

        return result;
    }

    /// <summary>
    /// [hook from <c>Read</c>] After every sentence was read: the Surge sentinel becomes X (a count of the opponent's Points;
    /// a line with an X and no Surge, or an X the vocabulary did not turn into an amount, refuses the card), and the
    /// instructions of a counted Crit ("For each ..., Crit: Draw 1 card") run once per success.
    /// </summary>
    private static List<VCardAbility> FinishChoices5(List<VCardAbility> abilities)
    {
        var sentinel = SurgeSentinel.ToString(System.Globalization.CultureInfo.InvariantCulture);

        VCardInstruction FixX(VCardInstruction step, VCardLine line)
        {
            var fixedStep = step;
            if (Math.Abs(step.Amount) == SurgeSentinel)
            {
                if (step.Count is not null || !line.Gates.Any(gate => gate.Kind == VCardGateKind.Surge))
                    throw new Refused(VCardRefusal.UnreadSentence, line.Text.Replace(sentinel, "X", StringComparison.Ordinal), null);
                fixedStep = step with { Amount = Math.Sign(step.Amount), Count = new VCardCount(VCardCountKind.OpponentPoints) };
            }

            if (fixedStep.Alternatives is { } alternatives)
                fixedStep = fixedStep with { Alternatives = alternatives.Select(alternative => (IReadOnlyList<VCardInstruction>)alternative.Select(inner => FixX(inner, line)).ToList()).ToList() };
            if (fixedStep.Text.Contains(sentinel, StringComparison.Ordinal))
            {
                if (fixedStep.Count is not { Kind: VCardCountKind.OpponentPoints } && fixedStep.Alternatives is null)
                    throw new Refused(VCardRefusal.UnreadSentence, line.Text.Replace(sentinel, "X", StringComparison.Ordinal), null);
                fixedStep = fixedStep with { Text = fixedStep.Text.Replace(sentinel, "X", StringComparison.Ordinal) };
            }

            return fixedStep;
        }

        VCardLine Finish(VCardLine line, VCardTrigger trigger)
        {
            var steps = line.Steps.Select(step => FixX(step, line)).ToList();
            var onFail = line.OnFail?.Select(step => FixX(step, line)).ToList();

            // "For each ..., Crit: X": every coin is a Crit of its own and X happens once per success.
            if (line.Gates.Any(gate => gate is { Kind: VCardGateKind.Crit, Count: not null }))
            {
                if (onFail is { Count: > 0 } || steps.Count == 0
                    || steps.Any(step => step.Count is not null || step.Alternatives is not null || step.Optional))
                    throw new Refused(VCardRefusal.UnreadSentence, line.Text, null);
                steps = steps.Select(step => step with { Count = new VCardCount(VCardCountKind.Successes) }).ToList();
            }

            // A Lock effect may not Unlock a card through "You and your Opp. Unlock a card" either (RequireNoLockLoop).
            if (trigger == VCardTrigger.OnLock && steps.Any(step => step is { Kind: VCardInstructionKind.EachPlayer }
                    && step.Alternatives!.SelectMany(alternative => alternative).Any(inner => inner.Kind == VCardInstructionKind.Unlock)))
                throw new Refused(VCardRefusal.UnreadSentence, line.Text, null);

            var text = line.Text.Replace(sentinel, "X", StringComparison.Ordinal);
            return line with { Text = text, Steps = steps, OnFail = onFail };
        }

        // "1 of them", "both VT's that moved this way" need a swap before them; "a VT adjacent to that VT" an instruction.
        static void RequireMovedAndNamed(VCardAbility ability)
        {
            var swapped = false;
            var named = ability.Trigger == VCardTrigger.YouEvolve; // [v1] the evolved VTuber is "that VT" of an evolve head
            var chose = false;
            var spot = false;
            foreach (var line in ability.Lines)
            {
                foreach (var step in line.Steps.Concat(line.OnFail ?? []))
                {
                    if ((step.Target?.Place == VCardPlace.Moved && !swapped) || (step.Target?.Place == VCardPlace.SubjectAdjacent && !named)
                        || (step.Target?.Place == VCardPlace.Chosen && !chose) || (step.Target?.Place == VCardPlace.SpotOccupant && !spot))
                        throw new Refused(VCardRefusal.UnreadSentence, line.Text, null);
                    spot |= step.Kind == VCardInstructionKind.RemoveSpotToken;
                    swapped |= step.Kind is VCardInstructionKind.Swap or VCardInstructionKind.SwapPair or VCardInstructionKind.SwapEachOnce;
                    chose |= step.Alternatives?.Any(alternative => alternative.Any(inner => inner.Kind == VCardInstructionKind.ChooseVt)) == true;
                    named = true;
                }
            }
        }

        // "Choose one: A, B and B2, or C and C2" is an ordinary list of three: its items are the top-level comma parts and the
        // last one opens with "or". An item of two instructions is read only where the list marks its boundaries that way.
        static void RequireUnambiguousList(VCardAbility ability)
        {
            foreach (var line in ability.Lines)
            {
                foreach (var step in line.Steps.Where(step => step.Alternatives is { Count: >= 3 } alternatives && alternatives.Any(alternative => alternative.Count > 1)))
                {
                    var list = Regex.Match(line.Text, @"\b(?:Choose one|choose two)\s*:\s*(?<list>.+?)\.?$", Options);
                    var items = list.Success ? Regex.Split(list.Groups["list"].Value, @",\s+") : [];
                    if (items.Length != step.Alternatives!.Count || !items[^1].StartsWith("or ", StringComparison.OrdinalIgnoreCase)
                        || items[..^1].Any(item => item.StartsWith("or ", StringComparison.OrdinalIgnoreCase)))
                        throw new Refused(VCardRefusal.UnreadSentence, line.Text, null);
                }
            }
        }

        abilities.ForEach(RequireUnambiguousList);
        // "For each card discarded this way, +1 PL to your Active VT, draw the rest.": "the rest" is every card left, so the count
        // does not multiply it, and none counted still draws them (the lead's reading: "for each" done zero times is no failed
        // condition).
        static VCardLine Uncounted(VCardLine line) => line with
        {
            Steps = line.Steps.Select(step => step is { Rest: true, Count.Kind: VCardCountKind.Tally }
                && step.Kind is VCardInstructionKind.RevealedToHand or VCardInstructionKind.RevealedDiscard or VCardInstructionKind.RevealedToBottom
                    or VCardInstructionKind.RevealedShuffle or VCardInstructionKind.RevealedToTop
                ? step with { Count = null }
                : step).ToList(),
        };

        abilities = abilities.Select(ability => ability with { Lines = ability.Lines.Select(Uncounted).ToList() }).ToList();
        var finished = abilities.Select(ability => ability with
        {
            Lines = ResolveFlips(ability.Lines.Select(line => Finish(line, ability.Trigger)).ToList()),
        }).ToList();
        finished.ForEach(RequireMovedAndNamed);
        return finished;
    }

    // ------------------------------------------------------------------------------------------ counted Crit

    private static readonly Regex PerVtCrit = new(@"^For each VT .+?, Crit: [+-]\d+ PL to that VT$", Options);

    private static readonly Regex CountedCrit = new(@"^For (?<count>(?:each|every) [^,]+),\s*Crit\s*(?::|\.\s*For each success,)\s*(?<rest>.+)$", Options);
    private static readonly Regex OpponentCrits = new(@"^your Opp\. Crits\s*(?:\((?<n>\d+)\))?\s*:\s*(?<rest>.+)$", Options);

    /// <summary>
    /// [hook from <c>ReadLines</c>] The Crit heads of this file: "For each Locked Backstage VT your Opp. controls, Crit: Draw 1
    /// card." (one coin per counted thing, 8.1 Crit, the count read when the coins are flipped) and "Your Opp. Crits(2): ..."
    /// (the opponent flips, 8.1: "the specified Player"); null when the body opens with neither.
    /// </summary>
    private static (VCardGate Gate, string Body)? ReadCountedCrit(string body)
    {
        if (OpponentCrits.Match(body) is { Success: true } theirs)
        {
            var coins = theirs.Groups["n"].Success ? int.Parse(theirs.Groups["n"].Value) : 1;
            return (new VCardGate(VCardGateKind.Crit, coins, VCardSide.Opponent), theirs.Groups["rest"].Value.Trim());
        }

        // "For each VT ..., Crit: +1 PL to that VT" is one coin per VTuber with its own subject (CritForEach), not a counted Crit.
        if (PerVtCrit.IsMatch(body))
            return null;
        if (CountedCrit.Match(body) is not { Success: true } match || ReadCount(match.Groups["count"].Value) is not { } count)
            return null;
        if (count.Kind is VCardCountKind.Successes or VCardCountKind.Fails or VCardCountKind.GreedTimes)
            return null;
        return (new VCardGate(VCardGateKind.Crit, 0, Count: count), match.Groups["rest"].Value.Trim());
    }

    // ------------------------------------------------------------------------------------------ whole sentences

    private static readonly Regex WorldCost = new(
        @"^If (?<cond>the Active World is (?:Fire|Water|Grass|Platinum|Electric|Divine|Chaos|Neutral)), you may discard it to (?<rest>.+)$", Options);
    private static readonly Regex DrawIfIts = new(
        @"^(?<first>[+-]\d+ PL to (?:target|a|any) VT), you may draw (?:a|1|one) card if it's a PL(?<a>8|9|10) or PL(?<b>8|9|10) VT$", Options);
    private static readonly Regex IfTargetVt = new(@"^If target VT has no Allies attached, \+(?<n>\d+) PL to that VT and (?<rest>.+)$", Options);
    private static readonly Regex IfFlip = new(@"^If (?:(?<both>both)|(?<n>\d+|two) or more) succeed,\s*(?<rest>.+)$", Options);
    private static readonly Regex Otherwise = new(@"^Otherwise,\s*(?<rest>.+)$", Options);

    /// <summary>The placeholder threshold of "If both succeed" until the Crit it reads is known (every coin of it).</summary>
    private const int AllCoins = -1;

    /// <summary>
    /// [hook from <c>ReadLines</c>] Sentences whose words reach back into their own condition or into the sentence before:
    /// "If the Active World is Electric, you may discard it to draw 2 cards." ("it" is the Active World; discarding it is
    /// the cost, 4.5.2.2), "+1 PL to Target VT, you may draw a card if it's a PL9 or PL10 VT." ("it" is the target: two
    /// lines, the draw read against it), "If target VT has no Allies attached, +1 PL to that VT and draw 1 card." (4.5.1.3:
    /// the condition names the valid targets), "If both succeed, X." / "If 2 or more succeed, X." (X once when the Crit's
    /// coins came up so) and "Otherwise, X." (the sentence before did not hold). Null when the sentence is none of them.
    /// </summary>
    private static IReadOnlyList<VCardLine>? ReadChoices5Line(string body, string sentence, IReadOnlyList<VCardGate> gates, bool continues)
    {
        // "You and your Opp. Crit(2): For each success, that player draws 1 card.": a Crit of each player's own (you first), each
        // with its own successes - two lines, so every Crit is a Crit of its flipper (the Crit windows and watches, 8.1).
        if (Regex.Match(body, @"^You and your Opp\. Crit\((?<n>\d+)\): For each success, that player draws (?<m>\d+) cards?$", Options) is { Success: true } both)
        {
            var (coins, cards) = (int.Parse(both.Groups["n"].Value), int.Parse(both.Groups["m"].Value));
            var per = new VCardCount(VCardCountKind.Successes);
            return
            [
                new VCardLine(sentence, [.. gates, new VCardGate(VCardGateKind.Crit, coins)], null,
                    [new VCardInstruction(VCardInstructionKind.Draw, $"draw {cards} card", cards, Count: per)], Continues: continues),
                new VCardLine(sentence, [.. gates, new VCardGate(VCardGateKind.Crit, coins, VCardSide.Opponent)], null,
                    [new VCardInstruction(VCardInstructionKind.Draw, $"your Opp. draws {cards} card", cards, Side: VCardSide.Opponent, Count: per)], Continues: continues),
            ];
        }

        // "For each VT you control with at least 1 attached Ally, Crit: +1 PL to that VT.": a coin for each VTuber counted, "that VT" the
        // VTuber its coin was flipped for.
        if (Regex.Match(body, @"^For each (?<target>VT .+?), Crit: (?<n>[+-]\d+) PL to that VT$", Options) is { Success: true } perVt
            && ComposeTarget(perVt.Groups["target"].Value) is { Place: not (VCardPlace.Subject or VCardPlace.This), Count: 1, UpTo: false } counted)
        {
            return
            [
                new VCardLine(sentence, gates, null,
                    [new VCardInstruction(VCardInstructionKind.CritForEach, body, int.Parse(perVt.Groups["n"].Value), counted with { All = true })],
                    Continues: continues),
            ];
        }

        if (Regex.IsMatch(body, @"^If this VT participates in combat, return an attached Ally to your hand instead of discarding it after combat$", Options))
            return [new VCardLine(sentence, gates, null, [new VCardInstruction(VCardInstructionKind.AllyReturnAfterCombat, body)], Continues: continues)];

        if (Regex.Match(body, @"^While that VT is Submerged this way, (?<rest>[+-]\d+ PL to .+?) when that VT moves$", Options) is { Success: true } whileSubmerged
            && ReadSteps(whileSubmerged.Groups["rest"].Value, sentence) is { Count: > 0 } onMove)
            return [new VCardLine(sentence, gates, null, [new VCardInstruction(VCardInstructionKind.SubmergedMoveWatch, body, Alternatives: [onMove])], Continues: continues)];

        // "If a VT was revealed this way, trigger a Bloom you control.": once when at least one revealed card still waiting is one.
        if (Regex.Match(body, @"^If (?:a|an) (?<filter>[A-Za-z0-9 ]+?) was revealed this way, (?<rest>.+)$", Options) is { Success: true } wasRevealed
            && ReadFilter(wasRevealed.Groups["filter"].Value) is { } revealedFilter
            && ReadSteps(wasRevealed.Groups["rest"].Value, sentence) is { Count: 1 } once && once[0] is { Count: null, Optional: false })
            return [new VCardLine(sentence, gates, null,
                [once[0] with { Count = new VCardCount(VCardCountKind.RevealedMatching, Cards: revealedFilter, Max: 1) }], Continues: continues)];

        if (Regex.Match(body, @"^You may use it to evolve a PL(?<pl>\d+) VT you played this turn\. If you do, only draw (?<n>\d+) cards? when evolving that VT$", Options) is { Success: true } evolveFound)
            return
            [
                new VCardLine(sentence, gates, null, [new VCardInstruction(VCardInstructionKind.EvolveWithFound, body, int.Parse(evolveFound.Groups["n"].Value),
                    new VCardTarget(VCardSide.You, VCardPlace.Any, Level: int.Parse(evolveFound.Groups["pl"].Value)), Optional: true)], Continues: continues),
            ];

        if (Regex.Match(body, @"^For each VT you targeted this way, you may Crit: On success, (?<s>[^.]+)\. On fail, (?<f>[^.]+)$", Options) is { Success: true } eachCrit)
        {
            var onSuccess = ReadSteps(eachCrit.Groups["s"].Value, sentence);
            var onFail = ReadSteps(eachCrit.Groups["f"].Value, sentence);
            return [new VCardLine(sentence, gates, null, [new VCardInstruction(VCardInstructionKind.MayCritEachTouched, body, Alternatives: [onSuccess, onFail])], Continues: continues)];
        }

        if (Regex.Match(body, @"^For each Exalt token removed this way, -(?<n>\d+) PL to those VT's and Generate\((?<g>\d+)\)$", Options) is { Success: true } payback)
            return
            [
                new VCardLine(sentence, gates, null, [new VCardInstruction(VCardInstructionKind.ExaltPayback, body, int.Parse(payback.Groups["n"].Value),
                    Fact: payback.Groups["g"].Value)], Continues: continues),
            ];

        // "You may remove a status effect on this VT or Crit: Draw 1 card." / "Coin Pile or Crit: Draw 1 card.": one question (OrCrit).
        if (Regex.Match(body, @"^(?<may>You may )?(?<a>.+?) or Crit: (?<b>.+)$", Options) is { Success: true } orCrit
            && ReadOrCritHalf(orCrit.Groups["a"].Value, sentence) is { } orFirst
            && ReadSteps(orCrit.Groups["b"].Value, sentence) is { Count: > 0 } orSecond
            && orSecond.All(step => step.Kind is VCardInstructionKind.Draw or VCardInstructionKind.Generate or VCardInstructionKind.CoinPile
                                  || step is { Kind: VCardInstructionKind.PowerLevel, Target.Place: VCardPlace.This }))
        {
            return
            [
                new VCardLine(sentence, gates, null,
                    [new VCardInstruction(VCardInstructionKind.OrCrit, body, Optional: orCrit.Groups["may"].Success, Alternatives: [orFirst, orSecond])],
                    Continues: continues),
            ];
        }

        // "If your Opp. evolved a VT last turn, return that card to their deck.": "that card" is the evolution card of a VTuber that
        // evolved in the opponent's last turn; with none, nothing happens (the printed clarifications: one VT, only the top card).
        if (Regex.IsMatch(body, @"^If your Opp\. evolved a VT last turn, return that card to their deck$", Options))
            return [new VCardLine(sentence, gates, null, [new VCardInstruction(VCardInstructionKind.ReturnEvolvedLastTurn, body)], Continues: continues)];

        // "If your Opp's Active VT is Decayed, +1 PL to this VT and Grow: Discard ...": the condition is read now, for both halves;
        // the Grow half waits for the start of the next turn without reading it again (ConditionFirst, 8.1 Grow).
        if (Regex.Match(body, @"^If (?<cond>[^,]+), (?<now>[+-]\d+ PL to this VT) and Grow: (?<later>.+)$", Options) is { Success: true } grow
            && ReadCondition(grow.Groups["cond"].Value) is { } growCondition)
        {
            return
            [
                new VCardLine(sentence, gates, growCondition, ReadSteps(grow.Groups["now"].Value, sentence), Continues: continues),
                new VCardLine(sentence, [.. gates, new VCardGate(VCardGateKind.Grow)], growCondition, ReadSteps(grow.Groups["later"].Value, sentence),
                    Continues: continues, ConditionFirst: true),
            ];
        }

        // "Reveal the top 2 cards of your deck, add 1 to your hand, Crit: On success, put the other back on top of your deck. On fail,
        // return the other to the bottom of your deck." and "+1 PL to a VT ..., Crit: +1 PL to another VT ...": the instructions before
        // the Crit run first; the Crit (8.1) decides what follows. "another" is not the VT the first instruction went to.
        if (Regex.Match(body, @"^(?<before>.+?), Crit: (?:On success, (?<success>.+?)\. On fail, (?<fail>.+)|(?<plain>(?!On )[^.]+))$", Options) is { Success: true } mid)
        {
            var beforeCrit = ReadSteps(mid.Groups["before"].Value, sentence);
            IReadOnlyList<VCardInstruction> then;
            IReadOnlyList<VCardInstruction>? onFail = null;
            if (mid.Groups["plain"].Success)
            {
                then = ReadSteps(mid.Groups["plain"].Value, sentence)
                    .Select(step => step.Target is { Other: true } another && mid.Groups["plain"].Value.Contains(" another ", StringComparison.Ordinal)
                        ? step with { Target = another with { Other = false, NotSubject = true } }
                        : step).ToList();
            }
            else
            {
                then = ReadSteps(mid.Groups["success"].Value, sentence);
                onFail = ReadSteps(mid.Groups["fail"].Value, sentence);
            }

            return
            [
                new VCardLine(sentence, gates, null, beforeCrit, Continues: continues),
                new VCardLine(sentence, [.. gates, new VCardGate(VCardGateKind.Crit, 1)], null, then, onFail, Continues: true),
            ];
        }

        // "For every Burn token on your Opp's board, Generate(1) (Max: Generate(3))."
        if (Regex.Match(body, @"^For every Burn token on your Opp's board, Generate\((?<n>\d+)\) \(Max: Generate\((?<max>\d+)\)\)$", Options) is { Success: true } capped)
        {
            return
            [
                new VCardLine(sentence, gates, null,
                [
                    new VCardInstruction(VCardInstructionKind.GenerateEach, body, int.Parse(capped.Groups["n"].Value),
                        Count: new VCardCount(VCardCountKind.Burns, Side: VCardSide.Opponent), Fact: $"{capped.Groups["n"].Value}:{capped.Groups["max"].Value}"),
                ], Continues: continues),
            ];
        }

        // "Each player chooses a VT they control and Crits: On success, +1 PL to that VT. On fail, -1 PL to that VT." - the lead's
        // reading: player by player, the resolving player first, each chooses, flips their own Crit (8.1) and applies it.
        if (Regex.Match(body, @"^Each player chooses a VT they control and Crits: On success, (?<s>[+-]\d+) PL to that VT\. On fail, (?<f>[+-]\d+) PL to that VT$", Options)
            is { Success: true } each)
        {
            var (good, bad) = (int.Parse(each.Groups["s"].Value), int.Parse(each.Groups["f"].Value));
            var that = new VCardTarget(VCardSide.Any, VCardPlace.Subject);
            VCardInstruction Hit(int amount) => new(VCardInstructionKind.PowerLevel, $"{(amount > 0 ? "+" : "")}{amount} PL to that VT", amount, that);
            IEnumerable<VCardLine> Turn(VCardSide side) =>
            [
                new VCardLine(sentence, gates, null,
                    [new VCardInstruction(VCardInstructionKind.ChooseSubject, "choose a VT they control", 1, new VCardTarget(side, VCardPlace.Any), Chooser: side)],
                    Continues: continues),
                new VCardLine(sentence, [.. gates, new VCardGate(VCardGateKind.Crit, 1, side)], null, [Hit(good)], [Hit(bad)], Continues: continues),
            ];
            return [.. Turn(VCardSide.You), .. Turn(VCardSide.Opponent)];
        }

        // "If your Opp. has a Submerged VT, you may discard 1 Support from your hand and remove Submerge from that VT." - the lead's
        // reading: the player first chooses the one Submerged VT ("that VT" of the next sentence too), then decides about the discard.
        if (Regex.Match(body, @"^If your Opp\. has a (?<state>Submerged|Decayed|Exalted) VT, you may discard (?:1|a|one) (?<kind>Support|Mascot|VT) from your hand and remove (?<tok>Submerge|Decay|Exalt) from that VT$", Options)
            is { Success: true } pay && ReadFilter(pay.Groups["kind"].Value) is { } paid)
        {
            var status = Enum.Parse<VCardVtState>(pay.Groups["state"].Value, true);
            var held = new VCardTarget(VCardSide.Opponent, VCardPlace.Any, States: [status]);
            return
            [
                new VCardLine(sentence, gates, new VCardCondition(VCardConditionKind.Exists, 1, Target: held with { All = true }),
                [
                    new VCardInstruction(VCardInstructionKind.ChooseSubject, $"a {pay.Groups["state"].Value} VT", 1, held),
                    new VCardInstruction(VCardInstructionKind.DiscardToRemove, body[(body.IndexOf("discard", StringComparison.Ordinal))..], 1, Optional: true,
                        Filter: paid, Token: TokenOf(pay.Groups["tok"].Value), Fact: Capitalise(pay.Groups["tok"].Value)),
                ], Continues: continues),
            ];
        }

        // "You may spend 3 Coins to trigger a Snap." - the lead's reading: another card the player controls on the board labelled Snap.
        if (Regex.Match(body, @"^You may spend (?<n>\d+) Coins to trigger a (?<label>Snap)$", Options) is { Success: true } spend)
        {
            return
            [
                new VCardLine(sentence, gates, new VCardCondition(VCardConditionKind.ControlsOtherLabelled, Value: spend.Groups["label"].Value),
                [
                    new VCardInstruction(VCardInstructionKind.SpendCoins, $"spend {spend.Groups["n"].Value} Coins", int.Parse(spend.Groups["n"].Value), Optional: true),
                    new VCardInstruction(VCardInstructionKind.TriggerLabelled, $"trigger a {spend.Groups["label"].Value}", 1, Fact: spend.Groups["label"].Value),
                ], Continues: continues),
            ];
        }

        // "Return a card from your hand to your deck to take a card from your discard pile.": the return is the price of the take, so
        // both piles must hold a card (1.1.0.3); the returned card is shuffled in (its clarification, 8.3.6).
        if (Regex.IsMatch(body, @"^Return a card from your hand to your deck to take a card from your discard pile$", Options))
        {
            return
            [
                new VCardLine(sentence, gates, new VCardCondition(VCardConditionKind.HandAndDiscard),
                [
                    new VCardInstruction(VCardInstructionKind.HandToDeck, "Return a card from your hand to your deck", 1),
                    new VCardInstruction(VCardInstructionKind.SearchDiscard, "take a card from your discard pile", 1,
                        Filter: new VCardCardFilter(Enum.GetValues<VCardCardKind>())),
                ], Continues: continues),
            ];
        }

        // "Draw 1 card, then if you have less than 5 cards in your hand, draw 1 more card.": the hand counted after the first draw.
        if (Regex.Match(body, @"^Draw (?<n>\d+) cards?, then if you have less than (?<m>\d+) cards in your hand, draw (?<k>\d+) more cards?$", Options)
            is { Success: true } more)
        {
            return
            [
                new VCardLine(sentence, gates, null,
                [
                    new VCardInstruction(VCardInstructionKind.Draw, $"Draw {more.Groups["n"].Value} card", int.Parse(more.Groups["n"].Value)),
                    new VCardInstruction(VCardInstructionKind.DrawIfHandBelow, body[(body.IndexOf("if you", StringComparison.Ordinal))..],
                        int.Parse(more.Groups["k"].Value), Fact: more.Groups["m"].Value),
                ], Continues: continues),
            ];
        }

        // "If this VT is adjacent to a VT with Chain, trigger that VT's Chain.": the adjacent VTuber printing that head (8.3.5).
        if (Regex.Match(body, @"^If this VT is adjacent to a VT with (?<kw>Chain|Jolt|Coastline|Circuit|Calamity), trigger that VT's \k<kw>$", Options)
                is { Success: true } beside
            && Enum.TryParse<VCardGateKind>(beside.Groups["kw"].Value, true, out var head))
        {
            var near = new VCardTarget(VCardSide.You, VCardPlace.Adjacent, Keyword: beside.Groups["kw"].Value);
            return
            [
                new VCardLine(sentence, gates, new VCardCondition(VCardConditionKind.Exists, 1, Target: near with { All = true }),
                [
                    new VCardInstruction(VCardInstructionKind.TriggerEffect, body[(body.IndexOf("trigger", StringComparison.Ordinal))..], 0, near,
                        Token: head.ToString(), Fact: beside.Groups["kw"].Value),
                ], Continues: continues),
            ];
        }

        // "If your Opp. has an empty spot on their Backstage, -1 PL to all VT's adjacent to that spot.": the player picks one
        // empty spot (the lead's reading), then its Backstage neighbours (8.3.5).
        if (Regex.Match(body, @"^If your Opp\. has an empty spot on their Backstage, (?<n>[+-]\d+) PL to all VT's adjacent to that spot$", Options)
            is { Success: true } gap)
        {
            return
            [
                new VCardLine(sentence, gates, new VCardCondition(VCardConditionKind.OpponentEmptyBackstageSpot),
                [
                    new VCardInstruction(VCardInstructionKind.ChooseEmptySpot, "an empty spot on their Backstage", 1, Side: VCardSide.Opponent),
                    new VCardInstruction(VCardInstructionKind.PowerLevel, body[(body.IndexOf(", ", StringComparison.Ordinal) + 2)..],
                        int.Parse(gap.Groups["n"].Value), new VCardTarget(VCardSide.Opponent, VCardPlace.SpotAdjacent, All: true)),
                ], Continues: continues),
            ];
        }

        if (WorldCost.Match(body) is { Success: true } cost && ReadCondition(cost.Groups["cond"].Value) is { } condition)
        {
            return
            [
                new VCardLine(sentence, gates, condition,
                [
                    new VCardInstruction(VCardInstructionKind.DiscardWorld, $"discard it to {cost.Groups["rest"].Value}", Optional: true),
                    .. ReadSteps(cost.Groups["rest"].Value, sentence),
                ], Continues: continues),
            ];
        }

        if (DrawIfIts.Match(body) is { Success: true } draw && gates.Count == 0 && ReadInstruction(draw.Groups["first"].Value) is { Target: { } } first)
        {
            var levels = new[] { int.Parse(draw.Groups["a"].Value), int.Parse(draw.Groups["b"].Value) };
            return
            [
                new VCardLine(sentence, gates, null, [first], Continues: continues),
                new VCardLine(sentence, gates,
                    new VCardCondition(VCardConditionKind.Exists, 1, Target: new VCardTarget(VCardSide.Any, VCardPlace.Subject, All: true, Levels: levels)),
                    [new VCardInstruction(VCardInstructionKind.Draw, body[(body.IndexOf("you may draw", StringComparison.OrdinalIgnoreCase) + 8)..], 1, Optional: true)],
                    Continues: continues),
            ];
        }

        if (IfTargetVt.Match(body) is { Success: true } target)
        {
            var bonus = new VCardInstruction(VCardInstructionKind.PowerLevel, body[..body.IndexOf(" and ", StringComparison.Ordinal)],
                int.Parse(target.Groups["n"].Value), new VCardTarget(VCardSide.Any, VCardPlace.Any, AlliesMax: 0));
            return [new VCardLine(sentence, gates, null, [bonus, .. ReadSteps(target.Groups["rest"].Value, sentence)], Continues: continues)];
        }

        // "If both succeed" / "If 2 or more succeed": the coins of the Crit the line belongs to (FinishChoices5 fills "both").
        if (IfFlip.Match(body) is { Success: true } flip)
        {
            var threshold = flip.Groups["both"].Success ? AllCoins : ToNumber(flip.Groups["n"].Value);
            var steps = ReadBody(flip.Groups["rest"].Value, sentence);
            if (steps.Any(step => step.Count is not null || step.Alternatives is not null))
                throw new Refused(VCardRefusal.UnreadSentence, sentence, null);
            return [new VCardLine(sentence, gates, null,
                steps.Select(step => step with { Count = new VCardCount(VCardCountKind.FlipAtLeast, Threshold: threshold) }).ToList(), Continues: continues)];
        }

        // "Otherwise": FinishChoices5 turns it into the other half of the sentence before (a flip, or a condition read then).
        if (Otherwise.Match(body) is { Success: true } otherwise)
        {
            var steps = ReadBody(otherwise.Groups["rest"].Value, sentence);
            if (steps.Any(step => step.Count is not null || step.Alternatives is not null))
                throw new Refused(VCardRefusal.UnreadSentence, sentence, null);
            return [new VCardLine(sentence, gates, new VCardCondition(VCardConditionKind.Otherwise), steps, Continues: continues)];
        }

        return null;
    }

    /// <summary>
    /// "If both succeed" reads every coin of the Crit in scope (the line's own or the head it continues); "Otherwise" after a
    /// flip sentence is its other half, after a condition the condition's "no" (both sentences without keywords, so the one
    /// before was read). Anything else refuses the sentence.
    /// </summary>
    private static List<VCardLine> ResolveFlips(IReadOnlyList<VCardLine> lines)
    {
        var result = new List<VCardLine>(lines.Count);
        var coins = 0;
        foreach (var line in lines)
        {
            if (line.Gates.FirstOrDefault(gate => gate is { Kind: VCardGateKind.Crit, Count: null }) is { } crit)
                coins = Math.Max(1, crit.Amount);
            else if (!line.Continues)
                coins = 0;

            var resolved = line;
            if (line.Steps.Any(step => step.Count is { Kind: VCardCountKind.FlipAtLeast, Threshold: AllCoins }))
            {
                if (coins == 0)
                    throw new Refused(VCardRefusal.UnreadSentence, line.Text, null);
                resolved = line with { Steps = line.Steps.Select(step => step with { Count = step.Count! with { Threshold = coins } }).ToList() };
            }
            else if (line.Steps.Any(step => step.Count is { Kind: VCardCountKind.FlipAtLeast }) && coins == 0)
            {
                throw new Refused(VCardRefusal.UnreadSentence, line.Text, null);
            }

            if (line.Condition is { Kind: VCardConditionKind.Otherwise } && coins > 0 && line.Continues && result.Count > 0
                && result[^1] is { Condition.Kind: VCardConditionKind.AllFailed } allFailed && allFailed.Gates.Any(gate => gate.Kind == VCardGateKind.Crit)
                && allFailed.Steps.All(step => step.Count is null))
            {
                // "Crit(2): If both fail, X. Otherwise, Y.": one Crit, both halves judged on it - no success, or at least one.
                result[^1] = allFailed with
                {
                    Condition = null,
                    Steps = allFailed.Steps.Select(step => step with { Count = new VCardCount(VCardCountKind.FlipBelow, Threshold: 1) }).ToList(),
                };
                result.Add(line with
                {
                    Condition = null,
                    Steps = line.Steps.Select(step => step with { Count = new VCardCount(VCardCountKind.FlipAtLeast, Threshold: 1) }).ToList(),
                });
                continue;
            }

            if (line.Condition is { Kind: VCardConditionKind.Otherwise })
            {
                var before = result.Count > 0 ? result[^1] : null;
                if (before?.Steps.FirstOrDefault(step => step.Count is { Kind: VCardCountKind.FlipAtLeast })?.Count is { } flip && line.Continues)
                {
                    resolved = line with
                    {
                        Condition = null,
                        Steps = line.Steps.Select(step => step with { Count = new VCardCount(VCardCountKind.FlipBelow, Threshold: flip.Threshold) }).ToList(),
                    };
                }
                else if (before is not { Condition: not null, Gates.Count: 0, Continues: false, ConditionFirst: false } || line.Gates.Count > 0 || line.Continues
                         || before.Condition.Kind == VCardConditionKind.Otherwise)
                {
                    throw new Refused(VCardRefusal.UnreadSentence, line.Text, null);
                }
            }

            result.Add(resolved);
        }

        return result;
    }

    // ------------------------------------------------------------------------------------------ bodies

    private static readonly Regex ChooseOneOr = new(@"^Choose one:\s*(?<a>.+?)\.?\s+OR\s+(?<b>.+)$", RegexOptions.CultureInvariant);
    private static readonly Regex ChooseTwoList = new(@"^choose two:\s*(?<list>.+)$", Options);

    /// <summary>
    /// [hook from <c>ReadBody</c>] "Choose one: A OR B" (the two alternatives printed as sentences of their own) and "choose
    /// two: A, B, or C" (two different ones, run in printed order). Every alternative must read whole.
    /// </summary>
    private static IReadOnlyList<VCardInstruction>? ReadChoices5Body(string body, string sentence)
    {
        if (ChooseOneOr.Match(body) is { Success: true } or)
        {
            var a = ReadAlternative(or.Groups["a"].Value, sentence);
            var b = ReadAlternative(or.Groups["b"].Value, sentence);
            return [new VCardInstruction(VCardInstructionKind.Choice, body, Chooser: VCardSide.You, Alternatives: [a, b])];
        }

        if (ChooseTwoList.Match(body) is { Success: true } two)
        {
            var alternatives = Regex.Split(two.Groups["list"].Value.Trim().TrimEnd('.'), @",\s*", Options)
                .Select(part => Regex.Replace(part.Trim(), @"^or\s+", "", Options))
                .Where(part => part.Length > 0)
                .Select(part => ReadAlternative(part, sentence))
                .ToList();
            if (alternatives.Count < 3)
                throw new Refused(VCardRefusal.UnreadSentence, sentence, null);
            return [new VCardInstruction(VCardInstructionKind.ChooseTwo, body, 2, Chooser: VCardSide.You, Alternatives: alternatives)];
        }

        return null;
    }

    private static IReadOnlyList<VCardInstruction> ReadAlternative(string text, string sentence)
    {
        IReadOnlyList<VCardInstruction> steps;
        try
        {
            steps = ReadSteps(text.Trim().TrimEnd('.'), sentence);
        }
        catch (Refused)
        {
            throw new Refused(VCardRefusal.UnreadSentence, sentence, null);
        }

        if (steps.Any(step => step.Optional || step.Alternatives is not null))
            throw new Refused(VCardRefusal.UnreadSentence, sentence, null);
        return steps;
    }

    // ------------------------------------------------------------------------------------------ instructions

    private static readonly Regex TopDiscardToDeck = new(@"^shuffle the top card of your discard(?: pile)? into your deck$", Options);
    private static readonly Regex ReturnMascotToHand = new(@"^return your Mascot to your hand$", Options);
    private static readonly Regex DiscardPileToDeckTop = new(
        @"^search your discard pile for (?:a|an) (?<filter>[A-Za-z0-9 ]+?),? reveal it,? and return it to the top of your deck$", Options);
    private static readonly Regex AllyToDeckTop = new(@"^return (?:an )?Opp's Ally to the top of their deck$", Options);
    private static readonly Regex RemoveSomeTokens = new(
        @"^remove (?<n>\d+|a|an|one) (?<token>Decay|Exalt|Submerge|Food|Bless|Bolster)(?: tokens?)? (?:from|on) (?<target>.+)$", Options);
    private static readonly Regex RemoveAllTokensFrom = new(@"^remove all (?<token>Decay|Exalt|Submerge|Food|Bless|Bolster)(?: tokens)? from (?<target>.+)$", Options);
    private static readonly Regex RemoveStatusOfThatVt = new(@"^remove a status effect affecting that VT$", Options);
    private static readonly Regex RemoveAllStatusesOf = new(@"^remove all status effects affecting (?<target>a VT you control)$", Options);
    private static readonly Regex RemoveUpToStatuses = new(@"^remove up to (?<n>\d+|two) status effects attached to (?<target>a VT)$", Options);
    private static readonly Regex RemoveOwnStatuses = new(@"^remove (?<n>\d+) status effects from your VT's or your board spots$", Options);
    private static readonly Regex AddRevealedCount = new(@"^add (?<n>\d+|two|three) of the revealed cards to your hand$", Options);
    private static readonly Regex AddOneCard = new(@"^add (?:1|one) card to your hand$", Options);
    private static readonly Regex UndertowTarget = new(@"^Undertow (?<target>.+)$", Options);
    private static readonly Regex DiscardOwnAttachedAlly = new(@"^discard an Ally attached to a VT you control$", Options);
    private static readonly Regex OpponentDiscardsOwnAlly = new(@"^your Opp\. discards an Ally they have attached to one of their VT's$", Options);
    private static readonly Regex OpponentChoosesDiscard = new(@"^your Opp\. chooses (?:one|1) to discard$", Options);
    private static readonly Regex OpponentChoosesToHand = new(@"^your Opp\. chooses (?<n>one|two|1|2) of the cards to add to your hand$", Options);

    /// <summary>[hook from <c>ReadPlainInstruction</c>] The single instructions of this file; null when the clause is none of them.</summary>
    private static VCardInstruction? ReadChoices5Instruction(string text)
    {
        Match match;

        // "Trigger a VT's High Tide effect": any VTuber's (4.5.1: an unqualified "a VT").
        if ((match = Regex.Match(text, @"^trigger a VT's (?<tide>High|Low) Tide effect$", Options)).Success)
            return new VCardInstruction(VCardInstructionKind.TriggerEffect, text, 0, new VCardTarget(VCardSide.Any, VCardPlace.Any),
                Token: (match.Groups["tide"].Value.Equals("High", StringComparison.OrdinalIgnoreCase) ? VCardGateKind.HighTide : VCardGateKind.LowTide).ToString(),
                Fact: $"{Capitalise(match.Groups["tide"].Value)} Tide");

        // The lead's reading (r1223): "Return the revealed cards to the top of your deck" - the player puts them back in an order of
        // their choice (as "put the rest back on top in any order").
        if (Regex.IsMatch(text, @"^return the revealed cards to the top of your deck$", Options))
            return new VCardInstruction(VCardInstructionKind.RevealedOrderTop, text, Rest: true);

        // "Trigger a Bloom you control": the Bloom section of a card on the player's board that prints one.
        if (Regex.IsMatch(text, @"^trigger a Bloom you control$", Options))
            return new VCardInstruction(VCardInstructionKind.TriggerEffect, text, 0, new VCardTarget(VCardSide.You, VCardPlace.Any), Token: "Bloom", Fact: "Bloom");

        // "Search your deck for a VT of the same element as your Active VT".
        if ((match = Regex.Match(text, @"^search your deck for (?:a|an) (?<f>VT|Mascot|Support|World) of the same element as your Active VT$", Options)).Success)
            return new VCardInstruction(VCardInstructionKind.Search, text, 1,
                Filter: new VCardCardFilter([KindOf(match.Groups["f"].Value)!.Value], SameElementAsActive: true));

        // "Search your discard pile for a card of the same type as the card you discarded": the card kind (the lead's reading) of
        // the card the player discarded from their own deck.
        if (Regex.IsMatch(text, @"^search your discard pile for a card of the same type as the card you discarded$", Options))
            return new VCardInstruction(VCardInstructionKind.SearchDiscard, text, 1, Filter: new VCardCardFilter(Enum.GetValues<VCardCardKind>(), SameKindAsOwnMilled: true));

        // "You may discard 1 card from your hand of the same card type as the discarded card": the card kind of the card discarded before.
        if ((match = Regex.Match(text, @"^discard (?<n>1|a|one) card from your hand of the same card type as the discarded card$", Options)).Success)
            return new VCardInstruction(VCardInstructionKind.DiscardFromHand, text, 1, Filter: new VCardCardFilter(Enum.GetValues<VCardCardKind>(), SameKindAsSubject: true));

        // "your Opp. may search their deck for a Support of the same subtype": the Support subtype (the lead's reading) of the card
        // this effect searched out; the opponent resolves it as "you".
        if (Regex.IsMatch(text, @"^your Opp\. may search their deck for a Support of the same subtype$", Options))
            return new VCardInstruction(VCardInstructionKind.Search, text, 1, Optional: true, Mirror: true,
                Filter: new VCardCardFilter([VCardCardKind.Support], SameSubtypeAsFound: true));

        // "You may return a VT you control to your hand" (its clarification: only the lowest form goes, the rest is discarded).
        if (Regex.IsMatch(text, @"^return a VT you control to your hand$", Options))
            return new VCardInstruction(VCardInstructionKind.ReturnVtToHand, text, 1, new VCardTarget(VCardSide.You, VCardPlace.Any));
        if (Regex.IsMatch(text, @"^move your Active VT to an empty spot on your Backstage$", Options))
            return new VCardInstruction(VCardInstructionKind.MoveActiveToBackstage, text);
        if (Regex.IsMatch(text, @"^move a VT you control to your Active spot$", Options))
            return new VCardInstruction(VCardInstructionKind.MoveToActive, text);
        if ((match = Regex.Match(text, @"^return your last discarded (?<filter>Ally|Support|VT|Mascot|World) to your hand$", Options)).Success
            && ReadFilter(match.Groups["filter"].Value) is { } lastKind)
            return new VCardInstruction(VCardInstructionKind.ReturnLastDiscarded, text, Filter: lastKind);
        // The card the instruction before named ("The returned Ally"): V1's bar on that card (VCardRules ThatBar5).
        if (Regex.IsMatch(text, @"^The returned (?:Ally|card) cannot be played this turn$", Options))
            return new VCardInstruction(VCardInstructionKind.ThatBar, text, Fact: VCardRules.ThatNoPlay5);
        if (Regex.IsMatch(text, @"^\(?The taken card cannot be played until after combat\.?\)?$", Options))
            return new VCardInstruction(VCardInstructionKind.NoPlayUntilCombat, text.Trim('(', ')', '.'));

        if ((match = Regex.Match(text, @"^(?<n>[+-]\d+) PL to (?:2|two) VT's your Opp\. controls that are adjacent and the same element$", Options)).Success)
            return new VCardInstruction(VCardInstructionKind.AdjacentPair, text, int.Parse(match.Groups["n"].Value), Side: VCardSide.Opponent);

        // "Reveal the top 2 cards of your deck, draw any Allies, shuffle the rest into your deck": "draw any Allies" places the revealed
        // Allies, as "draw any Allies revealed" does (a placing word without a reveal before it is refused, PlaceOnlyRevealed).
        if ((match = Regex.Match(text, @"^draw any (?<filter>[A-Za-z]+?)s?$", Options)).Success && ReadFilter(match.Groups["filter"].Value) is { } drawn)
            return new VCardInstruction(VCardInstructionKind.RevealedToHand, text, Filter: drawn, Rest: true);
        if ((match = Regex.Match(text, @"^search your deck for (?<n>\d+) Supports of different subtypes$", Options)).Success)
            return new VCardInstruction(VCardInstructionKind.SearchDifferentSubtypes, text, int.Parse(match.Groups["n"].Value));
        if (Regex.IsMatch(text, @"^your Opp\. may search their deck for a Support of a subtype you did not search for$", Options))
            return new VCardInstruction(VCardInstructionKind.OpponentSearchOtherSubtype, text);
        if ((match = Regex.Match(text, @"^reveal the top (?<n>\d+) cards of you and your Opp's deck$", Options)).Success)
            return new VCardInstruction(VCardInstructionKind.RevealBothTop, text, int.Parse(match.Groups["n"].Value));
        if (Regex.IsMatch(text, @"^discard 1 of your Opp's cards or draw 1 of yours$", Options))
            return new VCardInstruction(VCardInstructionKind.DiscardTheirsOrDrawMine, text);
        if (Regex.IsMatch(text, @"^shuffle the rest back in their owner's decks$", Options))
            return new VCardInstruction(VCardInstructionKind.ShuffleBothDecks, text);
        if (Regex.IsMatch(text, @"^swap the position of (?:2|two) attached Allies you control$", Options))
            return new VCardInstruction(VCardInstructionKind.SwapAttachedAllies, text);
        if ((match = Regex.Match(text, @"^discard up to (?<n>\d+) attached Allies you control$", Options)).Success)
            return new VCardInstruction(VCardInstructionKind.DiscardAlliesUpTo, text, int.Parse(match.Groups["n"].Value));
        if ((match = Regex.Match(text, @"^(?<n>[+-]\d+) PL to each VT you discarded an Ally from$", Options)).Success)
            return new VCardInstruction(VCardInstructionKind.PowerLevelToTouched, text, int.Parse(match.Groups["n"].Value));
        if ((match = Regex.Match(text, @"^remove up to (?<n>\d+) Exalt tokens from your Opp's VT's$", Options)).Success)
            return new VCardInstruction(VCardInstructionKind.RemoveExaltUpTo, text, int.Parse(match.Groups["n"].Value));
        if (Regex.IsMatch(text, @"^target all VT's you control$", Options))
            return new VCardInstruction(VCardInstructionKind.TargetAllOwn, text, 0, new VCardTarget(VCardSide.You, VCardPlace.Any, All: true));
        if ((match = Regex.Match(text, @"^return an adjacent PL(?<pl>\d+) VT to your deck$", Options)).Success)
            return new VCardInstruction(VCardInstructionKind.ReturnTopForm, text, 1,
                new VCardTarget(VCardSide.You, VCardPlace.Adjacent, Level: int.Parse(match.Groups["pl"].Value)));
        if (Regex.IsMatch(text, @"^that adjacent VT cannot evolve until your Opp\. plays a Mascot or until after combat$", Options))
            return new VCardInstruction(VCardInstructionKind.NoEvolveUntilMascotOrCombat, text);
        if (Regex.IsMatch(text, @"^put the rest back on top in any order$", Options))
            return new VCardInstruction(VCardInstructionKind.RevealedOrderTop, text, Rest: true);
        if (Regex.IsMatch(text, @"^put them both on top or bottom in any order$", Options))
            return new VCardInstruction(VCardInstructionKind.RevealedPlaceAndOrder, text, Rest: true);
        // "You may discard any number of them": the revealed or looked-at cards, none or all.
        if (Regex.IsMatch(text, @"^discard any number of them$", Options))
            return new VCardInstruction(VCardInstructionKind.RevealedDiscard, text, Any: true);
        if (Regex.IsMatch(text, @"^return the rest to the top or bottom of your deck$", Options))
            return new VCardInstruction(VCardInstructionKind.RevealedRestTopOrBottom, text, Rest: true);
        // 4.1.1.3f: "a PL9 VT" is a VTuber whose top card is PL9; the whole VTuber is discarded.
        if ((match = Regex.Match(text, @"^discard a PL(?<pl>\d+) VT you control$", Options)).Success)
            return new VCardInstruction(VCardInstructionKind.DiscardVt, text, 1, new VCardTarget(VCardSide.You, VCardPlace.Any, Level: int.Parse(match.Groups["pl"].Value)));

        if (Regex.IsMatch(text, @"^put the other back on top of your deck$", Options))
            return new VCardInstruction(VCardInstructionKind.RevealedToTop, text, Rest: true);
        if (Regex.IsMatch(text, @"^return the other to the bottom of your deck$", Options))
            return new VCardInstruction(VCardInstructionKind.RevealedToBottom, text, Rest: true);
        if ((match = Regex.Match(text, @"^return up to (?<n>\d+) cards with (?<label>Snap|Echo|Lock|Passive) from your discard pile to your deck$", Options)).Success)
            return new VCardInstruction(VCardInstructionKind.ShuffleUpToFromDiscard, text, int.Parse(match.Groups["n"].Value),
                Filter: new VCardCardFilter([VCardCardKind.Vt, VCardCardKind.Mascot], Label: match.Groups["label"].Value));

        if (Regex.IsMatch(text, @"^swap the position of (?:2|two) of your VT's that are different elements$", Options))
            return new VCardInstruction(VCardInstructionKind.SwapPair, text);
        if (Regex.IsMatch(text, @"^swap the position of all VT's you control once$", Options))
            return new VCardInstruction(VCardInstructionKind.SwapEachOnce, text);
        if (Regex.IsMatch(text, @"^you cannot swap your VT's again until after combat$", Options))
            return new VCardInstruction(VCardInstructionKind.NoSwapUntilCombat, text);
        if (Regex.IsMatch(text, @"^swap an attached Ally you control with a different Ally from your hand$", Options))
            return new VCardInstruction(VCardInstructionKind.SwapAllyFromHand, text);

        if (Regex.IsMatch(text, @"^swap all status effects affecting (?:2|two) VT's$", Options))
            return new VCardInstruction(VCardInstructionKind.SwapStatuses, text);

        // "Move all Decay tokens on one of your Opp's VT's to one on their Backstage".
        if ((match = Regex.Match(text, @"^move all (?<tok>Decay|Exalt) tokens on one of your Opp's VT's to one on their Backstage$", Options)).Success)
            return new VCardInstruction(VCardInstructionKind.MoveTokens, text, Token: TokenOf(match.Groups["tok"].Value), Fact: Capitalise(match.Groups["tok"].Value));

        // "You may remove a Burn from a spot" (8.2.7.7: one token).
        if ((match = Regex.Match(text, @"^remove a (?<tok>Burn|Fracture) from a spot$", Options)).Success)
            return new VCardInstruction(VCardInstructionKind.RemoveSpotToken, text,
                Token: match.Groups["tok"].Value.Equals("Burn", StringComparison.OrdinalIgnoreCase) ? VCardTokens.Burn : VCardTokens.Fracture,
                Fact: Capitalise(match.Groups["tok"].Value));

        // "You may discard up to 3 cards from the top of your deck": the player says how many.
        if ((match = Regex.Match(text, @"^discard up to (?<n>\d+) cards from the top of your deck$", Options)).Success)
            return new VCardInstruction(VCardInstructionKind.MillUpTo, text, int.Parse(match.Groups["n"].Value));

        // "Trigger up to 2 Surge effects you control as if your Opp. has 1 Point": cards of any kind the player controls.
        if ((match = Regex.Match(text, @"^trigger up to (?<n>\d+|two) Surge effects you control as if your Opp\. has (?<p>\d+) Points?$", Options)).Success)
            return new VCardInstruction(VCardInstructionKind.TriggerEffect, text, int.Parse(match.Groups["p"].Value),
                new VCardTarget(VCardSide.You, VCardPlace.Any, ToNumber(match.Groups["n"].Value), UpTo: true), Token: nameof(VCardGateKind.Surge),
                Fact: "Surge", Any: true);

        // The lead's reading (8.2.1.3: cards moved into the hand from another zone are drawn): "draw" from the pile is a draw.
        if ((match = Regex.Match(text, @"^draw the top (?<n>\d+|two|a) cards? of your discard pile$", Options)).Success)
            return new VCardInstruction(VCardInstructionKind.DrawFromDiscardTop, text, ToNumber(match.Groups["n"].Value));

        // "return ... to their/your deck" is shuffled in - the lead's reading, as a card clarification says for its own returned card.
        if ((match = Regex.Match(text, @"^(?:put|return) (?:1|a|an|one) (?<filter>[A-Za-z0-9 ]+?) from your discard pile (?:in)?to your deck$", Options)).Success
            && ReadFilter(match.Groups["filter"].Value) is { } fromPile)
            return new VCardInstruction(VCardInstructionKind.ShuffleFromDiscard, text, 1, Filter: fromPile);
        if (Regex.IsMatch(text, @"^return the other to (?:their|your) deck$", Options))
            return new VCardInstruction(VCardInstructionKind.RevealedShuffle, text, Rest: true);
        if ((match = Regex.Match(text, @"^return (?<target>.+? you control.*?) to your deck$", Options)).Success
            && ReadTarget(match.Groups["target"].Value) is { Side: VCardSide.You } returned)
            return new VCardInstruction(VCardInstructionKind.ReturnToDeck, text, 1, returned);

        // "If your Opp. has 6 or more cards in their hand, choose one at random to return to their deck.": "one" of their hand.
        if (Regex.IsMatch(text, @"^choose one at random to return to their deck$", Options))
            return new VCardInstruction(VCardInstructionKind.RandomHandToDeck, text, 1, Side: VCardSide.Opponent);

        // "Your Opp. may discard any number of them." (the revealed cards; the opponent chooses, none or all).
        if (Regex.IsMatch(text, @"^your Opp\. may discard any number of them$", Options))
            return new VCardInstruction(VCardInstructionKind.RevealedDiscard, text, Any: true, Chooser: VCardSide.Opponent);

        if (Regex.IsMatch(text, @"^add the revealed card to your hand$", Options))
            return new VCardInstruction(VCardInstructionKind.RevealedToHand, text, Rest: true);
        if (Regex.IsMatch(text, @"^return it to the bottom of your deck$", Options))
            return new VCardInstruction(VCardInstructionKind.RevealedToBottom, text, Rest: true);

        // "Decay up to 2 evolved VT's your Opp. controls."
        if ((match = Regex.Match(text, @"^(?<token>Decay|Exalt) (?<target>.+ your Opp\. controls)$", Options)).Success
            && ReadTarget(match.Groups["target"].Value) is { Side: VCardSide.Opponent } decayed)
            return new VCardInstruction(VCardInstructionKind.Token, text, 1, decayed, Token: TokenOf(match.Groups["token"].Value));
        if (TopDiscardToDeck.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.TopDiscardToDeck, text, 1);
        if (ReturnMascotToHand.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.ReturnMascotToHand, text, 1);
        if ((match = DiscardPileToDeckTop.Match(text)).Success)
            return ReadFilter(match.Groups["filter"].Value) is { } filter
                ? new VCardInstruction(VCardInstructionKind.DiscardPileToDeckTop, text, 1, Filter: filter)
                : null;
        if (AllyToDeckTop.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.AllyToDeckTop, text, 1, Side: VCardSide.Opponent);

        if ((match = RemoveSomeTokens.Match(text)).Success || (match = RemoveAllTokensFrom.Match(text)).Success)
        {
            if (ReadTarget(match.Groups["target"].Value) is not { All: false, UpTo: false, Count: 1 } target
                || target.Place is VCardPlace.Adjacent)
                return null;
            var amount = match.Groups["n"].Success ? ToNumber(match.Groups["n"].Value) : int.MaxValue;
            return new VCardInstruction(VCardInstructionKind.RemoveToken, text, amount, target, Token: TokenOf(match.Groups["token"].Value switch
            {
                var word when word.Equals("Food", StringComparison.OrdinalIgnoreCase) => "Feed",
                var word => word,
            }));
        }

        if (RemoveStatusOfThatVt.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.RemoveStatuses, text, 1, new VCardTarget(VCardSide.Any, VCardPlace.Subject));
        // "your Opp. cannot swap their VT's next turn": the standing bar "cannot swap the positions of their VT's next turn".
        if (Regex.IsMatch(text, @"^your Opp\. cannot swap their VT[’']s next turn$", Options))
            return new VCardInstruction(VCardInstructionKind.Standing, text, 1, Side: VCardSide.Opponent, Token: VCardStanding.NextTurn, Fact: VCardStanding.NoSwaps);
        if ((match = Regex.Match(text, @"^(?:you may )?store up to (?<n>\d+) coins after combat$", Options)).Success)
            return new VCardInstruction(VCardInstructionKind.StoreCoinsUpTo, text, int.Parse(match.Groups["n"].Value));
        if ((match = RemoveAllStatusesOf.Match(text)).Success && ReadTarget(match.Groups["target"].Value) is { } own)
            return new VCardInstruction(VCardInstructionKind.RemoveStatuses, text, int.MaxValue, own);
        if ((match = RemoveUpToStatuses.Match(text)).Success && ReadTarget(match.Groups["target"].Value) is { } any)
            return new VCardInstruction(VCardInstructionKind.RemoveStatuses, text, ToNumber(match.Groups["n"].Value), any, Any: true,
                Fact: VCardRules.AttachedStatusFact);
        if ((match = RemoveOwnStatuses.Match(text)).Success)
            return new VCardInstruction(VCardInstructionKind.RemoveOwnStatus, text, int.Parse(match.Groups["n"].Value));

        if ((match = AddRevealedCount.Match(text)).Success)
            return new VCardInstruction(VCardInstructionKind.RevealedToHand, text, ToNumber(match.Groups["n"].Value));
        if (AddOneCard.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.RevealedToHand, text, 1);

        // "Undertow 1 Opp's Backstage VT", "Undertow that VT": the plain "Undertow 1." and "Undertow an Opp's VT" stay the
        // existing instruction (any Unlocked card with Lock the opponent controls, a VTuber or not).
        if ((match = UndertowTarget.Match(text)).Success && ReadTarget(match.Groups["target"].Value) is { } undertowed
            && (undertowed.Place == VCardPlace.Subject || undertowed is { Place: VCardPlace.Backstage, Side: VCardSide.Opponent, All: false, Count: 1 }))
            return new VCardInstruction(VCardInstructionKind.Undertow, text, 1, undertowed, Side: VCardSide.Opponent);

        // "Discard any number of Mascots from your hand", "Discard up to 2 other PL8 VT's you control": counted for "this way".
        if (Regex.Match(text, @"^discard any number of (?<filter>[A-Za-z0-9 ]+?)s? from your hand$", Options) is { Success: true } anyNumber
            && ReadFilter(anyNumber.Groups["filter"].Value) is { } discarded)
            return new VCardInstruction(VCardInstructionKind.DiscardAnyFromHand, text, int.MaxValue, Filter: discarded);
        if (Regex.Match(text, @"^discard up to (?<n>\d+|two) other (?<rest>.+)$", Options) is { Success: true } others
            && ComposeTarget($"up to {others.Groups["n"].Value} {others.Groups["rest"].Value}") is { Side: VCardSide.You, UpTo: true, Other: false, All: false } vts)
            return new VCardInstruction(VCardInstructionKind.DiscardVtsCounted, text, vts.Count, vts with { Other = true });

        if (Regex.IsMatch(text, @"^discard a VT adjacent to that VT$", Options))
            return new VCardInstruction(VCardInstructionKind.DiscardVt, text, 1, new VCardTarget(VCardSide.You, VCardPlace.SubjectAdjacent));

        if (DiscardOwnAttachedAlly.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.DiscardAttachedAlly, text, 1);
        if (OpponentDiscardsOwnAlly.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.DiscardAttachedAlly, text, 1, Mirror: true);

        // "discard the revealed card", "return the revealed card to the bottom of your Opp's deck": the card the effect revealed.
        if (Regex.IsMatch(text, @"^discard the revealed cards?$", Options))
            return new VCardInstruction(VCardInstructionKind.RevealedDiscard, text, Rest: true);
        if (Regex.IsMatch(text, @"^return the revealed cards? to the bottom of (?:your|their|your Opp's) deck$", Options))
            return new VCardInstruction(VCardInstructionKind.RevealedToBottom, text, Rest: true);

        // The opponent places cards the resolving player revealed (8.3.13: they have seen them).
        if (OpponentChoosesDiscard.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.RevealedDiscard, text, 1, Chooser: VCardSide.Opponent);
        if ((match = OpponentChoosesToHand.Match(text)).Success)
            return new VCardInstruction(VCardInstructionKind.RevealedToHand, text, ToNumber(match.Groups["n"].Value), Chooser: VCardSide.Opponent);

        return null;
    }

    /// <summary>[hook from <c>ReadCompound</c>] Clauses that print two instructions or one for each player; null otherwise.</summary>
    private static IReadOnlyList<VCardInstruction>? ReadChoices5Compound(string text)
    {
        // "+1 PL to a VT you control and move it to an empty spot": the VT the first instruction went to (8.2.2.2).
        if (Regex.Match(text, @"^(?<pl>[+-]\d+) PL to a VT you control and move it to an empty spot$", Options) is { Success: true } moveIt)
            return [new VCardInstruction(VCardInstructionKind.PowerLevel, $"{moveIt.Groups["pl"].Value} PL to a VT you control", int.Parse(moveIt.Groups["pl"].Value),
                    new VCardTarget(VCardSide.You, VCardPlace.Any)),
                new VCardInstruction(VCardInstructionKind.MoveItToEmptySpot, "move it to an empty spot")];

        // "Discard 1 card from the top of your Opp's deck and 1 card from your Opp's hand": the hand card at random - the lead's
        // reading of "discard ... 1 card from your Opp's hand" (where the opponent picks, cards print "Your Opp. discards").
        if (Regex.IsMatch(text, @"^discard (?:1|a|one) card from the top of your Opp's deck and (?:1|a|one) card from your Opp's hand$", Options))
            return [new VCardInstruction(VCardInstructionKind.Mill, "discard 1 card from the top of your Opp's deck", 1, Side: VCardSide.Opponent),
                new VCardInstruction(VCardInstructionKind.DiscardRandomFromHand, "1 card from your Opp's hand", 1, Side: VCardSide.Opponent)];

        // "discard 1 of the revealed cards and return the other to their deck": two placements of the same revealed cards.
        if (Regex.Match(text, @"^(?<a>.+ of the revealed cards) and (?<b>return the other to (?:their|your) deck)$", Options) is { Success: true } pair
            && ReadInstruction(pair.Groups["a"].Value) is { Kind: VCardInstructionKind.RevealedDiscard } first
            && ReadInstruction(pair.Groups["b"].Value) is { } second)
            return [first, second];

        // "add the revealed card to your hand or return it to the bottom of your deck and draw 1 card": (add) or (bottom and
        // draw 1) - the lead's reading of where "or" ends.
        if (Regex.Match(text, @"^(?<a>add the revealed cards? to your hand) or (?<b>return it to the bottom of your deck) and (?<c>draw (?:\d+|a) cards?)$", Options)
                is { Success: true } either
            && ReadInstruction(either.Groups["a"].Value) is { } add && ReadInstruction(either.Groups["b"].Value) is { } bottom
            && ReadInstruction(either.Groups["c"].Value) is { } draw)
            return [new VCardInstruction(VCardInstructionKind.Choice, text, Alternatives: [[add], [bottom, draw]])];

        // "Your Opp. looks at the top two cards of their deck, discards one and puts the other on the bottom of their deck.":
        // the opponent alone looks and places (VCardInstruction.Chooser on a private look: the looking player).
        if (Regex.Match(text, @"^your Opp\. looks at the top (?<n>\d+|two|three) cards of their deck, discards one and puts the other on the bottom of their deck$", Options)
            is { Success: true } looks)
        {
            return
            [
                new VCardInstruction(VCardInstructionKind.RevealTop, text, ToNumber(looks.Groups["n"].Value), Side: VCardSide.Opponent, Private: true,
                    Chooser: VCardSide.Opponent),
                new VCardInstruction(VCardInstructionKind.RevealedDiscard, text, 1, Chooser: VCardSide.Opponent),
                new VCardInstruction(VCardInstructionKind.RevealedToBottom, text, Rest: true, Chooser: VCardSide.Opponent),
            ];
        }

        // "discard either 1 card from your Opp's hand or the top of their deck": the resolving player picks; the hand card is
        // random (the hand is hidden) - the lead's reading: where the opponent picks, the cards print "Your Opp. discards".
        if (Regex.IsMatch(text, @"^discard either (?:1|a|one) card from your Opp's hand or the top of their deck$", Options))
        {
            return
            [
                new VCardInstruction(VCardInstructionKind.Choice, text, Alternatives:
                [
                    [new VCardInstruction(VCardInstructionKind.DiscardRandomFromHand, "discard 1 card from your Opp's hand", 1, Side: VCardSide.Opponent)],
                    [new VCardInstruction(VCardInstructionKind.Mill, "discard the top of their deck", 1, Side: VCardSide.Opponent)],
                ]),
            ];
        }

        // "Your Opp. may search their discard pile for 1 card and return it to their deck." (shuffled in, the lead's reading).
        if (Regex.IsMatch(text, @"^your Opp\. may search their discard pile for (?:1|a|one) card and return it to their deck$", Options))
            return [new VCardInstruction(VCardInstructionKind.EachPlayer, text, 1, Side: VCardSide.Opponent, Alternatives:
                [[new VCardInstruction(VCardInstructionKind.ShuffleFromDiscard, "search their discard pile for 1 card and return it to their deck", 1,
                    Filter: new VCardCardFilter([VCardCardKind.Vt, VCardCardKind.Mascot, VCardCardKind.Support, VCardCardKind.World]), Optional: true)]])];

        // "Your Opp. chooses one to discard and puts the other back on top."
        if (Regex.IsMatch(text, @"^your Opp\. chooses (?:one|1) to discard and puts the other back on top$", Options))
        {
            return
            [
                new VCardInstruction(VCardInstructionKind.RevealedDiscard, text, 1, Chooser: VCardSide.Opponent),
                new VCardInstruction(VCardInstructionKind.RevealedToTop, text, Rest: true, Chooser: VCardSide.Opponent),
            ];
        }

        // "Each player chooses one of their VT's", "You and your Opp. may target a VT, +1 PL to those VT's": each player picks one
        // VTuber (their own, or any), the resolving player first; "those VT's" are the picks.
        if (Regex.IsMatch(text, @"^each player chooses (?:one of their VT's|a VT they control)$", Options))
            return [EachPlayer(text, new VCardInstruction(VCardInstructionKind.ChooseVt, "choose one of your VT's", 1, new VCardTarget(VCardSide.You, VCardPlace.Any)))];
        if (Regex.IsMatch(text, @"^you and your Opp\. may target a VT$", Options))
            return [EachPlayer(text, new VCardInstruction(VCardInstructionKind.ChooseVt, "target a VT", 1, new VCardTarget(VCardSide.Any, VCardPlace.Any), Optional: true))];
        if (Regex.Match(text, @"^you and your Opp\. may target a VT, (?<rest>.+ to those VT's)$", Options) is { Success: true } both
            && ReadInstruction(both.Groups["rest"].Value) is { Target.Place: VCardPlace.Chosen } then)
            return [EachPlayer(text, new VCardInstruction(VCardInstructionKind.ChooseVt, "target a VT", 1, new VCardTarget(VCardSide.Any, VCardPlace.Any), Optional: true)), then];

        // The opponent alone, as "you" of the instruction (VCardInstructionKind.EachPlayer with Side Opponent).
        if (Regex.IsMatch(text, @"^your Opp\. may swap the position of (?:2|two) VT's they control$", Options))
            return [new VCardInstruction(VCardInstructionKind.EachPlayer, text, 1, Side: VCardSide.Opponent, Alternatives:
                [[new VCardInstruction(VCardInstructionKind.Swap, text[text.IndexOf("swap", StringComparison.Ordinal)..], 2,
                    new VCardTarget(VCardSide.You, VCardPlace.Any, 2), Optional: true)]])];

        // Each player for themselves, the resolving player first (VCardInstructionKind.EachPlayer).
        if (Regex.IsMatch(text, @"^you and your Opp\. Unlock a card$", Options))
            return [EachPlayer(text, new VCardInstruction(VCardInstructionKind.Unlock, text[text.IndexOf("Unlock", StringComparison.Ordinal)..], 1))];
        if (Regex.IsMatch(text, @"^(?:you and your Opp\. discard the top card of your decks|discard the top card of you and your Opp's deck)$", Options))
            return [EachPlayer(text, new VCardInstruction(VCardInstructionKind.Mill, "discard the top card of your deck", 1))];
        if (Regex.Match(text, @"^you and your Opp\. may search your deck for (?:a|an) (?<filter>[A-Za-z0-9 ]+?) and put it in your hand$", Options)
                is { Success: true } search
            && ReadFilter(search.Groups["filter"].Value) is { } filter)
            return [EachPlayer(text, new VCardInstruction(VCardInstructionKind.Search, text[text.IndexOf("search", StringComparison.OrdinalIgnoreCase)..], 1,
                Filter: filter, Optional: true))];

        return null;
    }

    private static VCardInstruction EachPlayer(string text, VCardInstruction inner) =>
        new(VCardInstructionKind.EachPlayer, text, 1, Side: VCardSide.Both, Alternatives: [[inner]]);

    // ------------------------------------------------------------------------------------------ counts

    private static readonly Regex RemovedTokensCount = new(@"^for every (?<n>two|\d+) (?:Food|Decay|Exalt|Bless|Bolster|Submerge)(?: tokens)? removed$", Options);
    private static readonly Regex AlliesOnCount = new(@"^for each Ally attached to (?<target>your Opp's Active VT|your Active VT)$", Options);
    private static readonly Regex MatchesWorldCount = new(@"^for each VT you control that matches the element of the Active World$", Options);
    private static readonly Regex ComposedCount = new(@"^for each (?:of )?(?<target>.+)$", Options);

    /// <summary>[hook from <c>ReadCount</c>] The counts of this file; null when the phrase is none of them.</summary>
    private static VCardCount? ReadChoices5Count(string text)
    {
        Match match;

        // "for each adjacent VT with an attached Ally": this VTuber's Backstage neighbours (8.3.5) the phrase names.
        if ((match = Regex.Match(text, @"^for each (?<target>adjacent VT .+)$", Options)).Success
            && ComposeTarget(match.Groups["target"].Value) is { Place: VCardPlace.Adjacent, Side: VCardSide.You, Count: 1, UpTo: false, Other: false } near)
            return new VCardCount(VCardCountKind.BoardVts, Vts: near with { All = true });
        // "for each VT you control not adjacent to this VT with at least 12 PL" - the lead's reading: the card counts itself (8.3.5.1).
        if ((match = Regex.Match(text, @"^for each VT you control not adjacent to this VT with at least (?<pl>\d+) PL$", Options)).Success)
            return new VCardCount(VCardCountKind.BoardVts,
                Vts: new VCardTarget(VCardSide.You, VCardPlace.Any, All: true, MinPower: int.Parse(match.Groups["pl"].Value), NotAdjacent: true));
        if ((match = RemovedTokensCount.Match(text)).Success)
            return new VCardCount(VCardCountKind.Tally, ToNumber(match.Groups["n"].Value));
        if ((match = AlliesOnCount.Match(text)).Success && ReadTarget(match.Groups["target"].Value) is { } host)
            return new VCardCount(VCardCountKind.AttachedAllies, Vts: host with { All = true });
        if ((match = Regex.Match(text, @"^for (?:each|every) (?<filter>[A-Za-z0-9 ]+?) you discarded this way$", Options)).Success
            && !match.Groups["filter"].Value.Equals("VT", StringComparison.OrdinalIgnoreCase) && ReadFilter(match.Groups["filter"].Value) is { } milled)
            return new VCardCount(VCardCountKind.MilledMatching, Cards: milled);
        if (Regex.IsMatch(text, @"^for each VT you discarded this way$", Options))
            return new VCardCount(VCardCountKind.Tally);
        if ((match = Regex.Match(text, @"^for each (?<filter>[A-Za-z0-9 ]+?) revealed this way$", Options)).Success
            && ReadFilter(match.Groups["filter"].Value) is { } revealed)
            return new VCardCount(VCardCountKind.RevealedMatching, Cards: revealed);

        if (MatchesWorldCount.IsMatch(text))
            return new VCardCount(VCardCountKind.BoardVts, Vts: new VCardTarget(VCardSide.You, VCardPlace.Any, All: true, States: [VCardVtState.MatchesWorld]));

        // "For each Backstage VT you control with a Buff", "for each of your evolved VT's": the VTubers a composed target names.
        if ((match = ComposedCount.Match(text)).Success && ComposeTarget(match.Groups["target"].Value) is { } counted
            && counted is { Place: not (VCardPlace.Adjacent or VCardPlace.Subject or VCardPlace.This), Other: false, UpTo: false, Count: 1 })
            return new VCardCount(VCardCountKind.BoardVts, Vts: counted with { All = true });

        return null;
    }

    // ------------------------------------------------------------------------------------------ targets and conditions

    private static readonly Regex NextToEmptySpots = new(@"^(?<rest>.+?) adjacent to (?:an )?empty (?:board |Backstage )?spots?$", Options);

    /// <summary>[hook from <c>ReadTarget</c>] The target phrases of this file; null when the phrase is none of them.</summary>
    private static VCardTarget? ReadChoices5Target(string text)
    {
        if (Regex.Match(text, @"^(?<rest>.+?) that are the same element as your Opp's Mascot$", Options) is { Success: true } mascotElement
            && ComposeTarget(mascotElement.Groups["rest"].Value) is { Side: VCardSide.Opponent } mascotTarget)
            return mascotTarget with { States = [.. mascotTarget.States ?? [], VCardVtState.SameElementAsOwnMascot] };
        if (Regex.Match(text, @"^(?<rest>.+?) with Tide$", Options) is { Success: true } tide && ComposeTarget(tide.Groups["rest"].Value) is { } tideTarget)
            return tideTarget with { Keyword = "Tide" };
        if (Regex.Match(text, @"^(?<rest>.+?) with a Passive$", Options) is { Success: true } passive
            && ComposeTarget(passive.Groups["rest"].Value) is { } passiveTarget)
            return passiveTarget with { States = [.. passiveTarget.States ?? [], VCardVtState.WithPassive] };
        if (Regex.Match(text, @"^(?<rest>.+?) with Unity$", Options) is { Success: true } unity && ComposeTarget(unity.Groups["rest"].Value) is { } unityTarget)
            return unityTarget with { Keyword = "Unity" };

        if (Regex.Match(text, @"^(?<rest>.+?) with Lock or a Passive$", Options) is { Success: true } typed
            && ComposeTarget(typed.Groups["rest"].Value) is { } typedTarget)
            return typedTarget with { States = [.. typedTarget.States ?? [], VCardVtState.LockOrPassive] };

        if (Regex.IsMatch(text, @"^a VT that moved this way$", Options))
            return new VCardTarget(VCardSide.Any, VCardPlace.Moved);

        if (Regex.IsMatch(text, @"^the VT on that spot$", Options))
            return new VCardTarget(VCardSide.Any, VCardPlace.SpotOccupant);

        // "Shylily's VT": a VTuber printed with that name (any printing; the lead's reading).
        if (Regex.Match(text, @"^(?<name>[A-Z][A-Za-z0-9.]*(?: [A-Z][A-Za-z0-9.]*)*)'s VT$", Options) is { Success: true } owner
            && !Regex.IsMatch(owner.Groups["name"].Value, @"^(?:Opp|Your|This|That|Their|Active|Backstage)\b", Options))
            return new VCardTarget(VCardSide.Any, VCardPlace.Any, Name: owner.Groups["name"].Value);

        // Ties: the resolving player picks among the tied (the lead's reading).
        if (Regex.IsMatch(text, @"^the VT you control with the most attached Allies$", Options))
            return new VCardTarget(VCardSide.You, VCardPlace.Any, States: [VCardVtState.MostAttachedAllies]);
        if (Regex.Match(text, @"^(?<rest>an? .*VT) you control with Lock$", Options) is { Success: true } locking
            && ComposeTarget(locking.Groups["rest"].Value) is { Place: VCardPlace.Any, Count: 1 } withLock)
            return withLock with { Side = VCardSide.You, States = [.. withLock.States ?? [], VCardVtState.WithLock] };

        if (Regex.IsMatch(text, @"^(?:1|one) of them$", Options))
            return new VCardTarget(VCardSide.You, VCardPlace.Moved);
        if (Regex.IsMatch(text, @"^(?:a|one|1) VT that moved this way$", Options))
            return new VCardTarget(VCardSide.You, VCardPlace.Moved);
        if (Regex.IsMatch(text, @"^both VT's that moved this way$", Options))
            return new VCardTarget(VCardSide.You, VCardPlace.Moved, All: true);
        if (Regex.IsMatch(text, @"^those VT's$", Options))
            return new VCardTarget(VCardSide.Any, VCardPlace.Chosen, All: true);

        // "up to 2 evolved VT's your Opp. controls": the composed phrase with its owner behind it.
        if (Regex.Match(text, @"^(?<rest>.+?VT(?:'s)?) your Opp\. controls$", Options) is { Success: true } owned
            && ComposeTarget(owned.Groups["rest"].Value) is { Side: VCardSide.Any, Place: not (VCardPlace.Adjacent or VCardPlace.Subject or VCardPlace.This) } theirs)
            return theirs with { Side = VCardSide.Opponent };

        // "VT's adjacent to this VT that are Unlocked": this VTuber's Backstage neighbours (8.3.5), with the state named.
        if (Regex.Match(text, $@"^VT's adjacent to this VT(?: that are (?<state>{StateWords}))?$", Options) is { Success: true } beside)
            return new VCardTarget(VCardSide.You, VCardPlace.Adjacent, All: true,
                States: beside.Groups["state"].Success ? [StateOf(beside.Groups["state"].Value)] : null);

        // "VT's adjacent to empty board spots": every Backstage VTuber with an empty neighbouring spot (8.3.5).
        if (NextToEmptySpots.Match(text) is { Success: true } spots && ComposeTarget(spots.Groups["rest"].Value) is { Place: VCardPlace.Any } near)
            return near with { States = [.. near.States ?? [], VCardVtState.NextToEmptySpot] };
        return null;
    }

    private static readonly Regex AdjacentIs = new($@"^an adjacent VT is (?<state>{StateWords})$", Options);

    /// <summary>[hook from <c>ComposeCondition</c>] The conditions of this file; null when the phrase is none of them.</summary>
    private static VCardCondition? ReadChoices5Condition(string text)
    {
        if (Regex.IsMatch(text, @"^you moved any VT's this way$", Options))
            return new VCardCondition(VCardConditionKind.MovedThisWay);
        // "If you triggered a Bloom this turn": the turn history records every Bloom queued for the player (VCardRules.BloomQueued5).
        if (Regex.IsMatch(text, @"^you triggered a Bloom this turn$", Options))
            return new VCardCondition(VCardConditionKind.DidThisTurn, 1, TriggerKey("Bloom"));
        if (Regex.Match(text, @"^the discarded World was (?<not>not )?(?<e>Fire|Water|Grass|Platinum|Electric|Divine|Chaos|Neutral)$", Options) is { Success: true } worldWas)
            return new VCardCondition(VCardConditionKind.DiscardedWorldElement, worldWas.Groups["not"].Success ? 1 : 0, worldWas.Groups["e"].Value);
        if (Regex.IsMatch(text, @"^this card was drawn during your Opp's turn$", Options))
            return new VCardCondition(VCardConditionKind.EruptOnOpponentsTurn);
        if (Regex.Match(text, @"^the discarded VT was (?<e>Fire|Water|Grass|Platinum|Electric|Divine|Chaos|Neutral)$", Options) is { Success: true } vtWas)
            return new VCardCondition(VCardConditionKind.ThatCardElement, 0, vtWas.Groups["e"].Value);
        if (Regex.Match(text, @"^this Generated at least (?<n>twice|\d+ times)$", Options) is { Success: true } generated)
            return new VCardCondition(VCardConditionKind.GeneratedAtLeast, generated.Groups["n"].Value == "twice" ? 2 : int.Parse(generated.Groups["n"].Value.Split(' ')[0]));
        if (Regex.Match(text, @"^you control a (?<place>Backstage )?VT with a Passive$", Options) is { Success: true } passive)
            return new VCardCondition(VCardConditionKind.Exists, 1, Target: new VCardTarget(VCardSide.You,
                passive.Groups["place"].Success ? VCardPlace.Backstage : VCardPlace.Any, All: true, States: [VCardVtState.WithPassive]));
        if (Regex.Match(text, @"^you control more PL(?<n>8|9|10) VT's than your Opp\.?$", Options) is { Success: true } more)
            return new VCardCondition(VCardConditionKind.MoreOfLevelThanOpponent, int.Parse(more.Groups["n"].Value));
        if (Regex.IsMatch(text, @"^your Active VT has Elemental Advantage$", Options))
            return new VCardCondition(VCardConditionKind.ActiveHasElementalAdvantage);
        if (Regex.IsMatch(text, @"^the discarded World was played by your Opp\.?$", Options))
            return new VCardCondition(VCardConditionKind.DiscardedWorldOpponents);
        if (Regex.IsMatch(text, @"^that World is the same element as your Active VT$", Options))
            return new VCardCondition(VCardConditionKind.FoundSameElementAsActive);
        if (Regex.Match(text, @"^your Opp\. has (?<n>\d+) or less cards in their hand$", Options) is { Success: true } few)
            return new VCardCondition(VCardConditionKind.OpponentHandAtMost, int.Parse(few.Groups["n"].Value));
        if (AdjacentIs.Match(text) is { Success: true } adjacent)
            return new VCardCondition(VCardConditionKind.Exists, 1,
                Target: new VCardTarget(VCardSide.You, VCardPlace.Adjacent, All: true, States: [StateOf(adjacent.Groups["state"].Value)]));
        if (Regex.IsMatch(text, @"^this VT has an empty spot adjacent to it$", Options))
            return new VCardCondition(VCardConditionKind.Exists, 1,
                Target: new VCardTarget(VCardSide.You, VCardPlace.This, All: true, States: [VCardVtState.NextToEmptySpot]));
        if (Regex.IsMatch(text, @"^your Opp\. has an empty Backstage spot adjacent to that VT$", Options))
            return new VCardCondition(VCardConditionKind.Exists, 1,
                Target: new VCardTarget(VCardSide.Opponent, VCardPlace.Subject, All: true, States: [VCardVtState.NextToEmptySpot]));
        if (Regex.Match(text, @"^you control (?<n>\d+) Backstage VT's of the same Element$", Options) is { Success: true } same)
            return new VCardCondition(VCardConditionKind.SameElementBackstage, int.Parse(same.Groups["n"].Value));
        return null;
    }

    private static readonly Regex CannotTargetItself =
        new(@"^The (?<label>[A-Za-z ]+?) effect of (?<name>.+?) cannot target (?:herself|himself|itself|themselves)\.?$", Options);

    /// <summary>
    /// A printed clarification of the general form "The Positive effect of &lt;own name&gt; cannot target herself." (the lead's reading):
    /// every target of that keyword's lines excludes the card itself. A label that is no keyword gate refuses the card.
    /// </summary>
    private static List<VCardAbility> ClarifyChoices5(VCardCard card, List<VCardAbility> abilities)
    {
        static VCardInstruction Other(VCardInstruction step) => step.Target is { } target
            ? step with { Target = target with { Other = true } }
            : step.Kind == VCardInstructionKind.Unlock ? step with { Target = new VCardTarget(VCardSide.You, VCardPlace.Any, Other: true) } : step;

        foreach (var clarification in card.Clarifications)
        {
            if (CannotTargetItself.Match(clarification.Trim()) is not { Success: true } match
                || !string.Equals(match.Groups["name"].Value, card.Name, StringComparison.Ordinal))
                continue;
            if (!GateWords.TryGetValue(match.Groups["label"].Value, out var gate))
                throw new Refused(VCardRefusal.UnreadSentence, clarification, null);
            abilities = abilities.Select(ability => ability with
            {
                Lines = ability.Lines.Select(line => line.Gates.Any(each => each.Kind == gate)
                    ? line with { Steps = line.Steps.Select(Other).ToList(), OnFail = line.OnFail?.Select(Other).ToList() }
                    : line).ToList(),
            }).ToList();
        }

        return abilities;
    }

    /// <summary>
    /// [hook from <c>CountGreed</c>] "Greed 1. Crit: +1 PL to this VT.": Greed triggers the effect once for every X cards discarded
    /// (8.1 Greed), each time with its own Crit - one coin per trigger, each success runs the instructions once: a counted Crit whose
    /// count is the Greed triggers. Null for any other Greed line.
    /// </summary>
    private static VCardLine? GreedCrit5(VCardLine line)
    {
        if (line.Gates.Count(gate => gate.Kind == VCardGateKind.Crit) != 1 || line.Gates.Count(gate => gate.Kind == VCardGateKind.Greed) != 1
            || line.Gates.Any(gate => gate.Kind is VCardGateKind.Fuel or VCardGateKind.Invoke || gate is { Kind: VCardGateKind.Crit, Amount: > 1 }
                || gate is { Kind: VCardGateKind.Crit, Who: VCardSide.Opponent } || gate is { Kind: VCardGateKind.Crit, Count: not null })
            || line.OnFail is { Count: > 0 } || line.Steps.Count == 0
            || line.Steps.Any(step => step.Count is not null || step.Optional || step.Alternatives is not null || step.Kind == VCardInstructionKind.RevealTop))
            return null;
        return line with
        {
            Gates = line.Gates.Select(gate => gate.Kind == VCardGateKind.Crit ? gate with { Count = new VCardCount(VCardCountKind.GreedTimes) } : gate).ToList(),
            Steps = line.Steps.Select(step => step with { Count = new VCardCount(VCardCountKind.Successes) }).ToList(),
        };
    }

    /// <summary>
    /// [hook from <c>CountGreed</c>] "Greed(2): Remove a status effect or +1 PL to a VT you control that is Buffed.": every Greed trigger
    /// is the whole effect again (8.1), so the choice is made once per trigger. The target phrase after the last half closes both halves
    /// when the first is the bare "remove a status effect" (the status is removed from that VT). Null for any other Greed line.
    /// </summary>
    private static VCardLine? GreedChoice5(VCardLine line)
    {
        if (line.Gates.Count(gate => gate.Kind == VCardGateKind.Greed) != 1
            || line.Gates.Any(gate => gate.Kind is VCardGateKind.Crit or VCardGateKind.Fuel or VCardGateKind.Invoke)
            || line.OnFail is { Count: > 0 } || line.Steps is not [{ Kind: VCardInstructionKind.Choice, Chooser: VCardSide.You, Count: null, Optional: false } choice]
            || choice.Alternatives is not [[{ Kind: VCardInstructionKind.RemoveStatus } remove], [{ Kind: VCardInstructionKind.PowerLevel, Count: null, Optional: false, Target: { All: false } target } power]])
            return null;
        VCardInstruction[] removeThere = [new VCardInstruction(VCardInstructionKind.RemoveStatusOn, remove.Text, 1, target)];
        return line with
        {
            Steps = [choice with { Kind = VCardInstructionKind.ChoicePerTrigger, Amount = 1, Count = new VCardCount(VCardCountKind.GreedTimes), Alternatives = [removeThere, [power]] }],
        };
    }

    /// <summary>
    /// [hook from the condition-before-keyword reader] A Tide head after a condition reads both: the condition is about what the
    /// sentence before did ("If the discarded World was not Water, Low Tide: ..."), the Tide is the turn of the round (8.1). Only
    /// for the conditions on what this effect discarded, which no other phrasing prints before a Tide.
    /// </summary>
    private static bool TideAfterCondition5(VCardCondition condition) => condition.Kind is VCardConditionKind.DiscardedWorldElement;

    /// <summary>The first half of "X or Crit: Y": "remove a status effect on this VT" (the VTuber's own status tokens), or plain
    /// instructions that ask nothing (Coin Pile, Draw, Generate). Null for anything else.</summary>
    private static IReadOnlyList<VCardInstruction>? ReadOrCritHalf(string text, string sentence)
    {
        if (Regex.IsMatch(text.Trim(), @"^remove a status effect on this VT$", Options))
            return [new VCardInstruction(VCardInstructionKind.RemoveStatusOn, text.Trim(), 1, new VCardTarget(VCardSide.You, VCardPlace.This))];
        try
        {
            var steps = ReadSteps(text, sentence);
            return steps.Count > 0 && steps.All(step => step.Kind is VCardInstructionKind.CoinPile or VCardInstructionKind.Draw or VCardInstructionKind.Generate)
                ? steps
                : null;
        }
        catch (Refused)
        {
            return null;
        }
    }
}
