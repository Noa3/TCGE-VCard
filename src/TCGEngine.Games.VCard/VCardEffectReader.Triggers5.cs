// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.RegularExpressions;

namespace TCGEngine.Games.VCard;

/// <summary>
/// [v1] What a watched event is: the ledger event a <see cref="VCardTrigger.Watch"/> ability waits for, and its limits.
/// </summary>
/// <param name="Event">The event (<see cref="VCardWatchEvents"/>).</param>
/// <param name="Who">Whose event, from the side of the card's controller (on a World: the active player, 8.3.3.3).</param>
/// <param name="Kinds">The card kinds the event must name (a Lock of "a VT or Mascot"), or null for any.</param>
/// <param name="First">"The first time ... each turn": only that turn's first such event of that player.</param>
/// <param name="MaxPerTurn">"(Max: 3 Crits per turn)": the ability triggers at most this often in one turn.</param>
/// <param name="Adjacent">"After an adjacent VT evolves": the event's VTuber is adjacent to the card's own VTuber (8.3.5).</param>
/// <param name="OwnTurn">"... on their turn": only an event of the active player counts.</param>
/// <param name="Other">[v1] On a World: the other player than the one the event names resolves the line as its "you" (the lead's
/// reading, r1223: 4.1.4.3, 8.3.2.2 and 1.1.0.1 - the text holds for each player).</param>
/// <param name="Until">A kept line (<see cref="VCardGateKind.Later"/>): <c>turn</c> ends with this turn, <c>combat</c> at the next
/// After Combat Phase, <c>once</c> after it ran.</param>
/// <param name="WithLock">[final] The event's card prints the Lock Effect Type (4.4.0): "an Ally with Lock".</param>
public sealed record VCardWatch(string Event, VCardSide Who = VCardSide.You, IReadOnlyList<VCardCardKind>? Kinds = null, bool First = false,
    int? MaxPerTurn = null, bool Adjacent = false, bool OwnTurn = false, string? Until = null, bool Other = false, bool ThatCard = false,
    bool NotThis = false, bool WithLock = false);

/// <summary>[v1] The events the turn ledger raises for <see cref="VCardWatch"/>.</summary>
public static partial class VCardWatchEvents
{
    /// <summary>A player Locked a card by the turn action (6.2.2.2g); an Undertow is no Lock (8.1).</summary>
    public const string Lock = "lock";

    /// <summary>A VTuber Unlocked: by an effect or in the After Combat Procedures (7.4.1.3).</summary>
    public const string Unlock = "unlock";

    /// <summary>A player's turn reaches its End of Turn Phase (6.2.3).</summary>
    public const string TurnEnd = "turn-end";

    /// <summary>A VTuber evolved (4.1.1.3b); the evolved VTuber is the event's card.</summary>
    public const string Evolve = "evolve";

    /// <summary>A player put a Decay token on an opponent's VTuber (8.1 Decay), once per VTuber.</summary>
    public const string Decay = "decay";

    /// <summary>A card with Snap was played and its Snap triggered (4.4.3.1).</summary>
    public const string Snap = "snap";

    /// <summary>A player applied a Buff (8.2.6: Food, Bless, Bolster) to a VTuber - always one they control (8.2.6.1).</summary>
    public const string Buff = "buff";

    /// <summary>A player attached an Ally (8.2.3.3): played onto a VTuber, or moved or attached by an effect; its VTuber is the card.</summary>
    public const string Attach = "attach";

    /// <summary>A player's Crit had at least one success (8.1 Crit: a success is a coin landing on Heads).</summary>
    public const string CritSuccess = "crit-success";

    /// <summary>A card arrived in its owner's discard pile from anywhere during a turn; the owner is the event's player.</summary>
    public const string Discarded = "discarded";

    /// <summary>A VTuber moved from one board spot to another (8.2.2: a move or a swap; 7.4.1.2); only its own card watches it.</summary>
    public const string ThisMoved = "this-moved";

    /// <summary>An Erupt effect triggered (8.1 Erupt: its card was drawn from its owner's deck).</summary>
    public const string Erupt = "erupt";

    /// <summary>A player triggered an Invoke (8.1 Invoke: its Mana spent).</summary>
    public const string Invoke = "invoke";

    /// <summary>A player spent Coins (8.1 Coin Pile).</summary>
    public const string SpendCoins = "spend-coins";

    /// <summary>An Ally left its player's board for the discard pile; the VTuber it was attached to is "that VT".</summary>
    public const string ThisAllyDiscarded = "this-ally-discarded";

    /// <summary>A card was played (8.2.3.1): <c>play:</c> and its kind or Support subtype (<c>play:World</c>, <c>play:Reinforcement</c>).</summary>
    public static string Play(string kindOrSubtype) => "play:" + kindOrSubtype;

    /// <summary>A Bolster cancelled an effect (8.1 Bolster); the Bolstered VTuber's controller is the actor.</summary>
    public const string BolsterBlocks = "bolster-blocks";

    /// <summary>The active player's effect chose or named one VT of the other player (the first of the turn; VCardRules Targeted5).</summary>
    public const string Targets = "targets";

    /// <summary>A Bolster token left a VT it was on: it blocked (8.1), an effect removed it, or the After Combat step cleared the Active VT.</summary>
    public const string BolsterDiscarded = "bolster-discarded";

    /// <summary>A player shuffled their discard pile into their empty deck (8.2.10.1).</summary>
    public const string Reshuffle = "reshuffle";

    /// <summary>A player's effect swapped the positions of two VTs (8.2.2.3; raised where the swap's effect window opens).</summary>
    public const string Swap = "swap";

    /// <summary>
    /// The lead's reading (r1223), "After you discard Food": a VT of yours with Food is discarded (an effect, 7.4.1.1), the complete
    /// tie (7.3.1.8b), or an effect you resolve removes Food; once per event. The end-of-phase cleanup of Food is no one's discard.
    /// </summary>
    public const string FoodDiscarded = "food-discarded";

    /// <summary>A VTuber left the board (discarded, Revived, returned): not a move between spots, not an evolution.</summary>
    public const string VtLeft = "vt-left";

    /// <summary>A VTuber of the player was Revived (8.1); the spot it left goes with the event.</summary>
    public const string Revived = "revived";

    /// <summary>A VT was played from the hand onto a spot (not an evolution); only kept lines that remember that spot watch it.</summary>
    public const string SpotPlayed = "spot-played";

    /// <summary>
    /// The lead's reading (r1223), "When you draw from your deck": one event per draw instruction of that player that drew at least one
    /// card (the Draw Phase, the evolution draw, an effect's draw, a search, 8.2.1.3); a "draw again" it causes raises none.
    /// </summary>
    public const string YouDraw = "you-draw";

    /// <summary>
    /// The lead's reading (r1223): the resolving player's effect discarded a card from the other player's hand or deck (revealed deck
    /// cards included); one event per card, with its kind.
    /// </summary>
    public const string DiscardFromOpp = "discard-from-opp";
}

/// <summary>
/// [v1] Engineer V1, round r1223: the reader's vocabulary for WHEN and WHETHER an effect happens - the turn ledger's conditions and
/// counts ("on your Opp's last turn", "if you lost the previous combat", "if this VT was not played this turn"), standing effects
/// ("can only play one Support their next turn", "may not be Locked the turn it is played") and event heads. Every shape is one
/// explicit regular expression; no card name or id appears here.
/// </summary>
public sealed partial class VCardEffectReader
{
    private const string KindWord5 = "Reinforcement|Ally|Boost|Support|Mascot|World|VT";

    /// <summary>The turn-ledger key of a play of this kind: <c>played:Mascot</c>, <c>played:Reinforcement</c> (VCardRules PlayedKindPrefix).</summary>
    internal static string PlayedKey5(string word) => word.ToLowerInvariant() switch
    {
        "ally" or "allies" => "played:" + VCardSupportSubtype.Ally,
        "boost" or "boosts" => "played:" + VCardSupportSubtype.Boost,
        "reinforcement" or "reinforcements" => "played:" + VCardSupportSubtype.Reinforcement,
        "support" or "supports" => "played:" + VCardCardKind.Support,
        "mascot" or "mascots" => "played:" + VCardCardKind.Mascot,
        "world" or "worlds" => "played:" + VCardCardKind.World,
        _ => "played:" + VCardCardKind.Vt,
    };

    // ------------------------------------------------------------------------------------------ heads

    // "If your Opp. evolved a VT to a PL10 VT last turn, at the start of your turn, you may Greed(2): ...": the start-of-turn head
    // with its condition printed before it - read when the head triggers, like "At the start of your turn, if ..., ...".
    private static readonly Regex ConditionThenStartOfTurn = new(@"^If (?<cond>[^,]+), at the start of your turn,\s*(?<rest>.+)$", Options);

    // "If this is your Active VT and has at least 16 PL, draw 1 card when you play a Mascot." (4.4.1.4c: the condition at the end).
    private static readonly Regex TrailingPlayHead = new(
        $@"^If (?<cond>[^,]+), (?<rest>.+?) (?<when>when|after) you play (?:a|an) (?<kind>Mascot|Ally|Boost|Support|World|VT)\.?$", Options);

    // "While this VT is the same element as the Active World, when a VT you control evolves, +1 PL to that VT."
    private static readonly Regex WhileThenEvolves = new(@"^While (?<cond>[^,]+), (?<when>when|after) a VT you control evolves,\s*(?<rest>.+)$", Options);

