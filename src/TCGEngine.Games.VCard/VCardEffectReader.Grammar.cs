// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.RegularExpressions;

namespace TCGEngine.Games.VCard;

/// <summary>
/// Round 4 vocabulary of the reader: target phrases composed from parts, conditions over them, the World's
/// perspective (8.3.3.3) and the "X or Y" choice. Every part is still an explicit regular expression; a phrase with
/// one part this file does not know is not a target, and the card stays refused.
/// </summary>
public sealed partial class VCardEffectReader
{
    // ------------------------------------------------------------------------------------------ composed targets

    private const string StateWords = "Unlocked|Locked|evolved|Decayed|Submerged|Exalted|Blessed|Bolstered|Buffed|Fractured|Burned";

    private static readonly Regex ComposedTarget = new(
        @"^(?<quant>up to (?:\d+|two|three) |(?:all|each)(?: of)? |another |a different |(?:\d+|two|three|one)(?: of)? |a |an |any |target )?"
        + @"(?<own>your Opp's |Opp's |their |your )?"
        + $@"(?<pre>(?:(?:{StateWords}|adjacent|Backstage|Active|Fire|Water|Grass|Platinum|Electric|Divine|Chaos|PL(?:8|9|10)(?: or PL(?:8|9|10))?) )*)"
        + @"VT(?<plural>'s|s)?(?<post>(?: .+)?)$",
        Options);

    private static readonly (Regex Part, Action<Match, TargetParts> Apply)[] TargetPosts =
    [
        (new Regex(@"^ you control", Options), (_, parts) => parts.Owner(VCardSide.You)),
        (new Regex(@"^ your Opp\. controls", Options), (_, parts) => parts.Owner(VCardSide.Opponent)),
        (new Regex(@"^ on the board", Options), (_, parts) => parts.Owner(VCardSide.Any)),
        (new Regex(@"^ on your Backstage", Options), (_, parts) => { parts.Owner(VCardSide.You); parts.At(VCardPlace.Backstage); }),
        (new Regex(@"^ adjacent to this VT", Options), (_, parts) => parts.At(VCardPlace.Adjacent)),
        (new Regex(@"^ with Food", Options), (_, parts) => parts.States.Add(VCardVtState.Fed)),
        (new Regex(@"^ with a Buff", Options), (_, parts) => parts.States.Add(VCardVtState.Buffed)),
        (new Regex(@"^ (?:with no attached Allies|with no Allies attached|that do not have an attached Ally)", Options),
            (_, parts) => parts.AlliesMax = 0),
        (new Regex(@"^ with (?:at least (?<n>\d+|one) |an? )(?:attached All(?:y|ies)|All(?:y|ies)(?: attached)?)", Options),
            (match, parts) => parts.AlliesMin = match.Groups["n"].Success ? ToNumber(match.Groups["n"].Value) : 1),
        (new Regex(@"^ with at least (?<n>\d+) PL", Options), (match, parts) => parts.MinPower = int.Parse(match.Groups["n"].Value)),
        (new Regex($@"^ that (?:are|is) (?<state>{StateWords})", Options), (match, parts) => parts.States.Add(StateOf(match.Groups["state"].Value))),
        (new Regex(@"^ (?:that (?:are|is) )?affected by a status effect|^ that have status effects", Options), (_, parts) => parts.WithStatus = true),
        (new Regex($@"^ that (?:are|is) not (?<el>{ElementWord})", Options), (match, parts) => parts.NotElement = Capitalise(match.Groups["el"].Value)),
    ];

    /// <summary>The parts a composed target phrase is assembled from.</summary>
    private sealed class TargetParts
    {
        public VCardSide? Side { get; private set; }
        public VCardPlace Place { get; private set; } = VCardPlace.Any;
        public bool Conflict { get; private set; }
        public List<VCardVtState> States { get; } = [];
        public int? AlliesMin { get; set; }
        public int? AlliesMax { get; set; }
        public int? MinPower { get; set; }
        public bool WithStatus { get; set; }
        public string? NotElement { get; set; }

        public void Owner(VCardSide side)
        {
            if (Side is { } known && known != side)
                Conflict = true;
            Side = side;
        }

        public void At(VCardPlace place)
        {
            if (Place != VCardPlace.Any && Place != place)
                Conflict = true;
            Place = place;
        }
    }

    private static VCardVtState StateOf(string word) => word.ToLowerInvariant() switch
    {
        "unlocked" => VCardVtState.Unlocked,
        "locked" => VCardVtState.Locked,
        "evolved" => VCardVtState.Evolved,
        "decayed" => VCardVtState.Decayed,
        "submerged" => VCardVtState.Submerged,
        "exalted" => VCardVtState.Exalted,
        "blessed" => VCardVtState.Blessed,
        "bolstered" => VCardVtState.Bolstered,
        "buffed" => VCardVtState.Buffed,
        "fractured" => VCardVtState.Fractured,
        "burned" => VCardVtState.Burned,
        _ => throw new ArgumentOutOfRangeException(nameof(word), word, "Not a VTuber state."),
    };

