// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.RegularExpressions;

namespace TCGEngine.Games.VCard;

/// <summary>[final6] The standing rules of the last round of r1223, the facts the rules read (VCardRules.Effects.Final6.cs).</summary>
public static class VCardFinal6
{
    /// <summary>A World's "Players must discard 1 card from their hand before playing a Boost." (the amount is the cards).</summary>
    public const string BoostDiscard = "final6-boost-discard";

    /// <summary>An Ally's "While attached to your Active VT, it cannot move or swap.": its host stays where it is while it is the Active VT.</summary>
    public const string AnchorsActive = "final6-anchors-active";

    /// <summary><see cref="VCardInstruction.Fact"/> of a <see cref="VCardInstructionKind.DiscardAlly"/> that takes another Ally attached to
    /// this VT (the card's own host), not one from another VT.</summary>
    public const string SameVtAlly = "final6-same-vt-ally";

    /// <summary>An Ally's "Additional Allies cannot be attached to this VT.": no further Ally is attached to its host.</summary>
    public const string NoMoreAllies = "final6-no-more-allies";

    /// <summary>A Lock's "If your Opp. targets a VT you control with a Boost next turn, it must be this VT.": a standing effect on the
    /// opponent's next turn that remembers this VTuber.</summary>
    public const string BoostOnlyThis = "final6-boost-only-this";

    /// <summary>A Havoc's "When your Opp. attempts to search their deck this turn, they must Crit: On fail, they do not search.": a
    /// turn-long restriction (<see cref="VCardInstructionKind.Restrict"/>) on the opponent.</summary>
    public const string SearchCrit = "final6-search-crit";

    /// <summary>An Ally's "While attached to your Active VT, +1 PL to this VT when you attach an Ally to a Backstage VT. (Max: +3 PL)"
    /// (the amount is the most it gives, counted on the card).</summary>
    public const string BackstageAttachPl = "final6-backstage-attach-pl";
}

/// <summary>
/// [final6] Sentences of the last round of r1223, each read whole: a standing rule while the card is out (a World's, an Ally's) or
/// a turn-long rule a Lock or a Havoc writes. No card name or id appears here.
/// </summary>
public sealed partial class VCardEffectReader
{
    private static readonly Regex BoostDiscard6 = new(
        @"^(?:Players|You) must discard 1 card from (?:their|your) hand before playing a Boost\.?$", Options);

    private static readonly Regex DiscardAnotherAlly6 = new(
        @"^(?<may>You may )discard another Ally attached to this VT, (?<rest>[+-]\d+ PL to this VT)$", Options);

    /// <summary>
    /// [hook from <c>ReadLines</c>, after the gates] A sentence body of this round read whole, or null. "You may discard another Ally
    /// attached to this VT, +1 PL to this VT." reads like "you may discard an additional Ally from another VT you control, ..." (the
    /// comma ties the Power Level to the discard, 4.5.2.2), its discard taking an Ally from the card's own host instead.
    /// </summary>
    private static readonly Regex BoostOnlyThis6 = new(@"^If your Opp\. targets a VT you control with a Boost next turn, it must be this VT$", Options);

    private static readonly Regex SearchCrit6 = new(
        @"^When your Opp\. attempts to search their deck this turn, they must Crit: On fail, they do not search$", Options);

    private static IReadOnlyList<VCardLine>? ReadFinal6Line(string body, string sentence, IReadOnlyList<VCardGate> gates, VCardCondition? early, bool continues)
    {
        // Only as a Havoc's turn-long effect (8.1 Havoc: "this turn" is the opponent's turn it fires on).
        if (early is null && gates.Any(gate => gate.Kind == VCardGateKind.Havoc) && SearchCrit6.IsMatch(body))
            return [new VCardLine(sentence, gates, null, [new VCardInstruction(VCardInstructionKind.Restrict, body, 1, Side: VCardSide.Opponent,
                Fact: VCardFinal6.SearchCrit)], Continues: continues)];

        // The whole sentence is one standing effect: its "If" names the moment the rule acts, not a condition read now.
        if (early is null && BoostOnlyThis6.IsMatch(body))
            return [new VCardLine(sentence, gates, null, [new VCardInstruction(VCardInstructionKind.Standing, body, 1, Side: VCardSide.Opponent,
                Token: VCardStanding.NextTurn, Fact: VCardFinal6.BoostOnlyThis)], Continues: continues)];

        if (early is null && DiscardAnotherAlly6.Match(body) is { Success: true } another)
        {
            var steps = ReadSteps($"{another.Groups["may"].Value}discard an additional Ally from another VT you control, {another.Groups["rest"].Value}", sentence);
            if (steps is not [{ Kind: VCardInstructionKind.DiscardAlly } discard, { Kind: VCardInstructionKind.PowerLevel } power])
                return null;
            return [new VCardLine(sentence, gates, null, [discard with { Text = "discard another Ally attached to this VT", Fact = VCardFinal6.SameVtAlly }, power],
                Continues: continues)];
        }

        return null;
    }