    // "At the end of your Opp's turn, ..." (6.2.3): the other player's End of Turn Phase.
    private static readonly Regex EndOfOpponentTurn = new(@"^At the end of your Opp's turn,\s*(?<rest>.+)$", Options);

    // "After a VT Unlocks, -2 PL to that VT.": any player's VTuber, by an effect or in the After Combat Procedures (7.4.1.3).
    private static readonly Regex UnlocksHead = new(@"^(?<when>When|After) a VT Unlocks,\s*(?<rest>.+)$", Options);

    /// <summary>A watched event whose card is "that VT" (the VTuber that Unlocked or was Locked).</summary>
    private static bool WatchNamesSubject5(VCardAbility ability) =>
        ability is { Trigger: VCardTrigger.Watch, Watch.Event: VCardWatchEvents.Unlock or VCardWatchEvents.Lock or VCardWatchEvents.Evolve
            or VCardWatchEvents.ThisAllyDiscarded
            or VCardWatchEvents.Decay or VCardWatchEvents.BolsterBlocks
            or VCardWatchEvents.AllyAttached or VCardWatchEvents.StatusDiscarded }; // [final]

    /// <summary>The heads of this file, or null; a World cannot use a VTuber's head (its "you" is the active player, 8.3.3.3).</summary>
    private static HeadMatch? Triggers5Head(string sentence, bool world)
    {
        // Heads a World may print too: they name the event's card, not "you".
        if (UnlocksHead.Match(sentence) is { Success: true } unlocks)
            return new HeadMatch(VCardTrigger.Watch, unlocks.Groups["rest"].Value,
                Before: unlocks.Groups["when"].Value.Equals("when", StringComparison.OrdinalIgnoreCase),
                Watch: new VCardWatch(VCardWatchEvents.Unlock, VCardSide.Any, [VCardCardKind.Vt]));

        if (EventHead5(sentence, world) is { } watched)
            return watched;

        if (world)
            return null;

        if (ConditionThenStartOfTurn.Match(sentence) is { Success: true } start && ReadCondition(start.Groups["cond"].Value) is not null)
            return new HeadMatch(VCardTrigger.StartOfYourTurn, $"If {start.Groups["cond"].Value}, {start.Groups["rest"].Value}");

        if (TrailingPlayHead.Match(sentence) is { Success: true } play && ReadCondition(play.Groups["cond"].Value) is not null
            && KindOf(play.Groups["kind"].Value) is { } kind)
        {
            VCardSupportSubtype? subtype = play.Groups["kind"].Value.ToLowerInvariant() switch
            {
                "ally" => VCardSupportSubtype.Ally,
                "boost" => VCardSupportSubtype.Boost,
                _ => null,
            };
            return new HeadMatch(VCardTrigger.YouPlay, $"If {play.Groups["cond"].Value}, {play.Groups["rest"].Value}", kind,
                play.Groups["when"].Value.Equals("when", StringComparison.OrdinalIgnoreCase), subtype);
        }

        if (WhileThenEvolves.Match(sentence) is { Success: true } evolves && ReadCondition(evolves.Groups["cond"].Value) is not null)
            return new HeadMatch(VCardTrigger.YouEvolve, $"If {evolves.Groups["cond"].Value}, {evolves.Groups["rest"].Value}",
                Before: evolves.Groups["when"].Value.Equals("when", StringComparison.OrdinalIgnoreCase));

        if (EndOfOpponentTurn.Match(sentence) is { Success: true } end)
            return new HeadMatch(VCardTrigger.Watch, end.Groups["rest"].Value, Watch: new VCardWatch(VCardWatchEvents.TurnEnd, VCardSide.Opponent));

        return null;
    }

    // "you may Crit:" / "your Opp. may Crit:" (4.5.2.7, 8.1 Crit): an optional flip; the asked player flips.
    private static readonly Regex MayCritHead = new(@"^(?<who>you|your Opp\.) may Crit\s*(?:\((?<n>\d+)\))?\s*:\s*(?<rest>.+)$", Options);

    /// <summary>Strips an optional Crit head off a sentence body into its gate; the body unchanged when there is none.</summary>
    // A line kept for later in the same turn or until after combat: one watch for the moment it runs (VCardRules Later).
    private static readonly (Regex Suffix, Func<VCardWatch> Watch)[] LaterSuffixes =
    [
        (new Regex(@"^(?<rest>.+) at the end of this turn\.?$", Options), () => new VCardWatch(VCardWatchEvents.TurnEnd, VCardSide.Any, Until: "once")),
        (new Regex(@"^At the end of this turn, (?<rest>.+?)\.?$", Options), () => new VCardWatch(VCardWatchEvents.TurnEnd, VCardSide.Any, Until: "once")),
        // The lead's reading (r1223): in an effect played on your own turn (a Mascot), "at the end of your turn" is this turn's end;
        // the watch names the controller's own turn end, so a line kept on the opponent's turn never runs there.
        (new Regex(@"^At the end of your turn, (?<rest>.+?)\.?$", Options), () => new VCardWatch(VCardWatchEvents.TurnEnd, VCardSide.You, Until: "once")),
        (new Regex(@"^(?<rest>.+) when a World is played until after combat\.?$", Options),
            () => new VCardWatch(VCardWatchEvents.Play("World"), VCardSide.Any, Until: "combat")),
        (new Regex(@"^(?<rest>.+) when your Opp\. plays a Reinforcement until after combat\.?$", Options),
            () => new VCardWatch(VCardWatchEvents.Play("Reinforcement"), VCardSide.Opponent, Until: "combat")),
    ];

    private const string HavocEvent5 = @"plays a VT|Locks a card|swaps the position of 2 VT['’]s";

    private static readonly Regex HavocWindow5 = new(
        $@"^(?<head>.*?)Havoc: (?:When|After) your Opp\. (?<e1>{HavocEvent5}) this turn(?: or (?<e2>{HavocEvent5}))?, (?<rest>.+)$", Options);

    private static readonly Regex PlCap5 = new(@"^\(Max: \+(?<n>\d+) PL\)\.?$", Options);

    /// <summary>"(Max: +3 PL)" after a sentence: taken out here, the sentence before it is capped (<see cref="CapLines5"/>).</summary>
    private static IReadOnlyList<string> TakePlCaps5(IReadOnlyList<string> sentences, out Dictionary<string, int> caps)
    {
        caps = new Dictionary<string, int>(StringComparer.Ordinal);
        sentences = KeptTogether5(sentences);
        if (!sentences.Any(sentence => PlCap5.IsMatch(sentence.Trim())))
            return sentences;
        var kept = new List<string>();
        foreach (var sentence in sentences)
        {
            if (PlCap5.Match(sentence.Trim()) is { Success: true } cap && kept.Count > 0)
                caps[kept[^1].Trim().TrimEnd('.')] = int.Parse(cap.Groups["n"].Value);
            else
                kept.Add(sentence);
        }

        return kept;
    }

    private static readonly Regex KeptSwap5 = new(@"^(?<head>At the end of this turn, if [^,]+, you may swap the position of 2 VT['’]s you control)\.?$", Options);

    /// <summary>
    /// The lead's reading (r1223): "At the end of this turn, ..., you may swap .... If you swapped VT's this way, draw 1 card." is ONE
    /// kept line - the draw is tied to the swap (4.5.2.7: a refused or impossible swap stops it).
    /// </summary>
    private static IReadOnlyList<string> KeptTogether5(IReadOnlyList<string> sentences)
    {
        // "(This effect does not stack with itself)" after "When you draw from your deck, ... draw again": the draw it causes never
        // raises the event again (VCardWatchEvents.YouDraw), and a player has one Mascot Spot (3.1.1.1) - nothing is left to read.
        if (sentences.Count >= 2 && Regex.IsMatch(sentences[^2].Trim(), @"\bdraw again\.$", Options)
            && Regex.IsMatch(sentences[^1].Trim(), @"^\(This effect does not stack with itself\)\.?$", Options))
            return [.. sentences.Take(sentences.Count - 1)];

        // "... targets a Backstage VT and Crits. On success, X. On fail, Y.": one effect, the Crit decides for the targeted VT.
        for (var index = 0; index + 2 < sentences.Count; index++)
        {
            if (Regex.IsMatch(sentences[index].Trim(), @"\btargets? a Backstage VT and Crits\.$", Options)
                && Regex.IsMatch(sentences[index + 1].Trim(), @"^On success, ", Options) && Regex.IsMatch(sentences[index + 2].Trim(), @"^On fail, ", Options))
                return [.. sentences.Take(index), $"{sentences[index].Trim()} {sentences[index + 1].Trim()} {sentences[index + 2].Trim()}", .. sentences.Skip(index + 3)];
        }

        for (var index = 0; index + 1 < sentences.Count; index++)
        {
            if (KeptSwap5.Match(sentences[index].Trim()) is { Success: true } kept
                && Regex.IsMatch(sentences[index + 1].Trim(), @"^If you swapped VT['’]s this way, draw 1 card\.?$", Options))
                return [.. sentences.Take(index), $"{kept.Groups["head"].Value} and draw 1 card.", .. sentences.Skip(index + 2)];
        }

        return sentences;
    }

    private static readonly Regex TargetAndCrit5 = new(
        @"^(?:if you have more than (?<n>\d+) cards in your hand, )?target a Backstage VT and Crits\. On success, (?<success>[^.]+)\. On fail, (?<fail>[^.]+?)\.?$", Options);

