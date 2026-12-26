// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.RegularExpressions;

namespace TCGEngine.Games.VCard;

/// <summary>
/// Reads a card's printed effect into a <see cref="VCardProgram"/> with an explicit vocabulary, or refuses the
/// whole card with a recorded reason (VD6: a card's text runs completely or not at all - never half).
/// </summary>
/// <remarks>
/// <para>
/// <b>Grammar (4.5.2).</b> A period separates independent effects (4.5.2.3); a comma chains them so the part before
/// is a condition for the part after (4.5.2.2); "may"/"can" make an instruction optional (4.5.2.7); "you" is the
/// player who controls the card and "your Opp." the other one (8.3.3.1-2), except on Worlds, where "you" is the
/// active player (8.3.3.3). Keywords of 8.1.0.1 that gate a line (Jolt, Low/High Tide, Positive/Negative,
/// Coastline, Chain, Circuit, Calamity, Ash, Unity, Crit(X), Grow, Havoc, Aftershock, Fuel, Invoke(X)) are a registry
/// (<see cref="GateWords"/>), not per-card code; Low/High Tide and Positive/Negative head a section that runs until
/// the next head. Erupt and Bloom (8.1) open a section of their own that triggers on its own event (drawn, evolved).
/// </para>
/// <para>
/// <b>Vocabulary.</b> Every instruction, target phrase, count and condition the reader admits is one regular
/// expression below. A sentence that matches none refuses the card, and the refusal names the sentence, so the
/// coverage report can rank the next family by how many cards it would admit. No card name or id appears here.
/// </para>
/// </remarks>
public sealed partial class VCardEffectReader
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    private readonly VCardEffectTypes _types;

    public VCardEffectReader(VCardEffectTypes types)
    {
        ArgumentNullException.ThrowIfNull(types);
        _types = types;
    }

    /// <summary>Reads every card of a catalogue, in catalogue order.</summary>
    public IReadOnlyList<VCardReading> ReadAll(VCardCatalog catalogue) =>
        catalogue.Cards.Where(card => card.TextKind is VCardTextKind.Rule or VCardTextKind.MaybeRule).Select(Read).ToList();

    /// <summary>Reads one card.</summary>
    public VCardReading Read(VCardCard card)
    {
        ArgumentNullException.ThrowIfNull(card);

        // A maybe-rule card is read only once a person decided from the printed card that its text is a rule
        // (tools/vcard/text-class-decisions.json); one decided to be flavour text (4.5.3) is not a rule.
        var textKind = _types.TextKindOf(card);
        if (textKind == VCardTextKind.MaybeRule)
            return Refuse(card, VCardRefusal.MaybeRule, null, null);
        // [v1] A maybe-rule card reviewed as flavour text (4.5.3) has no effect: nothing to execute, so it is read as an empty program.
        if (textKind == VCardTextKind.Flavor && card.TextKind == VCardTextKind.MaybeRule)
            return new VCardReading(card.Id, new VCardProgram(card.Id, []), null, null, null);
        if (textKind != VCardTextKind.Rule || string.IsNullOrWhiteSpace(card.Text))
            return Refuse(card, VCardRefusal.NotARule, null, null);

        var sentences = PrepareFinal8(PrepareChoices5(Sentences(card.Text))); // [choices5] "Choose one: A. OR B.", Surge's X

        try
        {
            var (main, erupt, bloom) = SplitSections(sentences);
            var abilities = new List<VCardAbility>();
            if (main.Count > 0)
            {
                abilities.AddRange(card.Kind switch
                {
                    VCardCardKind.Vt or VCardCardKind.Mascot => ReadTyped(card, main),
                    VCardCardKind.World => ReadPassive(main, world: true, ally: false),
                    VCardCardKind.Support => ReadSupport(card, main),
                    _ => throw new Refused(VCardRefusal.NoEffectType, null, null),
                });
            }

            // 8.1 Erupt: when the card is drawn from the deck. 8.1 Bloom: when the VTuber with Bloom evolves.
            if (erupt.Count > 0)
                abilities.Add(new VCardAbility(VCardTrigger.OnDraw, ReadLines(erupt)));
            if (bloom.Count > 0)
                abilities.Add(new VCardAbility(VCardTrigger.OnEvolve, ReadLines(bloom)));

            if (abilities.Count == 0)
                throw new Refused(VCardRefusal.UnreadSentence, sentences.FirstOrDefault(), null);
            abilities = FinishChoices5(abilities); // [choices5] Surge's X, counted Crits
            abilities = ClarifyChoices5(card, abilities); // [choices5] "The Positive effect of X cannot target herself"
            RequireAntecedents(abilities);
            RequireNoLockLoop(abilities);
            abilities = abilities.Select(CountGreed).ToList();
            if (card.Kind == VCardCardKind.Support && _types.SubtypeOf(card) != VCardSupportSubtype.Ally)
                RequireReachable(abilities);
            if (card.Kind != VCardCardKind.Support || _types.SubtypeOf(card) != VCardSupportSubtype.Reinforcement)
                RequireAnswered(card, abilities, head: null); // [cards3] a Reinforcement was checked with its head
            return new VCardReading(card.Id, new VCardProgram(card.Id, abilities), null, null, null);
        }
        catch (Refused refused)
        {
            return Refuse(card, refused.Reason, refused.Sentence, refused.Keyword);
        }
    }

    private static VCardReading Refuse(VCardCard card, string reason, string? sentence, string? keyword) =>
        new(card.Id, null, reason, sentence, keyword);

    /// <summary>
    /// "that VT" names the VTuber an earlier instruction of the same effect went to, or the one its trigger names (an
    /// evolution, an Undertow). Before any instruction and without such a trigger the phrase names nothing the engine
    /// knows ("If you triggered Fuel this turn, +2 PL to that VT": the VTuber whose Fuel it was), and the sentence is
    /// refused rather than run as an instruction that silently does nothing.
    /// </summary>
    /// <summary>
    /// A Boost or a Reinforcement is attached to nobody: "VT's adjacent to this VT" on one names nobody, ever. Refused rather
    /// than admitted as an effect that can never do anything. An Ally may be attached to a Backstage VTuber (rules version
    /// 11), whose spot has neighbours (8.3.5).
    /// </summary>
    private static void RequireReachable(IEnumerable<VCardAbility> abilities)
    {
        foreach (var line in abilities.SelectMany(ability => ability.Lines))
        {
            if (line.Steps.Concat(line.OnFail ?? []).Any(step => step.Target is { Place: VCardPlace.Adjacent }))
                throw new Refused(VCardRefusal.UnreadSentence, line.Text, null);
        }
    }

    /// <summary>
    /// A Lock effect that may Unlock "a card you control" may Unlock its own card, which can then be Locked again
    /// (4.4.2.5 asks only that it be Unlocked): an endless loop the rules put no limit on. Refused until the rules decide.
    /// </summary>
    /// <summary>
    /// Greed[X] triggers its effect once per X cards discarded (8.1): the line it pays for repeats that often - a chosen
    /// target is chosen again each time, a fixed amount is multiplied. One line only: a coin, a choice or a count of its
    /// own inside the paid effect, or a second line under one Greed, is refused rather than repeated in a way the card
    /// does not say.
    /// </summary>
    private static VCardAbility CountGreed(VCardAbility ability)
    {
        var greedy = ability.Lines.Where(line => line.Gates.Any(gate => gate.Kind == VCardGateKind.Greed)).ToList();
        if (greedy.Count == 0)
            return ability;
        foreach (var line in greedy)
        {
            if (GreedCrit5(line) is not null || GreedChoice5(line) is not null) // [choices5] "Greed 1. Crit: ...", "Greed(2): X or Y"
                continue;
            if (greedy.Count > 1 || line.Gates.Any(gate => gate.Kind is VCardGateKind.Crit or VCardGateKind.Fuel or VCardGateKind.Invoke)
                || line.OnFail is { Count: > 0 } || line.Steps.Count == 0
                || line.Steps.Any(step => step.Count is not null || step.Optional || step.Target is { NotSubject: true }
                                         || step.Kind is VCardInstructionKind.Choice or VCardInstructionKind.RevealTop))
                throw new Refused(VCardRefusal.UnreadSentence, line.Text, null);
        }

        return ability with
        {
            Lines = ability.Lines.Select(line => greedy.Contains(line) && (GreedCrit5(line) ?? GreedChoice5(line)) is { } counted ? counted
                : greedy.Contains(line)
                ? line with { Steps = line.Steps.Select(step => step with { Count = new VCardCount(VCardCountKind.GreedTimes) }).ToList() }
                : line).ToList(),
        };
    }

    private static void RequireNoLockLoop(IEnumerable<VCardAbility> abilities)
    {
        foreach (var line in abilities.Where(ability => ability.Trigger == VCardTrigger.OnLock).SelectMany(ability => ability.Lines))
        {
            if (line.Steps.Concat(line.OnFail ?? []).Any(step => step.Kind == VCardInstructionKind.Unlock && step.Target is not { Other: true })) // [choices5] another card
                throw new Refused(VCardRefusal.UnreadSentence, line.Text, null);
        }
    }

    private static void RequireAntecedents(IEnumerable<VCardAbility> abilities)
    {
        static bool Names(VCardTarget? target) => target is { Place: VCardPlace.Subject };

        foreach (var ability in abilities)
        {
            var named = ability.NamesSubject || WatchNamesSubject5(ability) // [v1] an Unlock or Lock watched names its card
                        || ability.Trigger is VCardTrigger.OnEvolve or VCardTrigger.YouEvolve or VCardTrigger.OpponentEvolves
                            or VCardTrigger.YouUndertow or VCardTrigger.YouChain or VCardTrigger.YouEvolveFirst;
            foreach (var line in ability.Lines)
            {
                if (!named && (Names(line.Condition?.Target) || line.Condition?.Kind == VCardConditionKind.SubjectIs))
                    throw new Refused(VCardRefusal.UnreadSentence, line.Text, null);
                var before = named;
                foreach (var step in line.Steps)
                {
                    if (!named && Names(step.Target))
                        throw new Refused(VCardRefusal.UnreadSentence, line.Text, null);
                    named = true;
                }

                if (!before && (line.OnFail ?? []).Any(step => Names(step.Target)))
                    throw new Refused(VCardRefusal.UnreadSentence, line.Text, null);
            }
        }
    }

    private sealed class Refused(string reason, string? sentence, string? keyword) : Exception(reason)
    {
        public string Reason { get; } = reason;
        public string? Sentence { get; } = sentence;
        public string? Keyword { get; } = keyword;
    }

    private static readonly Regex SectionHead = new(@"^(?<kw>Erupt|Bloom)\s*:\s*(?<rest>.+)$", Options);

    /// <summary>Splits off the Erupt and Bloom sections: each runs from its keyword to the end of the text.</summary>
    private static (List<string> Main, List<string> Erupt, List<string> Bloom) SplitSections(IReadOnlyList<string> sentences)
    {
        var main = new List<string>();
        var erupt = new List<string>();
        var bloom = new List<string>();
        var current = main;
        foreach (var sentence in sentences)
        {
            var head = SectionHead.Match(sentence);
            if (head.Success)
            {
                current = head.Groups["kw"].Value.Equals("Erupt", StringComparison.OrdinalIgnoreCase) ? erupt : bloom;
                current.Add(head.Groups["rest"].Value);
                continue;
            }

            current.Add(sentence);
        }

        return (main, erupt, bloom);
    }

    // ------------------------------------------------------------------------------------------ card layouts

    private IReadOnlyList<VCardAbility> ReadTyped(VCardCard card, IReadOnlyList<string> sentences)
    {
        var type = _types.EffectTypeOf(card) ?? throw new Refused(VCardRefusal.NoEffectType, null, null);
        return type switch
        {
            // 4.4.3.1: on play from hand.
            VCardEffectType.Snap => [new VCardAbility(VCardTrigger.OnPlay, ReadLines(sentences))],
            // 4.4.2.4: when Locked.
            VCardEffectType.Lock => ReadLockWithRules(sentences), // [v1] a rule on the card itself first (Triggers5)
            // 4.4.4.1-2: on play, and at the end of the After Combat Phase.
            VCardEffectType.Echo => EchoOf(ReadLines(sentences)),
            _ => ReadPassive(sentences, world: false, ally: false),
        };
    }

    private static IReadOnlyList<VCardAbility> EchoOf(IReadOnlyList<VCardLine> lines) =>
    [
        new VCardAbility(VCardTrigger.OnPlay, lines),
        new VCardAbility(VCardTrigger.EndOfAfterCombat, lines),
    ];

    private IReadOnlyList<VCardAbility> ReadSupport(VCardCard card, IReadOnlyList<string> sentences)
    {
        switch (_types.SubtypeOf(card))
        {
            case VCardSupportSubtype.Boost:
                // 4.1.3.4a: a Boost triggers the moment it is played.
                return [new VCardAbility(VCardTrigger.OnPlay, ReadLines(sentences))];

            case VCardSupportSubtype.Reinforcement:
            {
                // 4.1.3.6/4.6.3: played in response to the opponent. [rules hook] The head names the event it answers and
                // whether it resolves before or after it (VCardReinforcementHead, VCardRules.Timing.cs); the rest reads
                // like a Boost's effect. A head naming an event the rules open no priority window for stays refused.
                if (sentences.Count == 0 || VCardReinforcementHead.Read(sentences[0]) is not { } head)
                    throw new Refused(VCardRefusal.UnreadSentence, sentences.FirstOrDefault(), null);
                // [cards3] A head naming a VTuber (played, Locked) gives "that VT" its antecedent; "it" is the answered card.
                // [cards3] "After your Opp. reveals 1 or more cards from their deck, discard 1 of the revealed cards": the
                // event's revealed cards are the ones it places (VCardRules ResolveInterrupt hands them over).
                IReadOnlyList<VCardAbility> abilities = [new VCardAbility(VCardTrigger.OnPlay,
                    ReadLines([head.Rest, .. sentences.Skip(1)], revealedBefore: head.Event == VCardReinforcementEvent.Reveals),
                    NamesSubject: head.NamesVt)];
                RequireAnswered(card, abilities, head);
                return abilities;
            }

            case VCardSupportSubtype.Ally:
                return ReadAlly(sentences);

            default:
                throw new Refused(VCardRefusal.NoEffectType, null, null);
        }
    }

    /// <summary>
    /// An Ally: unlabelled sentences are its own Power Level bonus ("+1 PL."), and "Lock:"/"Passive:" open a
    /// section with that VTuber effect type (4.1.3.5b) that runs to the next such prefix.
    /// </summary>
    private IReadOnlyList<VCardAbility> ReadAlly(IReadOnlyList<string> sentences)
    {
        var abilities = new List<VCardAbility>();
        var statics = new List<VCardLine>();
        string? section = null;
        var body = new List<string>();

        void Flush()
        {
            if (section is null)
                return;
            if (section == "Lock")
                abilities.Add(new VCardAbility(VCardTrigger.OnLock, ReadLines(body)));
            else
                abilities.AddRange(ReadPassive(body, world: false, ally: true));
            body.Clear();
        }

        foreach (var sentence in sentences)
        {
            var prefix = Regex.Match(sentence, @"^(Lock|Passive):\s*(.+)$", Options);
            if (prefix.Success)
            {
                Flush();
                section = char.ToUpperInvariant(prefix.Groups[1].Value[0]) + prefix.Groups[1].Value[1..].ToLowerInvariant();
                body.Add(prefix.Groups[2].Value);
                continue;
            }

            if (section is not null)
            {
                body.Add(sentence);
                continue;
            }

            statics.Add(Final6Rule(sentence, world: false, ally: true) ?? ReadAllyRule(sentence) ?? ReadStaticLine(sentence, ally: true)); // [cards3] the Shields' rules; [final6]
        }

        Flush();
        RequireFinal6(statics); // [final6] an attach bonus without its "(Max: ...)"
        if (statics.Count > 0)
            abilities.Insert(0, new VCardAbility(VCardTrigger.Static, statics));
        return abilities;
    }

    // ------------------------------------------------------------------------------------------ Passive heads

    /// <summary>
    /// "If this is on your Backstage after combat, ...": the After Combat head (7.4.2), its condition read when the effect
    /// resolves - after the Active VTubers left and one moved up (7.4.1). "If this is on your Backstage when you win
    /// combat, ...": when its controller wins combat, before the After Combat steps. The whole sentence is the line, so
    /// the condition is read from the printed words.
    /// </summary>
    private static readonly (Regex Head, VCardTrigger Trigger)[] BackstageHeads =
    [
        (new Regex(@"^If this(?: VT)? is (?:on your )?Backstage after combat,", Options), VCardTrigger.AfterCombat),
        (new Regex(@"^If this(?: VT)? is on your Backstage when you win combat,", Options), VCardTrigger.YouWinCombat),
    ];

    private static readonly (Regex Head, VCardTrigger Trigger)[] PassiveHeads =
    [
        (new Regex(@"^After combat,\s*(?<rest>.+)$", Options), VCardTrigger.AfterCombat),
        (new Regex(@"^At the start of your turn,\s*(?<rest>.+)$", Options), VCardTrigger.StartOfYourTurn),
        (new Regex(@"^At the end of your turn,\s*(?<rest>.+)$", Options), VCardTrigger.EndOfYourTurn),
    ];

    /// <summary>Event heads beyond playing a card: discard, Undertow, evolution (4.4.1.4, ordered by 4.6.6).</summary>
    private static readonly (Regex Head, VCardTrigger Trigger)[] EventHeads =
    [
        (new Regex(@"^(?<when>When) this (?:VT|card) is discarded from anywhere,\s*(?<rest>.+)$", Options), VCardTrigger.ThisDiscarded),
        (new Regex(@"^(?<when>When|After) you Undertow an Opp's VT,\s*(?<rest>.+)$", Options), VCardTrigger.YouUndertow),
        (new Regex(@"^(?<when>When|After) you evolve a VT(?: to a PL(?<level>9|10) VT)?,\s*(?<rest>.+)$", Options), VCardTrigger.YouEvolve),
        (new Regex(@"^(?<when>When|After) your Opp\. evolves a VT(?: to a PL(?<level>9|10) VT)?,\s*(?<rest>.+)$", Options),
            VCardTrigger.OpponentEvolves),
        (new Regex(@"^(?<when>When) this VT evolves,\s*(?<rest>.+)$", Options), VCardTrigger.OnEvolve),
        (new Regex(@"^(?<when>When|After) you activate a Chain,\s*(?<rest>.+)$", Options), VCardTrigger.YouChain),
        (new Regex(@"^(?<when>When|After) you Generate,\s*(?<rest>.+)$", Options), VCardTrigger.YouGenerate),
        (new Regex(@"^(?<when>When|After) you trigger an Aftershock,\s*(?<rest>.+)$", Options), VCardTrigger.YouAftershock),
        (new Regex(@"^(?<when>The first time) you evolve a VT(?: to a PL(?<level>9|10) VT)? each turn,\s*(?<rest>.+)$", Options), VCardTrigger.YouEvolveFirst),
    ];

    /// <summary>"When a World is played, ...": either player's play of that kind - the same lines on both play triggers.</summary>
    private static readonly Regex AnyPlaysHead = new(
        @"^(?<when>When|After) a (?<kind>Mascot|World|VT|Support|Boost|Ally) is played,\s*(?<rest>.+)$", Options);

    // The comma after the head is sometimes missing in print ("When your Opp. plays a Reinforcement you may ...").
    private static readonly Regex YouPlayHead = new(
        @"^(?<when>When|After) you play (?:a|an) (?<kind>Mascot|Ally|Boost|Support|World|Reinforcement|VT)(?:,\s*|\s+(?=you\b))(?<rest>.+)$",
        Options);

    private static readonly Regex OpponentPlaysHead = new(
        @"^(?<when>When|After) your Opp\. plays (?:a|an) (?<kind>Mascot|Ally|Boost|Support|World|Reinforcement|VT)(?:,\s*|\s+(?=you\b))(?<rest>.+)$",
        Options);

    private static readonly Regex EventLikeHead = new(@"^(?:When|After|Whenever|Each time|The first time|At the)\b", Options);

    /// <summary>
    /// A Passive effect (4.4.1): conditional-repeatable heads ("After combat, ...", "At the start of your turn, ...",
    /// "When you play a Mascot, ...", "When this VT is discarded from anywhere, ...") whose lines run each time the
    /// condition is met, and conditional-ongoing Power Level effects read from the board (4.4.1.5). A card may print
    /// several: every sentence that opens with a head starts an ability that takes the following head-less sentences
    /// along; head-less sentences before the first head are conditional-ongoing lines.
    /// </summary>
    /// <remarks>
    /// A World is read in the words of 8.3.3.3 first (<see cref="WorldPerspective"/>): "you" is the Active Player, so
    /// "At the start of your turn" on a World is every player's turn, and "that player"/"they" are "you".
    /// </remarks>
    private IReadOnlyList<VCardAbility> ReadPassive(IReadOnlyList<string> sentences, bool world, bool ally)
    {
        if (sentences.Count == 0)
            throw new Refused(VCardRefusal.UnsupportedPassive, null, null);
        if (world)
            sentences = sentences.Select(WorldPerspective).ToList();

        var abilities = new List<VCardAbility>();
        var statics = new List<VCardLine>();
        HeadMatch? head = null;
        var body = new List<string>();

        void Flush()
        {
            if (head is null)
                return;
            head = Limit5(body, head); // [v1] "(Max: 3 Crits per turn)" (VCardEffectReader.Triggers5.cs)
            var lines = ReadLines(body);
            abilities.Add(new VCardAbility(head.Trigger, lines, head.EventKind, head.Before, head.Subtype, head.Level, Watch: head.Watch));
            if (head.BothSides)
                abilities.Add(new VCardAbility(VCardTrigger.OpponentPlays, lines, head.EventKind, head.Before, head.Subtype, head.Level));
            body.Clear();
            head = null;
        }

        foreach (var sentence in sentences)
        {
            if (head is null && (Final8Rule(sentence, world) ?? Final6Rule(sentence, world, ally) ?? Final7Rule(sentence, world, ally) ?? Final9Rule(sentence, world)
                    ?? Final7Cap(sentence, statics) ?? Final6Cap(sentence, statics)) is { } final6) // [final6] VCardEffectReader.Final6.cs; [final7]; [final9]
            {
                if (statics.Count > 0
                    && ((final6.Steps is [{ Fact: VCardFinal6.BackstageAttachPl }] && statics[^1].Steps is [{ Fact: VCardFinal6.BackstageAttachPl, Amount: 0 }])
                        || (final6.Steps is [{ Fact: VCardFinal7.CritRetry }] && statics[^1].Steps is [{ Fact: VCardFinal7.CritRetry, Amount: 0 }])))
                    statics[^1] = final6;
                else
                    statics.Add(final6);
                continue;
            }

            if (HeadOf(sentence, world) is { } next)
            {
                Flush();
                head = next;
                if (next.Rest.Length > 0) // [v1] a World ability's head is a sentence of its own
                    body.Add(next.Rest);
                continue;
            }

            if (head is not null)
            {
                body.Add(sentence);
                continue;
            }

            // A head the vocabulary does not know is a trigger this module does not schedule yet.
            if (EventLikeHead.IsMatch(sentence))
                throw new Refused(VCardRefusal.UnsupportedPassive, sentence, null);

            // Conditional-ongoing (4.4.1.5): Power Level effects the board can be read for, on every card kind.
            statics.Add(WorldRule5(sentence, world) ?? ReadStaticLine(sentence, ally)); // [v1] a World's rule for both players
        }

        Flush();
        RequireFinal6(statics); // [final6] an attach bonus without its "(Max: ...)"
        RequireFinal7(statics); // [final7] a retry without its "If you do, ..." price
        if (statics.Count > 0)
            abilities.Insert(0, new VCardAbility(VCardTrigger.Static, statics));
        return abilities;
    }

    /// <summary>A matched Passive head: the trigger it schedules and the rest of its sentence.</summary>
    private sealed record HeadMatch(VCardTrigger Trigger, string Rest, VCardCardKind? EventKind = null, bool Before = false,
        VCardSupportSubtype? Subtype = null, int? Level = null, bool BothSides = false, VCardWatch? Watch = null);

    /// <summary>The Passive head a sentence opens with, or null; a known head a World cannot use refuses the card.</summary>
    private static HeadMatch? HeadOf(string sentence, bool world)
    {
        if (Final8Head(sentence, world) is { } paired)
            return paired; // [final8] VCardEffectReader.Final8.cs
        if (Triggers5Head(sentence, world) is { } watched)
            return watched; // [v1] VCardEffectReader.Triggers5.cs

        if (AnyPlaysHead.Match(sentence) is { Success: true } anyPlay)
        {
            var word = anyPlay.Groups["kind"].Value;
            if (world || KindOf(word) is not { } played)
                throw new Refused(VCardRefusal.UnsupportedPassive, sentence, null);
            VCardSupportSubtype? subtype = word.ToLowerInvariant() switch
            {
                "boost" => VCardSupportSubtype.Boost,
                "ally" => VCardSupportSubtype.Ally,
                _ => null,
            };
            return new HeadMatch(VCardTrigger.YouPlay, anyPlay.Groups["rest"].Value, played,
                string.Equals(anyPlay.Groups["when"].Value, "When", StringComparison.OrdinalIgnoreCase), subtype, BothSides: true);
        }

        foreach (var (head, trigger) in BackstageHeads)
        {
            if (!head.IsMatch(sentence))
                continue;
            if (world)
                throw new Refused(VCardRefusal.UnsupportedPassive, sentence, null);
            return new HeadMatch(trigger, sentence);
        }

        foreach (var (head, trigger) in PassiveHeads)
        {
            var match = head.Match(sentence);
            if (match.Success)
                return new HeadMatch(trigger, match.Groups["rest"].Value);
        }

        foreach (var (head, trigger) in EventHeads)
        {
            var match = head.Match(sentence);
            if (!match.Success)
                continue;
            if (world)
                throw new Refused(VCardRefusal.UnsupportedPassive, sentence, null);
            int? level = match.Groups["level"].Success ? int.Parse(match.Groups["level"].Value) : null;
            return new HeadMatch(trigger, match.Groups["rest"].Value,
                Before: string.Equals(match.Groups["when"].Value, "When", StringComparison.OrdinalIgnoreCase), Level: level);
        }

        foreach (var (regex, trigger) in new[] { (YouPlayHead, VCardTrigger.YouPlay), (OpponentPlaysHead, VCardTrigger.OpponentPlays) })
        {
            var match = regex.Match(sentence);
            if (!match.Success)
                continue;
            var kind = KindOf(match.Groups["kind"].Value);
            if (kind is null || world)
                throw new Refused(VCardRefusal.UnsupportedPassive, sentence, null);
            var word = match.Groups["kind"].Value.ToLowerInvariant();
            VCardSupportSubtype? subtype = word switch
            {
                "ally" => VCardSupportSubtype.Ally,
                "boost" => VCardSupportSubtype.Boost,
                "reinforcement" => VCardSupportSubtype.Reinforcement,
                _ => null,
            };
            return new HeadMatch(trigger, match.Groups["rest"].Value, kind,
                string.Equals(match.Groups["when"].Value, "When", StringComparison.OrdinalIgnoreCase), subtype);
        }

        return null;
    }

    private static readonly Regex StaticAllyBonus = new(@"^(?<sign>[+-])(?<n>\d+) PL(?: to this VT)?(?: for each (?<each>.+))?$", Options);

    private static readonly Regex StaticGate = new(
        @"^(?<word>Coastline|Positive|Negative|Chain|Calamity|Circuit|Low Tide|High Tide|Unity\s*\((?<unity>\d+)\))\s*:\s*(?<rest>.+)$",
        Options);

    private static readonly Regex StaticCondition = new(@"^(?:While|If) (?<cond>[^,]+),\s*(?<rest>.+)$", Options);

    /// <summary>
    /// One conditional-ongoing line (4.4.1.5): optional keyword gates, an optional "While/If ..." condition, then
    /// one or more "+N PL to &lt;target&gt;[ for each ...]" joined by "and". Every target is fixed ("this VT", "your
    /// Active VT", "all VT's ...") - a static effect cannot choose.
    /// </summary>
    private static VCardLine ReadStaticLine(string sentence, bool ally)
    {
        var body = sentence.TrimEnd('.').Trim();
        var gates = new List<VCardGate>();
        while (StaticGate.Match(body) is { Success: true } gate)
        {
            gates.Add(gate.Groups["unity"].Success
                ? new VCardGate(VCardGateKind.Unity, int.Parse(gate.Groups["unity"].Value))
                : new VCardGate(GateWords[Regex.Replace(gate.Groups["word"].Value, @"\s+", " ")]));
            body = gate.Groups["rest"].Value.Trim();
        }

        VCardCondition? condition = null;
        if (StaticCondition.Match(body) is { Success: true } conditional)
        {
            condition = ReadCondition(conditional.Groups["cond"].Value)
                        ?? throw new Refused(VCardRefusal.UnsupportedStatic, sentence, null);
            body = conditional.Groups["rest"].Value.Trim();
        }

        var bonus = ally ? StaticAllyBonus.Match(body) : Match.Empty;
        if (bonus.Success)
        {
            var amount = int.Parse(bonus.Groups["n"].Value) * (bonus.Groups["sign"].Value == "-" ? -1 : 1);
            // "+1 PL for each Backstage VT you control": the printed bonus times a count the board is read for.
            VCardCount? each = null;
            if (bonus.Groups["each"].Success
                && (each = ReadCount("for each " + bonus.Groups["each"].Value)) is not { Kind: VCardCountKind.BoardVts })
                throw new Refused(VCardRefusal.UnsupportedStatic, sentence, null);
            return new VCardLine(sentence, gates, condition,
                [new VCardInstruction(VCardInstructionKind.PowerLevel, sentence, amount, new VCardTarget(VCardSide.You, VCardPlace.This), Count: each)]);
        }

        var steps = new List<VCardInstruction>();
        foreach (var part in Regex.Split(body, @"\s+and\s+(?=[+-]\d+ PL)", Options))
        {
            var instruction = ReadInstruction(part);
            if (instruction is not { Kind: VCardInstructionKind.PowerLevel, Target: { } target } || !IsFixedTarget(target)
                || instruction.Count is { Kind: VCardCountKind.Successes or VCardCountKind.Fails or VCardCountKind.Tally })
                throw new Refused(VCardRefusal.UnsupportedStatic, sentence, null);
            steps.Add(instruction);
        }

        return new VCardLine(sentence, gates, condition, steps);
    }

    /// <summary>A target a static effect can apply to without anybody choosing.</summary>
    private static bool IsFixedTarget(VCardTarget target) =>
        target.All || target.Place == VCardPlace.This
                   || (target.Place == VCardPlace.Active && target.Side is VCardSide.You or VCardSide.Opponent);

    // ------------------------------------------------------------------------------------------ lines

    /// <summary>The keywords that gate a line, by their printed word. Unknown keywords refuse the card.</summary>
    private static readonly Dictionary<string, VCardGateKind> GateWords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Jolt"] = VCardGateKind.Jolt,
        ["Low Tide"] = VCardGateKind.LowTide,
        ["High Tide"] = VCardGateKind.HighTide,
        ["Positive"] = VCardGateKind.Positive,
        ["Negative"] = VCardGateKind.Negative,
        ["Coastline"] = VCardGateKind.Coastline,
        ["Chain"] = VCardGateKind.Chain,
        ["Circuit"] = VCardGateKind.Circuit,
        ["Calamity"] = VCardGateKind.Calamity,
        ["Crit"] = VCardGateKind.Crit,
        ["Grow"] = VCardGateKind.Grow,
        ["Havoc"] = VCardGateKind.Havoc,
        ["Aftershock"] = VCardGateKind.Aftershock,
        ["Fuel"] = VCardGateKind.Fuel,
        ["Surge"] = VCardGateKind.Surge, // [choices5] the lead's reading: one resolution, X = the opponent's Points
    };

    /// <summary>
    /// Keywords the engine does not run yet; a card that prints one is refused with the keyword named. Surge stays
    /// here on purpose: 8.1 says a Surge effect "triggers X times", while every Surge card also prints X inside its
    /// effect ("+X PL"), so the two readings give X or X squared and the rules do not say which.
    /// </summary>
    private static readonly string[] UnsupportedKeywords =
        ["Undertow the", "Corrupt"];

    private static readonly Regex GatePrefix = new(
        @"^(?<word>Jolt|Low Tide|High Tide|Positive|Negative|Coastline|Chain|Circuit|Calamity|Crit|Grow|Havoc|Aftershock|Fuel|Surge|Crit\s*\((?<crit>\d+)\)|Unity\s*\((?<unity>\d+)\)|Invoke\s*\((?<invoke>\d+)\))\s*:\s*(?<rest>.*)$",
        Options);

    private static readonly Regex UnknownPrefix = new(@"^(?<word>[A-Z][A-Za-z]+(?:\s*\(\d+\))?)\s*:\s", RegexOptions.CultureInvariant);

    private static readonly Regex AshSentence = new(@"^Ash (?<who>Self|Opp\.?) (?<n>\d+)$", Options);

    private static readonly Regex ChainSentence = new(@"^Chain$", Options);

    private static readonly Regex GreedSentence = new(@"^Greed\s*\(?(?<n>\d+)\)?$", Options);

    private static readonly Regex MayGreed = new(@"^(?:You|you) may Greed\s*\((?<greed>\d+)\)\s*:\s*(?<rest>.+)$", Options);

    private static readonly Regex OnSuccess = new(@"^On success,\s*(?<rest>.+)$", Options);

    private static readonly Regex OnFail = new(@"^On fail,\s*(?<rest>.+)$", Options);

    private static readonly Regex IfDo = new(@"^If you do,\s*(?<rest>.+)$", Options);

    private static readonly Regex IfHead = new(@"^If (?<cond>[^,]+),\s*(?<rest>.+)$", Options);

    private static readonly Regex TrailingIf = new(@"^(?<rest>.+?) if (?<cond>.+)$", Options);

    private static readonly Regex MayHead = new(@"^(?:You|you) (?:may|can) (?<rest>.+)$", Options);

    private static readonly Regex CritEachSentence = new(
        @"^for each (?:Opp's VT|VT your Opp\. controls) Crit\s*:\s*(?<sign>[+-])(?<n>\d+) PL to each VT that failed$", Options);

    private static readonly Regex LeadingCount = new(@"^For (?<count>(?:each|every) [^,]+),\s*(?<rest>.+)$", Options);

    private static readonly Regex ChoiceSentence = new(@"^Your Opp\. chooses to either (?<a>.+?),? or (?<b>.+)$", Options);

    private static readonly Regex CostDiscardSentence = new(@"^(?<clause>Discard (?:a|an|one|1) (?<filter>[A-Za-z0-9 ]+?) (?:in|from) your hand) to (?<rest>.+)$", Options);

    private static readonly Regex CostCoinsSentence = new(@"^Spend (?<n>\d+) Coins? to (?<rest>.+)$", Options);

    /// <param name="revealedBefore">[cards3] The cards are revealed before the effect starts (a Reinforcement answering "reveals 1 or more
    /// cards from their deck"): its placing words have them to place.</param>
    private IReadOnlyList<VCardLine> ReadLines(IReadOnlyList<string> sentences, bool revealedBefore = false)
    {
        sentences = TakePlCaps5(sentences, out var caps); // [v1] "(Max: +3 PL)" (VCardEffectReader.Triggers5.cs)
        var lines = new List<VCardLine>();
        var section = new List<VCardGate>();     // Low/High Tide, Positive/Negative: until the next head
        var persistent = new List<VCardGate>();  // "Ash Self 12." / "Chain.": for every following line

        // A keyword head ("Fuel:", "Invoke(1):", "Jolt:", "Crit:", "Grow:" ...) opens an effect that the sentences
        // after it belong to until the next head: "Invoke(1): -1 PL to this VT. +1 PL to 3 Backstage VT's you
        // control." is one paid effect, not a paid one and a free one (VCardLine.Continues).
        var carried = false;

        for (var index = 0; index < sentences.Count; index++)
        {
            var sentence = sentences[index];
            var body = sentence.TrimEnd('.').Trim();

            foreach (var keyword in UnsupportedKeywords)
            {
                if (Regex.IsMatch(body, $@"\b{Regex.Escape(keyword)}\b", Options)
                    && !Regex.IsMatch(body, @"\bUndertow the attached Ally$", Options)) // [final] the Ally the event named (VCardEffectReader.Final5.cs)
                    throw new Refused(VCardRefusal.UnsupportedKeyword, sentence, keyword.Split(' ')[0]);
            }

            var ash = AshSentence.Match(body);
            if (ash.Success)
            {
                var self = ash.Groups["who"].Value.StartsWith("Self", StringComparison.OrdinalIgnoreCase);
                persistent.Add(new VCardGate(self ? VCardGateKind.AshSelf : VCardGateKind.AshOpponent, int.Parse(ash.Groups["n"].Value)));
                continue;
            }

            if (ChainSentence.IsMatch(body))
            {
                persistent.Add(new VCardGate(VCardGateKind.Chain));
                continue;
            }

            // "Greed 2. -1 PL to this VT, +1 PL to another VT.": the sentence after it is the effect Greed pays for.
            if (GreedSentence.Match(body) is { Success: true } greedHead)
            {
                persistent.Add(new VCardGate(VCardGateKind.Greed, int.Parse(greedHead.Groups["n"].Value)));
                continue;
            }

            var gates = new List<VCardGate>();
            var sectionHead = false;
            body = MayCrit5(body, gates); // [v1] "you may Crit:", "your Opp. may Crit:" (VCardEffectReader.Triggers5.cs)
            while (true)
            {
                // [cards3] "they Crit: On fail, ..." - the opponent of the card's controller flips (8.1 Crit).
                if (TheyCrit.Match(body) is { Success: true } theirs)
                {
                    gates.Add(new VCardGate(VCardGateKind.Crit, 1, VCardSide.Opponent));
                    body = theirs.Groups["rest"].Value.Trim();
                    continue;
                }

                // [choices5] "For each Unlocked VT you control, Crit: ...": one coin per counted thing.
                if (ReadCountedCrit(body) is { } counted)
                {
                    gates.Add(counted.Gate);
                    body = counted.Body;
                    continue;
                }

                var gate = GatePrefix.Match(body);
                if (!gate.Success)
                    break;

                var word = Regex.Replace(gate.Groups["word"].Value, @"\s+", " ");
                if (gate.Groups["unity"].Success)
                {
                    gates.Add(new VCardGate(VCardGateKind.Unity, int.Parse(gate.Groups["unity"].Value)));
                }
                else if (gate.Groups["crit"].Success)
                {
                    gates.Add(new VCardGate(VCardGateKind.Crit, int.Parse(gate.Groups["crit"].Value)));
                }
                else if (gate.Groups["invoke"].Success)
                {
                    gates.Add(new VCardGate(VCardGateKind.Invoke, int.Parse(gate.Groups["invoke"].Value)));
                }
                else
                {
                    var kind = GateWords[word];
                    if (kind is VCardGateKind.LowTide or VCardGateKind.HighTide or VCardGateKind.Positive or VCardGateKind.Negative)
                    {
                        section.Clear();
                        section.Add(new VCardGate(kind));
                        sectionHead = true;
                    }
                    else
                    {
                        gates.Add(new VCardGate(kind, kind == VCardGateKind.Crit ? 1 : 0));
                    }
                }

                body = gate.Groups["rest"].Value.Trim();
            }

            // "You may Invoke(1): ..." - the cost is optional by its own definition (8.1: it triggers when the player
            // spends the Mana), so the "may" before it adds nothing the engine does not already ask.
            var mayInvoke = Regex.Match(body, @"^(?:You|you) may Invoke\s*\((?<invoke>\d+)\)\s*:\s*(?<rest>.+)$", Options);
            if (mayInvoke.Success)
            {
                gates.Add(new VCardGate(VCardGateKind.Invoke, int.Parse(mayInvoke.Groups["invoke"].Value)));
                body = mayInvoke.Groups["rest"].Value.Trim();
            }

            if (MayGreed.Match(body) is { Success: true } mayGreed)
            {
                gates.Add(new VCardGate(VCardGateKind.Greed, int.Parse(mayGreed.Groups["greed"].Value)));
                body = mayGreed.Groups["rest"].Value.Trim();
            }

            // "If this is your Active VT, Invoke(2): ..." - a condition before a keyword head: it is checked first, then
            // the keyword's gate or cost applies as if it opened the sentence.
            VCardCondition? early = null;
            if (IfHead.Match(body) is { Success: true } conditionFirst
                && (GatePrefix.IsMatch(conditionFirst.Groups["rest"].Value)
                    || Regex.IsMatch(conditionFirst.Groups["rest"].Value, @"^(?:You|you) may (?:(?:Invoke|Greed)\s*\(|Crit\s*:)", Options))
                && ReadCondition(conditionFirst.Groups["cond"].Value) is { } firstCondition)
            {
                early = firstCondition;
                body = conditionFirst.Groups["rest"].Value.Trim();
                while (GatePrefix.Match(body) is { Success: true } late)
                {
                    if (late.Groups["unity"].Success)
                        gates.Add(new VCardGate(VCardGateKind.Unity, int.Parse(late.Groups["unity"].Value)));
                    else if (late.Groups["crit"].Success)
                        gates.Add(new VCardGate(VCardGateKind.Crit, int.Parse(late.Groups["crit"].Value)));
                    else if (late.Groups["invoke"].Success)
                        gates.Add(new VCardGate(VCardGateKind.Invoke, int.Parse(late.Groups["invoke"].Value)));
                    else if (GateWords[Regex.Replace(late.Groups["word"].Value, @"\s+", " ")] is var kind
                             && kind is not (VCardGateKind.Positive or VCardGateKind.Negative)
                             && (kind is not (VCardGateKind.LowTide or VCardGateKind.HighTide) || TideAfterCondition5(firstCondition))) // [choices5]
                        gates.Add(new VCardGate(kind, kind == VCardGateKind.Crit ? 1 : 0));
                    else
                        throw new Refused(VCardRefusal.UnreadSentence, sentence, null);
                    body = late.Groups["rest"].Value.Trim();
                }

                var lateInvoke = Regex.Match(body, @"^(?:You|you) may Invoke\s*\((?<invoke>\d+)\)\s*:\s*(?<rest>.+)$", Options);
                if (lateInvoke.Success)
                {
                    gates.Add(new VCardGate(VCardGateKind.Invoke, int.Parse(lateInvoke.Groups["invoke"].Value)));
                    body = lateInvoke.Groups["rest"].Value.Trim();
                }

                if (MayGreed.Match(body) is { Success: true } lateGreed)
                {
                    gates.Add(new VCardGate(VCardGateKind.Greed, int.Parse(lateGreed.Groups["greed"].Value)));
                    body = lateGreed.Groups["rest"].Value.Trim();
                }

                body = MayCrit5(body, gates); // [v1]
            }

            // [cards3] "You may Invoke(1): Havoc: ..." (Nihmune, Crimson Bloom, Shylily): a delayed keyword after the optional cost.
            // The cost is paid when the effect triggers, then the line is scheduled (VCardRules OpenLine, ScheduleDelayed).
            if (early is null && gates.Count > 0 && gates[^1].Kind is VCardGateKind.Invoke or VCardGateKind.Greed)
            {
                while (GatePrefix.Match(body) is { Success: true } delayed
                       && !delayed.Groups["unity"].Success && !delayed.Groups["crit"].Success && !delayed.Groups["invoke"].Success
                       && GateWords.TryGetValue(Regex.Replace(delayed.Groups["word"].Value, @"\s+", " "), out var delayKind)
                       && delayKind is VCardGateKind.Grow or VCardGateKind.Havoc or VCardGateKind.Aftershock)
                {
                    gates.Add(new VCardGate(delayKind));
                    body = delayed.Groups["rest"].Value.Trim();
                }
            }

            var unknown = UnknownPrefix.Match(body + " ");
            if (unknown.Success && !body.StartsWith("On success", StringComparison.OrdinalIgnoreCase)
                                && !body.StartsWith("On fail", StringComparison.OrdinalIgnoreCase))
                throw new Refused(VCardRefusal.UnsupportedKeyword, sentence, unknown.Groups["word"].Value);

            if (body.Length == 0)
                throw new Refused(VCardRefusal.UnreadSentence, sentence, null);

            var allGates = persistent.Concat(section).Concat(gates).ToList();
            var crit = gates.Any(gate => gate.Kind == VCardGateKind.Crit);
            var continues = gates.Count == 0 && carried && !sectionHead;
            carried = gates.Count > 0 || (carried && !sectionHead);

            // "Crit: On success, X. On fail, Y." spans two sentences; "Crit: On fail, X." runs only on a fail.
            if (crit && OnSuccess.Match(body) is { Success: true } success)
            {
                IReadOnlyList<VCardInstruction>? onFail = null;
                if (index + 1 < sentences.Count && OnFail.Match(sentences[index + 1].TrimEnd('.').Trim()) is { Success: true } fail)
                {
                    onFail = ReadSteps(fail.Groups["rest"].Value, sentences[index + 1]);
                    index++;
                }

                // [v1] A condition printed before the Crit ("if ..., you may Crit: On success, ...") is the line's condition.
                lines.Add(new VCardLine(sentence, allGates, early, ReadSteps(success.Groups["rest"].Value, sentence), onFail, continues));
                continue;
            }

            if (crit && OnFail.Match(body) is { Success: true } failOnly)
            {
                lines.Add(new VCardLine(sentence, allGates, early, [], ReadSteps(failOnly.Groups["rest"].Value, sentence), continues));
                continue;
            }

            // "for each Opp's VT Crit: -1 PL to each VT that failed": one coin per VTuber, the failures pay.
            if (CritEachSentence.Match(body) is { Success: true } each)
            {
                var amount = int.Parse(each.Groups["n"].Value) * (each.Groups["sign"].Value == "-" ? -1 : 1);
                lines.Add(new VCardLine(sentence, allGates, null,
                [
                    new VCardInstruction(VCardInstructionKind.CritEach, body, amount, new VCardTarget(VCardSide.Opponent, VCardPlace.Any, All: true)),
                ], Continues: continues));
                continue;
            }

            if (ReadFinal8Line(body, sentence, allGates, early, continues) is { } final8) // [final8] VCardEffectReader.Final8.cs
            {
                lines.AddRange(final8);
                continue;
            }

            if (ReadFinal6Line(body, sentence, allGates, early, continues) is { } final6) // [final6] VCardEffectReader.Final6.cs
            {
                lines.AddRange(final6);
                continue;
            }

            if (ReadTriggers5Line(body, sentence, allGates, early, continues) is { } aimed) // [v1]
            {
                lines.AddRange(aimed);
                continue;
            }

            if (early is null && ReadFinal5Line(body, sentence, allGates, continues) is { } final5) // [final] VCardEffectReader.Final5.cs
            {
                lines.AddRange(final5);
                continue;
            }

            // [choices5] A sentence whose instruction names what its own condition names (VCardEffectReader.Choices5.cs).
            if (early is null && ReadChoices5Line(body, sentence, allGates, continues) is { } special)
            {
                lines.AddRange(special);
                continue;
            }

            VCardCondition? condition = early;
            var ifDo = early is null ? IfDo.Match(body) : Match.Empty;
            if (ifDo.Success)
            {
                condition = new VCardCondition(VCardConditionKind.YouDid);
                body = ifDo.Groups["rest"].Value;
            }
            else if (early is null)
            {
                var conditional = IfHead.Match(body);
                if (conditional.Success)
                {
                    condition = ReadCondition(conditional.Groups["cond"].Value)
                                ?? throw new Refused(VCardRefusal.UnreadSentence, sentence, null);
                    body = conditional.Groups["rest"].Value;
                }
                else if (TrailingIf.Match(body) is { Success: true } trailing && !trailing.Groups["rest"].Value.Contains(',')
                         && ReadCondition(trailing.Groups["cond"].Value) is { } after)
                {
                    // "+1 PL to this VT if it matches the element of the Active World": one instruction, its condition behind it.
                    condition = after;
                    body = trailing.Groups["rest"].Value;
                }
            }

            // [cards3] A condition printed before a delayed keyword ("If you applied a status effect this turn, Havoc: ...") is
            // read when the effect triggers, not when the delayed line fires (VCardRules OpenLine).
            var earlyBeforeDelay = early is not null && allGates.Any(gate => gate.Kind is VCardGateKind.Grow or VCardGateKind.Havoc or VCardGateKind.Aftershock);
            lines.Add(new VCardLine(sentence, allGates, condition, ReadBody(body, sentence), Continues: continues, ConditionFirst: earlyBeforeDelay));
        }

        if (lines.Count == 0)
            throw new Refused(VCardRefusal.UnreadSentence, sentences.FirstOrDefault(), null);

        return PlaceOnlyRevealed(CapLines5(lines, caps), revealedBefore); // [v1]
    }

    /// <summary>
    /// The placing words ("draw 1", "add 1 to your hand", "put the rest on the bottom") place cards an earlier
    /// "Reveal/Look at the top N" of the same effect showed. Without one before them "draw 1" is a plain draw ("If you
    /// played an Ally this turn, draw 1."), and every other placing word has nothing to place: refused.
    /// </summary>
    private static List<VCardLine> PlaceOnlyRevealed(List<VCardLine> lines, bool revealedBefore = false)
    {
        var revealed = revealedBefore;

        IReadOnlyList<VCardInstruction> Check(IReadOnlyList<VCardInstruction> steps, string sentence)
        {
            var result = new List<VCardInstruction>(steps.Count);
            foreach (var step in steps)
            {
                var checkedStep = step;
                if (step.Kind == VCardInstructionKind.RevealTop)
                {
                    revealed = true;
                }
                else if (step.Alternatives is { } alternatives)
                {
                    checkedStep = step with { Alternatives = alternatives.Select(alternative => Check(alternative, sentence)).ToList() };
                }
                else if (!revealed && step.Kind is VCardInstructionKind.RevealedToHand or VCardInstructionKind.RevealedDiscard
                             or VCardInstructionKind.RevealedToBottom or VCardInstructionKind.RevealedToTop or VCardInstructionKind.RevealedShuffle
                             or VCardInstructionKind.RevealedToTopOrBottom or VCardInstructionKind.RevealedDiscardOrTop)
                {
                    checkedStep = step is { Kind: VCardInstructionKind.RevealedToHand, Amount: > 0, Filter: null, Rest: false }
                        ? step with { Kind = VCardInstructionKind.Draw }
                        : throw new Refused(VCardRefusal.UnreadSentence, sentence, null);
                }

                result.Add(checkedStep);
            }

            return result;
        }

        return lines.Select(line => line with
        {
            Steps = Check(line.Steps, line.Text),
            OnFail = line.OnFail is null ? null : Check(line.OnFail, line.Text),
        }).ToList();
    }

    /// <summary>
    /// The instructions of one sentence body: the special shapes (a leading "For each ...", "Your Opp. chooses to
    /// either X or Y", a cost "Discard a Support in your hand to X", "Spend 1 Coin to X"), else comma/"and" chains.
    /// </summary>
    private static IReadOnlyList<VCardInstruction> ReadBody(string body, string sentence)
    {
        if (ReadTriggers5Body(body) is { } standing)
            return standing; // [v1] standing effects that "can only" reads before MayHead (VCardEffectReader.Triggers5.cs)

        // [cards3] "Your Opp. may/can X" with X in their words: the opponent resolves X as "you" (VCardEffectReader.Cards3.cs).
        if (ReadMirrored(body, sentence) is { } mirrored)
            return mirrored;
        if (ReadChoices5Body(body, sentence) is { } choices5) // [choices5] "Choose one: A OR B", "choose two: A, B, or C"
            return choices5;

        if (LeadingCount.Match(body) is { Success: true } leading)
        {
            var count = ReadCount(leading.Groups["count"].Value) ?? throw new Refused(VCardRefusal.UnreadSentence, sentence, null);
            return ReadSteps(leading.Groups["rest"].Value, sentence).Select(step => step with { Count = count }).ToList();
        }

        if (ReadChooseOne(body, sentence) is { } chooseOne)
            return chooseOne;

        if (ChoiceSentence.Match(body) is { Success: true } choice)
        {
            var a = ReadOpponentAlternative(choice.Groups["a"].Value) ?? throw new Refused(VCardRefusal.UnreadSentence, sentence, null);
            var b = ReadOpponentAlternative(choice.Groups["b"].Value) ?? throw new Refused(VCardRefusal.UnreadSentence, sentence, null);
            return [new VCardInstruction(VCardInstructionKind.Choice, body, Chooser: VCardSide.Opponent, Alternatives: [a, b])];
        }

        // "Discard this Mascot to trigger the Positive effect of a Negative VT": discarding it is the cost (4.5.2.2 chain).
        if (Regex.Match(body, @"^(?<clause>Discard this Mascot) to (?<rest>.+)$", Options) is { Success: true } mascotCost)
            return [new VCardInstruction(VCardInstructionKind.DiscardMascot, mascotCost.Groups["clause"].Value), .. ReadSteps(mascotCost.Groups["rest"].Value, sentence)];

        if (CostDiscardSentence.Match(body) is { Success: true } cost)
        {
            // "Discard one card from your hand to X": any card; "Discard a Support in your hand to X": a filtered one.
            var word = cost.Groups["filter"].Value;
            var anyCard = word.Equals("card", StringComparison.OrdinalIgnoreCase);
            var filter = anyCard ? null : ReadFilter(word) ?? throw new Refused(VCardRefusal.UnreadSentence, sentence, null);
            return
            [
                new VCardInstruction(VCardInstructionKind.DiscardFromHand, cost.Groups["clause"].Value, 1, Filter: filter),
                .. ReadSteps(cost.Groups["rest"].Value, sentence),
            ];
        }

        if (CostCoinsSentence.Match(body) is { Success: true } coins)
        {
            return
            [
                new VCardInstruction(VCardInstructionKind.SpendCoins, $"Spend {coins.Groups["n"].Value} Coin", int.Parse(coins.Groups["n"].Value)),
                .. ReadSteps(coins.Groups["rest"].Value, sentence),
            ];
        }

        return ReadSteps(body, sentence);
    }

    /// <summary>One alternative of "Your Opp. chooses to either X or Y", read from the card controller's side ("their" = the opponent).</summary>
    private static IReadOnlyList<VCardInstruction>? ReadOpponentAlternative(string text)
    {
        var clause = text.Trim().TrimEnd('.').Trim();
        var both = Regex.Match(clause, $@"^discard the top card of their deck and {Number} cards? from their hand$", Options);
        if (both.Success)
        {
            return
            [
                new VCardInstruction(VCardInstructionKind.Mill, "discard the top card of their deck", 1, Side: VCardSide.Opponent),
                new VCardInstruction(VCardInstructionKind.DiscardFromHand, clause, ToNumber(both.Groups["n"].Value), Side: VCardSide.Opponent),
            ];
        }

        var single = ReadInstruction(clause);
        return single is null ? null : [single];
    }

    /// <summary>Comma- and "and"-chained instructions (4.5.2.2), each one fully read or the card is refused.</summary>
    private static IReadOnlyList<VCardInstruction> ReadSteps(string body, string sentence)
    {
        if (ReadTriggers5Body(body) is { } standing)
            return standing; // [v1] "you can only play 1 Support this turn" is not an optional instruction

        var optional = false;
        var may = MayHead.Match(body.Trim());
        if (may.Success)
        {
            optional = true;
            body = may.Groups["rest"].Value;
        }

        // A word that is optional by itself ("your Opp. may do the same") stays optional without a "may" before it.
        var whole = ReadInstruction(body.Trim());
        if (whole is not null)
            return [whole with { Optional = optional || whole.Optional }];

        // Two instructions under one verb ("discard your Mascot and 1 card from your hand"), or a choice of two
        // ("draw 1 card or +1 PL to a Backstage VT you control"): the whole clause, before it is split.
        if (ReadCompound(body.Trim()) is { } compound)
            return compound.Select((step, index) => index == 0 ? step with { Optional = optional } : step).ToList();
        if (ReadOwnChoice(body.Trim()) is { } choice)
            return [choice with { Optional = optional }];

        var steps = new List<VCardInstruction>();
        // [choices5] ", and" ("discard one, and add one to their hand") is the same comma.
        foreach (var commaPart in Regex.Split(body, @",\s*(?:then\s+|and\s+(?:then\s+)?)?", Options))
        {
            var part = commaPart.Trim();
            if (part.Length == 0)
                continue;

            // A comma part is read whole first ("draw any Worlds and Boosts revealed"), then split at "and".
            var partMay = MayHead.Match(part);
            var partText = partMay.Success ? partMay.Groups["rest"].Value : part;
            var partWhole = ReadInstruction(partText) ?? ReadOwnChoice(partText);
            if (partWhole is not null)
            {
                steps.Add(partWhole with { Optional = (optional && steps.Count == 0) || partMay.Success || partWhole.Optional });
                continue;
            }

            var first = true;
            foreach (var andPart in Regex.Split(part, @"\s+and\s+(?:then\s+)?", Options))
            {
                var text = andPart.Trim();
                if (text.Length == 0)
                    continue;
                var innerMay = MayHead.Match(text);
                var instruction = ReadInstruction(innerMay.Success ? innerMay.Groups["rest"].Value : text)
                                  ?? throw new Refused(VCardRefusal.UnreadSentence, sentence, null);
                var optionalHere = (optional && steps.Count == 0) || innerMay.Success || (first && partMay.Success) || instruction.Optional;
                steps.Add(instruction with { Optional = optionalHere });
                first = false;
            }
        }

        if (steps.Count == 0)
            throw new Refused(VCardRefusal.UnreadSentence, sentence, null);

        // "Bolster a VT you control, +1 PL to a different VT you control": after an instruction that went to a VTuber,
        // "a different"/"another" VT is one other than that VTuber.
        for (var index = 1; index < steps.Count; index++)
        {
            // After "this VT" the two readings agree, and "other than this card" stays put when the step repeats.
            if (steps[index].Target is { Other: true } other
                && Regex.IsMatch(steps[index].Text, @"\b(?:a different|another) VT\b", Options)
                && steps.Take(index).LastOrDefault(before => before.Target is not null
                                                           && before.Kind is VCardInstructionKind.PowerLevel or VCardInstructionKind.Token)
                    is { Target.Place: not VCardPlace.This })
                steps[index] = steps[index] with { Target = other with { Other = false, NotSubject = true } };
        }

        return steps;
    }

    // ------------------------------------------------------------------------------------------ vocabulary

    private const string Number = @"(?<n>\d+|a|an|one|two|three)";

    private static readonly Regex Draw = new($@"^draw {Number} cards?$", Options);
    private static readonly Regex OpponentDraws = new($@"^your Opp\. draws {Number} cards?$", Options);
    private static readonly Regex BothDraw = new($@"^you and your Opp\. draw {Number} cards?$", Options);
    private static readonly Regex PowerLevel = new(@"^(?<sign>[+-])(?<n>\d+) PL to (?<target>.+)$", Options);
    private static readonly Regex Mill = new(
        @"^discard the top (?:(?<n>\d+) cards|card) of (?<whose>your|your Opp's|Opp's) deck$", Options);
    private static readonly Regex DiscardHand = new($@"^discard {Number} cards? from your hand$", Options);
    private static readonly Regex OpponentDiscardsHand = new($@"^your Opp\. discards {Number} cards? from their hand$", Options);
    private static readonly Regex Search = new(@"^search your deck for (?:a|an) (?<filter>.+)$", Options);
    private static readonly Regex Generate = new(@"^Generate\s*\((?<n>\d+)\)$", Options);
    private static readonly Regex CoinPile = new(@"^Coin Pile(?:\s*\((?<n>\d+)\)|(?<twice> twice))?$", Options);
    private static readonly Regex Buff = new(@"^(?<token>Feed|Bolster|Bless|Submerge) (?<target>.+?)(?<twice> twice)?$", Options);
    private static readonly Regex Stacked = new(
        @"^(?<token>Decay|Exalt) (?<n>\d+|a) (?:of your Opp's VT's|Opp's VT|of your Opp's VT) by (?<m>\d+)$", Options);
    private static readonly Regex Spot = new(@"^(?<token>Burn|Fracture) any (?:VT spot|spot a VT is on)$", Options);
    private static readonly Regex Swap = new(@"^swap the position of 2 of your VT's$", Options);
    private static readonly Regex MascotToDeck = new(@"^move your Opp's Mascot to their deck$", Options);
    private static readonly Regex DiscardMascot = new(@"^discard (?<whose>your|your Opp's) Mascot$", Options);
    private static readonly Regex DiscardWorld = new(@"^discard the Active World$", Options);
    private static readonly Regex Undertow = new(@"^Undertow (?:1|an Opp's VT)$", Options);
    private static readonly Regex Unlock = new(@"^Unlock a card you control$", Options);

    // Run 2 vocabulary.
    private static readonly Regex DiscardVt = new(@"^discard (?<target>(?:\d+|a|an|one) of your (?:Backstage )?(?:PL\d+ )?VT's|a (?:Backstage )?VT you control)$", Options);
    private static readonly Regex ReturnToDeck = new(@"^return (?<target>.+?) to (?:their|its owner's) deck$", Options);
    private static readonly Regex SwapWithThis = new(@"^swap this VT with (?:another|a different) VT you control$", Options);
    private static readonly Regex RevealTop = new(
        @"^(?<verb>reveal|look at) the top (?:(?<n>\d+|two|three) cards|card) of (?<whose>your|your Opp's|you Opp's|their) deck$", Options);
    private static readonly Regex RevealedHandCount = new(
        @"^(?:draw|add) (?<n>1|one|2|two)(?: of them| revealed cards?| of the revealed cards)?(?: to (?<whose>your|their) hand)?$", Options);
    private static readonly Regex RevealedHandRest = new(@"^(?:add the (?:last 1|last card|rest|revealed cards) to (?<whose>your|their) hand|draw the rest)$", Options);
    private static readonly Regex RevealedHandFilter = new(@"^draw any (?<filter>[A-Za-z]+?)s? revealed$", Options);
    private static readonly Regex RevealedDiscardCount = new(@"^(?:discard (?<n>1|one)(?: of (?:them|the revealed cards))?|choose one to discard)$", Options);
    private static readonly Regex RevealedDiscardAny = new(@"^discard any (?<filter>[A-Za-z]+?)s? you revealed this way$", Options);
    private static readonly Regex RevealedDiscardRest = new(@"^discard the (?:last card|rest)$", Options);
    private static readonly Regex RevealedBottomRest = new(@"^(?:put|return) the (?:rest|other|others) (?:on|to|at) the bottom(?: of (?:your|their) deck)?$", Options);
    private static readonly Regex RevealedBottomCount = new(@"^put (?<n>1|one) on the bottom of (?:your|their) deck$", Options);
    private static readonly Regex RevealedBottomFilter = new(@"^return each (?<filter>[A-Za-z]+) revealed to the bottom of (?:your|their) deck$", Options);
    private static readonly Regex RevealedTopRest = new(
        @"^(?:put|return) the (?:rest|other|others|revealed cards) (?:back )?(?:on|to) (?:the )?top(?: of (?:your|their) deck)?$", Options);
    private static readonly Regex RevealedTopOrBottom = new(
        @"^(?:put|return) (?:it|that card|the rest) (?:back )?(?:to|on) (?:either )?the top or bottom of (?:your|their) deck$", Options);
    private static readonly Regex RevealedShuffle = new(@"^shuffle the rest (?:back )?(?:in|into (?:your|their) deck)$", Options);
    private static readonly Regex RevealedDiscardOrTop = new(@"^either discard it or put it back on top$", Options);
    private static readonly Regex SearchDiscard = new(@"^search your discard pile for (?:a|an) (?<filter>.+?)(?: to add to your hand)?$", Options);
    private static readonly Regex RepeatForOpponent = new(@"^your Opp\. may do the same with their discard pile$", Options);
    private static readonly Regex RemoveStatus = new(@"^(?:remove|clear) a status effect$", Options);
    private static readonly Regex UnlockAllies = new(@"^Unlock (?<n>two|\d+) Allies on a different VT$", Options);
    private static readonly Regex DiscardAlly = new(@"^discard an additional Ally from another VT you control$", Options);
    private static readonly Regex SpendCoins = new(@"^spend (?:(?<up>up to )?(?<n>\d+)|(?<any>any number of)) Coins?$", Options);
    private static readonly Regex TrailingCount = new(@"^(?<core>.+?)\s+(?<count>for (?:each|every|all) .+)$", Options);

    /// <summary>One instruction, or null when the clause is not in the vocabulary.</summary>
    public static VCardInstruction? ReadInstruction(string clause)
    {
        var text = clause.Trim().TrimEnd('.').Trim();
        var plain = ReadPlainInstruction(text);
        if (plain is not null)
            return plain;

        // "+1 PL to this VT for each PL8 VT in your discard pile", "Draw 1 card for each success".
        if (TrailingCount.Match(text) is { Success: true } counted && ReadCount(counted.Groups["count"].Value) is { } count
            && ReadPlainInstruction(counted.Groups["core"].Value) is { } core)
            return core with { Text = text, Count = count };

        return null;
    }

    private static VCardInstruction? ReadPlainInstruction(string text)
    {
        if (ReadChoices5Instruction(text) is { } choices5) // [choices5] VCardEffectReader.Choices5.cs
            return choices5;
        if (ReadFinal5Instruction(text) is { } final5) // [final] VCardEffectReader.Final5.cs
            return final5;

        Match match;

        if ((match = Draw.Match(text)).Success)
            return new VCardInstruction(VCardInstructionKind.Draw, text, ToNumber(match.Groups["n"].Value));
        if ((match = OpponentDraws.Match(text)).Success)
            return new VCardInstruction(VCardInstructionKind.Draw, text, ToNumber(match.Groups["n"].Value), Side: VCardSide.Opponent);
        if ((match = BothDraw.Match(text)).Success)
            return new VCardInstruction(VCardInstructionKind.Draw, text, ToNumber(match.Groups["n"].Value), Side: VCardSide.Both);

        if ((match = PowerLevel.Match(text)).Success)
        {
            var target = ReadTarget(match.Groups["target"].Value);
            if (target is null)
                return null;
            var amount = int.Parse(match.Groups["n"].Value) * (match.Groups["sign"].Value == "-" ? -1 : 1);
            return new VCardInstruction(VCardInstructionKind.PowerLevel, text, amount, target);
        }

        if ((match = Mill.Match(text)).Success)
        {
            var count = match.Groups["n"].Success ? int.Parse(match.Groups["n"].Value) : 1;
            var side = match.Groups["whose"].Value.Equals("your", StringComparison.OrdinalIgnoreCase) ? VCardSide.You : VCardSide.Opponent;
            return new VCardInstruction(VCardInstructionKind.Mill, text, count, Side: side);
        }

        if ((match = DiscardHand.Match(text)).Success)
            return new VCardInstruction(VCardInstructionKind.DiscardFromHand, text, ToNumber(match.Groups["n"].Value));
        if ((match = OpponentDiscardsHand.Match(text)).Success)
            return new VCardInstruction(VCardInstructionKind.DiscardFromHand, text, ToNumber(match.Groups["n"].Value), Side: VCardSide.Opponent);

        if ((match = Search.Match(text)).Success)
        {
            // [cards3] An unread filter falls through: "search your deck for a Mascot, reveal it, and add it to your hand".
            if (ReadFilter(match.Groups["filter"].Value) is { } filter)
                return new VCardInstruction(VCardInstructionKind.Search, text, 1, Filter: filter);
        }

        if ((match = SearchDiscard.Match(text)).Success)
        {
            var filter = ReadFilter(match.Groups["filter"].Value);
            return filter is null ? null : new VCardInstruction(VCardInstructionKind.SearchDiscard, text, 1, Filter: filter);
        }

        if ((match = Generate.Match(text)).Success)
            return new VCardInstruction(VCardInstructionKind.Generate, text, int.Parse(match.Groups["n"].Value));

        if ((match = CoinPile.Match(text)).Success)
        {
            var coins = match.Groups["n"].Success ? int.Parse(match.Groups["n"].Value) : match.Groups["twice"].Success ? 2 : 1;
            return new VCardInstruction(VCardInstructionKind.CoinPile, text, coins);
        }

        if ((match = SpendCoins.Match(text)).Success)
        {
            return match.Groups["any"].Success
                ? new VCardInstruction(VCardInstructionKind.SpendCoins, text, int.MaxValue, Any: true)
                : new VCardInstruction(VCardInstructionKind.SpendCoins, text, int.Parse(match.Groups["n"].Value),
                    Any: match.Groups["up"].Success);
        }

        if ((match = Stacked.Match(text)).Success)
        {
            var count = ToNumber(match.Groups["n"].Value);
            return new VCardInstruction(VCardInstructionKind.Token, text, int.Parse(match.Groups["m"].Value),
                new VCardTarget(VCardSide.Opponent, VCardPlace.Any, count), Token: TokenOf(match.Groups["token"].Value));
        }

        if ((match = Buff.Match(text)).Success)
        {
            var target = ReadTarget(match.Groups["target"].Value);
            if (target is null)
                return null;
            return new VCardInstruction(VCardInstructionKind.Token, text, 1, target, Token: TokenOf(match.Groups["token"].Value),
                Times: match.Groups["twice"].Success ? 2 : 1);
        }

        // 8.2.7.1: an Opponent's Board Spot. "any spot a VT is on" names an occupied one; "any VT spot" any of them.
        if ((match = Spot.Match(text)).Success)
            return new VCardInstruction(VCardInstructionKind.SpotStatus, text, 1, Token: TokenOf(match.Groups["token"].Value),
                Occupied: text.EndsWith("spot a VT is on", StringComparison.OrdinalIgnoreCase));

        if (Swap.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.Swap, text, 2, new VCardTarget(VCardSide.You, VCardPlace.Any, 2));
        if (SwapWithThis.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.SwapWithThis, text, 1, new VCardTarget(VCardSide.You, VCardPlace.Any, Other: true));
        if (MascotToDeck.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.MoveMascotToDeck, text, Side: VCardSide.Opponent);
        if ((match = DiscardMascot.Match(text)).Success)
            return new VCardInstruction(VCardInstructionKind.DiscardMascot, text,
                Side: match.Groups["whose"].Value.Equals("your", StringComparison.OrdinalIgnoreCase) ? VCardSide.You : VCardSide.Opponent);
        if (DiscardWorld.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.DiscardWorld, text);
        if (Undertow.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.Undertow, text, 1, Side: VCardSide.Opponent);
        if (Unlock.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.Unlock, text, 1);

        if ((match = DiscardVt.Match(text)).Success)
        {
            var target = ReadTarget(match.Groups["target"].Value);
            return target is { Side: VCardSide.You } ? new VCardInstruction(VCardInstructionKind.DiscardVt, text, 1, target) : null;
        }

        if ((match = ReturnToDeck.Match(text)).Success)
        {
            var target = ReadTarget(match.Groups["target"].Value);
            return target is null ? null : new VCardInstruction(VCardInstructionKind.ReturnToDeck, text, 1, target);
        }

        if ((match = RevealTop.Match(text)).Success)
        {
            var count = match.Groups["n"].Success ? ToNumber(match.Groups["n"].Value) : 1;
            var whose = match.Groups["whose"].Value.Equals("your", StringComparison.OrdinalIgnoreCase) ? VCardSide.You : VCardSide.Opponent;
            return new VCardInstruction(VCardInstructionKind.RevealTop, text, count, Side: whose,
                Private: match.Groups["verb"].Value.StartsWith("look", StringComparison.OrdinalIgnoreCase));
        }

        if ((match = RevealedHandCount.Match(text)).Success)
            return new VCardInstruction(VCardInstructionKind.RevealedToHand, text, ToNumber(match.Groups["n"].Value));
        if (RevealedHandRest.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.RevealedToHand, text, Rest: true);
        if ((match = RevealedHandFilter.Match(text)).Success)
        {
            var filter = ReadFilter(match.Groups["filter"].Value);
            return filter is null ? null : new VCardInstruction(VCardInstructionKind.RevealedToHand, text, Filter: filter, Rest: true);
        }

        if ((match = RevealedDiscardCount.Match(text)).Success)
            return new VCardInstruction(VCardInstructionKind.RevealedDiscard, text, 1);
        if ((match = RevealedDiscardAny.Match(text)).Success)
        {
            var filter = ReadFilter(match.Groups["filter"].Value);
            return filter is null ? null : new VCardInstruction(VCardInstructionKind.RevealedDiscard, text, Filter: filter, Any: true);
        }

        if (RevealedDiscardRest.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.RevealedDiscard, text, Rest: true);
        if (RevealedBottomRest.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.RevealedToBottom, text, Rest: true);
        if ((match = RevealedBottomCount.Match(text)).Success)
            return new VCardInstruction(VCardInstructionKind.RevealedToBottom, text, 1);
        if ((match = RevealedBottomFilter.Match(text)).Success)
        {
            var filter = ReadFilter(match.Groups["filter"].Value);
            return filter is null ? null : new VCardInstruction(VCardInstructionKind.RevealedToBottom, text, Filter: filter, Rest: true);
        }

        if (RevealedTopRest.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.RevealedToTop, text, Rest: true);
        if (RevealedTopOrBottom.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.RevealedToTopOrBottom, text, Rest: true);
        if (RevealedShuffle.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.RevealedShuffle, text, Rest: true);
        if (RevealedDiscardOrTop.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.RevealedDiscardOrTop, text, Rest: true);

        if (RepeatForOpponent.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.Repeat, text, Side: VCardSide.Opponent, Optional: true, Chooser: VCardSide.Opponent);
        if (RemoveStatus.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.RemoveStatus, text, 1);
        if ((match = UnlockAllies.Match(text)).Success)
            return new VCardInstruction(VCardInstructionKind.UnlockAllies, text, ToNumber(match.Groups["n"].Value));
        if (DiscardAlly.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.DiscardAlly, text, 1);

        return ReadRound4Instruction(text);
    }

    /// <summary>The token keyword's stable counter name.</summary>
    private static string TokenOf(string word) => word.ToLowerInvariant() switch
    {
        "feed" => VCardTokens.Food,
        "bolster" => VCardTokens.Bolster,
        "bless" => VCardTokens.Bless,
        "submerge" => VCardTokens.Submerge,
        "decay" => VCardTokens.Decay,
        "exalt" => VCardTokens.Exalt,
        "burn" => VCardTokens.Burn,
        "fracture" => VCardTokens.Fracture,
        _ => throw new ArgumentOutOfRangeException(nameof(word), word, "Not a token keyword."),
    };

    private static int ToNumber(string word) => word.ToLowerInvariant() switch
    {
        "a" or "an" or "one" => 1,
        "two" => 2,
        "three" => 3,
        _ => int.Parse(word),
    };

    private static VCardCardKind? KindOf(string word) => word.ToLowerInvariant() switch
    {
        "mascot" => VCardCardKind.Mascot,
        "world" => VCardCardKind.World,
        "vt" => VCardCardKind.Vt,
        "support" or "ally" or "allie" or "boost" or "reinforcement" => VCardCardKind.Support,
        _ => null,
    };

    // ------------------------------------------------------------------------------------------ counts

    private const string ElementWord = "(?:Fire|Water|Grass|Platinum|Electric|Divine|Chaos)";

    private static readonly (Regex Phrase, Func<Match, VCardCount> Build)[] CountPhrases =
    [
        (new Regex(@"^for each success$", Options), _ => new VCardCount(VCardCountKind.Successes)),
        (new Regex(@"^for each fail$", Options), _ => new VCardCount(VCardCountKind.Fails)),
        (new Regex(@"^for (?:each|every) (?:Support|card|Mascot|VT|Ally|Boost) (?:you discarded|discarded this way)$", Options),
            _ => new VCardCount(VCardCountKind.Tally)),
        (new Regex(@"^for each Coin(?: spent)?(?: this way)?$", Options), _ => new VCardCount(VCardCountKind.Tally)),
        (new Regex(@"^for every (?<n>\d+|two|three) Coins(?: spent)?(?: this way)?$", Options),
            m => new VCardCount(VCardCountKind.Tally, ToNumber(m.Groups["n"].Value))),
        (new Regex(@"^for each PL(?<l>8|9|10) VT in your discard pile$", Options),
            m => new VCardCount(VCardCountKind.DiscardPile, Cards: new VCardCardFilter([VCardCardKind.Vt], int.Parse(m.Groups["l"].Value)))),
        (new Regex($@"^for all your Backstage VT's that are not (?<el>{ElementWord})$", Options),
            m => new VCardCount(VCardCountKind.BoardVts, Vts: new VCardTarget(VCardSide.You, VCardPlace.Backstage, All: true,
                NotElement: Capitalise(m.Groups["el"].Value)))),
        (new Regex($@"^for each (?<el>{ElementWord}) VT with (?<kw>Tide|Low Tide|High Tide|Coastline|Chain|Jolt) on your Backstage$", Options),
            m => new VCardCount(VCardCountKind.BoardVts, Vts: new VCardTarget(VCardSide.You, VCardPlace.Backstage, All: true,
                Element: Capitalise(m.Groups["el"].Value), Keyword: m.Groups["kw"].Value))),
        (new Regex(@"^for each Backstage VT you control$", Options),
            _ => new VCardCount(VCardCountKind.BoardVts, Vts: new VCardTarget(VCardSide.You, VCardPlace.Backstage, All: true))),
        (new Regex(@"^for each Backstage VT your Opp\. controls$", Options),
            _ => new VCardCount(VCardCountKind.BoardVts, Vts: new VCardTarget(VCardSide.Opponent, VCardPlace.Backstage, All: true))),
        (new Regex(@"^for each Backstage PL(?<l>8|9|10) VT you control$", Options),
            m => new VCardCount(VCardCountKind.BoardVts, Vts: new VCardTarget(VCardSide.You, VCardPlace.Backstage, All: true,
                Level: int.Parse(m.Groups["l"].Value)))),
        (new Regex(@"^for each VT you control affected by a status effect$", Options),
            _ => new VCardCount(VCardCountKind.BoardVts, Vts: new VCardTarget(VCardSide.You, VCardPlace.Any, All: true, WithStatus: true))),
        (new Regex(@"^for every (?<n>two|\d+) Burns your Opp\. has$", Options),
            m => new VCardCount(VCardCountKind.Burns, ToNumber(m.Groups["n"].Value), Side: VCardSide.Opponent)),
        (new Regex(@"^for every Burn token on your Opp's board$", Options),
            _ => new VCardCount(VCardCountKind.Burns, Side: VCardSide.Opponent)),
        (new Regex(@"^for each Decayed VT your Opp\. has$", Options),
            _ => new VCardCount(VCardCountKind.BoardVts, Vts: new VCardTarget(VCardSide.Opponent, VCardPlace.Any, All: true, States: [VCardVtState.Decayed]))),
        (new Regex(@"^for each Backstage VT your Opp\. controls with at least (?<n>\d+) PL$", Options),
            m => new VCardCount(VCardCountKind.BoardVts, Vts: new VCardTarget(VCardSide.Opponent, VCardPlace.Backstage, All: true,
                MinPower: int.Parse(m.Groups["n"].Value)))),
        (new Regex($@"^for every {CountWord} VT's that are Fractured$", Options),
            m => new VCardCount(VCardCountKind.BoardVts, ToNumber(m.Groups["n"].Value),
                new VCardTarget(VCardSide.Any, VCardPlace.Any, All: true, States: [VCardVtState.Fractured]))),
        (new Regex($@"^for every {CountWord} Coastline VT's you control on your Backstage$", Options),
            m => new VCardCount(VCardCountKind.BoardVts, ToNumber(m.Groups["n"].Value),
                new VCardTarget(VCardSide.You, VCardPlace.Backstage, All: true, Keyword: "Coastline"))),
        (new Regex($@"^for every {CountWord} Decay tokens on your Opp's VT's$", Options),
            m => new VCardCount(VCardCountKind.Tokens, ToNumber(m.Groups["n"].Value), Side: VCardSide.Opponent, Fact: VCardTokens.Decay)),
        (new Regex(@"^for each VT you targeted this way$", Options), _ => new VCardCount(VCardCountKind.Hits)),
        (new Regex(@"^for each VT you evolved this turn$", Options), _ => new VCardCount(VCardCountKind.TurnFact, Fact: "evolved")),
        (new Regex($@"^for each (?<kw>{TriggerWords}) you triggered this turn$", Options),
            m => new VCardCount(VCardCountKind.TurnFact, Fact: TriggerKey(m.Groups["kw"].Value))),
        // [cards3] Secret Recipe: "for each Buff your Opp. applied this turn" - each Buff (a token, 8.2.6.4) they put on a VTuber
        // this turn: the history's Buff count (one per VTuber Buffed; every Buff instruction in the catalogue puts one token).
        (new Regex(@"^for each Buff your Opp\. applied this turn$", Options),
            _ => new VCardCount(VCardCountKind.TurnFact, Side: VCardSide.Opponent, Fact: VCardRules.BuffFact)),
        (new Regex(@"^for each (?<k>Ally|Boost|Support|Mascot|Reinforcement|World) your Opp\. played last turn$", Options),
            m => new VCardCount(VCardCountKind.TurnFact, Side: VCardSide.Opponent, Fact: "played:" + Capitalise(m.Groups["k"].Value), LastTurn: true)),
    ];

    /// <summary>A "for each ..." clause, or null when it is not in the vocabulary.</summary>
    public static VCardCount? ReadCount(string phrase)
    {
        var text = phrase.Trim().TrimEnd('.').Trim();
        if (!text.StartsWith("for ", StringComparison.OrdinalIgnoreCase))
            text = "for " + text;
        foreach (var (regex, build) in CountPhrases)
        {
            var match = regex.Match(text);
            if (match.Success)
                return build(match);
        }

        return ReadTriggers5Count(text) ?? ReadChoices5Count(text); // [v1] [choices5]
    }

    private static string Capitalise(string word) => char.ToUpperInvariant(word[0]) + word[1..].ToLowerInvariant();

    // ------------------------------------------------------------------------------------------ targets

    private const string CountWord = @"(?<n>\d+|two|three)";

    private static readonly (Regex Phrase, Func<Match, VCardTarget> Build)[] TargetPhrases =
    [
        (new Regex(@"^this VT$", Options), _ => new VCardTarget(VCardSide.You, VCardPlace.This)),
        (new Regex(@"^that VT$", Options), _ => new VCardTarget(VCardSide.Any, VCardPlace.Subject)),
        (new Regex(@"^your Active VT$", Options), _ => new VCardTarget(VCardSide.You, VCardPlace.Active)),
        (new Regex(@"^(?:your Opp's|Opp's|their) Active VT$", Options), _ => new VCardTarget(VCardSide.Opponent, VCardPlace.Active)),
        (new Regex(@"^(?:a|any|target) VT$", Options), _ => new VCardTarget(VCardSide.Any, VCardPlace.Any)),
        (new Regex(@"^a VT you control$", Options), _ => new VCardTarget(VCardSide.You, VCardPlace.Any)),
        (new Regex(@"^(?:a VT your Opp\. controls|an Opp's VT|1 Opp's VT)$", Options), _ => new VCardTarget(VCardSide.Opponent, VCardPlace.Any)),
        (new Regex(@"^(?:a|target) Backstage VT$", Options), _ => new VCardTarget(VCardSide.Any, VCardPlace.Backstage)),
        (new Regex(@"^a Backstage VT you control$", Options), _ => new VCardTarget(VCardSide.You, VCardPlace.Backstage)),
        (new Regex(@"^(?:an Opp's Backstage VT|a Backstage VT your Opp\. controls)$", Options),
            _ => new VCardTarget(VCardSide.Opponent, VCardPlace.Backstage)),
        (new Regex(@"^(?:another|a different) VT you control$", Options), _ => new VCardTarget(VCardSide.You, VCardPlace.Any, Other: true)),
        (new Regex(@"^(?:another|a different) VT$", Options), _ => new VCardTarget(VCardSide.Any, VCardPlace.Any, Other: true)),
        (new Regex(@"^an adjacent VT$", Options), _ => new VCardTarget(VCardSide.You, VCardPlace.Adjacent)),
        (new Regex(@"^an adjacent VT of a different Element$", Options),
            _ => new VCardTarget(VCardSide.You, VCardPlace.Adjacent, DifferentElement: true)),
        (new Regex($@"^(?<up>up to )?{CountWord} (?:VT's you control|of your VT's|of your VT)$", Options),
            m => new VCardTarget(VCardSide.You, VCardPlace.Any, ToNumber(m.Groups["n"].Value), UpTo: m.Groups["up"].Success)),
        (new Regex($@"^(?<up>up to )?{CountWord} Backstage VT's you control$", Options),
            m => new VCardTarget(VCardSide.You, VCardPlace.Backstage, ToNumber(m.Groups["n"].Value), UpTo: m.Groups["up"].Success)),
        (new Regex($@"^(?<up>up to )?{CountWord} Backstage VT's$", Options),
            m => new VCardTarget(VCardSide.Any, VCardPlace.Backstage, ToNumber(m.Groups["n"].Value), UpTo: m.Groups["up"].Success)),
        (new Regex($@"^(?<up>up to )?{CountWord} (?:VT's your Opp\. controls|of your Opp's VT's|Opp's VT's|of their VT's)$", Options),
            m => new VCardTarget(VCardSide.Opponent, VCardPlace.Any, ToNumber(m.Groups["n"].Value), UpTo: m.Groups["up"].Success)),
        (new Regex($@"^(?<up>up to )?{CountWord} (?:of your Opp's Backstage VT's|Backstage VT's your Opp\. controls)$", Options),
            m => new VCardTarget(VCardSide.Opponent, VCardPlace.Backstage, ToNumber(m.Groups["n"].Value), UpTo: m.Groups["up"].Success)),
        (new Regex($@"^(?<up>up to )?{CountWord} VT's$", Options),
            m => new VCardTarget(VCardSide.Any, VCardPlace.Any, ToNumber(m.Groups["n"].Value), UpTo: m.Groups["up"].Success)),
        (new Regex(@"^(?<n>\d+|a|an|one) of your Backstage PL(?<l>8|9|10) VT's$", Options),
            m => new VCardTarget(VCardSide.You, VCardPlace.Backstage, ToNumber(m.Groups["n"].Value), Level: int.Parse(m.Groups["l"].Value))),
        (new Regex(@"^(?<n>\d+|a|an|one) of your Backstage VT's$", Options),
            m => new VCardTarget(VCardSide.You, VCardPlace.Backstage, ToNumber(m.Groups["n"].Value))),
        (new Regex(@"^a PL(?<a>8|9|10) or PL(?<b>8|9|10) VT your Opp\. controls$", Options),
            m => new VCardTarget(VCardSide.Opponent, VCardPlace.Any, Levels: [int.Parse(m.Groups["a"].Value), int.Parse(m.Groups["b"].Value)])),
        (new Regex(@"^all VT's(?: on the board)?$", Options), _ => new VCardTarget(VCardSide.Any, VCardPlace.Any, All: true)),
        (new Regex(@"^all PL(?<l>8|9|10) VT's(?: on the board)?$", Options),
            m => new VCardTarget(VCardSide.Any, VCardPlace.Any, All: true, Level: int.Parse(m.Groups["l"].Value))),
        (new Regex(@"^(?:all VT's you control|VT's you control|all your VT's)$", Options), _ => new VCardTarget(VCardSide.You, VCardPlace.Any, All: true)),
        (new Regex(@"^(?:all Backstage VT's you control|Backstage VT's you control)$", Options),
            _ => new VCardTarget(VCardSide.You, VCardPlace.Backstage, All: true)),
        (new Regex(@"^(?:all VT's your Opp\. controls|VT's your Opp\. controls)$", Options),
            _ => new VCardTarget(VCardSide.Opponent, VCardPlace.Any, All: true)),
        (new Regex(@"^(?:adjacent VT's|all VT's adjacent to this VT|VT's adjacent to this VT)$", Options),
            _ => new VCardTarget(VCardSide.You, VCardPlace.Adjacent, All: true)),
        (new Regex(@"^all PL(?<l>8|9|10) VT's you control$", Options),
            m => new VCardTarget(VCardSide.You, VCardPlace.Any, All: true, Level: int.Parse(m.Groups["l"].Value))),
        (new Regex(@"^VT's (?:that are )?affected by a status effect$", Options),
            _ => new VCardTarget(VCardSide.Any, VCardPlace.Any, All: true, WithStatus: true)),
    ];

    /// <summary>A printed target phrase, or null when it is not in the vocabulary.</summary>
    public static VCardTarget? ReadTarget(string phrase)
    {
        var text = phrase.Trim().TrimEnd('.').Trim();
        foreach (var (regex, build) in TargetPhrases)
        {
            var match = regex.Match(text);
            if (match.Success)
                return build(match);
        }

        // Round 4: a phrase assembled from known parts (quantifier, owner, states, place, Element, level, conditions).
        return ComposeTarget(text) ?? ReadChoices5Target(text) ?? ReadTriggers5Target(text) ?? ReadFinal8Target(text); // [choices5] [v1] [final8]
    }

    private static readonly Regex FilterPhrase = new(
        @"^(?:(?<element>Fire|Water|Grass|Platinum|Electric|Divine|Chaos) )?(?:PL(?<level>8|9|10) )?(?<kind>VT|Mascot|Support|Boost|Ally|Allie|Reinforcement|World)s?(?: or (?:a |an )?(?<kind2>VT|Mascot|Support|Boost|Ally|Allie|Reinforcement|World)s?)?(?<same> of the same subtype)?$",
        Options);

    private static VCardCardFilter? ReadFilter(string phrase)
    {
        // "a Fire VT that evolves from one on your Backstage": the plain filter, narrowed to the evolutions of the
        // searching player's Backstage VTubers.
        var evolves = Regex.Match(phrase.Trim().TrimEnd('.').Trim(), @"^(?<rest>.+?) that evolves from one on your Backstage$", Options);
        if (evolves.Success)
        {
            return ReadFilter(evolves.Groups["rest"].Value) is { Level: null, SameSubtypeAsSubject: false } plain
                   && plain.Kinds.SequenceEqual([VCardCardKind.Vt])
                ? plain with { EvolvesFromBackstage = true }
                : null;
        }

        var match = FilterPhrase.Match(phrase.Trim().TrimEnd('.').Trim());
        if (!match.Success)
            return null;

        var words = new List<string> { match.Groups["kind"].Value };
        if (match.Groups["kind2"].Success)
            words.Add(match.Groups["kind2"].Value);

        VCardSupportSubtype? subtype = null;
        var kinds = new List<VCardCardKind>();
        foreach (var word in words)
        {
            VCardSupportSubtype? named = word.ToLowerInvariant() switch
            {
                "boost" => VCardSupportSubtype.Boost,
                "ally" or "allie" => VCardSupportSubtype.Ally,
                "reinforcement" => VCardSupportSubtype.Reinforcement,
                _ => null,
            };

            // Two subtypes ("a Boost or Ally") or a subtype beside the plain kind ("a Support or Ally") would need a
            // filter per alternative; refused instead of read as something narrower or wider than printed.
            if (named is not null)
            {
                if (subtype is not null || words.Any(other => other.Equals("Support", StringComparison.OrdinalIgnoreCase)))
                    return null;
                subtype = named;
            }

            kinds.Add(KindOf(word)!.Value);
        }

        int? level = match.Groups["level"].Success ? int.Parse(match.Groups["level"].Value) : null;
        if (level is not null && kinds.Any(kind => kind != VCardCardKind.Vt))
            return null;

        var same = match.Groups["same"].Success;
        if (same && (kinds.Count != 1 || kinds[0] != VCardCardKind.Support || subtype is not null))
            return null;

        var element = match.Groups["element"].Success ? Capitalise(match.Groups["element"].Value) : null;
        return new VCardCardFilter(kinds.Distinct().ToList(), level, element, subtype, same);
    }

    // ------------------------------------------------------------------------------------------ conditions

    private static readonly (Regex Phrase, Func<Match, VCardCondition> Build)[] ConditionPhrases =
    [
        (new Regex(@"^the Active World is (?<not>not )?(?<el>Fire|Water|Grass|Platinum|Electric|Divine|Chaos|Neutral)$", Options),
            m => new VCardCondition(m.Groups["not"].Success ? VCardConditionKind.ActiveWorldIsNot : VCardConditionKind.ActiveWorldIs,
                Value: Capitalise(m.Groups["el"].Value))),
        (new Regex(@"^your Mascot is Paired$", Options), _ => new VCardCondition(VCardConditionKind.MascotPaired)),
        (new Regex(@"^this VT has at least (?<n>\d+) PL$", Options),
            m => new VCardCondition(VCardConditionKind.ThisLevelAtLeast, int.Parse(m.Groups["n"].Value))),
        (new Regex(@"^this (?:VT )?is your Active VT$", Options), _ => new VCardCondition(VCardConditionKind.ThisIsActive)),
        // [cards3] For the Alliance: "discard this Ally if it is attached to your Active VT".
        (new Regex(@"^it is attached to your Active VT$", Options), _ => new VCardCondition(VCardConditionKind.ThisAllyOnActive)),
        // [cards3] Medicinal Herbs (a Boost): "If you played another Boost this turn" - its own play counted, two of them.
        (new Regex(@"^you played another (?<k>Boost|Ally|Support|Mascot|Reinforcement) this turn$", Options),
            m => PlayedCondition(m.Groups["k"].Value) with { Amount = 2 }),
        (new Regex(@"^this (?:VT )?is on your Backstage$", Options), _ => new VCardCondition(VCardConditionKind.ThisIsBackstage)),
        (new Regex(@"^your Opp\. has (?<n>\d+) or more cards in their hand$", Options),
            m => new VCardCondition(VCardConditionKind.OpponentHandAtLeast, int.Parse(m.Groups["n"].Value))),
        (new Regex(@"^you have more than (?<n>\d+) cards in your hand$", Options),
            m => new VCardCondition(VCardConditionKind.OwnHandMoreThan, int.Parse(m.Groups["n"].Value))),
        (new Regex(@"^you have less than (?<n>\d+) cards in your hand$", Options),
            m => new VCardCondition(VCardConditionKind.OwnHandLessThan, int.Parse(m.Groups["n"].Value))),
        (new Regex(@"^you control a PL(?<l>8|9|10) VT$", Options),
            m => new VCardCondition(VCardConditionKind.ControlsAtLeastOfLevel, 1, m.Groups["l"].Value)),
        (new Regex(@"^you control at least (?<n>\d+) PL(?<l>8|9|10) VT's$", Options),
            m => new VCardCondition(VCardConditionKind.ControlsAtLeastOfLevel, int.Parse(m.Groups["n"].Value), m.Groups["l"].Value)),
        (new Regex(@"^you played (?:a|an) (?<k>Ally|Boost|Reinforcement|Mascot|World|Support) this turn$", Options),
            m => PlayedCondition(m.Groups["k"].Value)),
        (new Regex(@"^you have less Points than your Opp\.?$", Options), _ => new VCardCondition(VCardConditionKind.FewerPointsThanOpponent)),
        (new Regex(@"^your Opp\. has (?<n>\d) Backstage VT's$", Options),
            m => new VCardCondition(VCardConditionKind.OpponentBackstageCount, int.Parse(m.Groups["n"].Value))),
        (new Regex(@"^(?:it's|it is|the discarded card is|the revealed card is) (?:a|an) (?<f>.+)$", Options),
            m => ReadFilter(m.Groups["f"].Value) is { } filter ? new VCardCondition(VCardConditionKind.SubjectIs, Filter: filter) : null!),
        (new Regex(@"^the combined PL of your board is higher than the combined PL of your Opp's board$", Options),
            _ => new VCardCondition(VCardConditionKind.CombinedBoardHigher)),
        (new Regex(@"^you evolved a VT to a PL(?<l>9|10) VT this turn$", Options),
            m => new VCardCondition(VCardConditionKind.EvolvedToLevelThisTurn, int.Parse(m.Groups["l"].Value))),
        (new Regex(@"^you removed a status effect affecting an Opp's VT$", Options),
            _ => new VCardCondition(VCardConditionKind.RemovedOpponentStatus)),
        (new Regex(@"^this VT has at least (?<n>two|\d+) Allies attached$", Options),
            m => new VCardCondition(VCardConditionKind.AlliesAttachedAtLeast, ToNumber(m.Groups["n"].Value))),
        (new Regex(@"^your Backstage is full$", Options), _ => new VCardCondition(VCardConditionKind.BackstageFull)),
        (new Regex(@"^your Opp's Backstage is full$", Options), _ => new VCardCondition(VCardConditionKind.OpponentBackstageCount, 4)),
        (new Regex(@"^this(?: VT)? is (?:on your )?Backstage (?:after combat|when you win combat)$", Options),
            _ => new VCardCondition(VCardConditionKind.ThisIsBackstage)),
        (new Regex(@"^this VT is affected by a status effect$", Options),
            _ => new VCardCondition(VCardConditionKind.Exists, 1, Target: new VCardTarget(VCardSide.You, VCardPlace.This, All: true, WithStatus: true))),
        (new Regex(@"^(?<name>[A-Z][A-Za-z]+(?:-[A-Z][a-z]+)+) is attached to this VT$", Options),
            m => new VCardCondition(VCardConditionKind.AllyNamedAttached, Value: m.Groups["name"].Value)),
        (new Regex(@"^this VT has (?<type>Snap|Lock|Passive|Echo)$", Options),
            m => new VCardCondition(VCardConditionKind.ThisVtHasEffectType, Value: m.Groups["type"].Value)),
        (new Regex(@"^both fail$", Options), _ => new VCardCondition(VCardConditionKind.AllFailed)),
    ];

    private static VCardCondition PlayedCondition(string word)
    {
        var subtype = word.ToLowerInvariant() switch
        {
            "ally" => VCardSupportSubtype.Ally,
            "boost" => VCardSupportSubtype.Boost,
            "reinforcement" => VCardSupportSubtype.Reinforcement,
            _ => (VCardSupportSubtype?)null,
        };
        return new VCardCondition(VCardConditionKind.PlayedKindThisTurn, CardKind: KindOf(word), Subtype: subtype);
    }

    /// <summary>An "If ..." condition, or null when it is not in the vocabulary.</summary>
    public static VCardCondition? ReadCondition(string phrase)
    {
        var text = phrase.Trim();
        foreach (var (regex, build) in ConditionPhrases)
        {
            var match = regex.Match(text);
            if (match.Success)
                return build(match);
        }

        return ComposeCondition(text) ?? ReadTriggers5Condition(text) ?? ReadFinal5Condition(text); // [v1], [final]
    }

    // ------------------------------------------------------------------------------------------ sentences

    /// <summary>
    /// Splits printed text into sentences at a period or a line break. "Opp." is an abbreviation (4.5.2.6), never
    /// the end of a sentence; typographic quotes are normalised so one vocabulary reads every set.
    /// </summary>
    public static IReadOnlyList<string> Sentences(string text)
    {
        var normal = text.Replace('\u2019', '\'').Replace('\u2018', '\'').Replace('\u201C', '"').Replace('\u201D', '"')
            .Replace('\u00A0', ' ').Replace("\r", string.Empty);

        // The database drops the space in a few printed counts ("Feed up to 3VT's" prints "3 VT's" on the card).
        normal = Regex.Replace(normal, @"(?<=\b\d)(?=VT)", " ");
        var sentences = new List<string>();

        foreach (var paragraph in normal.Split('\n'))
        {
            var buffer = new System.Text.StringBuilder();
            var depth = 0;
            for (var i = 0; i < paragraph.Length; i++)
            {
                var c = paragraph[i];
                buffer.Append(c);
                if (c == '(') depth++;
                if (c == ')') depth = Math.Max(0, depth - 1);
                if (c != '.' || depth > 0)
                    continue;

                var atEnd = i + 1 >= paragraph.Length || char.IsWhiteSpace(paragraph[i + 1]);
                if (!atEnd)
                    continue;

                var current = buffer.ToString();
                if (current.EndsWith("Opp.", StringComparison.Ordinal) && i + 1 < paragraph.Length)
                    continue;

                AddSentence(sentences, current);
                buffer.Clear();
            }

            AddSentence(sentences, buffer.ToString());
        }

        return sentences;
    }

    private static void AddSentence(List<string> sentences, string sentence)
    {
        var trimmed = Regex.Replace(sentence, @"\s+", " ").Trim();
        if (trimmed.Length > 0)
            sentences.Add(trimmed);
    }
}