    /// <summary>
    /// A target phrase assembled from parts when no fixed phrase of <see cref="TargetPhrases"/> names it: a quantifier
    /// ("all", "up to 2", "another", "each of"), an owner ("your Opp's", "your"), adjectives (a state such as "Unlocked"
    /// or "evolved", "adjacent", "Backstage", an Element, a level), "VT"/"VT's", then owners and conditions behind it
    /// ("you control", "on your Backstage", "with no attached Allies", "with at least 13 PL", "that are Fractured",
    /// "affected by a status effect"). Null when any part is unknown or two parts contradict each other.
    /// </summary>
    private static VCardTarget? ComposeTarget(string phrase)
    {
        var match = ComposedTarget.Match(phrase.Trim().TrimEnd('.').Trim());
        if (!match.Success)
            return null;

        var parts = new TargetParts();
        var plural = match.Groups["plural"].Success;
        var quant = match.Groups["quant"].Value.Trim().ToLowerInvariant();
        int count = 1;
        bool upTo = false, all = false, other = false;
        if (quant.StartsWith("up to ", StringComparison.Ordinal))
        {
            (count, upTo) = (ToNumber(quant[6..]), true);
        }
        else if (quant.StartsWith("all", StringComparison.Ordinal) || quant.StartsWith("each", StringComparison.Ordinal))
        {
            all = true;
        }
        else if (quant is "another" or "a different")
        {
            other = true;
        }
        else if (quant.Length > 0 && quant is not ("a" or "an" or "any" or "target"))
        {
            count = ToNumber(quant.Replace(" of", string.Empty).Trim());
        }
        else if (quant.Length == 0)
        {
            all = plural; // "Decayed VT's", "VT's you control": every one
        }

        switch (match.Groups["own"].Value.Trim().ToLowerInvariant())
        {
            case "your opp's" or "opp's" or "their":
                parts.Owner(VCardSide.Opponent);
                break;
            case "your":
                parts.Owner(VCardSide.You);
                break;
        }

        int? level = null;
        IReadOnlyList<int>? levels = null;
        string? element = null;
        foreach (Match token in Regex.Matches(match.Groups["pre"].Value, @"PL(?:8|9|10)(?: or PL(?:8|9|10))?|\S+", Options))
        {
            var word = token.Value;
            if (Regex.Match(word, @"^PL(?<a>8|9|10)(?: or PL(?<b>8|9|10))?$", Options) is { Success: true } pl)
            {
                if (pl.Groups["b"].Success)
                    levels = [int.Parse(pl.Groups["a"].Value), int.Parse(pl.Groups["b"].Value)];
                else
                    level = int.Parse(pl.Groups["a"].Value);
            }
            else if (word.Equals("adjacent", StringComparison.OrdinalIgnoreCase))
            {
                parts.At(VCardPlace.Adjacent);
            }
            else if (word.Equals("Backstage", StringComparison.OrdinalIgnoreCase))
            {
                parts.At(VCardPlace.Backstage);
            }
            else if (word.Equals("Active", StringComparison.OrdinalIgnoreCase))
            {
                parts.At(VCardPlace.Active);
            }
            else if (Regex.IsMatch(word, $"^{ElementWord}$", Options))
            {
                element = Capitalise(word);
            }
            else
            {
                parts.States.Add(StateOf(word));
            }
        }

        var post = match.Groups["post"].Value;
        while (post.Length > 0)
        {
            var advanced = false;
            foreach (var (regex, apply) in TargetPosts)
            {
                var part = regex.Match(post);
                if (!part.Success)
                    continue;
                apply(part, parts);
                post = post[part.Length..];
                advanced = true;
                break;
            }

            if (!advanced)
                return null;
        }

        if (parts.Conflict)
            return null;

        // An adjacent VTuber is one of the source's own Backstage neighbours (8.3.5); the fixed phrases say the same.
        var side = parts.Side ?? (parts.Place == VCardPlace.Adjacent ? VCardSide.You : VCardSide.Any);
        if (parts.Place == VCardPlace.Adjacent && side != VCardSide.You)
            return null;

        return new VCardTarget(side, parts.Place, count, upTo, all, other, level, levels, element, parts.NotElement,
            WithStatus: parts.WithStatus,
            States: parts.States.Count > 0 ? parts.States.Distinct().ToList() : null,
            AlliesMin: parts.AlliesMin, AlliesMax: parts.AlliesMax, MinPower: parts.MinPower);
    }

