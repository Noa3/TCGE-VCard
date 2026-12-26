// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.RegularExpressions;

namespace TCGEngine.Games.VCard;

/// <summary>[final7] The standing rule of WIP: the first time a player fails a Crit on their turn they may attempt it again.</summary>
public static class VCardFinal7
{
    /// <summary>A World's "The first time a player fails a Crit on their turn, they may attempt that Crit again. If they do, -1 PL to a VT they control." (the amount is the signed Power Level change).</summary>
    public const string CritRetry = "final7-crit-retry";
}

/// <summary>[final7] Sentences of WIP, read whole: the rule and the price sentence that completes it.</summary>
public sealed partial class VCardEffectReader
{
    private static readonly Regex CritRetry7 = new(
        @"^The first time a player fails a Crit on your turn, you may attempt that Crit again\.?$", Options);

    private static readonly Regex CritRetryPrice7 = new(
        @"^If you do, (?<pl>[+-]\d+) PL to a VT you control\.?$", Options);

    /// <summary>
    /// [hook from <c>ReadPassive</c>] A standing World rule of this round, or null. On a World "their turn" reads "your turn"
    /// and "they may" "you may" (8.3.3.3), so the sentence is matched as read. The price sentence completes it (<see cref="Final7Cap"/>).
    /// </summary>
    private static VCardLine? Final7Rule(string sentence, bool world, bool ally)
    {
        if (!world || !CritRetry7.IsMatch(sentence.Trim()))
            return null;
        return new VCardLine(sentence.Trim(), [], null,
            [new VCardInstruction(VCardInstructionKind.Standing, sentence.Trim(), 0, Token: VCardStanding.Rule, Fact: VCardFinal7.CritRetry)]);
    }

    /// <summary>
    /// [hook from <c>ReadPassive</c>, right after <see cref="Final7Rule"/>] "If you do, -1 PL to a VT you control." gives the
    /// retry its price (signed, as printed); null when the line before is no retry without one.
    /// </summary>
    private static VCardLine? Final7Cap(string sentence, IReadOnlyList<VCardLine> before)
    {
        if (before.Count == 0
            || before[^1].Steps is not [{ Kind: VCardInstructionKind.Standing, Token: VCardStanding.Rule, Fact: VCardFinal7.CritRetry, Amount: 0 } retry]
            || CritRetryPrice7.Match(sentence.Trim()) is not { Success: true } price)
            return null;
        var pl = int.Parse(price.Groups["pl"].Value, System.Globalization.NumberStyles.AllowLeadingSign,
            System.Globalization.CultureInfo.InvariantCulture);
        return before[^1] with { Text = $"{before[^1].Text} {sentence.Trim()}", Steps = [retry with { Amount = pl }] };
    }

    /// <summary>[hook from <c>ReadPassive</c>] A retry whose "If you do, ..." price never came is refused, not run for free.</summary>
    private static void RequireFinal7(IReadOnlyList<VCardLine> statics)
    {
        if (statics.FirstOrDefault(line => line.Steps is [{ Fact: VCardFinal7.CritRetry, Amount: 0 }]) is { } open)
            throw new Refused(VCardRefusal.UnreadSentence, open.Text, null);
    }
}
