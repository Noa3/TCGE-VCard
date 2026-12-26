// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.RegularExpressions;

namespace TCGEngine.Games.VCard;

/// <summary>
/// Round 4 vocabulary of engineer cards3: the Reinforcement bodies (Snack Cat, Frouge Ambush, Energy Feedback, Green Gang),
/// Cancel (8.3.4: Reaper, Pool Party Droid, Cash Withdraw) and Immediate copies (4.6.1: Doppelganger). Every shape is one
/// explicit regular expression; a clause that matches none stays unread and its card refused.
/// </summary>
public sealed partial class VCardEffectReader
{
    private static readonly Regex SearchRevealAdd = new(
        @"^search your deck for (?:a|an) (?<filter>[A-Za-z0-9 ]+?),? reveal it,? and add it to your hand$", Options);

    private static readonly Regex DiscardAllyOfActive = new(@"^discard (?:1|an|one) Ally attached to (?:your Opp's|their) Active VT$", Options);
    private static readonly Regex CancelIts = new(@"^cancel its effect,? (?:and |then )+discard it$", Options);
    private static readonly Regex CopyIt = new(@"^play this as a copy of it immediately$", Options);
    private static readonly Regex StopTheLock = new(@"^that VT does not Lock and cannot be Locked this turn$", Options);
    private static readonly Regex GenerateNextTurn = new(@"^Generate\s*\((?<n>\d+)\) at the start of your next turn$", Options);
    private static readonly Regex ReturnAllyToHand = new(@"^return an Ally you control to your hand$", Options);

    // The effect-event Reinforcements (4.6.3.1 "or Effect being triggered"): Restraining Order, Let's Play, Shift D.
    private static readonly Regex StopMoving = new(@"^stop them from moving$", Options);
    private static readonly Regex MoveAppliedStatus = new(@"^move it to a different spot or VT you control$", Options);
    private static readonly Regex CopyTriggeredEffect = new(@"^copy its effect and trigger it immediately$", Options);
    private static readonly Regex NoAnotherReinforcement = new(@"^you cannot play another Reinforcement this turn$", Options);
    private static readonly Regex AttemptCritAgain = new(@"^they must attempt that Crit again$", Options);

    // Havoc's turn-long Effects (8.1): restrictions on the opponent for the turn the Havoc fires on (VCardRestrictions).
    private static readonly (Regex Sentence, string Restriction)[] Restrictions =
    [
        (new Regex(@"^your Opp\. cannot trigger Snaps this turn$", Options), VCardRestrictions.NoSnaps),
        (new Regex(@"^your Opp\. cannot draw more than (?<n>\d+) cards this turn$", Options), VCardRestrictions.DrawCap),
        (new Regex(@"^your Opp\. cannot attach Allies to their Active VT this turn$", Options), VCardRestrictions.NoAlliesOnActive),
        (new Regex(@"^your Opp\. cannot attach Allies to any VT they control this turn$", Options), VCardRestrictions.NoAllies),
        (new Regex(@"^your Opp's Passives do not trigger their effects this turn$", Options), VCardRestrictions.NoPassives),
        (new Regex(@"^your Opp\. draws (?<n>\d+|one) extra cards? when evolving VT['\u2019]s this turn$", Options), VCardRestrictions.EvolveExtraDraw),
    ];

    // 8.2.2.5 moving Allies: "Move an Ally you control to a different VT you control", "Move an Opp's Ally to a different Opp's VT",
    // "move an Ally attached to an Opp's VT to a different VT they control", "move this Ally to a Backstage VT you control",
    // "Attach one of your discarded Ally's to a Backstage VT you control".
    private static readonly Regex MoveOwnAlly = new(@"^move an (?:attached )?Ally you control to a different VT you control$", Options);
    private static readonly Regex MoveOppAlly = new(
        @"^move (?:an Opp's Ally to a different Opp's VT|an Ally attached to an Opp's VT to a different VT they control)$", Options);
    private static readonly Regex MoveThisAlly = new(@"^move this Ally to a Backstage VT you control$", Options);
    private static readonly Regex AttachDiscardedAlly = new(@"^attach one of your discarded Ally['\u2019]s to a Backstage VT you control$", Options);