    // ------------------------------------------------------------------------------------------ composed conditions

    private static readonly Regex ControlsCondition = new(
        @"^(?<who>you|your Opp\.) (?:control|controls|has|have) (?<n>at least (?:\d+|two|three) |(?:\d+|two|three) or more |(?:\d+|two|three) |a |an )(?<rest>.+)$",
        Options);

    private static readonly Regex IsCondition = new(
        $@"^(?<subject>your Opp's Active VT|your Active VT|that VT|this VT) is (?:(?<state>{StateWords})|a PL(?<level>8|9|10) VT)$",
        Options);

    /// <summary>
    /// Conditions over the board built from a composed target: "you control a VT that is Buffed", "your Opp. controls
    /// at least 2 Decayed VT's", "your Opp. has a Submerged VT", "your Opp's Active VT is Decayed", "that VT is a PL9
    /// VT", plus the Points and play-count conditions of round 4. Null when not in the vocabulary.
    /// </summary>
    private static VCardCondition? ComposeCondition(string phrase)
    {
        var text = phrase.Trim();
        if (ReadChoices5Condition(text) is { } choices5) // [choices5] before the composed "you control ..." it would shadow
            return choices5;

        if (ControlsCondition.Match(text) is { Success: true } controls)
        {
            var amount = controls.Groups["n"].Value.Trim().ToLowerInvariant() switch
            {
                "a" or "an" => 1,
                var words => ToNumber(Regex.Replace(words, @"^at least |\s*or more$", string.Empty)),
            };
            var target = ComposeTarget((amount == 1 ? "a " : $"{amount} ") + controls.Groups["rest"].Value);
            if (target is null || target.Place == VCardPlace.Adjacent || target.Other)
                return null;
            var side = controls.Groups["who"].Value.Equals("you", StringComparison.OrdinalIgnoreCase) ? VCardSide.You : VCardSide.Opponent;
            if (target.Side != VCardSide.Any && target.Side != side)
                return null;
            return new VCardCondition(VCardConditionKind.Exists, amount, Target: target with { Side = side, Count = 1, All = true });
        }

        if (IsCondition.Match(text) is { Success: true } state)
        {
            var subject = state.Groups["subject"].Value.ToLowerInvariant();
            var target = subject switch
            {
                "your opp's active vt" => new VCardTarget(VCardSide.Opponent, VCardPlace.Active, All: true),
                "your active vt" => new VCardTarget(VCardSide.You, VCardPlace.Active, All: true),
                "that vt" => new VCardTarget(VCardSide.Any, VCardPlace.Subject, All: true),
                _ => new VCardTarget(VCardSide.You, VCardPlace.This, All: true),
            };
            target = state.Groups["state"].Success
                ? target with { States = [StateOf(state.Groups["state"].Value)] }
                : target with { Level = int.Parse(state.Groups["level"].Value) };
            return new VCardCondition(VCardConditionKind.Exists, 1, Target: target);
        }

        if (Regex.Match(text, @"^you have (?<n>\d+) or less Points$", Options) is { Success: true } points)
            return new VCardCondition(VCardConditionKind.PointsAtMost, int.Parse(points.Groups["n"].Value));

        if (Regex.Match(text, @"^you did not play (?<n>\d+|two) (?<k>Supports|Boosts|Allies|Mascots|VT's) this turn$", Options) is { Success: true } fewer)
        {
            var played = PlayedCondition(fewer.Groups["k"].Value switch
            {
                var word when word.Equals("Allies", StringComparison.OrdinalIgnoreCase) => "Ally",
                var word when word.Equals("VT's", StringComparison.OrdinalIgnoreCase) => "VT",
                var word => word.TrimEnd('s'),
            });
            return played with { Kind = VCardConditionKind.PlayedKindFewerThan, Amount = ToNumber(fewer.Groups["n"].Value) };
        }

        foreach (var (regex, build) in HistoryConditions)
        {
            var match = regex.Match(text);
            if (match.Success)
                return build(match);
        }

        if (PowerCondition.Match(text) is { Success: true } power)
        {
            var target = power.Groups["subject"].Value.ToLowerInvariant() switch
            {
                "that vt" => new VCardTarget(VCardSide.Any, VCardPlace.Subject, All: true),
                "your active vt" => new VCardTarget(VCardSide.You, VCardPlace.Active, All: true),
                "your opp's active vt" => new VCardTarget(VCardSide.Opponent, VCardPlace.Active, All: true),
                _ => new VCardTarget(VCardSide.You, VCardPlace.This, All: true),
            };
            target = power.Groups["min"].Success
                ? target with { MinPower = int.Parse(power.Groups["min"].Value) }
                : target with { MaxPower = int.Parse(power.Groups["less"].Value) - 1 };
            return new VCardCondition(VCardConditionKind.Exists, 1, Target: target);
        }

        return null;
    }