    /// <summary>
    /// The lead's reading (r1223), The Atrium: "that player targets a Backstage VT and Crits. On success, Feed that VT. On fail, Decay
    /// that VT." - the player must pick a Backstage VT of either board, flips, and the result goes to that VT (8.2.6.1/8.2.7.1 still
    /// decide whether a Buff or a status can go on it).
    /// </summary>
    internal static IReadOnlyList<VCardLine>? ReadTriggers5Line(string body, string sentence, IReadOnlyList<VCardGate> gates, VCardCondition? early, bool continues)
    {
        if (TargetAndCrit5.Match(body) is not { Success: true } aimed)
            return null;
        var condition = early ?? (aimed.Groups["n"].Success ? new VCardCondition(VCardConditionKind.OwnHandMoreThan, int.Parse(aimed.Groups["n"].Value)) : null);
        // "Decay that VT": one Decay token on the targeted VT, as "Feed that VT" is one Food (8.2.7.1 decides whether it may go there).
        IReadOnlyList<VCardInstruction> Read(string text) => Regex.IsMatch(text, @"^Decay that VT$", Options)
            ? [new VCardInstruction(VCardInstructionKind.Token, text, 1, new VCardTarget(VCardSide.Any, VCardPlace.Subject), Token: VCardTokens.Decay)]
            : ReadSteps(text, sentence);
        var (success, fail) = (Read(aimed.Groups["success"].Value), Read(aimed.Groups["fail"].Value));
        if (success.Count == 0 || fail.Count == 0)
            return null;
        return
        [
            new VCardLine(sentence, gates, condition,
                [new VCardInstruction(VCardInstructionKind.ChooseSubject, "target a Backstage VT", 1, new VCardTarget(VCardSide.Any, VCardPlace.Backstage), Chooser: VCardSide.You)],
                Continues: continues),
            new VCardLine(sentence, [.. gates, new VCardGate(VCardGateKind.Crit, 1)], null, success, fail, Continues: true),
        ];
    }

    /// <summary>
    /// "For each Erupt you triggered this turn, +1 PL to a Backstage VT you control. (Max: +3 PL)": the count of a one-PL step stops
    /// at the cap; a cap on any other sentence is refused.
    /// </summary>
    private static List<VCardLine> CapLines5(List<VCardLine> lines, Dictionary<string, int> caps)
    {
        if (caps.Count == 0)
            return lines;
        var capped = new List<VCardLine>();
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in lines)
        {
            var key = line.Text.Trim().TrimEnd('.');
            if (caps.TryGetValue(key, out var max) && line.Steps is [{ Kind: VCardInstructionKind.PowerLevel, Amount: 1 or -1, Count: { } count } step])
            {
                capped.Add(line with { Steps = [step with { Count = count with { Max = max } }] });
                used.Add(key);
            }
            else
                capped.Add(line);
        }