/// <summary>
/// The token, status and resource names the engine writes - the client contract's vocabulary.
/// </summary>
/// <remarks>
/// <para>
/// <b>Tokens on a VTuber</b> are <see cref="TCGEngine.Core.CardInstance.Counters"/> and reach the client as
/// <c>CardView.Counters</c> (type, amount): <see cref="PowerLevel"/> (signed Power Level counters, 7.2.0.2),
/// <see cref="Food"/>, <see cref="Bless"/>, <see cref="Bolster"/> (Buffs, 8.2.6), <see cref="Decay"/>,
/// <see cref="Exalt"/>, <see cref="Submerge"/> (Status Effects, 8.2.7).
/// </para>
/// <para>
/// <b>Tokens on a board spot</b> (<see cref="Burn"/>, <see cref="Fracture"/>) belong to the spot, not to the card,
/// and are player resources keyed by spot: <c>vcard:burn:active</c>, <c>vcard:burn:backstage:0</c> ...
/// (<see cref="SpotKey"/>), visible in <c>PlayerViewEntry.Resources</c> of the spot's owner.
/// </para>
/// <para>
/// <b>Mana and Coins</b> are player resources <see cref="Mana"/> and <see cref="Coins"/>.
/// </para>
/// </remarks>
public static class VCardTokens
{
    public const string PowerLevel = "vcard:pl";
    public const string Food = "vcard:food";
    public const string Bless = "vcard:bless";
    public const string Bolster = "vcard:bolster";
    public const string Decay = "vcard:decay";
    public const string Exalt = "vcard:exalt";
    public const string Submerge = "vcard:submerge";
    public const string Burn = "vcard:burn";
    public const string Fracture = "vcard:fracture";
    public const string Mana = "vcard:mana";
    public const string Coins = "vcard:coins";

    /// <summary>[cards3] 8.1 Corrupt: neither a Buff nor a Status Effect; one per player, on a VTuber.</summary>
    public const string Corrupt = "vcard:corrupt";

    /// <summary>The Status Effects of 8.2.7 that sit on a VTuber.</summary>
    public static readonly IReadOnlyList<string> VtStatuses = [Decay, Exalt, Submerge];

    /// <summary>The Status Effects of 8.2.7 that sit on a board spot.</summary>
    public static readonly IReadOnlyList<string> SpotStatuses = [Burn, Fracture];

    /// <summary>The resource key of a spot token: <c>vcard:burn:active</c> or <c>vcard:burn:backstage:2</c>.</summary>
    public static string SpotKey(string token, TCGEngine.Core.ZoneId spot) =>
        spot.Kind == TCGEngine.Core.ZoneKind.ActiveSpot ? $"{token}:active" : $"{token}:backstage:{spot.Slot}";
}
