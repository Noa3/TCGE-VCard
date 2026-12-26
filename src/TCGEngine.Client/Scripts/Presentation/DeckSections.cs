// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Groups the cards of a deck the way a player reads a deck list: by what a card is.
/// </summary>
/// <remarks>
/// <para>
/// <b>Display only.</b> A section says where a row is drawn. Which cards a deck may hold, and which of them a
/// game moves to another pile when a match is set up, is decided by the rules module; a section of set-aside cards
/// asks that module's own rule rather than keeping a list of kinds here, so the editor cannot show a card in one pile
/// and the match deal it into the other.
/// </para>
/// <para>
/// <b>One section per card.</b> An artifact creature is listed with the creatures and an artifact land with the
/// lands, so the section counts add up to the deck size.
/// </para>
/// </remarks>
public static class DeckSections
{
    public const string Creatures = "creatures";
    public const string Instants = "instants";
    public const string Sorceries = "sorceries";
    public const string Artifacts = "artifacts";
    public const string Enchantments = "enchantments";
    public const string Lands = "lands";
    public const string Monsters = "monsters";
    public const string Spells = "spells";
    public const string Traps = "traps";
    public const string Extra = "extra";
    /// <summary>
    /// The catalogue key of a section's heading: one literal per section, so an edition carries the headings of its
    /// own games only.
    /// </summary>
    public static string TitleKey(string section) => section switch
    {
        Creatures => "deck_sections.creatures",
        VCardPowerLevel8 => "deck_sections.vcard_pl8",
        VCardPowerLevel9 => "deck_sections.vcard_pl9",
        VCardPowerLevel10 => "deck_sections.vcard_pl10",
        VCardMascots => "deck_sections.vcard_mascots",
        VCardSupports => "deck_sections.vcard_supports",
        VCardWorlds => "deck_sections.vcard_worlds",
        "side" => "deck_sections.side",
        _ => "deck_sections.other",
    };

    public const string Other = "other";
    public const string VCardPowerLevel8 = "vcard_pl8";
    public const string VCardPowerLevel9 = "vcard_pl9";
    public const string VCardPowerLevel10 = "vcard_pl10";
    public const string VCardMascots = "vcard_mascots";
    public const string VCardSupports = "vcard_supports";
    public const string VCardWorlds = "vcard_worlds";

    /// <summary>
    /// One card of the deck with its number of copies; a printing whose copies have different finishes (two foil, two
    /// ordinary) is one entry per finish.
    /// </summary>
    public sealed record Entry(CardDefinition Card, int Count, bool IsLeader = false, string Finish = "");

    /// <summary>A named group of entries, in display order.</summary>
    public sealed record Section(string Key, IReadOnlyList<Entry> Entries)
    {
        /// <summary>Copies in this section, not rows.</summary>
        public int Copies => Entries.Sum(entry => entry.Count);
    }



    private static readonly string[] VCardOrder =
        { VCardPowerLevel8, VCardPowerLevel9, VCardPowerLevel10, VCardMascots, VCardSupports, VCardWorlds, Other };

    /// <summary>Whether a game is VCard, whose deck list reads by kind: VTubers by Power Level, Mascots, Supports, Worlds.</summary>
    public static bool IsVCard(string? gameId) => string.Equals(gameId, VCardOffer.GameId, StringComparison.OrdinalIgnoreCase);

    /// <summary>The printed Power Level of a VCard VTuber, or null for any other card.</summary>
    public static int? VCardPowerLevel(CardDefinition card) =>
        card.Stats.Extra.TryGetValue(VCardDefinitions.PowerLevelKey, out var level) ? level : null;

    /// <summary>Whether the game deals part of a deck list into a pile set aside at setup.</summary>
    public static bool HasExtraDeck(string? gameId) =>
        false;

    /// <summary>The section a card is listed in.</summary>
    public static string KeyFor(string? gameId, CardDefinition card, bool isLeader = false)
    {
        ArgumentNullException.ThrowIfNull(card);
        if (HasExtraDeck(gameId))
        {
            return Other;
        }
        if (IsVCard(gameId))
        {
            // The kind is the first type of a VCard definition (VCardDefinitions), the Power Level its one number.
            if (card.HasType(nameof(VCardCardKind.Vt)))
                return VCardPowerLevel(card) switch { 8 => VCardPowerLevel8, 9 => VCardPowerLevel9, 10 => VCardPowerLevel10, _ => Other };
            if (card.HasType(nameof(VCardCardKind.Mascot))) return VCardMascots;
            if (card.HasType(nameof(VCardCardKind.Support))) return VCardSupports;
            return card.HasType(nameof(VCardCardKind.World)) ? VCardWorlds : Other;
        }
        return Other;
    }

    /// <summary>
    /// The deck's entries as sections. Empty sections are left out; inside a section cheaper cards come first,
    /// then names in ordinal order, so the same deck always reads the same.
    /// </summary>
    public static IReadOnlyList<Section> Group(string? gameId, IEnumerable<Entry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var order =
            IsVCard(gameId) ? VCardOrder :
            new[] { Other };
        return entries.Where(entry => entry.Count > 0)
            .GroupBy(entry => KeyFor(gameId, entry.Card, entry.IsLeader), StringComparer.Ordinal)
            .OrderBy(group => Array.IndexOf(order, group.Key) is var index && index >= 0 ? index : order.Length)
            .Select(group => new Section(group.Key, group
                .OrderBy(entry => HasExtraDeck(gameId) || IsVCard(gameId) ? 0 : DeckCatalogueQuery.PrintedManaValue(entry.Card))
                .ThenBy(entry => entry.Card.Name, StringComparer.Ordinal)
                .ThenBy(entry => entry.Card.Id, StringComparer.Ordinal)
                // The ordinary copies of a printing before its foil and its etched ones.
                .ThenBy(entry => entry.Finish == CardFinish.Etched ? 2 : entry.Finish == CardFinish.Foil ? 1 : 0)
                .ToArray()))
            .ToArray();
    }

    /// <summary>Copies the game draws from, and copies it sets aside in a pile of its own.</summary>
    public static (int Main, int Extra) Piles(string? gameId, IEnumerable<Entry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var main = 0; var extra = 0;
        foreach (var entry in entries)
        {
            if (entry.Count <= 0) continue;
            if (KeyFor(gameId, entry.Card, entry.IsLeader) == Extra) extra += entry.Count; else main += entry.Count;
        }
        return (main, extra);
    }
}
