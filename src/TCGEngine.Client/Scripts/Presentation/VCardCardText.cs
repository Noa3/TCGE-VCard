// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// What a VCard card's printed effect says to a reader: the text in their language, the keywords in it explained, and the
/// two words a held card shows about it.
/// </summary>
/// <remarks>
/// <para>
/// <b>Read for display only.</b> The rules read the printed English text (<c>VCardEffectReader</c>) and never anything
/// from here; a translation cannot change what a card does. A text without a translation is shown as printed.
/// </para>
/// <para>
/// <b>Keyed by the printed text.</b> <c>Localization/vcard-effects.json</c> names each effect by its English words, so a
/// card whose text is corrected shows the new print until it is translated again, never an old meaning. The keywords stay
/// in English in every language because they are what the player sees on the card. Godot-free: linked into the managed tests.
/// </para>
/// </remarks>
public static partial class VCardCardText
{
    private const string Resource = "TCGEngine.Client.VCardEffects.json";

    private static readonly Lazy<IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> Effects = new(Load);

    private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource)
            ?? throw new InvalidOperationException("Missing " + Resource);
        return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(stream)!
            .ToDictionary(entry => entry.Key, entry => (IReadOnlyDictionary<string, string>)entry.Value, StringComparer.Ordinal);
    }

    /// <summary>The printed texts this client knows as effects; every other printed text is a quote or a joke.</summary>
    public static IReadOnlyCollection<string> KnownEffects => Effects.Value.Keys.ToArray();

    /// <summary>True when the printed text is an effect. Most cards print one line of flavour instead.</summary>
    public static bool IsEffect(string? printed) => printed is not null && Effects.Value.ContainsKey(printed);

    /// <summary>The effect in the reader's language, or the text as printed.</summary>
    public static string Read(string? printed, string locale) =>
        printed is null ? "" : Effects.Value.TryGetValue(printed, out var known) && known.TryGetValue(locale, out var text) ? text : printed;

    /// <summary>The effect to read with its keywords explained; a card that only prints a quote says that it has none.</summary>
    public static string Words(string? printed, string locale, Func<string, object[], string> text)
    {
        if (string.IsNullOrWhiteSpace(printed)) return text("match.vcard.no_effect", []);
        if (!IsEffect(printed)) return text("match.vcard.no_effect", []) + "\n" + printed;
        var explained = Explain(printed, text);
        return Read(printed, locale) + (explained.Count > 0 ? "\n\n" + string.Join("\n", explained) : "");
    }

    // ------------------------------------------------------------------ keywords

    /// <summary>The printed keywords and the catalogue key that explains each.</summary>
    private static readonly (Regex Printed, string Key)[] Keywords =
    [
        (Word("Low Tide"), "match.vcard.keyword.low_tide"), (Word("High Tide"), "match.vcard.keyword.high_tide"),
        (Word("Crits?"), "match.vcard.keyword.crit"), (Word("Invoke"), "match.vcard.keyword.invoke"),
        (Word("Generate"), "match.vcard.keyword.generate"), (Word("Jolt"), "match.vcard.keyword.jolt"),
        (Word("Aftershock"), "match.vcard.keyword.aftershock"), (Word("Ash"), "match.vcard.keyword.ash"),
        (Word("Blooms?"), "match.vcard.keyword.bloom"), (Word("Calamity"), "match.vcard.keyword.calamity"),
        (Word("Chain"), "match.vcard.keyword.chain"), (Word("Circuit"), "match.vcard.keyword.circuit"),
        (Word("Coastline"), "match.vcard.keyword.coastline"), (Word("Coin Pile"), "match.vcard.keyword.coin_pile"),
        (Word("Erupt"), "match.vcard.keyword.erupt"), (Word("Fuel"), "match.vcard.keyword.fuel"),
        (Word("Greed"), "match.vcard.keyword.greed"), (Word("Grow"), "match.vcard.keyword.grow"),
        (Word("Havoc"), "match.vcard.keyword.havoc"), (Word("Positive"), "match.vcard.keyword.positive"),
        (Word("Negative"), "match.vcard.keyword.negative"), (Word("Surge"), "match.vcard.keyword.surge"),
        (Word("Undertow"), "match.vcard.keyword.undertow"), (Word("Unity"), "match.vcard.keyword.unity"),
        (Word("Bolster(?:ed)?"), "match.vcard.keyword.bolster"), (Word("Bless(?:ed)?"), "match.vcard.keyword.bless"),
        (Word("Burn(?:ed|ing)?"), "match.vcard.keyword.burn"), (Word("Decay"), "match.vcard.keyword.decay"),
        (Word("Exalt(?:ed)?"), "match.vcard.keyword.exalt"), (Word("Fractured?"), "match.vcard.keyword.fracture"),
        (Word("Feed|Food"), "match.vcard.keyword.food"), (Word("Submerged?"), "match.vcard.keyword.submerge"),
        (Word("Revived?"), "match.vcard.keyword.revive"), (Word("Corrupt(?:ed)?"), "match.vcard.keyword.corrupt"),
    ];

    private static Regex Word(string printed) => new(@"\b(?:" + printed + @")\b", RegexOptions.CultureInvariant);

    /// <summary>Every key that explains a keyword, for the check that each language has them.</summary>
    public static IReadOnlyList<string> KeywordKeys { get; } = Keywords.Select(keyword => keyword.Key).ToArray();

    /// <summary>The explanations of the keywords an effect prints, in the order they stand on the card.</summary>
    public static IReadOnlyList<string> Explain(string? printed, Func<string, object[], string> text) => !IsEffect(printed) ? []
        : Keywords.Select(keyword => (keyword.Key, Match: keyword.Printed.Match(printed!))).Where(found => found.Match.Success)
            .OrderBy(found => found.Match.Index).Select(found => text(found.Key, [])).ToArray();

    // ------------------------------------------------------------------ the held card

    /// <summary>Good for the player who plays it, aimed at the opponent, or neither.</summary>
    public enum HintTone { Gain, Attack, Neutral }

    /// <summary>One small label on a held card: "+1 PL", "Draw 2", "Burn".</summary>
    public sealed record Hint(string Text, HintTone Tone);

    /// <summary>Labels a held card has room for.</summary>
    public const int MaxHints = 2;

    [GeneratedRegex(@"(?<sign>[+\-\u2212\u2013])\s?(?<n>\d+|X) PL(?: to (?<whom>[^.,;:]*))?", RegexOptions.CultureInvariant)]
    private static partial Regex PowerLevel();

    [GeneratedRegex(@"(?<foe>Opp\.? )?\b[Dd]raws? (?:up to )?(?<n>\d+|X|an?|one|two)(?: (?:additional )?cards?\b|\.)", RegexOptions.CultureInvariant)]
    private static partial Regex Draw();

    [GeneratedRegex(@"\bGenerate\s?\((?<n>\d+)\)", RegexOptions.CultureInvariant)]
    private static partial Regex Mana();

    private static readonly (Regex Printed, string Key, HintTone Tone)[] Deeds =
    [
        (new(@"\b[Ss]earch(?:es)? (?:your|their) (?:deck|discard pile)", RegexOptions.CultureInvariant), "match.vcard.hint.search", HintTone.Gain),
        (new(@"\b[Cc]ancel", RegexOptions.CultureInvariant), "match.vcard.hint.cancel", HintTone.Attack),
        (new(@"\b[Dd]iscard[^.]*\bOpp's (?:hand|deck)|\bOpp\. (?:must )?discards?\b", RegexOptions.CultureInvariant), "match.vcard.hint.foe_discards", HintTone.Attack),
        (new(@"\b(?:[Mm]ove|[Rr]eturn)\b[^.]*\bOpp's\b[^.]*\bto (?:their|the)\b", RegexOptions.CultureInvariant), "match.vcard.hint.remove", HintTone.Attack),
        (new(@"\belemental advantage\b", RegexOptions.CultureInvariant), "match.vcard.hint.element", HintTone.Gain),
        (new(@"\b[Ss]wap", RegexOptions.CultureInvariant), "match.vcard.hint.swap", HintTone.Neutral),
        (new(@"\b[Mm]ove\b", RegexOptions.CultureInvariant), "match.vcard.hint.move", HintTone.Neutral),
        (new(@"\b(?:to (?:your|their|its owner's) hand|[Rr]eturn)\b", RegexOptions.CultureInvariant), "match.vcard.hint.take_back", HintTone.Neutral),
        (new(@"\b[Rr]eveal|\b[Ll]ook at", RegexOptions.CultureInvariant), "match.vcard.hint.reveal", HintTone.Neutral),
        (new(@"\bevol(?:ve|ution)", RegexOptions.CultureInvariant), "match.vcard.hint.evolve", HintTone.Gain),
        (new(@"\b(?:cannot|can't|may not|only play|do not trigger|to fail)\b", RegexOptions.CultureInvariant), "match.vcard.hint.forbid", HintTone.Attack),
        (new(@"\b(?:clear|[Rr]emove)\b[^.]*\bstatus effect", RegexOptions.CultureInvariant), "match.vcard.hint.cleanse", HintTone.Gain),
        (new(@"\b[Uu]nlock\b", RegexOptions.CultureInvariant), "match.vcard.hint.unlock", HintTone.Gain),
        (new(@"\b[Tt]rigger (?!Chain\b)", RegexOptions.CultureInvariant), "match.vcard.hint.trigger", HintTone.Gain),
        (new(@"\b[Ss]huffle\b", RegexOptions.CultureInvariant), "match.vcard.hint.shuffle", HintTone.Neutral),
        (new(@"\b[Cc]oins?\b", RegexOptions.CultureInvariant), "match.vcard.hint.coins", HintTone.Gain),
        (new(@"\b[Dd]iscards?\b", RegexOptions.CultureInvariant), "match.vcard.hint.discard", HintTone.Neutral),
    ];

    /// <summary>Statuses and tokens by their printed name; the word is the label.</summary>
    private static readonly (Regex Printed, string Name, HintTone Tone)[] Statuses =
    [
        (Word("Burn"), "Burn", HintTone.Attack), (Word("Decay"), "Decay", HintTone.Attack), (Word("Exalt"), "Exalt", HintTone.Attack),
        (Word("Fracture"), "Fracture", HintTone.Attack), (Word("Submerge"), "Submerge", HintTone.Attack), (Word("Undertow"), "Undertow", HintTone.Attack),
        (Word("Corrupt"), "Corrupt", HintTone.Attack), (Word("Revive"), "Revive", HintTone.Attack), (Word("Bolster"), "Bolster", HintTone.Gain),
        (Word("Bless"), "Bless", HintTone.Gain), (Word("Feed|Food"), "Food", HintTone.Gain), (Word("Coin Pile"), "Coins", HintTone.Gain),
    ];

    /// <summary>
    /// What a held card does, in at most <see cref="MaxHints"/> labels: what changes a combat first, then cards and Mana, then
    /// the rest. A card without an effect has none; an effect nothing here has a short word for says only that it is one.
    /// </summary>
    public static IReadOnlyList<Hint> Hints(string? printed, Func<string, object[], string> text)
    {
        if (!IsEffect(printed)) return [];
        printed = printed!.Replace('\u2019', '\''); // Both apostrophes are printed.
        var hints = new List<Hint>();
        void Add(string label, HintTone tone) { if (hints.Count < MaxHints && hints.All(hint => hint.Text != label)) hints.Add(new Hint(label, tone)); }

        foreach (Match change in PowerLevel().Matches(printed))
        {
            var gain = change.Groups["sign"].Value == "+"; var whom = change.Groups["whom"].Value;
            var amount = (gain ? "+" : "\u2212") + change.Groups["n"].Value;
            var foe = whom.Contains("Opp", StringComparison.Ordinal);
            // A loss on the player's own side is the price of the card, not an attack.
            var own = !foe && (whom.Contains("your", StringComparison.OrdinalIgnoreCase) || whom.Contains("you control", StringComparison.Ordinal) || whom.StartsWith("this", StringComparison.Ordinal));
            var tone = gain ? foe ? HintTone.Neutral : HintTone.Gain : own ? HintTone.Neutral : HintTone.Attack;
            Add(foe ? text("match.vcard.hint.foe_pl", [amount]) : amount + " PL", tone);
        }
        foreach (var (word, name, tone) in Statuses) if (word.IsMatch(printed)) Add(name, tone);
        foreach (Match draw in Draw().Matches(printed))
            if (!draw.Groups["foe"].Success)
                Add(text("match.vcard.hint.draw", [draw.Groups["n"].Value switch { "a" or "an" or "one" => "1", "two" => "2", var n => n }]), HintTone.Gain);
        foreach (Match mana in Mana().Matches(printed)) Add(text("match.vcard.hint.mana", [mana.Groups["n"].Value]), HintTone.Gain);
        foreach (var (word, key, tone) in Deeds) if (word.IsMatch(printed)) Add(text(key, []), tone);
        if (hints.Count == 0) Add(text("match.vcard.hint.effect", []), HintTone.Neutral);
        return hints;
    }
}
