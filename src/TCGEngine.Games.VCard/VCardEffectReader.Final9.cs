// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.RegularExpressions;

namespace TCGEngine.Games.VCard;

/// <summary>[final9] The standing rule of Artist Alley: the first discard of each player each turn may be returned to the deck by a Crit.</summary>
public static class VCardFinal9
{
    /// <summary>
    /// A World's "The first time each turn a player discards a card from their hand or deck, they may Crit: That player returns the
    /// discarded card to their deck instead." (a replacement: <c>VCardRules.Effects.Final9.cs</c>).
    /// </summary>
    public const string DiscardReturn = "final9-discard-return";
}

/// <summary>[final9] The sentence of Artist Alley, read whole.</summary>
public sealed partial class VCardEffectReader
{
    // On a World the reader has turned "they may Crit" into "you may Crit" and "That player returns" into "returns" (8.3.3.3,
    // WorldPerspective); both forms are matched, so that the sentence reads the same before and after that step.
    private static readonly Regex DiscardReturn9 = new(
        @"^The first time each turn a player discards a card from (?:their|your) hand or deck, (?:they|you) may Crit: (?:That player )?returns? the discarded card to (?:their|your) deck instead\.?$",
        Options);

    /// <summary>
    /// [hook from <c>ReadPassive</c>] Artist Alley's rule on a World, or null. The whole sentence is one standing rule: its "Crit" is
    /// the rule's own (a question and a coin before the card moves), not a line gate.
    /// </summary>
    private static VCardLine? Final9Rule(string sentence, bool world)
    {
        if (!world || !DiscardReturn9.IsMatch(sentence.Trim()))
            return null;
        return new VCardLine(sentence.Trim(), [], null,
            [new VCardInstruction(VCardInstructionKind.Standing, sentence.Trim(), 0, Token: VCardStanding.Rule, Fact: VCardFinal9.DiscardReturn)]);
    }
}