    // 8.1 Corrupt: "This VT Corrupts your Mascot", "A VT you control Corrupts your Mascot", "a Backstage VT you control
    // Corrupts your Mascot", "A VT you control Corrupts this Mascot".
    private static readonly Regex CorruptsMascot = new(
        @"^(?<who>this VT|(?:a|1|one) VT you control|(?:a|1|one) Backstage VT you control) Corrupts (?<mascot>your|this) Mascot$", Options);

    /// <summary>The single instructions of this file; null when the clause is none of them.</summary>
    private static VCardInstruction? ReadCards3Instruction(string text)
    {
        Match match;

        // 8.2.1.4/8.2.1.6: a card drawn by a search is revealed and goes to the hand - the plain search says the same.
        if ((match = SearchRevealAdd.Match(text)).Success)
        {
            var filter = ReadFilter(match.Groups["filter"].Value);
            return filter is null ? null : new VCardInstruction(VCardInstructionKind.Search, text, 1, Filter: filter);
        }

        if (DiscardAllyOfActive.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.DiscardAttachedAlly, text, 1, new VCardTarget(VCardSide.Opponent, VCardPlace.Active),
                Side: VCardSide.Opponent);
        if (CancelIts.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.CancelAnswered, text, 1);
        if (CopyIt.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.CopyAnswered, text, 1);
        if (StopTheLock.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.CancelLock, text, 1, new VCardTarget(VCardSide.Any, VCardPlace.Subject));
        if ((match = GenerateNextTurn.Match(text)).Success)
            return new VCardInstruction(VCardInstructionKind.GenerateNextTurn, text, int.Parse(match.Groups["n"].Value));
        if (ReturnAllyToHand.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.ReturnAllyToHand, text, 1);
        if (StopMoving.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.StopEvent, text, 1);
        if (MoveAppliedStatus.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.MoveStatus, text, 1);
        if (CopyTriggeredEffect.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.CopyTriggered, text, 1);
        if (NoAnotherReinforcement.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.NoMoreReinforcements, text, 1);
        if (AttemptCritAgain.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.RepeatCrit, text, 1);

        foreach (var (sentence, restriction) in Restrictions)
        {
            if (sentence.Match(text) is not { Success: true } restricted)
                continue;
            var amount = restricted.Groups["n"].Success ? ToNumber(restricted.Groups["n"].Value) : 1;
            return new VCardInstruction(VCardInstructionKind.Restrict, text, amount, Side: VCardSide.Opponent, Fact: restriction);
        }

        // For the Alliance: "discard this Ally if it is attached to your Active VT" (the condition reads after it).
        if (Regex.IsMatch(text, @"^discard this Ally$", Options))
            return new VCardInstruction(VCardInstructionKind.DiscardThisAlly, text, 1);

        if (MoveOwnAlly.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.MoveAlly, text, 1, new VCardTarget(VCardSide.You, VCardPlace.Any));
        if (MoveOppAlly.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.MoveAlly, text, 1, new VCardTarget(VCardSide.Opponent, VCardPlace.Any), Side: VCardSide.Opponent);
        if (MoveThisAlly.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.MoveAlly, text, 1, new VCardTarget(VCardSide.You, VCardPlace.Backstage), Fact: VCardRules.ThisAllyFact);
        if (AttachDiscardedAlly.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.MoveAlly, text, 1, new VCardTarget(VCardSide.You, VCardPlace.Backstage), Fact: VCardRules.FromDiscardFact);

        if ((match = CorruptsMascot.Match(text)).Success)
        {
            var who = match.Groups["who"].Value;
            var target = who.StartsWith("this", StringComparison.OrdinalIgnoreCase)
                ? new VCardTarget(VCardSide.You, VCardPlace.This)
                : new VCardTarget(VCardSide.You, who.Contains("Backstage", StringComparison.OrdinalIgnoreCase) ? VCardPlace.Backstage : VCardPlace.Any);
            return new VCardInstruction(VCardInstructionKind.Corrupt, text, 1, target,
                Fact: match.Groups["mascot"].Value.Equals("this", StringComparison.OrdinalIgnoreCase) ? VCardRules.ThisMascotFact : null);
        }

        return ReadTriggers5Instruction(text); // [v1] VCardEffectReader.Triggers5.cs
    }