    private static readonly Regex PowerCondition = new(
        @"^(?<subject>that VT|this VT|the attached VT|your Active VT|your Opp's Active VT) has (?:at least (?<min>\d+)|less than (?<less>\d+)) PL$",
        Options);

    /// <summary>The keywords whose triggering the engine writes into the turn history: the gates a line runs behind.</summary>
    private const string TriggerWords = "Chain|Fuel|Jolt|Negative|Positive|Invoke|Circuit|Coastline|Calamity|Greed";

    /// <summary>
    /// Conditions over this turn's and the last turn's history, the hands, Coins, Burns, the Active World's Element,
    /// Pairing and the Active VTubers' levels (round 4).
    /// </summary>
    private static readonly (Regex Phrase, Func<Match, VCardCondition> Build)[] HistoryConditions =
    [
        (new Regex($@"^you (?:have )?triggered (?:a |an )?(?<kw>{TriggerWords})(?: effect)? this turn$", Options),
            m => new VCardCondition(VCardConditionKind.DidThisTurn, 1, TriggerKey(m.Groups["kw"].Value))),
        (new Regex(@"^you Generated this turn$", Options), _ => new VCardCondition(VCardConditionKind.DidThisTurn, 1, "generate")),
        (new Regex(@"^you (?:applied a Buff|Buffed a VT you control) this turn$", Options),
            _ => new VCardCondition(VCardConditionKind.DidThisTurn, 1, "buff")),
        (new Regex(@"^you Buffed (?<n>\d+|two) or more VT's this turn$", Options),
            m => new VCardCondition(VCardConditionKind.DidThisTurn, ToNumber(m.Groups["n"].Value), "buffed:")),
        (new Regex(@"^you removed a status effect this turn$", Options), _ => new VCardCondition(VCardConditionKind.DidThisTurn, 1, "removed-status")),
        // [cards3] Goro: "If you applied a status effect this turn"; Giwi: "If a Backstage VT you control Corrupted your Mascot this turn".
        (new Regex(@"^you applied a status effect this turn$", Options),
            _ => new VCardCondition(VCardConditionKind.DidThisTurn, 1, VCardRules.StatusAppliedFact)),
        (new Regex(@"^a Backstage VT you control Corrupted your Mascot this turn$", Options),
            _ => new VCardCondition(VCardConditionKind.DidThisTurn, 1, VCardRules.CorruptedFromBackstageFact)),
        (new Regex(@"^you Locked (?<n>\d+|two) or more VT's this turn$", Options),
            m => new VCardCondition(VCardConditionKind.DidThisTurn, ToNumber(m.Groups["n"].Value), "locked-vt:")),
        (new Regex(@"^you evolved your Active VT this turn$", Options), _ => new VCardCondition(VCardConditionKind.DidThisTurn, 1, "evolved-active")),
        (new Regex(@"^you played (?:2|two) Supports of the same subtype this turn$", Options),
            _ => new VCardCondition(VCardConditionKind.SameSubtypeSupportsThisTurn, 2)),
        (new Regex(@"^this is the first Support you played this turn$", Options),
            _ => new VCardCondition(VCardConditionKind.FirstOfKindThisTurn, CardKind: VCardCardKind.Support)),
        (new Regex(@"^your Opp\. evolved a VT(?: to a PL(?<l>9|10) VT)? last turn$", Options),
            m => new VCardCondition(VCardConditionKind.OpponentDidLastTurn, 1, m.Groups["l"].Success ? "evolved:" + m.Groups["l"].Value : "evolved")),
        (new Regex(@"^your Opp\. Locked an Ally or Mascot last turn$", Options),
            _ => new VCardCondition(VCardConditionKind.OpponentDidLastTurn, 1, "locked-ally-or-mascot")),
        (new Regex(@"^your Opp\. has (?<n>\d+) or less cards in their hand$", Options),
            m => new VCardCondition(VCardConditionKind.OpponentHandAtMost, int.Parse(m.Groups["n"].Value))),
        (new Regex(@"^your Opp\. has more than (?<n>\d+) cards in their hand$", Options),
            m => new VCardCondition(VCardConditionKind.OpponentHandAtLeast, int.Parse(m.Groups["n"].Value) + 1)),
        (new Regex(@"^you have at least (?<n>\d+) Coins$", Options), m => new VCardCondition(VCardConditionKind.CoinsAtLeast, int.Parse(m.Groups["n"].Value))),
        (new Regex(@"^(?:your )?Opp\. has a Burn$", Options), _ => new VCardCondition(VCardConditionKind.OpponentBurnsAtLeast, 1)),
        (new Regex(@"^your Active VT and the Active World are the same element$", Options), _ => new VCardCondition(VCardConditionKind.ActiveMatchesWorld)),
        (new Regex(@"^(?:it|this VT) matches the element of the Active World$|^this VT is the same element as the Active World$", Options),
            _ => new VCardCondition(VCardConditionKind.ThisMatchesWorld)),
        (new Regex(@"^this Mascot is Paired$", Options), _ => new VCardCondition(VCardConditionKind.MascotPaired)),
        (new Regex(@"^your Mascot is Paired with your Active VT$", Options), _ => new VCardCondition(VCardConditionKind.MascotPairedWithActive)),
        (new Regex(@"^your Opp's Active VT is Paired$", Options), _ => new VCardCondition(VCardConditionKind.OpponentActivePaired)),
        (new Regex(@"^this affected (?:at least )?(?<n>\d+)(?: or more)? VT(?:'s|s)?$", Options),
            m => new VCardCondition(VCardConditionKind.AffectedAtLeast, int.Parse(m.Groups["n"].Value))),
        (new Regex(@"^your Opp's Active VT's PL is higher than your Active VT's PL$", Options), _ => new VCardCondition(VCardConditionKind.OpponentActiveHigher)),
        (new Regex(@"^the combined PL of you and your Opp's Active VT's is at least (?<n>\d+) PL$", Options),
            m => new VCardCondition(VCardConditionKind.CombinedActivesAtLeast, int.Parse(m.Groups["n"].Value))),
        (new Regex(@"^you control more attached Allies than your Opp\.?$", Options), _ => new VCardCondition(VCardConditionKind.MoreAlliesThanOpponent)),
        (new Regex(@"^a VT is Backstage with at least (?<n>\d+) PL$", Options),
            m => new VCardCondition(VCardConditionKind.Exists, 1,
                Target: new VCardTarget(VCardSide.Any, VCardPlace.Backstage, All: true, MinPower: int.Parse(m.Groups["n"].Value)))),
        (new Regex(@"^this Mascot is the same element as the Active World$", Options), _ => new VCardCondition(VCardConditionKind.SourceMatchesWorld)),
        (new Regex(@"^the Active World was not played this turn$", Options), _ => new VCardCondition(VCardConditionKind.WorldNotPlayedThisTurn)),
        (new Regex(@"^the Active World was played by your Opp\.?$", Options), _ => new VCardCondition(VCardConditionKind.WorldPlayedByOpponent)),
        (new Regex(@"^you played the Active World$", Options), _ => new VCardCondition(VCardConditionKind.WorldPlayedByYou)),
        (new Regex(@"^you discarded more than (?<n>\d+) cards with Greed this turn$", Options),
            m => new VCardCondition(VCardConditionKind.DidThisTurn, int.Parse(m.Groups["n"].Value) + 1, "greed-discarded")),
    ];