        if (caps.Keys.FirstOrDefault(key => !used.Contains(key)) is { } unread)
            throw new Refused(VCardRefusal.UnreadSentence, $"(Max: +{caps[unread]} PL)", null);
        return capped;
    }

    /// <summary>"... at the end of this turn" and the like: the suffix becomes a <see cref="VCardGateKind.Later"/> gate.</summary>
    private static string Later5(string body, List<VCardGate> gates)
    {
        // A Havoc window (8.1: the Havoc fires at the start of the opponent's turn): "Havoc: When your Opp. plays a VT this turn, X" is
        // kept for that turn and runs at every such event; "... swaps ... this turn or Locks a card" watches both, each time.
        if (HavocWindow5.Match(body) is { Success: true } window)
        {
            foreach (var group in new[] { "e1", "e2" }.Where(name => window.Groups[name].Success))
            {
                var watched = window.Groups[group].Value.StartsWith("plays", StringComparison.OrdinalIgnoreCase) ? VCardWatchEvents.Play(nameof(VCardCardKind.Vt))
                    : window.Groups[group].Value.StartsWith("Locks", StringComparison.OrdinalIgnoreCase) ? VCardWatchEvents.Lock
                    : VCardWatchEvents.Swap;
                gates.Add(new VCardGate(VCardGateKind.Later, Later: new VCardWatch(watched, VCardSide.Opponent, Until: VCardRules.HavocTurn5)));
            }

            return $"{window.Groups["head"].Value}Havoc: {window.Groups["rest"].Value}";
        }

        // The lead's reading (r1223): the SPOT is remembered, used up by the next VT played onto it from the hand (not an evolution,
        // not a move or swap), with no time limit. "..., X at the end of that turn": X is then kept for the end of that turn.
        if (Regex.Match(body, @"^The next time you play a VT on that board spot, (?<rest>.+?) at the end of that turn\.?$", Options) is { Success: true } spotPlay)
        {
            gates.Add(new VCardGate(VCardGateKind.Later, Later: new VCardWatch(VCardWatchEvents.SpotPlayed, VCardSide.You, Until: VCardRules.SpotThenTurnEnd5)));
            return spotPlay.Groups["rest"].Value.Trim();
        }

        if (Regex.Match(body, @"^the next time a VT is played on the board spot of that Revived VT, (?<rest>.+?)\.?$", Options) is { Success: true } revivedSpot)
        {
            gates.Add(new VCardGate(VCardGateKind.Later, Later: new VCardWatch(VCardWatchEvents.SpotPlayed, VCardSide.Any, Until: VCardRules.SpotPlay5)));
            return revivedSpot.Groups["rest"].Value.Trim();
        }

        // The lead's reading (r1223): "Search your deck for a PL9 VT. If you play that PL9 VT this turn, X" is kept for this turn and
        // for the card the search found (nothing found: nothing kept).
        if (Regex.Match(body, @"^If you play that PL\d+ VT this turn, (?<rest>.+)$", Options) is { Success: true } that)
        {
            gates.Add(new VCardGate(VCardGateKind.Later, Later: new VCardWatch(VCardWatchEvents.Play(nameof(VCardCardKind.Vt)), VCardSide.You, Until: "once", ThatCard: true)));
            return that.Groups["rest"].Value.Trim();
        }

        // The lead's reading (r1223): the Havoc's "this turn" condition is judged at the end of the turn the Havoc fires in.
        if (Regex.IsMatch(body, @"\bHavoc: If your Opp\. does not play a Mascot this turn, ", Options))
            gates.Add(new VCardGate(VCardGateKind.Later, Later: new VCardWatch(VCardWatchEvents.TurnEnd, VCardSide.Any, Until: VCardRules.EndOfHavocTurn5)));
        // "search your discard pile for a VT and shuffle it into your deck" is one instruction (the clause splitter would cut it at "and").
        if (Regex.Match(body, @"^(?<head>If you triggered (?:a |an )?\w+ this turn, )search your discard pile for (?<what>an? \w+) and shuffle it into your deck(?<tail>\.?)$", Options)
            is { Success: true } shuffled)
            return $"{shuffled.Groups["head"].Value}shuffle {shuffled.Groups["what"].Value} from your discard pile into your deck{shuffled.Groups["tail"].Value}";
        // The lead's reading (r1223): "that VT" after "If you triggered Fuel this turn" is a VT whose Fuel triggered (one is picked).
        if (Regex.Match(body, @"^If you triggered Fuel this turn, (?<rest>[+-]\d+ PL to) that VT\.?$", Options) is { Success: true } fuel)
            return $"If you triggered Fuel this turn, choose a VT whose Fuel you triggered this turn, {fuel.Groups["rest"].Value} that VT";

        foreach (var (suffix, watch) in LaterSuffixes)
        {
            if (suffix.Match(body) is { Success: true } later)
            {
                gates.Add(new VCardGate(VCardGateKind.Later, Later: watch()));
                return later.Groups["rest"].Value.Trim();
            }
        }

        return body;
    }

    private static string MayCrit5(string body, List<VCardGate> gates)
    {
        body = Later5(body, gates);
        if (MayCritHead.Match(body) is not { Success: true } may)
            return body;
        var who = may.Groups["who"].Value.StartsWith("you", StringComparison.OrdinalIgnoreCase) && !may.Groups["who"].Value.Contains("Opp")
            ? VCardSide.You
            : VCardSide.Opponent;
        gates.Add(new VCardGate(VCardGateKind.Crit, may.Groups["n"].Success ? int.Parse(may.Groups["n"].Value) : 1, who, May: true));
        return may.Groups["rest"].Value.Trim();
    }

    // ------------------------------------------------------------------------------------------ conditions

    private static readonly (Regex Phrase, Func<Match, VCardCondition> Build)[] Triggers5Conditions =
    [
        // The ledger keeps each player's last finished turn (7.4.3.1: turns do not always alternate).
        (new Regex($@"^you played (?:a|an) (?<k>{KindWord5}) on your Opp's last turn$", Options),
            m => Ledger5("opp-last|you|" + PlayedKey5(m.Groups["k"].Value))),
        (new Regex($@"^your Opp\. triggered (?:a|an) (?<kw>{TriggerWords}) on their last turn$", Options),
            m => Ledger5("opp-last|opp|" + TriggerKey(m.Groups["kw"].Value))),
        (new Regex(@"^your Opp\. Unlocked a card or triggered a Snap on their last turn$", Options),
            _ => Ledger5($"opp-last|opp|{VCardRules.UnlockedFact5},{VCardRules.SnapFact5}")),
        (new Regex($@"^you played (?:a|an) (?<k>{KindWord5}) last turn$", Options), m => Ledger5("last|you|" + PlayedKey5(m.Groups["k"].Value))),
        (new Regex($@"^your Opp\. did not play (?:a|an) (?<k>{KindWord5}) that turn$", Options),
            m => Ledger5("not|this|opp|" + PlayedKey5(m.Groups["k"].Value))),
        (new Regex(@"^you lost the previous combat$", Options), _ => new VCardCondition(VCardConditionKind.LostPreviousCombat)),
        (new Regex(@"^you evolved a VT this turn$", Options), _ => new VCardCondition(VCardConditionKind.DidThisTurn, 1, VCardRules.EvolvedAnyFact)),
        (new Regex(@"^this VT was not played this turn$", Options), _ => new VCardCondition(VCardConditionKind.ThisNotPlayedThisTurn)),
        // "the Active World" discarded by you: by an effect you resolved or by playing a World over it (the lead's reading, r1223).
        (new Regex(@"^you discarded the Active World this turn$", Options), _ => new VCardCondition(VCardConditionKind.DidThisTurn, 1, VCardRules.WorldDiscardedFact5)),
        (new Regex(@"^you discarded a card from your Opp's deck this turn$", Options),
            _ => new VCardCondition(VCardConditionKind.DidThisTurn, 1, VCardRules.MilledOpponentFact5)),
        // "If you played Soaked in Happiness this turn": the lead's reading (r1223), a card with that name, played by you.
        (new Regex(@"^you played (?<name>(?-i:[A-Z])(?!(?:Reinforcement|Ally|Boost|Support|Mascot|World|VT)s?\b)[^,]*?) this turn$", Options),
            m => new VCardCondition(VCardConditionKind.Ledger, 1, "this|you|" + VCardRules.PlayedNamePrefix5 + m.Groups["name"].Value.Replace('’', '\''))),
        // The lead's reading (r1223): an effect of a VT of yours in which a VT adjacent to it was chosen or named.
        (new Regex(@"^a VT targeted an adjacent VT this turn$", Options), _ => new VCardCondition(VCardConditionKind.Ledger, 1, "this|you|" + VCardRules.TargetedAdjacentFact5)),
        (new Regex(@"^you have (?<n>\d+) or more empty spots on your Backstage$", Options),
            m => new VCardCondition(VCardConditionKind.Ledger, int.Parse(m.Groups["n"].Value), VCardRules.EmptyBackstageFact5)),
        (new Regex(@"^that VT already gained PL this turn$", Options), _ => new VCardCondition(VCardConditionKind.Ledger, 1, VCardRules.SubjectGainedFact5)),
        (new Regex(@"^you had to reshuffle your discard pile into your deck this turn$", Options),
            _ => new VCardCondition(VCardConditionKind.Ledger, 1, "this|you|" + VCardRules.ReshuffledFact5)),
        (new Regex(@"^you replaced your Mascot with one of a different element this turn$", Options),
            _ => new VCardCondition(VCardConditionKind.Ledger, 1, "this|you|" + VCardRules.MascotReplacedPrefix5)),
        // A World's "After combat, players with 1 or less Points may ..." reads "if you have 1 or less Points" (VCardEffectReader.Grammar.cs);
        // 7.4.2.2 runs the Active World in each player's After Combat Effects Phase, for that player.
        (new Regex(@"^you have (?<n>\d+) or less Points$", Options), m => new VCardCondition(VCardConditionKind.PointsAtMost, int.Parse(m.Groups["n"].Value))),
        (new Regex(@"^you have at least (?<n>\d+) Coins$", Options), m => new VCardCondition(VCardConditionKind.CoinsAtLeast, int.Parse(m.Groups["n"].Value))),
        (new Regex(@"^your Opp\. does not play a Mascot this turn$", Options), _ => new VCardCondition(VCardConditionKind.Ledger, 1, "not|this|opp|played:Mascot")),
        (new Regex(@"^you have not played a Mascot this turn$", Options), _ => new VCardCondition(VCardConditionKind.Ledger, 1, "not|this|you|played:Mascot")),
        (new Regex(@"^your Mascot is Paired with this VT$", Options), _ => new VCardCondition(VCardConditionKind.Ledger, 1, VCardRules.PairedWithThisFact5)),
        (new Regex(@"^that VT was already Decayed$", Options), _ => new VCardCondition(VCardConditionKind.Ledger, 1, VCardRules.SubjectAlreadyDecayedFact5)),
        (new Regex(@"^this is the first VT you Locked this turn$", Options), _ => new VCardCondition(VCardConditionKind.Ledger, 1, VCardRules.FirstVtLockedFact5)),
        (new Regex(@"^you attached an Ally to this VT this turn$", Options),
            _ => new VCardCondition(VCardConditionKind.Ledger, 1, VCardRules.AttachedToThisFact5)),
        (new Regex(@"^a VT evolved in your Active spot this turn$", Options),
            _ => new VCardCondition(VCardConditionKind.DidThisTurn, 1, VCardRules.EvolvedActiveFact)),
        (new Regex(@"^a VT evolved to a PL(?<pl>9|10) VT on your Backstage this turn$", Options),
            m => new VCardCondition(VCardConditionKind.DidThisTurn, 1, VCardRules.EvolvedBackstagePrefix5 + m.Groups["pl"].Value)),
        (new Regex(@"^you played less than (?<n>\d+|two) (?<k>Supports|Boosts|Allies|Mascots) this turn$", Options),
            m => PlayedCondition(m.Groups["k"].Value.Equals("Allies", StringComparison.OrdinalIgnoreCase) ? "Ally" : m.Groups["k"].Value.TrimEnd('s'))
                with { Kind = VCardConditionKind.PlayedKindFewerThan, Amount = ToNumber(m.Groups["n"].Value) }),
        (new Regex(@"^this is the second Support you played this turn$", Options),
            _ => new VCardCondition(VCardConditionKind.NthOfKindThisTurn, 2, CardKind: VCardCardKind.Support)),
        (new Regex(@"^you replaced the Active World with one of a different element this turn$", Options),
            _ => new VCardCondition(VCardConditionKind.DidThisTurn, 1, VCardRules.WorldReplacedFact5)),
        (new Regex(@"^this is your Active VT and has at least (?<n>\d+) PL$", Options),
            m => new VCardCondition(VCardConditionKind.ThisIsActive, And: new VCardCondition(VCardConditionKind.ThisLevelAtLeast, int.Parse(m.Groups["n"].Value)))),
        (new Regex(@"^you have (?<n>\d+|two) or more empty spots on your Backstage$", Options),
            m => new VCardCondition(VCardConditionKind.EmptyBackstageAtLeast, ToNumber(m.Groups["n"].Value))),
    ];

    private static VCardCondition Ledger5(string value) => new(VCardConditionKind.Ledger, 1, value);

    /// <summary>The conditions of this file, or null.</summary>
    private static VCardCondition? ReadTriggers5Condition(string text)
    {
        foreach (var (regex, build) in Triggers5Conditions)
        {
            var match = regex.Match(text);
            if (match.Success)
                return build(match);
        }

        return null;
    }

    // ------------------------------------------------------------------------------------------ counts

    private static VCardCount? ReadTriggers5Count(string text)
    {
        // The lead's reading (r1223): "unique" = the different kinds (Buff kinds, Status Effect kinds) you applied this turn.
        if (Regex.IsMatch(text, @"^for each unique Buff you applied this turn$", Options))
            return new VCardCount(VCardCountKind.TurnFact, Fact: VCardRules.UniqueBuffFact5);
        if (Regex.IsMatch(text, @"^for each unique status effect you applied this turn$", Options))
            return new VCardCount(VCardCountKind.TurnFact, Fact: VCardRules.UniqueStatusFact5);
        if (Regex.IsMatch(text, @"^for (?:each|every) VT your Opp\. controls that lost PL this turn$", Options))
            return new VCardCount(VCardCountKind.Ledger, Fact: VCardRules.OppLostCountFact5);
        if (Regex.IsMatch(text, @"^for each Revive you have triggered this turn$", Options))
            return new VCardCount(VCardCountKind.TurnFact, Fact: "revive"); // the ledger key the Revive instruction counts
        if (Regex.IsMatch(text, @"^for each Erupt you triggered this turn$", Options))
            return new VCardCount(VCardCountKind.TurnFact, Fact: VCardRules.EruptsFact5);
        if (Regex.Match(text, @"^for each (?<k>Boost|Ally|Support|Reinforcement|Mascot|World) you have played this turn$", Options) is { Success: true } played)
            return new VCardCount(VCardCountKind.TurnFact, Fact: PlayedKey5(played.Groups["k"].Value));
        if (Regex.Match(text, @"^for each (?<k>Boost|Ally|Support|Reinforcement|Mascot|World) you played during your Opp's last turn$", Options) is
            { Success: true } during)
            return new VCardCount(VCardCountKind.Ledger, Fact: "opp-last|you|" + PlayedKey5(during.Groups["k"].Value));
        return null;
    }

    // ------------------------------------------------------------------------------------------ instructions

    private static readonly Regex StartOfNextTurnGenerate = new(@"^At the start of your next turn, Generate\s*\((?<n>\d+)\)$", Options);

    /// <summary>The single instructions of this file; null when the clause is none of them.</summary>
    private static VCardInstruction? ReadTriggers5Instruction(string text)
    {
        // "At the start of your next turn, Generate(1)." is "Generate(1) at the start of your next turn" (8.1 Generate).
        if (StartOfNextTurnGenerate.Match(text) is { Success: true } later)
            return new VCardInstruction(VCardInstructionKind.GenerateNextTurn, text, int.Parse(later.Groups["n"].Value));

        // "your Opp. discards 1 card from the top of their deck", "discard 1 card from the top of your deck": a Mill.
        if (Regex.Match(text, $@"^(?<who>your Opp\. discards|discard) {Number} cards? from the top of (?<whose>their|your) deck$", Options) is { Success: true } top
            && top.Groups["who"].Value.StartsWith("your", StringComparison.OrdinalIgnoreCase) == top.Groups["whose"].Value.Equals("their", StringComparison.OrdinalIgnoreCase))
            return new VCardInstruction(VCardInstructionKind.Mill, text, ToNumber(top.Groups["n"].Value),
                Side: top.Groups["whose"].Value.Equals("their", StringComparison.OrdinalIgnoreCase) ? VCardSide.Opponent : VCardSide.You);

        // "both players return their Mascot to their deck" (8.2.11.2; on a World "their deck" reads "your deck", 8.3.3.3).
        if (Regex.IsMatch(text, @"^both players return their Mascots? to (?:their|your) decks?$", Options))
            return new VCardInstruction(VCardInstructionKind.MoveMascotToDeck, text, Side: VCardSide.Both);

        if (Regex.IsMatch(text, @"^choose a VT whose Fuel you triggered this turn$", Options))
            return new VCardInstruction(VCardInstructionKind.ChooseFueledVt, text, 1);
        if (Regex.IsMatch(text, @"^Discard 1 Support from your hand$", Options) && ReadFilter("Support") is { } support)
            return new VCardInstruction(VCardInstructionKind.DiscardFromHand, text, 1, Filter: support);
        if (Regex.IsMatch(text, @"^Unlock a VT you control$", Options))
            return new VCardInstruction(VCardInstructionKind.Unlock, text, 1, new VCardTarget(VCardSide.You, VCardPlace.Any), Fact: VCardRules.VtOnlyFact5);
        if (Regex.IsMatch(text, @"^Shuffle 1 card from your hand into your deck$", Options))
            return new VCardInstruction(VCardInstructionKind.HandToDeck, text, 1);
        // On a World "their hand" reads "your hand" (8.3.3.3).
        // The lead's reading (r1223): each player discards one card of their own choice, you first.
        if (Regex.IsMatch(text, @"^you and your Opp\. discard 1 card from your hands$", Options))
            return new VCardInstruction(VCardInstructionKind.BothDiscardDraw, text, 1, Side: VCardSide.Both, Fact: VCardRules.DiscardOnlyFact5);
        if (Regex.IsMatch(text, @"^both players may discard up to (?:3|three) cards from (?:their|your) hand and draw the same amount of cards they discarded this way$", Options))
            return new VCardInstruction(VCardInstructionKind.BothDiscardDraw, text, 3, Side: VCardSide.Both);

        if (Regex.Match(text, @"^(?<may>you may )?move a VT you control to an empty spot$", Options) is { Success: true } move)
            return new VCardInstruction(VCardInstructionKind.MoveToEmptySpot, text, 1, new VCardTarget(VCardSide.You, VCardPlace.Any), Optional: move.Groups["may"].Success);

        // "That X cannot ...": the card or spot the instruction before it in the sentence's line named (VCardRules ThatBar5).
        if (Regex.IsMatch(text, @"^That Mascot cannot be played this turn$", Options))
            return new VCardInstruction(VCardInstructionKind.ThatBar, text, Fact: VCardRules.ThatNoPlay5);
        if (Regex.IsMatch(text, @"^That VT cannot be Locked this turn$", Options))
            return new VCardInstruction(VCardInstructionKind.ThatBar, text, Fact: VCardRules.ThatNoLock5);
        if (Regex.IsMatch(text, @"^You cannot play a VT in that spot this turn$", Options))
            return new VCardInstruction(VCardInstructionKind.ThatBar, text, Fact: VCardRules.ThatSpotNoVt5, Token: VCardStanding.ThisTurn);
        // The lead's reading (r1223): the bar ends at the first of the two.
        if (Regex.IsMatch(text, @"^Your Opp\. cannot play VT'?s on that spot until they play a World or until after combat$", Options))
            return new VCardInstruction(VCardInstructionKind.ThatBar, text, Side: VCardSide.Opponent, Fact: VCardRules.ThatSpotNoVt5,
                Token: VCardRules.UntilWorldOrCombat5);
        if (Regex.IsMatch(text, @"^Target an empty spot on your Opp's Backstage$", Options))
            return new VCardInstruction(VCardInstructionKind.TargetSpot, text, Side: VCardSide.Opponent, Target: new VCardTarget(VCardSide.Opponent, VCardPlace.Backstage));
        if (Regex.IsMatch(text, @"^Target a VT or Mascot your Opp\. controls, that card's Passives do not trigger their effects until the end of your Opp's next turn$", Options))
            return new VCardInstruction(VCardInstructionKind.Silence, text, Side: VCardSide.Opponent);
        // "Discard a VT on your Backstage and all Allies attached to it": its Allies go with it anyway (G14, FollowHost).
        if (Regex.IsMatch(text, @"^Discard a VT on your Backstage and all Allies attached to it$", Options))
            return new VCardInstruction(VCardInstructionKind.DiscardVt, text, 1, new VCardTarget(VCardSide.You, VCardPlace.Backstage));

        // "Unlock this Mascot": the card itself, when it is Locked.
        if (Regex.IsMatch(text, @"^Unlock this Mascot$", Options))
            return new VCardInstruction(VCardInstructionKind.Unlock, text, 1, new VCardTarget(VCardSide.You, VCardPlace.This));


        // A World's "Both players draw 1 card" (8.3.3.3 changes nothing here): you, then your Opp.
        if (Regex.Match(text, $@"^both players draw {Number} cards?$", Options) is { Success: true } both)
            return new VCardInstruction(VCardInstructionKind.Draw, text, ToNumber(both.Groups["n"].Value), Side: VCardSide.Both);
        return null;
    }

    /// <summary>
    /// Standing effects: a restriction that binds a player for this or their next turn. "next turn" is the bound player's next turn:
    /// a player plays no Mascot on the other player's turn, so "You may not play a Mascot next turn" can only mean their own.
    /// </summary>
    private static readonly (Regex Sentence, string Fact, string When, VCardSide Side)[] Standings =
    [
        (new Regex(@"^your Opp\. can only play (?:one|1) Support their next turn$", Options), VCardStanding.SupportCap, VCardStanding.NextTurn, VCardSide.Opponent),
        (new Regex(@"^your Opp\. cannot swap the positions? of their VT's next turn$", Options), VCardStanding.NoSwaps, VCardStanding.NextTurn, VCardSide.Opponent),
        (new Regex(@"^you may not play a Mascot next turn$", Options), VCardStanding.NoMascots, VCardStanding.NextTurn, VCardSide.You),
        (new Regex(@"^your Opp\. may not play Supports of the same subtype next turn$", Options), VCardStanding.NoSameSubtype, VCardStanding.NextTurn,
            VCardSide.Opponent),
        (new Regex(@"^you (?:can|may) only play (?:one|1) Support this turn$", Options), VCardStanding.SupportCap, VCardStanding.ThisTurn, VCardSide.You),
        (new Regex(@"^your Opp\. cannot play a World next turn$", Options), VCardStanding.NoWorlds, VCardStanding.NextTurn, VCardSide.Opponent),
    ];

    /// <summary>A sentence body that is one standing effect, read before "may"/"can" would make it optional; null otherwise.</summary>
    private static IReadOnlyList<VCardInstruction>? ReadTriggers5Body(string body)
    {
        var text = body.Trim().TrimEnd('.').Trim();
        foreach (var (sentence, fact, when, side) in Standings)
        {
            if (sentence.IsMatch(text))
                return [new VCardInstruction(VCardInstructionKind.Standing, text, 1, Side: side, Token: when, Fact: fact)];
        }

        // "you may discard this Mascot from your board to cause your Opp. to fail their next Crit": the discard is the cost.
        if (Regex.IsMatch(text, @"^you may discard this Mascot from your board to cause your Opp\. to fail their next Crit$", Options))
            return
            [
                new VCardInstruction(VCardInstructionKind.DiscardMascot, "discard this Mascot from your board", Optional: true),
                new VCardInstruction(VCardInstructionKind.Standing, text, 1, Side: VCardSide.Opponent, Token: VCardStanding.Pending, Fact: VCardRules.FailNextCritFact5),
            ];
        if (Regex.IsMatch(text, @"^The next time your Opp\. discards a card from your deck, draw that card instead of discarding it$", Options))
            return [new VCardInstruction(VCardInstructionKind.Standing, text, 1, Token: VCardStanding.Pending, Fact: VCardRules.DrawInsteadFact5)];
        if (Regex.IsMatch(text, @"^Your Opp\. reveals cards they draw until after combat$", Options))
            return [new VCardInstruction(VCardInstructionKind.Standing, text, 1, Side: VCardSide.Opponent, Token: VCardStanding.Pending, Fact: VCardRules.RevealDrawsFact5)];
        if (Regex.IsMatch(text, @"^Discard the highest PL VT you control$", Options))
            return [new VCardInstruction(VCardInstructionKind.DiscardHighestVt, text, 1)];

        if (Regex.Match(text, @"^(?<rest>[+-]\d+ PL to a VT you control) the targeting missed$", Options) is { Success: true } missed
            && ReadInstruction(missed.Groups["rest"].Value) is { } spared)
            return [spared with { Text = Regex.Replace(text, "a VT you control the targeting missed$", "a different VT you control"), Fact = VCardRules.NotTargetedFact5 }];
        // "3 of their VT's": three different VTs; with fewer, nothing (as every "N VT's" target, VCardRules ChooseCards).
        if (Regex.Match(text, @"^(?<n>[+-]\d+) PL to (?<count>\d+) of (?:your Opp['’]s|their) VT['’]s$", Options) is { Success: true } several)
            return [new VCardInstruction(VCardInstructionKind.PowerLevel, text, int.Parse(several.Groups["n"].Value),
                new VCardTarget(VCardSide.Opponent, VCardPlace.Any, int.Parse(several.Groups["count"].Value)))];
        if (Regex.Match(text, @"^(?<pl>[+-]\d+ PL to) your (?<side>left|right)-most Backstage VT$", Options) is { Success: true } most
            && ReadInstruction(most.Groups["pl"].Value + " a Backstage VT you control") is { } edge)
            return [edge with { Text = text, Fact = most.Groups["side"].Value.Equals("left", StringComparison.OrdinalIgnoreCase) ? VCardRules.LeftMostFact5 : VCardRules.RightMostFact5 }];
        if (Regex.Match(text, @"^(?<rest>[+-]\d+ PL to a VT) that matches the element of that Mascot$", Options) is { Success: true } kin2
            && ReadInstruction(kin2.Groups["rest"].Value) is { } matching)
            return [matching with { Text = text, Fact = VCardRules.MatchesThatMascotFact5 }];
        if (Regex.Match(text, @"^(?<may>you may )?return a VT you control that triggered Chain this turn to your hand$", Options) is { Success: true } chain
            && ReadInstruction("return a VT you control to your hand") is { } back)
            return [back with { Text = text[chain.Groups["may"].Length..], Fact = VCardRules.ChainVtFact5, Optional = chain.Groups["may"].Success }];
        if (Regex.IsMatch(text, @"^draw again$", Options))
            return [new VCardInstruction(VCardInstructionKind.Draw, text, 1, Fact: VCardRules.DrawAgainFact5)];
        if (Regex.IsMatch(text, @"^Revive it$", Options))
            return [new VCardInstruction(VCardInstructionKind.Revive, text, 1, new VCardTarget(VCardSide.You, VCardPlace.Subject))];
        if (Regex.IsMatch(text, @"^Target an empty spot on your board$", Options))
            return [new VCardInstruction(VCardInstructionKind.TargetSpot, text, Side: VCardSide.You, Target: new VCardTarget(VCardSide.You, VCardPlace.Any))];
        // 4.5.2.7: every VTuber of yours whose program has that keyword triggers it (none: nothing happens).
        if (Regex.Match(text, @"^trigger (?<kw>Jolt|Chain|Positive|Negative) on all VT['’]s you control with \k<kw>$", Options) is { Success: true } all)
            return [new VCardInstruction(VCardInstructionKind.TriggerKeyword, text, 1, new VCardTarget(VCardSide.You, VCardPlace.Any, All: true),
                Token: char.ToUpperInvariant(all.Groups["kw"].Value[0]) + all.Groups["kw"].Value[1..].ToLowerInvariant())];
        // The lead's reading (r1223): a hidden hand's card is the match RNG's pick (V2's instruction for aw-160).
        if (Regex.IsMatch(text, @"^discard 1 card from your Opp['’]s hand$", Options))
            return [new VCardInstruction(VCardInstructionKind.DiscardRandomFromHand, text, 1, Side: VCardSide.Opponent)];
        if (Regex.IsMatch(text, @"^Feed all VT['’]s that moved this turn$", Options) && ReadInstruction("Feed all VT's") is { } feed)
            return [feed with { Text = text, Fact = VCardRules.MovedThisTurnFact5 }];
        if (Regex.Match(text, @"^(?<rest>[+-]\d+ PL to an Opp['’]s Backstage VT) with no adjacent VT['’]s$", Options) is { Success: true } lone
            && ReadInstruction(lone.Groups["rest"].Value) is { } alone)
            return [alone with { Text = text, Fact = VCardRules.NoAdjacentFact5 }];
        if (Regex.Match(text, @"^(?<rest>[+-]\d+ PL to up to \d+ VT['’]s you control) of the new element$", Options) is { Success: true } kin
            && ReadInstruction(kin.Groups["rest"].Value) is { } ofElement)
            return [ofElement with { Text = text, Fact = VCardRules.NewMascotElementFact5 }];
        // The lead's reading (r1223): both boards.
        if (Regex.IsMatch(text, @"^return all PL10 VT['’]s on the board back to their deck$", Options))
            return [new VCardInstruction(VCardInstructionKind.ReturnAllPl10, text, 1, Side: VCardSide.Both)];

        // The lead's reading (r1223): one optional action "swap and draw", offered only when two VTs can swap; then both happen.
        if (Regex.IsMatch(text, @"^you may swap the position of 2 (?:of your VT's|VT's you control) and draw 1 card$", Options)
            && ReadInstruction("swap the position of 2 of your VT's") is { } swap)
            return [swap with { Text = text, Optional = true }, new VCardInstruction(VCardInstructionKind.Draw, "draw 1 card", 1)];

        // "You may spend 3 Coins to draw 1 card" (a World's "You may then spend", VCardEffectReader.Grammar): the coins are the cost;
        // a refusal, or too few Coins, and the draw does not happen (4.5.2.7, 1.1.0.3).
        if (Regex.Match(text, @"^You may spend (?<n>\d+) Coins to (?<rest>.+)$", Options) is { Success: true } spend)
            return
            [
                new VCardInstruction(VCardInstructionKind.SpendCoins, $"Spend {spend.Groups["n"].Value} Coins", int.Parse(spend.Groups["n"].Value), Optional: true),
                .. ReadSteps(spend.Groups["rest"].Value, body),
            ];

        // "Your Opp. chooses a Backstage VT they control, +1 PL to that VT": the opponent picks one of their own, then it gains.
        if (Regex.Match(text, @"^Your Opp\. chooses a Backstage VT they control, \+(?<n>\d+) PL to that VT$", Options) is { Success: true } chooses)
            return
            [
                new VCardInstruction(VCardInstructionKind.EachPlayer, text, 1, Side: VCardSide.Opponent, Alternatives:
                    [[new VCardInstruction(VCardInstructionKind.ChooseVt, "choose a Backstage VT you control", 1, new VCardTarget(VCardSide.You, VCardPlace.Backstage))]]),
                new VCardInstruction(VCardInstructionKind.PowerLevel, text, int.Parse(chooses.Groups["n"].Value), new VCardTarget(VCardSide.Any, VCardPlace.Chosen)),
            ];

        return null;
    }

    // ------------------------------------------------------------------------------------------ rules on the card itself

    private static readonly (Regex Sentence, string Fact)[] LockRules =
    [
        (new Regex(@"^This Mascot may not be Locked the turn it is played\.?$", Options), VCardStanding.NotLockedTurnPlayed),
        (new Regex(@"^This Mascot may only be Locked once each turn\.?$", Options), VCardStanding.LockOnce),
    ];

    /// <summary>
    /// A Lock card (4.4.2.4): its effect triggers when Locked, except for the sentences that are rules on the card itself ("This
    /// Mascot may not be Locked the turn it is played.") - a static ability the Lock turn action reads.
    /// </summary>
    private IReadOnlyList<VCardAbility> ReadLockWithRules(IReadOnlyList<string> sentences)
    {
        var rules = new List<VCardLine>();
        var rest = new List<string>();
        var watches = new List<VCardAbility>(); // "This Mascot Unlocks when you spend Coins.": a Passive beside the Lock effect
        var food = false; // [final8] "When this Food is discarded" (VCardEffectReader.Final8.cs)
        foreach (var sentence in sentences)
        {
            var fact = LockRules.FirstOrDefault(rule => rule.Sentence.IsMatch(sentence)).Fact;
            if (fact is null && ReadFoodDiscarded8(sentence, rest) is { } thisFood)
            {
                watches.Add(thisFood);
                food = true;
            }
            else if (fact is null && Triggers5Head(sentence, world: false) is { Trigger: VCardTrigger.Watch } watched)
                watches.Add(new VCardAbility(VCardTrigger.Watch, ReadLines([watched.Rest]), Before: watched.Before, Watch: watched.Watch));
            else if (fact is null)
                rest.Add(sentence);
            else
                rules.Add(new VCardLine(sentence, [], null, [new VCardInstruction(VCardInstructionKind.Standing, sentence, Token: VCardStanding.Rule, Fact: fact)]));
        }

        var lockAbility = new VCardAbility(VCardTrigger.OnLock, food ? MarkFood8(ReadLines(rest)) : ReadLines(rest));
        return (rules.Count == 0 ? new[] { lockAbility } : [new VCardAbility(VCardTrigger.Static, rules), lockAbility]).Concat(watches).ToList();
    }

    // ------------------------------------------------------------------------------------------ event heads

    private const string LockKind5 = "VT|Mascot|card";

    private static readonly Regex AnyPlayerEvolves = new(@"^(?<when>When|After) a player evolves a VT,\s*(?<rest>.+)$", Options);
    private static readonly Regex AdjacentEvolves = new(@"^(?<when>When|After) an adjacent VT evolves,\s*(?<rest>.+)$", Options);
    private static readonly Regex SnapAddition = new(@"^Cards with Snap now have an additional effect:\s*(?<rest>.+)$", Options);
    private static readonly Regex YouLock = new($@"^(?<when>When|After) you Lock (?:a|an) (?<k>{LockKind5})(?: you control)?,\s*(?<rest>.+)$", Options);
    private static readonly Regex OpponentLocks = new(
        $@"^(?<when>When|After) your Opp\. Locks (?:a|an) (?<k>{LockKind5})(?: or (?:a |an )?(?<k2>{LockKind5}))?,\s*(?<rest>.+)$", Options);
    private static readonly Regex FirstLockEachTurn = new(@"^The first time a player Locks a VT (?:they|you) control each turn,\s*(?<rest>.+)$", Options);
    private static readonly Regex FirstBuffOnOwnTurn = new(
        @"^The first time a player Buffs a VT (?:they|you) control on (?:their|your) turn,\s*they (?<rest>draw .+)$", Options);
    private static readonly Regex FirstAttachOnOwnTurn = new(
        @"^The first time a player attaches an Ally on (?:their|your) turn,\s*(?:they|you) (?<rest>may Crit: .+)$", Options);
    private static readonly Regex FirstCritSuccess = new(@"^The first time you Crit successfully each turn,\s*(?<rest>.+)$", Options);
    private static readonly Regex FirstEruptEachTurn = new(@"^The first time you trigger an Erupt each turn,\s*(?<rest>.+)$", Options);
    private static readonly Regex FirstOpponentCardDiscarded = new(@"^The first time an Opp's card is discarded during your turn,\s*(?<rest>.+)$", Options);
    private static readonly Regex ThisVtMoves = new(@"^(?<rest>.+?) when this VT moves to a new spot\.?$", Options);
    private static readonly Regex TrailingInvokeHead = new(@"^If (?<cond>[^,]+), (?<rest>.+?) when you trigger an Invoke\.?$", Options);
    private static readonly Regex UnlocksWhenCoinsSpent = new(@"^This Mascot Unlocks when you spend Coins\.?$", Options);
    private static readonly Regex ThisAllyDiscardedFromBoard = new(@"^When this Ally is discarded from your board,\s*(?<rest>.+)$", Options);
    private static readonly Regex APlayerPlaysMascot = new(@"^(?<when>When|After) a player plays a Mascot,\s*(?<rest>.+)$", Options);
    private static readonly Regex WorldOpponentPlaysAlly = new(@"^When your Opp\. plays an Ally,\s*(?<rest>.+)$", Options);
    private static readonly Regex WorldOpponentSnaps = new(@"^After your Opp\. triggers a Snap,\s*(?<rest>.+)$", Options);
    private static readonly Regex WorldLockThenOpponentMoves = new(@"^After a player Locks a card, your Opp\. (?<rest>may move a VT) they control (?<to>to an empty spot)\.?$", Options);
    private static readonly Regex WorldYouLockVt = new(@"^When you Lock a VT,\s*(?<rest>.+)$", Options);
    private static readonly Regex WorldAbilityHead = new(@"^(?:Players|You) may use this ability once on (?:their|your) turn\.?$", Options);
    private static readonly Regex YouDecay = new(@"^(?<when>When|After) you Decay an Opp's VT,\s*(?<rest>.+)$", Options);
    private static readonly Regex OnceDiscardOppSupport5 = new(@"^Once per turn, (?<rest>.+?) when you discard a Support from your Opp['\u2019]s hand or deck\.?$", Options);
    private static readonly Regex YouDrawFromDeck5 = new(@"^When you draw from your deck,\s*(?<rest>.+)$", Options);
    private static readonly Regex VtRevived5 = new(@"^When a VT you control is Revived,\s*(?<rest>.+)$", Options);
    private static readonly Regex AnotherVtLeaves5 = new(@"^The first time another VT you control leaves the board each turn,\s*(?<rest>.+)$", Options);
    private static readonly Regex AdjacentVtLeaves5 = new(@"^If an adjacent VT you control leaves the board,\s*(?<rest>.+)$", Options);
    private static readonly Regex YouDiscardFood5 = new(@"^After you discard Food,\s*(?<rest>.+)$", Options);

    private static readonly Regex OpponentReshuffles5 = new(@"^If your Opp\. has to reshuffle their discard pile into their deck,\s*(?<rest>.+)$", Options);

    private static readonly Regex BolsterDiscarded5 = new(@"^(?<when>When) a Bolster token is discarded from a VT you control,\s*(?<rest>.+)$", Options);

    private static readonly Regex BolsterBlocks = new(@"^(?<when>When) your Bolster blocks an effect,\s*(?<rest>.+)$", Options);
    private static readonly Regex ThisWorldDiscarded = new(@"^When this World is discarded,\s*(?<rest>.+)$", Options);
    private static readonly Regex GateThenHead = new(@"^(?<gate>Coastline|Positive|Negative|Chain)\s*:\s*(?<head>(?:When|After) .+)$", Options);

    private static IReadOnlyList<VCardCardKind>? LockKinds5(Match match)
    {
        var words = new[] { match.Groups["k"].Value, match.Groups["k2"].Value }.Where(word => word.Length > 0).ToList();
        if (words.Any(word => word.Equals("card", StringComparison.OrdinalIgnoreCase)))
            return null;
        return words.Select(word => word.Equals("VT", StringComparison.OrdinalIgnoreCase) ? VCardCardKind.Vt : VCardCardKind.Mascot).ToList();
    }

    private static bool IsWhen5(Match match) => match.Groups["when"].Value.Equals("When", StringComparison.OrdinalIgnoreCase);

    /// <summary>The event heads (<see cref="VCardTrigger.Watch"/>), on a World read in its words (8.3.3.3); null when none.</summary>
    private static HeadMatch? EventHead5(string sentence, bool world)
    {
        if (Final5Head(sentence, world) is { } final5) // [final] VCardEffectReader.Final5.cs
            return final5;
        Match m;
        if ((m = AnyPlayerEvolves.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value, Before: IsWhen5(m), Watch: new VCardWatch(VCardWatchEvents.Evolve, VCardSide.Any));
        if ((m = SnapAddition.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value, Watch: new VCardWatch(VCardWatchEvents.Snap, VCardSide.Any));
        if ((m = YouLock.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value, Before: IsWhen5(m), Watch: new VCardWatch(VCardWatchEvents.Lock, VCardSide.You, LockKinds5(m)));
        if (world && (m = FirstLockEachTurn.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value, Watch: new VCardWatch(VCardWatchEvents.Lock, VCardSide.Any, [VCardCardKind.Vt], First: true)); // "that player": the actor
        // Lead's reading (r1223), not an official ruling: a World is discarded whenever it reaches the discard pile - by an effect,
        // or replaced by a newly played World (as 4.1.2.3 says for the Mascot; 3.3.0.2, 3.1.5.3) - and its effect triggers once.
        if (world && (m = ThisWorldDiscarded.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.ThisDiscarded, m.Groups["rest"].Value, Before: true);
        // 8.2.3.3: playing an Ally onto a VTuber and moving an attached Ally are both attaching; the first of either on the turn.
        if (world && (m = FirstAttachOnOwnTurn.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, "you " + m.Groups["rest"].Value,
                Watch: new VCardWatch(VCardWatchEvents.Attach, VCardSide.Any, First: true, OwnTurn: true));
        // "during your turn": a World's "you" is the active player (8.3.3.3); the After Combat Phase is no turn (7.1.0.2).
        if (world && (m = FirstOpponentCardDiscarded.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value, Watch: new VCardWatch(VCardWatchEvents.Discarded, VCardSide.Opponent, First: true));
        // Only the active player plays a Mascot (4.1.2.1, 6.2.2.2): on a World "a player" is "you" (8.3.3.3), "their Opp." yours.
        if (world && (m = APlayerPlaysMascot.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.YouPlay, m.Groups["rest"].Value, VCardCardKind.Mascot, IsWhen5(m));
        // The lead's reading (r1223) for Worlds that say "your Opp." of an event only the active player can cause: the text holds for
        // each player, and when a player does it the OTHER player resolves the line as its "you" (never the World's owner).
        if (world && (m = WorldOpponentPlaysAlly.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.OpponentPlays, m.Groups["rest"].Value, VCardCardKind.Support, Before: true, Subtype: VCardSupportSubtype.Ally);
        // The lead's reading (r1223): "targets" is an effect of the active player that chooses or names one VT of the other player;
        // that other player resolves it, and "a different VT" is one the targeting effect did not hit.
        if (world && (m = WorldOpponentTargets.Match(sentence)).Success
            && Regex.Match(m.Groups["rest"].Value, @"^(?<pl>[+-]\d+ PL to) a different VT you control\.?$", Options) is { Success: true } different)
            return new HeadMatch(VCardTrigger.Watch, $"{different.Groups["pl"].Value} a VT you control the targeting missed",
                Watch: new VCardWatch(VCardWatchEvents.Targets, VCardSide.Any, First: true, Other: true));
        if (world && (m = WorldOpponentSnaps.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value, Watch: new VCardWatch(VCardWatchEvents.Snap, VCardSide.Any, Other: true));
        // The lead's reading: the opponent of the player who Locked may move one of their own VTs.
        if (world && (m = WorldLockThenOpponentMoves.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, $"you {m.Groups["rest"].Value} you control {m.Groups["to"].Value}",
                Watch: new VCardWatch(VCardWatchEvents.Lock, VCardSide.Any, Other: true));
        // The lead's reading: "you" is the player who Locked; "your Opp." chooses one of their own Backstage VTs.
        if (world && (m = WorldYouLockVt.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value, Before: true,
                Watch: new VCardWatch(VCardWatchEvents.Lock, VCardSide.Any, Kinds: [VCardCardKind.Vt]));
        // The ability itself is the sentences after it; each player uses it in their own Main Phase, once a turn.
        if (world && WorldAbilityHead.IsMatch(sentence))
            return new HeadMatch(VCardTrigger.WorldAbility, string.Empty);
        // "they draw 1 card": on a World the actor resolves the ability as its "you" (RaiseWatch5).
        if (world && (m = FirstBuffOnOwnTurn.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value,
                Watch: new VCardWatch(VCardWatchEvents.Buff, VCardSide.Any, First: true, OwnTurn: true));
        if (world)
            return null;

        if ((m = OpponentLocks.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value, Before: IsWhen5(m), Watch: new VCardWatch(VCardWatchEvents.Lock, VCardSide.Opponent, LockKinds5(m)));
        // "If C, +1 PL to this VT when you trigger an Invoke." (4.4.1.4c: the condition read when the head triggers).
        if ((m = TrailingInvokeHead.Match(sentence)).Success && ReadCondition(m.Groups["cond"].Value) is not null)
            return new HeadMatch(VCardTrigger.Watch, $"If {m.Groups["cond"].Value}, {m.Groups["rest"].Value}", Before: true,
                Watch: new VCardWatch(VCardWatchEvents.Invoke, VCardSide.You));
        if (UnlocksWhenCoinsSpent.IsMatch(sentence))
            return new HeadMatch(VCardTrigger.Watch, "Unlock this Mascot", Before: true, Watch: new VCardWatch(VCardWatchEvents.SpendCoins, VCardSide.You));
        // "the VT this Ally was attached to" is the event's VTuber (VCardRules Moved5).
        if ((m = ThisAllyDiscardedFromBoard.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value.Replace("the VT this Ally was attached to", "that VT", StringComparison.OrdinalIgnoreCase),
                Before: true, Watch: new VCardWatch(VCardWatchEvents.ThisAllyDiscarded, VCardSide.Any));
        if ((m = FirstCritSuccess.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value, Watch: new VCardWatch(VCardWatchEvents.CritSuccess, VCardSide.You, First: true));
        if ((m = FirstEruptEachTurn.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value, Watch: new VCardWatch(VCardWatchEvents.Erupt, VCardSide.You, First: true));
        // "+1 PL when this VT moves to a new spot": the head printed last (4.4.1.4c).
        // A bare "+1 PL" on a VTuber's own head names that VTuber: the only card the sentence speaks of.
        if ((m = ThisVtMoves.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, Regex.IsMatch(m.Groups["rest"].Value, @"^[+-]\d+ PL$") ? m.Groups["rest"].Value + " to this VT" : m.Groups["rest"].Value,
                Before: true, Watch: new VCardWatch(VCardWatchEvents.ThisMoved, VCardSide.Any));
        if ((m = YouDecay.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value, Before: IsWhen5(m), Watch: new VCardWatch(VCardWatchEvents.Decay, VCardSide.You));
        if ((m = AdjacentEvolves.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value, Before: IsWhen5(m),
                Watch: new VCardWatch(VCardWatchEvents.Evolve, VCardSide.Any, Adjacent: true));
        // The lead's reading (r1223), Milky: the second sentence is its own trigger (every time), the first only once per turn;
        // "another" is never this VT itself, and adjacency is judged where the VT stood before it left (8.3.5).
        // The lead's reading (r1223): the first Support of the turn you discard from your Opp's hand or deck by your own effect.
        if ((m = OnceDiscardOppSupport5.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value,
                Watch: new VCardWatch(VCardWatchEvents.DiscardFromOpp, VCardSide.You, Kinds: [VCardCardKind.Support], First: true));
        if ((m = YouDrawFromDeck5.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value, Watch: new VCardWatch(VCardWatchEvents.YouDraw, VCardSide.You));
        if ((m = VtRevived5.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value, Watch: new VCardWatch(VCardWatchEvents.Revived, VCardSide.You));
        if ((m = AnotherVtLeaves5.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value,
                Watch: new VCardWatch(VCardWatchEvents.VtLeft, VCardSide.You, First: true, NotThis: true));
        if ((m = AdjacentVtLeaves5.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value,
                Watch: new VCardWatch(VCardWatchEvents.VtLeft, VCardSide.You, Adjacent: true, NotThis: true));
        if ((m = YouDiscardFood5.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value, Watch: new VCardWatch(VCardWatchEvents.FoodDiscarded, VCardSide.You));
        if ((m = OpponentReshuffles5.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value,
                Watch: new VCardWatch(VCardWatchEvents.Reshuffle, VCardSide.Opponent));
        if ((m = BolsterDiscarded5.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value, Before: true, Watch: new VCardWatch(VCardWatchEvents.BolsterDiscarded, VCardSide.You));
        if ((m = BolsterBlocks.Match(sentence)).Success)
            return new HeadMatch(VCardTrigger.Watch, m.Groups["rest"].Value, Before: true, Watch: new VCardWatch(VCardWatchEvents.BolsterBlocks, VCardSide.You));

        // "Coastline: When your Opp. Locks a VT or Mascot, ...": the keyword gates the effect the head triggers.
        if ((m = GateThenHead.Match(sentence)).Success && EventHead5(m.Groups["head"].Value, world) is { Trigger: VCardTrigger.Watch } gated)
            return gated with { Rest = $"{m.Groups["gate"].Value}: {gated.Rest}" };
        return null;
    }

    private static readonly Regex WorldOpponentTargets = new(@"^The first time your Opp\. targets a VT you control during their turn,\s*(?<rest>.+)$", Options);

    private static readonly Regex MaxCritsPerTurn = new(@"^\(Max: (?<n>\d+) Crits per turn\)\.?$", Options);

    /// <summary>
    /// "(Max: 3 Crits per turn)" after a watched effect whose one coin is its Crit: the ability triggers at most that often in a
    /// turn. Taken off the body before it is read; the body and head unchanged otherwise.
    /// </summary>
    private static HeadMatch Limit5(List<string> body, HeadMatch head)
    {
        if (head.Watch is null || body.Count < 2 || MaxCritsPerTurn.Match(body[^1]) is not { Success: true } max)
            return head;
        body.RemoveAt(body.Count - 1);
        return head with { Watch = head.Watch with { MaxPerTurn = int.Parse(max.Groups["n"].Value) } };
    }

    // ------------------------------------------------------------------------------------------ World rules

    private static readonly Regex WorldTurnCap = new(
        @"^(?<gate>Low Tide|High Tide):\s*Players may only (?<what>Lock (?<n>\d+) cards?|evolve (?<n>\d+) VTs?) on (?:their|your) turn\.?$", Options);

    /// <summary>
    /// A World's standing rule for both players ("Low Tide: Players may only Lock 1 card on their turn."): a static line with its
    /// Tide gate the Lock and evolution checks read (VCardRules.Effects.Triggers5.cs); null for any other sentence.
    /// </summary>
    // Standing rules for both players: a World's, or a card's while it is on the board (4.4.1).
    private static readonly (Regex Sentence, string Fact, bool WorldOnly)[] BoardRules =
    [
        // On a World "Players may" reads "You may" (8.3.3.3, VCardEffectReader.Grammar).
        (new Regex(@"^(?:Players|You) may not Lock cards (?:they|you) control the turn they are played\.?$", Options), VCardStanding.NotLockedTurnPlayed, true),
        (new Regex(@"^Reinforcements do not count towards the Support Limit during a player's turn\.?$", Options), VCardStanding.ReinforcementsUncounted, true),
        (new Regex(@"^VT's that are Submerged cannot have Buffs applied to them\.?$", Options), VCardStanding.NoBuffsSubmerged, false),
        // The lead's reading (r1223): a standing rule while the card is out - the After Combat discard keeps 1 Coin of its controller.
        (new Regex(@"^Store 1 Coin for after combat\.?$", Options), VCardStanding.StoreCoin, false),
    ];

    /// <summary>"a VT adjacent to that VT" (8.3.5): a Backstage VTuber next to the event's VTuber, on its player's board.</summary>
    private static VCardTarget? ReadTriggers5Target(string text) =>
        Regex.IsMatch(text, @"^(?:a VT adjacent to that VT|an adjacent VT to the VT that evolved)$", Options)
            ? new VCardTarget(VCardSide.You, VCardPlace.SubjectAdjacent) : null;

    private static VCardLine? WorldRule5(string sentence, bool world)
    {
        if (BoardRules.FirstOrDefault(rule => rule.Sentence.IsMatch(sentence) && (world || !rule.WorldOnly)) is { Fact: { } rule })
            return new VCardLine(sentence, [], null, [new VCardInstruction(VCardInstructionKind.Standing, sentence, 1, Token: VCardStanding.Rule, Fact: rule)]);
        if (!world || WorldTurnCap.Match(sentence) is not { Success: true } cap)
            return null;
        var gate = cap.Groups["gate"].Value.StartsWith("Low", StringComparison.OrdinalIgnoreCase) ? VCardGateKind.LowTide : VCardGateKind.HighTide;
        var fact = cap.Groups["what"].Value.StartsWith("Lock", StringComparison.OrdinalIgnoreCase) ? VCardStanding.LockCap : VCardStanding.EvolveCap;
        return new VCardLine(sentence, [new VCardGate(gate)], null,
            [new VCardInstruction(VCardInstructionKind.Standing, sentence, int.Parse(cap.Groups["n"].Value), Token: VCardStanding.Rule, Fact: fact)]);
    }
}