    /// <summary>
    /// The cancelling costs (8.3.4): "discard 1 Support from your hand of the same subtype to cancel theirs" (Pool Party
    /// Droid) and "discard this Ally to cancel the Reinforcement" (Cash Withdraw) - the discard is the cost, the cancel its
    /// consequence (4.5.2.2); a "may" before them makes the discard optional.
    /// </summary>
    private static IReadOnlyList<VCardInstruction>? ReadCards3Compound(string text)
    {
        if (Regex.IsMatch(text, @"^discard (?:a|1|one) Support from your hand of the same subtype to cancel theirs$", Options))
        {
            return
            [
                new VCardInstruction(VCardInstructionKind.DiscardFromHand, text, 1,
                    Filter: new VCardCardFilter([VCardCardKind.Support], SameSubtypeAsAnswered: true)),
                new VCardInstruction(VCardInstructionKind.CancelAnswered, text, 1),
            ];
        }

        // "Both players may move an Ally they control to a different VT they control" (8.2.2.5): each player may, the resolving
        // player first; each chooses their own Ally and where it goes (one instruction: a "no" does not stop the other player).
        if (Regex.IsMatch(text, @"^both players may move an Ally they control to a different VT they control$", Options))
        {
            return [new VCardInstruction(VCardInstructionKind.MoveAlly, text, 1, new VCardTarget(VCardSide.Any, VCardPlace.Any), Fact: VCardRules.BothPlayersFact)];
        }

        if (Regex.IsMatch(text, @"^discard this Ally to cancel the Reinforcement$", Options))
        {
            return
            [
                new VCardInstruction(VCardInstructionKind.DiscardThisAlly, text, 1),
                new VCardInstruction(VCardInstructionKind.CancelAnswered, text, 1),
            ];
        }

        return null;
    }

    // The Shields' rules on their host (an Ally's unlabelled sentences, 4.1.3.5b): "Must be attached to a Fire VT." and "Your
    // Opp's Active VT does not get elemental advantage from this VT." (4.3.1.2).
    private static readonly Regex MustBeAttached = new(@"^Must be attached to (?:a|an) (?<element>Fire|Water|Grass|Electric|Platinum|Divine|Chaos) VT\.?$", Options);
    private static readonly Regex NoAdvantageFromThis = new(@"^Your Opp's Active VT does not get elemental advantage from this VT\.?$", Options);

    /// <summary>An Ally's rule on its host, as a static line, or null.</summary>
    private static VCardLine? ReadAllyRule(string sentence)
    {
        if (MustBeAttached.Match(sentence) is { Success: true } attached)
        {
            var element = attached.Groups["element"].Value;
            return new VCardLine(sentence, [], null,
                [new VCardInstruction(VCardInstructionKind.AttachOnlyTo, sentence, Filter: new VCardCardFilter([VCardCardKind.Vt], Element: element))]);
        }

        return NoAdvantageFromThis.IsMatch(sentence)
            ? new VCardLine(sentence, [], null, [new VCardInstruction(VCardInstructionKind.DenyElementalAdvantage, sentence)])
            : null;
    }

    // "Your Opp. may swap the position of 2 of their VT's or draw 1 card." (FeFe), "Your Opp. can search their deck for a
    // Mascot." (Lampchamp): an instruction the opponent may take, written in their words.
    private static readonly Regex OpponentMay = new(@"^your Opp\. (?:may|can) (?<rest>.+)$", Options);