    /// <summary>The turn-history key the engine writes when a keyword's effect triggers ("trigger:Chain").</summary>
    public static string TriggerKey(string keyword) => "trigger:" + Capitalise(keyword);

    // ------------------------------------------------------------------------------------------ Worlds (8.3.3.3)

    /// <summary>
    /// A World's text speaks of "a player", "that player", "they" and "their Opp."; on a World "you" is the Active
    /// Player (8.3.3.3), and every event a World names in those words happens to the player whose turn or phase it is.
    /// So the sentence is read in the words the rest of the vocabulary knows: "that player discards" is "discard",
    /// "they control" is "you control", "their Opp." is "your Opp.". "their" alone becomes "your" only in a sentence
    /// that does not also name the opponent, where it could be the opponent's.
    /// </summary>
    private static string WorldPerspective(string sentence)
    {
        var period = sentence.EndsWith('.') && !sentence.EndsWith("Opp.", StringComparison.Ordinal);
        var text = period ? sentence[..^1] : sentence;
        (string Pattern, string Replacement)[] heads =
        [
            (@"^At the start of (?:a|each) player's turn,", "At the start of your turn,"),
            (@"^At the start of each turn,", "At the start of your turn,"),
            (@"^At the end of (?:a|each|that) player's turn,", "At the end of your turn,"),
            (@"^After combat, players with (?<n>\d+) or less Points may ", "After combat, if you have ${n} or less Points, you may "),
            (@"^After combat, (?:players|each player) may ", "After combat, you may "),
            (@"^After combat, players ", "After combat, "),
            (@"^Players may (?<rest>.+) at the end of their turn$", "At the end of your turn, you may ${rest}"),
            (@"^Players may ", "You may "),
            (@"^You may then (?=spend )", "You may "), // [v1] "then" only orders it after the sentence before
        ];
        foreach (var (pattern, replacement) in heads)
            text = Regex.Replace(text, pattern, replacement, Options);

        // [v1] "their Opp. may move a VT they control": that "they" is the opponent, not the World's "you" (the lead's reading, r1223).
        const string OpponentControls = "\u0001";
        text = Regex.Replace(text, @"\b(?<opp>(?:their|your) Opp\.)(?<mid>[^,.]*?)\bthey control\b", "${opp}${mid}" + OpponentControls, Options);

        (string Pattern, string Replacement)[] words =
        [
            (@"\bthat player's\b", "your"),
            (@"\b(?:that player|they) (?<verb>discard|draw|target)s\b", "${verb}"),
            (@"\b(?:that player|they) Crits\b", "Crit"),
            (@"\b(?:that player|they) (?:has|have)\b", "you have"),
            (@"\b(?:that player|they) controls?\b", "you control"),
            (@"\bthey (?<verb>may|can|did)\b", "you ${verb}"),
            (@"\bIf they do\b", "If you do"),
            (@"\band (?<verb>discard|draw)s\b", "and ${verb}"),
            (@"\btheir Opp\.", "your Opp."),
        ];
        foreach (var (pattern, replacement) in words)
            text = Regex.Replace(text, pattern, replacement, Options);
        text = text.Replace(OpponentControls, "they control", StringComparison.Ordinal); // [v1]

        if (!text.Contains("Opp", StringComparison.OrdinalIgnoreCase))
            text = Regex.Replace(text, @"\btheir (?<what>hand|Active VT|deck|turn|discard pile)\b", "your ${what}", Options);
        return period ? text + "." : text;
    }

