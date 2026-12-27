// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text;
using System.Text.RegularExpressions;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// One of the player's own VCard decks as the match setup offers it: what it is called, what it holds and, when the
/// rules refuse it, why.
/// </summary>
/// <param name="File">The file's name in the deck folder; the setup remembers a choice by it.</param>
/// <param name="Name">The deck's own name.</param>
/// <param name="Text">The deck text a room takes. Its format line is set by <see cref="VCardDeckShelf.ForFormat"/>.</param>
/// <param name="Cards">Cards in the deck.</param>
/// <param name="PowerLevel8">Power Level 8 VTubers in it.</param>
/// <param name="Elements">The Elements the rules count, most cards first.</param>
/// <param name="Problem">The first reason the deck may not be played; null for a legal deck.</param>
public sealed record VCardOwnDeck(string File, string Name, string Text, int Cards, int PowerLevel8, IReadOnlyList<string> Elements,
    VCardDeckProblem? Problem)
{
    public bool Playable => Problem is null;
}

/// <summary>
/// The player's own decks for a match against the bot, read from the deck folder the workshop saves into.
/// </summary>
/// <remarks>
/// <b>Judged by the rules module, before a match is set up.</b> A deck that is not legal stays in the list with its
/// reason, so nobody searches for a deck that silently is not there. The three VCard formats share every deck rule and
/// differ only in the points a match is played to, so one saved deck is offered for all of them. Godot-free: linked into
/// the managed tests.
/// </remarks>
public static class VCardDeckShelf
{
    /// <summary>Decks read for one setup; a folder holding more offers the ones changed last.</summary>
    public const int MaxDecks = 100;

    /// <summary>The VCard decks of the folder, the one changed last first. A file that is no VCard deck is left out.</summary>
    public static IReadOnlyList<VCardOwnDeck> Own(DeckLibrary library, VCardCatalog catalogue)
    {
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(catalogue);
        var decks = new List<VCardOwnDeck>();
        IReadOnlyList<DeckLibrary.Entry> entries;
        try { entries = library.Entries(); }
        catch (Exception ex) when (Unreadable(ex)) { return decks; }
        var sources = new Dictionary<string, VCardDeckSource>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            if (decks.Count >= MaxDecks) break;
            if (entry.Problem is not null) continue;
            var stated = entry.FormatName.Length > 0 && !entry.FormatName.Equals("Unknown", StringComparison.OrdinalIgnoreCase);
            var format = VCardFormat.ByName(entry.FormatName);
            if (stated && format is null) continue;
            format ??= VCardFormat.Standard;
            try
            {
                if (!sources.TryGetValue(format.Name, out var source)) sources[format.Name] = source = new VCardDeckSource(catalogue, format);
                var deck = DeckFileLoadPolicy.Read(source, library.Read(entry));
                if (deck.Size == 0) continue;
                decks.Add(Describe(entry, deck, source));
            }
            catch (Exception ex) when (Unreadable(ex)) { /* A list of another game, or a damaged file: the workshop names the reason. */ }
        }
        return decks;
    }

    private static bool Unreadable(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or OverflowException or InvalidOperationException;

    private static VCardOwnDeck Describe(DeckLibrary.Entry entry, DeckBuilder deck, VCardDeckSource source)
    {
        var cards = deck.Cards.Select(id => (Card: source.Card(id)!, Count: deck.CountOf(id))).ToArray();
        var weight = cards.GroupBy(card => card.Card.Element ?? "", StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Sum(card => card.Count), StringComparer.OrdinalIgnoreCase);
        var elements = VCardDeckValidator.CountedElements(cards.Select(card => card.Card).OrderByDescending(card => weight[card.Element ?? ""]));
        var problem = VCardDeckCheck.Check(source.Format, source.Catalogue, cards.Select(card => (card.Card.Id, card.Count))).FirstOrDefault();
        return new VCardOwnDeck(entry.FileName ?? entry.Path, entry.Name, deck.ToDeckFile(), cards.Sum(card => card.Count),
            cards.Where(card => card.Card.PowerLevel == 8).Sum(card => card.Count), elements, problem);
    }

    /// <summary>The deck text for a room of this format: the same cards under the room's format name.</summary>
    public static string ForFormat(string text, string formatName)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentException.ThrowIfNullOrWhiteSpace(formatName);
        var line = new Regex("^FORMAT:[^\\r\\n]*", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant);
        return line.IsMatch(text) ? line.Replace(text, "FORMAT: " + formatName, 1)
            : new StringBuilder().Append("FORMAT: ").Append(formatName).Append('\n').Append(text).ToString();
    }

    /// <summary>The menu picture of a deck, by the Element most of its cards have.</summary>
    public static string Picture(VCardOwnDeck deck) => (deck.Elements.Count > 0 ? deck.Elements[0].ToLowerInvariant() : "") switch
    {
        "water" => "vcard/deck-water",
        "fire" => "vcard/deck-fire",
        "grass" => "vcard/deck-grass",
        "divine" => "vcard/deck-divine",
        _ => "vcard/tile-decks",
    };

    /// <summary>One line under a chosen deck: its cards, Elements and Power Level 8 VTubers, or why it cannot be played.</summary>
    public static string Line(VCardOwnDeck deck, Func<string, object[], string> text) => deck.Problem is { } problem
        ? text("quick_vcard.deck_not_ready", [VCardWorkshopText.Problem(problem, text)])
        : text("quick_vcard.deck_line", [deck.Cards, string.Join(" + ", deck.Elements.Select(element => text("deck_vcard.element." + element.ToLowerInvariant(), []))), deck.PowerLevel8]);
}
