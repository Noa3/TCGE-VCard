// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// How many copies of one card a deck source accepts, read from the same rules the deck editor adds by.
/// </summary>
/// <remarks>
/// <para>
/// <b>Asked, not listed.</b> Every game and format answers through <see cref="DeckBuildRules"/>: banned types,
/// the singleton rule, the base copy cap and the per-card hook that carries banned cards and Forbidden /
/// Limited lists. The hook is probed with one, two, three copies, so a list entry shows up as the number a
/// player may actually add, and no table of formats or lists is kept in the client.
/// </para>
/// <para>
/// <b>A hint for the editor.</b> The room's server decides what may be played; this number only tells a
/// player beforehand what the editor's own "add" will refuse.
/// </para>
/// </remarks>
public static class DeckCardLimits
{
    /// <summary>Highest copy count probed where the rules name no cap of their own.</summary>
    public const int ProbeCeiling = 4;

    /// <summary>
    /// The most copies of <paramref name="card"/> the source's rules accept: 0 when the card is not allowed at
    /// all, <c>null</c> when nothing caps it.
    /// </summary>
    public static int? MaxCopies(IDeckSource source, CardDefinition card)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(card);
        // A game may cap copies per card identity and by kind; the format says how many.
        if (source is VCardDeckSource vcard) return vcard.MaxCopiesOf(card.Id);
        var rules = source.Rules;
        if (rules.BannedTypes.Any(card.HasType)) return 0;
        // The key the editor hands to the hook: a printing source resolves an exact printing id, the other sources a name.
        var key = card.Name;
        if (rules.ValidateCard?.Invoke(key, 1) is not null) return 0;
        int? cap;
        {
            if (rules.UniqueCardNames) return 1;
            cap = rules.MaxCopiesPerCard;
        }
        if (rules.ValidateCard is { } validate)
        {
            var ceiling = cap ?? ProbeCeiling;
            for (var copies = 2; copies <= ceiling; copies++)
                if (validate(key, copies) is not null) return copies - 1;
        }
        return cap;
    }

    /// <summary>
    /// Why the source takes no copy of a card, in the words a fresh editor's own "add" gives for the first
    /// copy; <c>null</c> when it takes one. The sentence is the rules', shown as it comes.
    /// </summary>
    public static string? Refusal(IDeckSource source, CardDefinition card)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(card);
        return new DeckBuilder(source).Add(card.Id, 1);
    }

    /// <summary>
    /// The copies of a card the editor's own "add" holds against its limit, for the deck given: where the editor
    /// counts by name - a printing catalogue, a singleton format, any format with a copy cap - every printing of the name
    /// together, otherwise the copies of that one card.
    /// </summary>
    /// <remarks>
    /// A catalogue holds reprints, and a deck can hold two printings of one name. A limit of four is then full
    /// at three and one, where a count per printing would still read "3/4".
    /// </remarks>
    public static Func<CardDefinition, int> CountedCopies(IDeckSource source, IEnumerable<(CardDefinition Card, int Copies)> deck)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(deck);
        var byName = source.Rules.UniqueCardNames || source.Rules.MaxCopiesPerCard is not null;
        var totals = new Dictionary<string, int>(byName ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        foreach (var (card, copies) in deck)
        {
            if (copies <= 0) continue;
            var key = byName ? card.Name : card.Id;
            totals[key] = totals.GetValueOrDefault(key) + copies;
        }
        return card => totals.GetValueOrDefault(byName ? card.Name : card.Id);
    }

    /// <summary>The cap every ordinary card of the source shares, or <c>null</c> when there is none.</summary>
    public static int? BaseCap(IDeckSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return source.Rules.UniqueCardNames ? 1 : source.Rules.MaxCopiesPerCard;
    }

    /// <summary>
    /// Whether a card is held below what the format allows an ordinary card: not allowed, or on a list with
    /// fewer copies. Basic lands, which a format allows beyond its cap, are not restricted.
    /// </summary>
    public static bool IsRestricted(IDeckSource source, CardDefinition card) => IsHeldBack(source, MaxCopies(source, card));

    /// <summary>
    /// Whether a limit already read through <see cref="MaxCopies"/> is a restriction: no copy at all, or fewer
    /// than the source allows an ordinary card.
    /// </summary>
    public static bool IsHeldBack(IDeckSource source, int? limit) =>
        limit is { } most && (most == 0 || (BaseCap(source) is { } cap && most < cap));
}
