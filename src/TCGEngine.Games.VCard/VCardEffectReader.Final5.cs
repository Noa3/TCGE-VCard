// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.RegularExpressions;

namespace TCGEngine.Games.VCard;

/// <summary>
/// [final] The last open cards of round r1223: event heads that name the attached Ally or the discarded status effect, the count of
/// attached Allies a player discarded, and the restrictions that bind a player's plays, moves and attachments. Every shape is one
/// explicit regular expression; no card name or id appears here.
/// </summary>
public sealed partial class VCardEffectReader
{
    // "If this is your Active VT and you discarded 2 or more attached Allies this turn, +2 PL to this VT and Crit: Return an Ally
    // from your discard pile to your deck." - the instruction before "and Crit:" runs when the condition holds, the Crit (8.1)
    // decides the one after it.
    private static readonly Regex ConditionPlAndCrit5 = new(@"^If (?<cond>[^,]+), (?<before>[+-]\d+ PL to this VT) and Crit: (?<then>(?!On )[^.]+)$", Options);

    // "After your Opp. attaches an Ally with Lock to a VT they control, ...": the attached Ally is the event's card (4.1.3.5c: an
    // Ally is only ever attached to a VTuber its player controls).
    private static readonly Regex OpponentAttachesLockAlly5 = new(@"^(?<when>When|After) your Opp\. attaches an Ally with Lock to a VT they control,\s*(?<rest>.+)$", Options);

    // "After your Opp. discards one or more status effects from a VT or board spot they control, -1 PL to that VT or the VT on that
    // board spot, and your Opp. discards the top card of their deck."
    private static readonly Regex OpponentDiscardsStatuses5 = new(
        @"^After your Opp\. discards one or more status effects from a VT or board spot they control,\s*(?<rest>.+)$", Options);

    /// <summary>[hook from <c>EventHead5</c>] The event heads of this file; null when none.</summary>
    private static HeadMatch? Final5Head(string sentence, bool world)
    {
        if (world)
            return null;
        Match m;
        if ((m = OpponentAttachesLockAlly5.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value, Before: IsWhen5(m),
                Watch: new VCardWatch(VCardWatchEvents.AllyAttached, VCardSide.Opponent, WithLock: true));
        // "that VT or the VT on that board spot": the VTuber the status left, or the one standing on the spot it left (the event's card).
        if ((m = OpponentDiscardsStatuses5.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch,
                m.Groups["rest"].Value.Replace("that VT or the VT on that board spot", "that VT", StringComparison.OrdinalIgnoreCase),
                Watch: new VCardWatch(VCardWatchEvents.StatusDiscarded, VCardSide.Opponent));
        return null;
    }

    /// <summary>[hook from <c>ReadLines</c>] A sentence of this file read as whole lines; null when it is none of them.</summary>
    private static IReadOnlyList<VCardLine>? ReadFinal5Line(string body, string sentence, IReadOnlyList<VCardGate> gates, bool continues)
    {
        if (ConditionPlAndCrit5.Match(body) is { Success: true } plAndCrit && ReadCondition(plAndCrit.Groups["cond"].Value) is { } condition)
        {
            var before = ReadSteps(plAndCrit.Groups["before"].Value, sentence);
            var then = ReadSteps(plAndCrit.Groups["then"].Value, sentence);
            if (before.Count == 0 || then.Count == 0)
                return null;
            return
            [
                new VCardLine(sentence, gates, condition, before, Continues: continues),
                new VCardLine(sentence, [.. gates, new VCardGate(VCardGateKind.Crit, 1)], null, then, Continues: true),
            ];
        }

        // "-1 PL to that VT, and your Opp. discards the top card of their deck": two instructions joined by "and" (no comma condition,
        // 4.5.2.2) - the discard happens when no VT stands on the spot the status left.
        if (Regex.Match(body, @"^(?<pl>[+-]\d+ PL to that VT), and (?<rest>your Opp\. discards the top card of their deck)$", Options) is { Success: true } both)
        {
            var pl = ReadSteps(both.Groups["pl"].Value, sentence);
            var mill = ReadSteps(both.Groups["rest"].Value, sentence);
            if (pl.Count == 0 || mill.Count == 0)
                return null;
            return
            [
                new VCardLine(sentence, gates, null, pl, Continues: continues),
                new VCardLine(sentence, gates, null, mill, Continues: true),
            ];
        }

        return null;
    }

    /// <summary>[hook from <c>ReadPlainInstruction</c>] The single instructions of this file; null when the clause is none of them.</summary>
    private static VCardInstruction? ReadFinal5Instruction(string text)
    {
        // 8.1 Undertow: the attached Ally the event named is forced into a Locked state; its Lock effect does not run.
        if (Regex.IsMatch(text, @"^Undertow the attached Ally$", Options))
            return new VCardInstruction(VCardInstructionKind.UndertowSubject, text, 1, new VCardTarget(VCardSide.Opponent, VCardPlace.Subject));
        // "your Opp. discards the top card of their deck": a Mill of the opponent's deck, resolved as this card's effect.
        if (Regex.IsMatch(text, @"^your Opp\. discards the top card of their deck$", Options))
            return new VCardInstruction(VCardInstructionKind.Mill, text, 1, Side: VCardSide.Opponent);
        return null;
    }

    /// <summary>[hook from <c>ReadCondition</c>] The conditions of this file, or null.</summary>
    private static VCardCondition? ReadFinal5Condition(string text)
    {
        // The lead's reading (r1223): only attached Allies the player's own effects discarded, those discarded with their VTuber too.
        if (Regex.Match(text, @"^you discarded (?<n>\d+|two) or more attached Allies this turn$", Options) is { Success: true } allies)
            return new VCardCondition(VCardConditionKind.DidThisTurn, ToNumber(allies.Groups["n"].Value), VCardRules.AlliesDiscardedFact5);
        if (Regex.Match(text, @"^this is your Active VT and (?<rest>you .+)$", Options) is { Success: true } active
            && ReadCondition(active.Groups["rest"].Value) is { } also)
            return new VCardCondition(VCardConditionKind.ThisIsActive, And: also);
        return null;
    }
}