    // ------------------------------------------------------------------------------------------ round 4 instructions

    private static readonly Regex DiscardDownTo = new(@"^discard down to (?<n>\d+) cards$", Options);
    private static readonly Regex TheyDiscardDownTo = new(@"^they discard (?:back )?down to (?<n>\d+)(?: cards)?$", Options);
    private static readonly Regex TheyChooseOneToDiscard = new(@"^they choose one to discard$", Options);
    private static readonly Regex OpponentDiscardsFiltered = new(@"^your Opp\. discards (?:a|an|one|1) (?<filter>[A-Za-z]+) from their hand$", Options);
    private static readonly Regex RemoveAllTokens = new(@"^remove all (?<token>Decay|Exalt|Submerge|Food|Bless|Bolster)$", Options);
    private static readonly Regex YouDraw = new($@"^you draw {Number} cards?$", Options);
    private static readonly Regex Revive = new(@"^Revive (?<target>.+)$", Options);
    private static readonly Regex TriggerOn = new(@"^trigger (?<kw>Jolt|Chain|Positive|Negative) on (?<target>.+)$", Options);
    private static readonly Regex TriggerActive = new(@"^trigger your Active VT's (?<kw>Positive|Negative) effect$", Options);
    private static readonly Regex TriggerOfA = new(@"^trigger the (?<kw>Positive|Negative) effect of a (?<has>Positive|Negative) VT$", Options);
    private static readonly Regex ShuffleFromDiscard = new(
        @"^(?:Shuffle (?:a|an|1|one) (?<filter>[A-Za-z]+) from your discard pile into your deck|search your discard pile for (?:a|an) (?<filter>[A-Za-z]+) and shuffle it into your deck)$",
        Options);
    private static readonly Regex GenerateMore = new(@"^Generate\s*\((?<n>\d+)\) more$", Options);
    private static readonly Regex DiscardFilteredFromHand = new(@"^discard (?:a|an|one|1) (?<filter>[A-Za-z]+) from your hand$", Options);
    private static readonly Regex OpponentDiscardsMascot = new(@"^your Opp\. discards their Mascot$", Options);
    private static readonly Regex DiscardAttachedAlly = new(
        @"^(?:discard an Ally attached to (?:one of your Opp's VT|an Opp's VT)|choose one Ally to discard from an Opp's VT)$", Options);

