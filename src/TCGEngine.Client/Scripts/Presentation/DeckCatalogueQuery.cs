// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// What the deck editor's catalogue screen asks for: a text query and the narrowing beside it.
/// </summary>
/// <remarks>
/// <para>
/// <b>One value, not eight parameters.</b> The editor already had a search box; what it did not have
/// were the filters a player reaches for when a pool is 65 000 cards deep - a type, a colour, a set,
/// a mana-value window, and "only the ones I already have". Passing those as eight arguments would
/// make every call site a place to forget one, and the empty default (<see cref="Text"/> and friends
/// are <c>""</c>, the bounds are null) means "no filter" is spelled by not mentioning it.
/// </para>
/// <para>
/// <b>The empty string is a browse, not a search for nothing.</b> An editor that only showed results
/// after a keystroke could not show a player the pool at all. An empty <see cref="Text"/> therefore
/// matches every card, and the other filters still apply - "all red creatures" is a real question.
/// </para>
/// </remarks>
public sealed record DeckCatalogueFilter
{
    /// <summary>Substring of the card name, or of the rules text when <see cref="SearchRulesText"/>. Empty browses.</summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>A whole card-type token to match, ignoring case. Empty is no filter.</summary>
    public string Type { get; init; } = string.Empty;

    /// <summary>A colour, or the words <c>colorless</c> and <c>multicolor</c>. Empty is no filter.</summary>
    public string Color { get; init; } = string.Empty;

    /// <summary>The printed set code, matched in full. Empty is no filter.</summary>
    public string SetCode { get; init; } = string.Empty;

    /// <summary>The lowest cost to keep, inclusive, or null for no floor.</summary>
    public int? MinimumValue { get; init; }

    /// <summary>The highest cost to keep, inclusive, or null for no ceiling.</summary>
    public int? MaximumValue { get; init; }

    /// <summary>A card's element, matched as the whole type token the card carries (<c>Fire</c>). Empty is no filter.</summary>
    public string Element { get; init; } = string.Empty;

    /// <summary>A printed level (8, 9 or 10), or null for no filter.</summary>
    public int? PowerLevel { get; init; }

    /// <summary>A monster's printed Attribute (DARK, LIGHT, ...), or empty for no filter.</summary>
    public string Attribute { get; init; } = string.Empty;

    /// <summary>A monster's printed Type (Warrior, Dragon, ...), or empty for no filter.</summary>
    public string Race { get; init; } = string.Empty;

    /// <summary>A monster's Level, Rank or Link Rating, or null for no filter.</summary>
    public int? Level { get; init; }

    /// <summary>Inclusive ATK and DEF ranges of a monster, or null for no filter.</summary>
    public (int Low, int High)? Attack { get; init; }

    public (int Low, int High)? Defense { get; init; }

    /// <summary>Keep only cards the deck under construction already holds.</summary>
    public bool InDeckOnly { get; init; }

    /// <summary>Whether <see cref="Text"/> also searches the rules text, not just the name.</summary>
    public bool SearchRulesText { get; init; }

    /// <summary>
    /// List each card name once instead of once per printing. The printing the deck already holds stands
    /// for its name, so the entry shows those copies and adds to them. Otherwise the printing the source's
    /// own lookup gives for the name does - the one a deck file's line is read as, so an entry adds what a
    /// saved deck comes back with. The other filters decide which names are listed, not which printing: a
    /// name is listed when one of its printings passes them, and the entry is the same printing either way.
    /// The limit then counts names.
    /// </summary>
    public bool OnePerName { get; init; }

    /// <summary>Keep cards by what the format and the list in force accept. The default keeps every card.</summary>
    public DeckCatalogueLegality Legality { get; init; }
}

/// <summary>How a catalogue search treats what the deck source accepts of a card.</summary>
public enum DeckCatalogueLegality
{
    /// <summary>Every card, whatever the rules say about it.</summary>
    Any,

    /// <summary>Only cards a deck may hold at least one copy of.</summary>
    Allowed,

    /// <summary>Only cards that are refused or held below what an ordinary card is allowed: the list, as cards.</summary>
    HeldBack,
}