    private static readonly Regex NoMoreAllies6 = new(@"^Additional Allies cannot be attached to this VT\.?$", Options);

    private static readonly Regex BackstageAttachPl6 = new(
        @"^While attached to your Active VT, \+1 PL to this VT when you attach an Ally to a Backstage VT\.?(?:\s*\(Max: \+(?<max>\d+) PL\)\.?)?$", Options);

    private static readonly Regex PlMax6 = new(@"^\(Max: \+(?<max>\d+) PL\)\.?$", Options);

    /// <summary>
    /// [hook from <c>ReadPassive</c>] "(Max: +3 PL)" printed as a sentence of its own after the attach bonus: the bonus's most, or null
    /// when the line before is no attach bonus without one.
    /// </summary>
    private static VCardLine? Final6Cap(string sentence, IReadOnlyList<VCardLine> before) =>
        PlMax6.Match(sentence.Trim()) is { Success: true } max && before.Count > 0
        && before[^1].Steps is [{ Kind: VCardInstructionKind.Standing, Fact: VCardFinal6.BackstageAttachPl, Amount: 0 } bonus]
            ? before[^1] with { Text = $"{before[^1].Text} {sentence.Trim()}", Steps = [bonus with { Amount = int.Parse(max.Groups["max"].Value) }] }
            : null;

    /// <summary>[hook from <c>ReadPassive</c>] An attach bonus whose "(Max: ...)" never came is refused, not run without a limit.</summary>
    private static void RequireFinal6(IReadOnlyList<VCardLine> statics)
    {
        if (statics.FirstOrDefault(line => line.Steps is [{ Fact: VCardFinal6.BackstageAttachPl, Amount: 0 }]) is { } open)
            throw new Refused(VCardRefusal.UnreadSentence, open.Text, null);
    }

    private static readonly Regex AnchorsActive6 = new(@"^While attached to your Active VT, it cannot move or swap\.?$", Options);

    /// <summary>
    /// [hook from <c>ReadPassive</c> and <c>ReadAlly</c>, before the heads] A standing rule of the card while it is out, or null. On a World "Players"
    /// reads "You" and "their hand" "your hand" (8.3.3.3), so both spellings are read.
    /// </summary>
    private static VCardLine? Final6Rule(string sentence, bool world, bool ally)
    {
        var text = sentence.Trim();
        if (world && BoostDiscard6.IsMatch(text))
            return new VCardLine(text, [], null, [new VCardInstruction(VCardInstructionKind.Standing, text, 1, Token: VCardStanding.Rule, Fact: VCardFinal6.BoostDiscard)]);
        if (ally && NoMoreAllies6.IsMatch(text))
            return new VCardLine(text, [], null, [new VCardInstruction(VCardInstructionKind.Standing, text, 1, Token: VCardStanding.Rule, Fact: VCardFinal6.NoMoreAllies)]);
        // Without its "(Max: ...)" yet the amount is 0; the next sentence gives it (Final6Cap), or the card is refused (RequireFinal6).
        if (ally && BackstageAttachPl6.Match(text) is { Success: true } bonus)
            return new VCardLine(text, [], null, [new VCardInstruction(VCardInstructionKind.Standing, text,
                bonus.Groups["max"].Success ? int.Parse(bonus.Groups["max"].Value) : 0, Token: VCardStanding.Rule, Fact: VCardFinal6.BackstageAttachPl)]);
        if (ally && AnchorsActive6.IsMatch(text))
            return new VCardLine(text, [], null, [new VCardInstruction(VCardInstructionKind.Standing, text, 1, Token: VCardStanding.Rule, Fact: VCardFinal6.AnchorsActive)]);
        return null;
    }
}