    /// <summary>The instructions of round 4 that have one shape each; null when the clause is none of them.</summary>
    private static VCardInstruction? ReadRound4Instruction(string text)
    {
        Match match;
        if ((match = DiscardDownTo.Match(text)).Success)
            return new VCardInstruction(VCardInstructionKind.DiscardDownTo, text, int.Parse(match.Groups["n"].Value));

        // After "If your Opp. has more than 7 cards in their hand," - "they" is the opponent.
        if ((match = TheyDiscardDownTo.Match(text)).Success)
            return new VCardInstruction(VCardInstructionKind.DiscardDownTo, text, int.Parse(match.Groups["n"].Value), Side: VCardSide.Opponent);
        if (TheyChooseOneToDiscard.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.DiscardFromHand, text, 1, Side: VCardSide.Opponent);
        if ((match = OpponentDiscardsFiltered.Match(text)).Success && !match.Groups["filter"].Value.Equals("card", StringComparison.OrdinalIgnoreCase))
        {
            var filter = ReadFilter(match.Groups["filter"].Value);
            return filter is null ? null : new VCardInstruction(VCardInstructionKind.DiscardFromHand, text, 1, Side: VCardSide.Opponent, Filter: filter);
        }

        if ((match = RemoveAllTokens.Match(text)).Success)
        {
            var token = match.Groups["token"].Value.ToLowerInvariant() switch
            {
                "decay" => VCardTokens.Decay,
                "exalt" => VCardTokens.Exalt,
                "submerge" => VCardTokens.Submerge,
                "food" => VCardTokens.Food,
                "bless" => VCardTokens.Bless,
                _ => VCardTokens.Bolster,
            };
            return new VCardInstruction(VCardInstructionKind.RemoveAllTokens, text, Token: token);
        }

        if ((match = TriggerOn.Match(text)).Success && ReadTarget(match.Groups["target"].Value) is { Side: VCardSide.You, All: false } onTarget)
            return new VCardInstruction(VCardInstructionKind.TriggerKeyword, text, 1, onTarget, Token: Capitalise(match.Groups["kw"].Value));
        if ((match = TriggerActive.Match(text)).Success)
            return new VCardInstruction(VCardInstructionKind.TriggerKeyword, text, 1, new VCardTarget(VCardSide.You, VCardPlace.Active),
                Token: Capitalise(match.Groups["kw"].Value));
        if ((match = TriggerOfA.Match(text)).Success)
            return new VCardInstruction(VCardInstructionKind.TriggerKeyword, text, 1,
                new VCardTarget(VCardSide.You, VCardPlace.Any, Keyword: Capitalise(match.Groups["has"].Value)), Token: Capitalise(match.Groups["kw"].Value));

        if ((match = Revive.Match(text)).Success && ReadTarget(match.Groups["target"].Value) is { } revived
            && revived.Place is VCardPlace.This or VCardPlace.Backstage or VCardPlace.Any && !revived.All)
            return new VCardInstruction(VCardInstructionKind.Revive, text, 1, revived);

        if ((match = ShuffleFromDiscard.Match(text)).Success)
        {
            var filter = ReadFilter(match.Groups["filter"].Value);
            return filter is null ? null : new VCardInstruction(VCardInstructionKind.ShuffleFromDiscard, text, 1, Filter: filter);
        }

        // "you draw 2 cards" is "draw 2 cards"; "Generate(1) more" after a Generate(1) is one more Generate(1).
        if ((match = YouDraw.Match(text)).Success)
            return new VCardInstruction(VCardInstructionKind.Draw, text, ToNumber(match.Groups["n"].Value));
        if ((match = GenerateMore.Match(text)).Success)
            return new VCardInstruction(VCardInstructionKind.Generate, text, int.Parse(match.Groups["n"].Value));

        if ((match = DiscardFilteredFromHand.Match(text)).Success && !match.Groups["filter"].Value.Equals("card", StringComparison.OrdinalIgnoreCase))
        {
            var filter = ReadFilter(match.Groups["filter"].Value);
            return filter is null ? null : new VCardInstruction(VCardInstructionKind.DiscardFromHand, text, 1, Filter: filter);
        }

        if (OpponentDiscardsMascot.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.DiscardMascot, text, Side: VCardSide.Opponent);

        if (DiscardAttachedAlly.IsMatch(text))
            return new VCardInstruction(VCardInstructionKind.DiscardAttachedAlly, text, 1, Side: VCardSide.Opponent);

        return ReadCards3Instruction(text); // [cards3] VCardEffectReader.Cards3.cs
    }