/// <summary>
/// The copy-weighted shape of a deck: how many cards, how many of them are lands, and the curve and
/// composition of the rest.
/// </summary>
/// <remarks>
/// <para>
/// <b>Weighted by copies, not by entries.</b> A summary that counted the deck's distinct cards would
/// report a four-of as one card; the questions this answers - "how many lands is this, really" - are
/// about copies, so every count here multiplies by the number of copies the deck holds.
/// </para>
/// <para>
/// <b>Lands are outside the curve and the mean.</b> A land's cost is zero and it is not cast,
/// so counting ten Mountains as ten zero-drops would flatten the curve and drag the average to a
/// number that describes nothing. <see cref="ManaCurve"/> and
/// <see cref="AverageNonlandManaValue"/> are about the spells; <see cref="Lands"/> is where the
/// lands are reported.
/// </para>
/// <para>
/// <b>The cost is not another game's level, and <see cref="Colors"/> is not colour identity.</b>
/// The curve and its mean combine the generic <see cref="CardDefinition.ManaValue"/> with the
/// separate colored symbols, never a game-specific "level" out of <c>Extra</c>, which would put a leveled
/// Level-8 monster and an eight-mana spell in the same place for no reason. And
/// <see cref="Colors"/> counts the symbols actually printed in the mana cost
/// (<see cref="CardDefinition.ManaColors"/>), not the colour identity a deck-legality rule uses:
/// identity is a derived, deck-level question and a different one from "what does this cost".
/// </para>
/// </remarks>
public sealed record DeckCatalogueStats
{
    /// <summary>Every card in the deck, counting copies. The leader card is included, exactly once.</summary>
    public int TotalCards { get; init; }

    /// <summary>How many distinct cards the deck holds, the leader card among them.</summary>
    public int UniqueCards { get; init; }

    /// <summary>Lands, counting copies.</summary>
    public int Lands { get; init; }

    /// <summary>Everything that is not a land, counting copies.</summary>
    public int Nonlands { get; init; }

    /// <summary>
    /// The mean cost of the deck's nonland copies, or null when it holds no nonlands.
    /// </summary>
    /// <remarks>
    /// A divisor of zero is not a mean of zero, so this is null rather than 0.0 - an all-lands deck
    /// has no average spell cost, and reporting 0 would look like "all the spells are free".
    /// </remarks>
    public double? AverageNonlandManaValue { get; init; }

    /// <summary>
    /// Nonland copies by cost, in buckets 0 through 6 with 7 standing for 7-or-more.
    /// </summary>
    /// <remarks>
    /// Every bucket from 0 to 7 is always present, zero-valued where empty, so a client can draw a
    /// full curve without deciding which keys exist. The top bucket folds everything at 7 and above
    /// in, because the tall end of a curve is counted, not read one card at a time.
    /// </remarks>
    public IReadOnlyDictionary<int, int> ManaCurve { get; init; } = new Dictionary<int, int>();

    /// <summary>Distinct type tokens across the deck's copies, counting each card's copies per token.</summary>
    public IReadOnlyDictionary<string, int> Types { get; init; } = new Dictionary<string, int>();

    /// <summary>Distinct printed mana-cost colours across the deck's copies, counting copies.</summary>
    public IReadOnlyDictionary<string, int> Colors { get; init; } = new Dictionary<string, int>();
}