    /// <summary>
    /// "Your Opp. may X": X read with "their" as "your" and "they control" as "you control", then resolved by the opponent as
    /// "you" (<see cref="VCardInstruction.Mirror"/>), the first instruction optional - asked to them (4.5.2.7). A clause that
    /// also names the card's controller ("your", "Opp") is not a plain mirror and is left to the other readings.
    /// </summary>
    private static IReadOnlyList<VCardInstruction>? ReadMirrored(string body, string sentence)
    {
        if (OpponentMay.Match(body) is not { Success: true } may)
            return null;
        var rest = may.Groups["rest"].Value;
        if (Regex.IsMatch(rest, @"\b(?:your|you|Opp)\b", Options))
            return null;
        var mirrored = Regex.Replace(rest, @"\bthey control\b", "you control", Options);
        mirrored = Regex.Replace(mirrored, @"\btheir\b", "your", Options);
        if (Regex.IsMatch(mirrored, @"\b(?:they|them)\b", Options))
            return null;

        static VCardInstruction Mirror(VCardInstruction step) => step with
        {
            Mirror = true,
            Alternatives = step.Alternatives?.Select(alternative => (IReadOnlyList<VCardInstruction>)alternative.Select(Mirror).ToList()).ToList(),
        };

        // A clause the mirror does not read is left to the other readings ("your Opp. may do the same ..." is a Repeat).
        IReadOnlyList<VCardInstruction> steps;
        try
        {
            steps = ReadBody(mirrored, sentence);
        }
        catch (Refused)
        {
            return null;
        }

        return steps.Select((step, index) => Mirror(step) with { Optional = index == 0 || step.Optional }).ToList();
    }

    /// <summary>"they Crit:" - the opponent of the card's controller flips (8.1 Crit names who flips).</summary>
    private static readonly Regex TheyCrit = new(@"^they Crit\s*:\s*(?<rest>.*)$", Options);

    /// <summary>
    /// The instructions that act on the card a play answers ("it", "theirs", "the Reinforcement") are read only where
    /// that card exists: in a Reinforcement (the item it answers) and in a Passive that watches a Support being played (the
    /// played card). Doppelganger's copy and Green Gang's stopped Lock only in a Reinforcement whose head names that event.
    /// </summary>
    private static void RequireAnswered(VCardCard card, IEnumerable<VCardAbility> abilities, VCardReinforcementHead? head)
    {
        static IEnumerable<VCardInstruction> All(IEnumerable<VCardInstruction> steps) =>
            steps.SelectMany(step => new[] { step }.Concat(step.Alternatives?.SelectMany(alternative => All(alternative)) ?? []));

        foreach (var ability in abilities)
        {
            var watchesSupport = ability.Trigger is VCardTrigger.YouPlay or VCardTrigger.OpponentPlays && ability.EventKind == VCardCardKind.Support;
            foreach (var line in ability.Lines)
            {
                foreach (var step in All(line.Steps.Concat(line.OnFail ?? [])))
                {
                    var allowed = step.Kind switch
                    {
                        VCardInstructionKind.CancelAnswered => head is { Event: VCardReinforcementEvent.Plays, Kind: VCardCardKind.Support } || watchesSupport,
                        VCardInstructionKind.CopyAnswered => head is { Event: VCardReinforcementEvent.Plays, Kind: VCardCardKind.Support, Subtype: null },
                        VCardInstructionKind.CancelLock => head is { Event: VCardReinforcementEvent.Locks, VtOnly: true, Before: true },
                        VCardInstructionKind.DiscardThisAlly => card.Kind == VCardCardKind.Support,
                        // The effect events: only the Reinforcement answering that event has its swap, status or effect.
                        VCardInstructionKind.StopEvent => head is { Event: VCardReinforcementEvent.MovesOrSwaps, Before: true },
                        VCardInstructionKind.MoveStatus => head is { Event: VCardReinforcementEvent.AppliesStatus },
                        VCardInstructionKind.CopyTriggered => head is { Event: VCardReinforcementEvent.TriggersSnapOrEcho },
                        VCardInstructionKind.NoMoreReinforcements => card.Kind == VCardCardKind.Support,
                        VCardInstructionKind.RepeatCrit => head is { Event: VCardReinforcementEvent.Crits },
                        _ => true,
                    };
                    if (!allowed)
                        throw new Refused(VCardRefusal.UnreadSentence, line.Text, null);
                }
            }
        }
    }
}