    /// <summary>
    /// Clauses that print two instructions with one verb ("discard your Mascot and 1 card from your hand"): read as
    /// both, chained (4.5.2.2). Null when the clause is not one of them.
    /// </summary>
    private static IReadOnlyList<VCardInstruction>? ReadCompound(string text)
    {
        // "+1 PL to this and a Backstage VT", "+1 PL to your Active VT and a Backstage VT": one amount, two targets.
        if (Regex.Match(text, @"^(?<amount>[+-]\d+ PL) to (?<a>this|this VT|your Active VT) and (?<b>a Backstage VT(?: you control)?)$", Options)
                is { Success: true } two
            && ReadInstruction($"{two.Groups["amount"].Value} to {(two.Groups["a"].Value.Equals("this", StringComparison.OrdinalIgnoreCase) ? "this VT" : two.Groups["a"].Value)}") is { } first
            && ReadInstruction($"{two.Groups["amount"].Value} to {two.Groups["b"].Value}") is { } second)
            // "this and a Backstage VT": the second is another VTuber than this one.
            return [first with { Text = text }, second with { Text = text, Target = second.Target! with { Other = first.Target!.Place == VCardPlace.This } }];

        // "Discard a card from your hand and the top of your deck."
        if (Regex.IsMatch(text, @"^discard (?:a|1|one) card from your hand and the top of your deck$", Options))
        {
            return
            [
                new VCardInstruction(VCardInstructionKind.DiscardFromHand, text, 1),
                new VCardInstruction(VCardInstructionKind.Mill, text, 1),
            ];
        }

        // "Discard this Mascot and 1 Mascot from your hand."
        if (Regex.IsMatch(text, @"^discard this Mascot and (?:a|1|one) Mascot from your hand$", Options))
        {
            return
            [
                new VCardInstruction(VCardInstructionKind.DiscardMascot, text),
                new VCardInstruction(VCardInstructionKind.DiscardFromHand, text, 1, Filter: new VCardCardFilter([VCardCardKind.Mascot])),
            ];
        }

        // "you and your Opp. discard 1 card from your hands": each player discards one of their choice, you first.
        if (Regex.IsMatch(text, @"^you and your Opp\. discard (?:a|1|one) card from your hands$", Options))
        {
            return
            [
                new VCardInstruction(VCardInstructionKind.DiscardFromHand, text, 1),
                new VCardInstruction(VCardInstructionKind.DiscardFromHand, text, 1, Side: VCardSide.Opponent),
            ];
        }

        if (Regex.Match(text, $@"^discard your Mascot and {Number} cards? from your hand$", Options) is { Success: true } mascotAndHand)
        {
            return
            [
                new VCardInstruction(VCardInstructionKind.DiscardMascot, "discard your Mascot"),
                new VCardInstruction(VCardInstructionKind.DiscardFromHand, text, ToNumber(mascotAndHand.Groups["n"].Value)),
            ];
        }

        return ReadCards3Compound(text) ?? ReadChoices5Compound(text); // [cards3] the cancelling costs; [choices5]
    }

    /// <summary>
    /// "X or Y" where both halves are instructions ("draw 1 card or +1 PL to a Backstage VT you control", "Burn any VT
    /// spot or draw 1 card"): the resolving player chooses one. Tried only after the whole clause failed to read, at
    /// each " or " from the left, so an "or" inside a phrase ("a PL9 or PL10 VT") is never split when the phrase reads.
    /// </summary>
    /// <summary>
    /// "Choose one: A, OR B" and "Choose one: A, B, or C": the resolving player picks one alternative; each alternative
    /// is read whole like a sentence body (its own "and" chain), and the card is refused unless every one reads.
    /// </summary>
    private static IReadOnlyList<VCardInstruction>? ReadChooseOne(string body, string sentence)
    {
        var list = Regex.Match(body, @"^Choose one:\s*(?<list>.+)$", Options);
        if (!list.Success)
            return null;

        var alternatives = new List<IReadOnlyList<VCardInstruction>>();
        foreach (var part in Regex.Split(list.Groups["list"].Value.Trim().TrimEnd('.'), @",\s*", Options))
        {
            var text = Regex.Replace(part.Trim(), @"^or\s+", "", Options);
            if (text.Length == 0)
                continue;
            try
            {
                alternatives.Add(ReadSteps(text, sentence));
            }
            catch (Refused)
            {
                throw new Refused(VCardRefusal.UnreadSentence, sentence, null);
            }
        }

        if (alternatives.Count < 2 || alternatives.Any(steps => steps.Any(step => step.Optional || step.Kind == VCardInstructionKind.Choice)))
            throw new Refused(VCardRefusal.UnreadSentence, sentence, null);
        return [new VCardInstruction(VCardInstructionKind.Choice, body, Chooser: VCardSide.You, Alternatives: alternatives)];
    }

    private static VCardInstruction? ReadOwnChoice(string text)
    {
        foreach (Match or in Regex.Matches(text, @"\s+or\s+", Options))
        {
            var left = text[..or.Index].Trim().TrimEnd(',');
            var right = text[(or.Index + or.Length)..].Trim();
            if (ReadInstruction(left) is { } a && ReadInstruction(right) is { } b
                && a.Kind != VCardInstructionKind.Choice && b.Kind != VCardInstructionKind.Choice)
                return new VCardInstruction(VCardInstructionKind.Choice, text, Chooser: VCardSide.You, Alternatives: [[a], [b]]);
        }

        return null;
    }
}
