// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.RegularExpressions;

namespace TCGEngine.Games.VCard;

/// <summary>[final8] The facts of round r1226 (Chibidoki, D.A.D., Sweet Doughmain, Chat, Doki's True Form).</summary>
public static class VCardFinal8
{
    /// <summary>A World's "When a player evolves a VT, instead of drawing, +1 PL to a different VT for every card they would have drawn." (the amount per card).</summary>
    public const string EvolveDrawToPl = "final8-evolve-draw-to-pl";

    /// <summary>On a Feed instruction (<c>Token</c> Food): the Food it places is this card's, remembered so "When this Food is discarded" triggers.</summary>
    public const string FoodMark = "final8-food-mark";
}

/// <summary>[final8] Sentences of round r1226, each read whole.</summary>
public sealed partial class VCardEffectReader
{
    private static readonly Regex EvolveDrawToPl8 = new(
        @"^When (?:a player evolves|you evolve) a VT, instead of drawing, \+(?<n>\d+) PL to a different VT for every card (?:they|you) would have drawn\.?$", Options);

    /// <summary>
    /// [hook from <c>ReadPassive</c>, before <c>Final6Rule</c>] Sweet Doughmain's rule: the evolution's draw (4.1.1.5b, 4.1.1.6b) is
    /// replaced while it is the Active World - a standing rule, not a triggered effect (the draw it replaces is a rules step).
    /// </summary>
    private static VCardLine? Final8Rule(string sentence, bool world)
    {
        if (!world || EvolveDrawToPl8.Match(sentence.Trim()) is not { Success: true } rule)
            return null;
        return new VCardLine(sentence.Trim(), [], null,
            [new VCardInstruction(VCardInstructionKind.Standing, sentence.Trim(), int.Parse(rule.Groups["n"].Value), Token: VCardStanding.Rule,
                Fact: VCardFinal8.EvolveDrawToPl)]);
    }

    private static readonly Regex PairingChanged8 = new(@"^When this Mascot changes which VT it is Paired with,\s*(?<rest>.+)$", Options);

    /// <summary>[hook from <c>HeadOf</c>] Chat's head: "When this Mascot changes which VT it is Paired with, ..." (VCardTrigger.PairingChanged8).</summary>
    private static HeadMatch? Final8Head(string sentence, bool world) =>
        !world && PairingChanged8.Match(sentence.Trim()) is { Success: true } head
            ? new HeadMatch(VCardTrigger.PairingChanged8, head.Groups["rest"].Value)
            : null;

    private static readonly Regex ThisFoodDiscarded8 = new(@"^When this Food is discarded,\s*(?<rest>.+)$", Options);

    /// <summary>
    /// [hook from <c>ReadLockWithRules</c>] Doki's True Form: "Feed a VT. When this Food is discarded, X." - the printed clarification
    /// (only the Food this card creates triggers it) makes the Feed's Food a marked one (<see cref="VCardFinal8.FoodMark"/>) and X an
    /// ability of its own (<see cref="VCardTrigger.FoodDiscarded8"/>). Null when the sentence is not such a head; a head without a Feed
    /// before it refuses the card.
    /// </summary>
    private VCardAbility? ReadFoodDiscarded8(string sentence, IReadOnlyList<string> before)
    {
        if (ThisFoodDiscarded8.Match(sentence.Trim()) is not { Success: true } head)
            return null;
        if (!before.Any(earlier => Regex.IsMatch(earlier, @"^Feed\b", Options)))
            throw new Refused(VCardRefusal.UnreadSentence, sentence, null);
        return new VCardAbility(VCardTrigger.FoodDiscarded8, ReadLines([head.Groups["rest"].Value]));
    }

    /// <summary>The Lock effect's lines with every Feed marked as this card's Food (only when the card prints "When this Food is discarded").</summary>
    private static IReadOnlyList<VCardLine> MarkFood8(IReadOnlyList<VCardLine> lines)
    {
        var marked = lines.Select(line => line with
        {
            Steps = line.Steps.Select(step => step is { Kind: VCardInstructionKind.Token, Token: VCardTokens.Food, Fact: null }
                ? step with { Fact = VCardFinal8.FoodMark } : step).ToList(),
        }).ToList();
        if (!marked.SelectMany(line => line.Steps).Any(step => step.Fact == VCardFinal8.FoodMark))
            throw new Refused(VCardRefusal.UnreadSentence, "When this Food is discarded", null);
        return marked;
    }

    /// <summary>[hook from <c>Read</c>, after <c>PrepareChoices5</c>] D.A.D.'s two sentences are one effect: the flips and what a heads gives.</summary>
    private static IReadOnlyList<string> PrepareFinal8(IReadOnlyList<string> sentences)
    {
        var result = new List<string>(sentences.Count);
        foreach (var sentence in sentences)
        {
            if (result.Count > 0 && FlipHead8.IsMatch(result[^1]) && FlipGain8.IsMatch(sentence))
                result[^1] = $"{result[^1]} {sentence}";
            else
                result.Add(sentence);
        }

        return result;
    }

    private static readonly Regex FlipHead8 = new(
        @"^Each player chooses a Backstage VT they control and take turns flipping a coin, starting with the Active player\.?$", Options);

    private static readonly Regex FlipGain8 = new(@"^\+\d+ PL to those VT['’]s for every heads flipped by that player\.?$", Options);

    private static readonly Regex FlipLine8 = new(
        @"^Each player chooses a Backstage VT they control and take turns flipping a coin, starting with the Active player\.\s*\+(?<n>\d+) PL to those VT['’]s for every heads flipped by that player\.?$",
        Options);

    /// <summary>
    /// [hook from <c>ReadLines</c>, before <c>ReadFinal6Line</c>] D.A.D. (the lead's reading, r1226): each player chooses a Backstage VT
    /// they control, the active player first, both before the first coin; then each player who chose flips one coin, the active player
    /// first, and a heads gives that player's VT +N PL. A plain coin flip, not a Crit (8.1 Crit is a keyword this card does not print).
    /// </summary>
    private static IReadOnlyList<VCardLine>? ReadFinal8Line(string body, string sentence, IReadOnlyList<VCardGate> gates, VCardCondition? early, bool continues)
    {
        if (FlipLine8.Match(body.Trim()) is not { Success: true } flip)
            return null;
        return
        [
            new VCardLine(sentence, gates, early,
                [new VCardInstruction(VCardInstructionKind.FlipForChosen8, body.Trim(), int.Parse(flip.Groups["n"].Value),
                    new VCardTarget(VCardSide.You, VCardPlace.Backstage))], Continues: continues),
        ];
    }

    /// <summary>
    /// [hook from <c>ReadTarget</c>] "VT's adjacent to a VT of the same element" (Chibidoki): every VTuber on either board with a
    /// Backstage neighbour (8.3.5) of its own Element - each once, however many such neighbours it has.
    /// </summary>
    private static VCardTarget? ReadFinal8Target(string text) =>
        Regex.IsMatch(text, @"^VT['’]s adjacent to a VT of the same element$", Options)
            ? new VCardTarget(VCardSide.Any, VCardPlace.Any, All: true, States: [VCardVtState.AdjacentSameElement8])
            : null;
}