/// <summary>
/// Pure queries over a game's card catalogue and a deck under construction: filter the pool, and
/// summarise the deck. No UI, no Godot, nothing that has to run at a table.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why this is a separate, static helper and not a method on the screen.</b> The editor's search
/// box had one behaviour and no tests, because it lived inside a Godot node that a headless test
/// cannot press. The logic here takes an <see cref="IDeckSource"/>, a <see cref="DeckBuilder"/> and
/// a <see cref="DeckCatalogueFilter"/> and returns data - so it can be checked without a scene, and
/// the same filter can serve the search list, the deck list and any future view without being
/// reimplemented in each.
/// </para>
/// <para>
/// <b>Game-agnostic.</b> It speaks only the generic interfaces, so it works for every game or
/// any other module that offers an <see cref="IDeckSource"/>.
/// </para>
/// </remarks>
public static class DeckCatalogueQuery
{
    /// <summary>
    /// The cards that pass every set filter in <paramref name="filter"/>, best-match-ordered and cut
    /// to <paramref name="limit"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The filters are applied, then the limit - never the other way round.</b> A limit applied
    /// first would cut the pool to its first N cards and then filter those, so a query would return
    /// fewer than N matches while N or more existed. Narrowing first is what makes the limit a cap
    /// on results rather than a cap on candidates.
    /// </para>
    /// <para>
    /// <b>The order is deterministic.</b> Primary sort is the name, ignoring case; ties break on the
    /// card id. Two cards can share a name (different printings, or a card and its token), and a
    /// screen that listed them in a different order on each keystroke would be a screen nobody could
    /// click through. The id tie-break makes the order a function of the data alone.
    /// </para>
    /// </remarks>
    /// <param name="source">Whose pool to search.</param>
    /// <param name="builder">The deck, for <see cref="DeckCatalogueFilter.InDeckOnly"/>.</param>
    /// <param name="filter">What to keep. All set fields must hold (a logical AND).</param>
    /// <param name="limit">The most cards to return; a non-positive limit returns nothing.</param>
    /// <param name="limitOf">
    /// The most copies the source accepts of a card, for <see cref="DeckCatalogueFilter.Legality"/>, when the
    /// caller already keeps those answers. Left out, the source's rules are asked through
    /// <see cref="DeckCardLimits.MaxCopies"/>. It is asked only for cards every other filter kept, and not at
    /// all while the legality filter is off.
    /// </param>
    public static IReadOnlyList<CardDefinition> Search(
        IDeckSource source,
        DeckBuilder builder,
        DeckCatalogueFilter filter,
        int limit = 100,
        Func<CardDefinition, int?>? limitOf = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(filter);

        if (limit <= 0)
            return Array.Empty<CardDefinition>();

        if (!filter.OnePerName && filter.Legality == DeckCatalogueLegality.Any)
        {
            return source.All.Where(card => Matches(card, builder, filter))
                .OrderBy(card => card.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(card => card.Id, StringComparer.Ordinal)
                .Take(limit)
                .ToList();
        }

        // One entry per name, or narrowed by what the rules accept: walk the cards in the order of the result
        // and stop when the page is full. Sorting every match first, and asking the rules about every card,
        // cost the whole pool on each keystroke.
        var most = limitOf ?? (card => DeckCardLimits.MaxCopies(source, card));
        var results = new List<CardDefinition>(Math.Min(limit, 128));
        var (cards, runStart) = InNameOrder(source);
        // The open run of one name: the first of its printings the filters keep, and the first of its printings
        // the deck holds, kept by the filters or not.
        CardDefinition? first = null, held = null;
        for (var index = 0; index < cards.Length; index++)
        {
            var card = cards[index];
            if (first is not null && runStart[index] == index)
            {
                results.Add(held ?? UsualPrinting(source, first));
                first = held = null;
                if (results.Count >= limit) return results;
            }
            if (first is not null && held is null && builder.CountOf(card.Id) > 0) held = card;
            if (!Matches(card, builder, filter)) continue;
            if (filter.Legality == DeckCatalogueLegality.Allowed && most(card) == 0) continue;
            if (filter.Legality == DeckCatalogueLegality.HeldBack && !DeckCardLimits.IsHeldBack(source, most(card))) continue;
            if (!filter.OnePerName)
            {
                results.Add(card);
                if (results.Count >= limit) return results;
                continue;
            }
            if (first is not null) continue;
            first = card;
            // The name is listed. Its printings before this one were passed over without a look at the deck.
            for (var earlier = runStart[index]; earlier <= index && held is null; earlier++)
                if (builder.CountOf(cards[earlier].Id) > 0) held = cards[earlier];
        }
        if (first is not null) results.Add(held ?? UsualPrinting(source, first));
        return results;
    }

    /// <summary>
    /// The printing that stands for a listed name when the deck holds none of them: the one the game's own
    /// lookup gives for the name, whether or not the filters keep that printing.
    /// </summary>
    /// <remarks>
    /// A filter decides which names are listed, not which printing an entry adds. A deck text names a card, and
    /// the name reads back as this printing; an entry that added the printing a set filter happened to keep
    /// would put a card into the draft that its own deck text does not give back.
    /// </remarks>
    private static CardDefinition UsualPrinting(IDeckSource source, CardDefinition listed) =>
        source.Find(listed.Name) is { } usual && string.Equals(usual.Name, listed.Name, StringComparison.OrdinalIgnoreCase)
            ? usual : listed;

    /// <summary>
    /// A source's cards in the order every result list has, by name and then by id, and for each of them where
    /// the run of its name starts.
    /// </summary>
    private sealed record NameOrdered(CardDefinition[] Cards, int[] RunStart);

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IDeckSource, NameOrdered> NameOrder = new();

    /// <summary>Sorted once per source: a search walks this order instead of sorting its matches.</summary>
    private static NameOrdered InNameOrder(IDeckSource source) => NameOrder.GetValue(source, static key =>
    {
        var cards = key.All
            .OrderBy(card => card.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(card => card.Id, StringComparer.Ordinal)
            .ToArray();
        var runStart = new int[cards.Length];
        for (var index = 1; index < cards.Length; index++)
            runStart[index] = string.Equals(cards[index - 1].Name, cards[index].Name, StringComparison.OrdinalIgnoreCase) ? runStart[index - 1] : index;
        return new NameOrdered(cards, runStart);
    });

    /// <summary>
    /// The copy-weighted summary of <paramref name="builder"/>'s deck: totals, lands, the nonland
    /// curve and mean, and the type and colour composition.
    /// </summary>
    /// <remarks>
    /// The deck's cards are read through <paramref name="source"/> so that a card the deck names but
    /// the pool does not know is still counted in the totals, just without a type or a curve slot
    /// to land in - a deck with an unresolved name is smaller than it says, and pretending otherwise
    /// would hide the problem.
    /// </remarks>
    public static DeckCatalogueStats Summarize(IDeckSource source, DeckBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(builder);

        var byId = source.All.ToDictionary(card => card.Id, StringComparer.OrdinalIgnoreCase);

        var total = 0;
        var lands = 0;
        var nonlands = 0;
        long nonlandValueSum = 0;

        var curve = new Dictionary<int, int>();
        var types = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var colors = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var id in builder.Cards)
        {
            var copies = builder.CountOf(id);

            if (copies <= 0)
                continue;

            total += copies;

            if (!byId.TryGetValue(id, out var card))
                continue;

            foreach (var type in card.Types.Distinct(StringComparer.OrdinalIgnoreCase))
                types[type] = types.GetValueOrDefault(type) + copies;

            foreach (var color in card.ManaColors.Select(NormalizeColor).Where(c => c.Length > 0).Distinct(StringComparer.Ordinal))
                colors[color] = colors.GetValueOrDefault(color) + copies;

            if (card.HasType("Land"))
            {
                lands += copies;
                continue;
            }

            nonlands += copies;
            nonlandValueSum += (long)copies * PrintedManaValue(card);

            var bucket = Math.Clamp(PrintedManaValue(card), 0, 7);
            curve[bucket] = curve.GetValueOrDefault(bucket) + copies;
        }

        // Every bucket from 0 to 7, so a curve diagram has all its columns whether or not a card
        // landed in each one.
        for (var slot = 0; slot <= 7; slot++)
            curve.TryAdd(slot, 0);

        return new DeckCatalogueStats
        {
            TotalCards = total,
            UniqueCards = builder.Cards.Count,
            Lands = lands,
            Nonlands = nonlands,
            AverageNonlandManaValue = nonlands == 0 ? null : (double)nonlandValueSum / nonlands,
            ManaCurve = curve,
            Types = types,
            Colors = colors,
        };
    }

    private static bool Matches(CardDefinition card, DeckBuilder builder, DeckCatalogueFilter filter) =>
        MatchesText(card, filter)
        && MatchesType(card, filter)
        && MatchesColor(card, filter)
        && MatchesSetCode(card, filter)
        && MatchesManaValue(card, filter)
        && (string.IsNullOrWhiteSpace(filter.Element) || card.HasType(filter.Element))
        && (filter.PowerLevel is not { } level || DeckSections.VCardPowerLevel(card) == level)
        && MatchesDuelStats(card, filter)
        && (!filter.InDeckOnly || builder.CountOf(card.Id) > 0);

    /// <summary>The monster filters: only monsters pass a set one, by their printed values.</summary>
    private static bool MatchesDuelStats(CardDefinition card, DeckCatalogueFilter filter)
    {
        if (filter.Attribute.Length == 0 && filter.Race.Length == 0 && filter.Level is null && filter.Attack is null && filter.Defense is null)
            return true;
        if (filter.Attribute.Length > 0 && !card.Tags.Contains(filter.Attribute, StringComparer.OrdinalIgnoreCase)) return false;
        if (filter.Race.Length > 0 && !card.Keywords.Contains(filter.Race, StringComparer.OrdinalIgnoreCase)) return false;
        var level = card.Stats.Extra.TryGetValue("level", out var printed) ? printed
            : card.Stats.Extra.TryGetValue("linkRating", out var rating) ? rating : (int?)null;
        if (filter.Level is { } wanted && level != wanted) return false;
        var monster = card.Types.Contains("Monster", StringComparer.Ordinal);
        if (filter.Attack is { } atk && (!monster || card.Stats.Power < atk.Low || card.Stats.Power > atk.High)) return false;
        // A Link Monster has no DEF.
        if (filter.Defense is { } def && (!monster || card.Types.Contains("Link", StringComparer.Ordinal)
            || card.Stats.Toughness < def.Low || card.Stats.Toughness > def.High)) return false;
        return true;
    }

    /// <summary>Empty text browses; otherwise the name always, and the rules text when asked.</summary>
    private static bool MatchesText(CardDefinition card, DeckCatalogueFilter filter)
    {
        if (string.IsNullOrWhiteSpace(filter.Text))
            return true;

        if (card.Name.Contains(filter.Text, StringComparison.OrdinalIgnoreCase))
            return true;

        return filter.SearchRulesText
            && card.OracleText.Contains(filter.Text, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A whole type token, in any case. <see cref="CardDefinition.HasType"/> already reads it so.</summary>
    private static bool MatchesType(CardDefinition card, DeckCatalogueFilter filter) =>
        string.IsNullOrWhiteSpace(filter.Type) || card.HasType(filter.Type);

    /// <summary>
    /// A colour, or the words <c>colorless</c> and <c>multicolor</c>, read off the printed mana cost.
    /// </summary>
    /// <remarks>
    /// <b>These are the printed colours, not colour identity.</b> Identity is derived from a card's
    /// rules and defines which deck it may join; the printed mana-cost colours are what a player
    /// looking for "a red card" means, and they are what the filter matches.
    /// </remarks>
    private static bool MatchesColor(CardDefinition card, DeckCatalogueFilter filter)
    {
        if (string.IsNullOrWhiteSpace(filter.Color))
            return true;

        var colorless = string.Equals(filter.Color, "colorless", StringComparison.OrdinalIgnoreCase);
        var multicolor = string.Equals(filter.Color, "multicolor", StringComparison.OrdinalIgnoreCase);
        var requested = colorless || multicolor ? string.Empty : NormalizeColor(filter.Color);
        string? first = null;
        var multiple = false;
        var matched = false;
        // Only zero, one or several distinct colors matter; no per-card set or array is needed.
        for (var i = 0; i < card.ManaColors.Count; i++)
        {
            var color = NormalizeColor(card.ManaColors[i]);
            if (color.Length == 0) continue;
            if (first is null) first = color;
            else if (!string.Equals(first, color, StringComparison.Ordinal)) multiple = true;
            if (string.Equals(color, requested, StringComparison.Ordinal)) matched = true;
        }
        return colorless ? first is null : multicolor ? multiple : matched;
    }

    private static string NormalizeColor(string color) => color.ToUpperInvariant() switch
    {
        "W" or "WHITE" => "W", "U" or "BLUE" => "U", "B" or "BLACK" => "B",
        "R" or "RED" => "R", "G" or "GREEN" => "G", "C" or "COLORLESS" => "", _ => color.ToUpperInvariant(),
    };

    /// <summary>
    /// The distinct colours of a card's mana cost as letters in W-U-B-R-G order; empty for a card without a
    /// coloured symbol. Reads the same normalised colours the colour filter matches by.
    /// </summary>
    public static string CostColors(CardDefinition card)
    {
        ArgumentNullException.ThrowIfNull(card);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raw in card.ManaColors)
            if (NormalizeColor(raw) is { Length: 1 } color) seen.Add(color);
        return string.Concat("WUBRG".Where(letter => seen.Contains(letter.ToString())));
    }

    /// <summary>The engine stores generic mana separately from each colored cost symbol.</summary>
    public static int PrintedManaValue(CardDefinition card) =>
        // Explicitly no cost takes precedence: a costless token's ManaColors describe its color.
        card.PrintedManaCost == string.Empty ? 0
            : (int)Math.Clamp((long)card.ManaValue + card.ManaColors.Count, 0, int.MaxValue);

    /// <summary>
    /// The printed set code, matched in full and case-sensitively.
    /// </summary>
    /// <remarks>
    /// <b>Full value, not a substring.</b> A set code is a short identifier, and a prefix match would
    /// let <c>MOM</c> pull in <c>MOMX</c>. The comparison is ordinal, the way an identifier is
    /// compared - unlike the type token above, which is a word and is matched ignoring case.
    /// </remarks>
    private static bool MatchesSetCode(CardDefinition card, DeckCatalogueFilter filter) =>
        string.IsNullOrWhiteSpace(filter.SetCode)
        || string.Equals(card.SetCode, filter.SetCode, StringComparison.Ordinal);

    /// <summary>The mana-value window, both ends inclusive.</summary>
    private static bool MatchesManaValue(CardDefinition card, DeckCatalogueFilter filter)
    {
        if (filter.MinimumValue is { } min && PrintedManaValue(card) < min)
            return false;

        if (filter.MaximumValue is { } max && PrintedManaValue(card) > max)
            return false;

        return true;
    }
}
