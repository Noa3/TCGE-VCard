// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using System.Text;
using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>
/// VCard's cards and deck rules as a deck editor and a server's deck import need them.
/// </summary>
/// <remarks>
/// <para>
/// <b>A card is named by its identity, never by its name alone.</b> The catalogue holds 972 card identities under
/// 448 names: an evolution line shares its VTuber's name over three Power Levels and several sets ("Nyanners" names
/// twelve cards). A deck line that names a card by its name would stand for any of them, so <see cref="Find"/>
/// answers only to a card id (<c>vcard:rs-019</c>). Every line an editor writes therefore names the set and the
/// collector number (<c>3 Nyanners (RS) 19</c>), which picks exactly one card: name, set and number are unique in
/// the catalogue, and every card carries a number. A list that names a card by its name alone is refused, with the
/// cards the name could mean (<see cref="CardsNamed"/>), instead of being read as the first of them.
/// </para>
/// <para>
/// <b>The rules are the module's, read rather than restated.</b> The deck size, the copy caps and every verdict
/// come from <see cref="VCardFormat"/> and <see cref="VCardDeckValidator"/>; this class only answers what an
/// editor asks before a deck is complete (how many copies of this card may I add). The copy caps are per card
/// identity, which is why <see cref="DeckBuildRules.MaxCopiesPerCard"/> stays empty: a generic editor counts that
/// cap by card NAME, and twelve Nyanners at three copies each would read as 36 copies of one card.
/// </para>
/// </remarks>
public sealed class VCardDeckSource : IDeckSource, ICopyVersions
{
    private readonly VCardCatalog _catalogue;
    private readonly List<CardDefinition> _all;
    private readonly Dictionary<string, CardDefinition> _byId;
    private readonly Dictionary<string, List<VCardCard>> _byName;

    /// <summary>The deck source of one VCard format over a catalogue.</summary>
    public VCardDeckSource(VCardCatalog catalogue, VCardFormat format)
    {
        ArgumentNullException.ThrowIfNull(catalogue);
        ArgumentNullException.ThrowIfNull(format);
        _catalogue = catalogue;
        Format = format;
        var definitions = VCardDefinitions.Build(catalogue);
        // Catalogue order (set, then number), materialised once: an editor searches this on every keystroke.
        _all = catalogue.Cards.Select(card => definitions[card.Id]).ToList();
        _byId = _all.ToDictionary(card => card.Id, StringComparer.OrdinalIgnoreCase);
        _byName = new Dictionary<string, List<VCardCard>>(StringComparer.OrdinalIgnoreCase);
        foreach (var card in catalogue.Cards)
        {
            if (!_byName.TryGetValue(card.Name, out var cards)) _byName[card.Name] = cards = new List<VCardCard>();
            cards.Add(card);
        }
        // The size is the format's exact number (5.1.0.1). No copy cap here: the caps are per identity, see above.
        Rules = new DeckBuildRules { MinimumSize = format.DeckSize, MaximumSize = format.DeckSize };
    }

    /// <summary>The format whose rules this source answers with.</summary>
    public VCardFormat Format { get; }

    /// <summary>The catalogue the cards come from.</summary>
    public VCardCatalog Catalogue => _catalogue;

    /// <inheritdoc />
    public string DisplayName => Format.DisplayName;

    /// <inheritdoc />
    public string FormatName => Format.Name;

    /// <inheritdoc />
    public DeckBuildRules Rules { get; }

    /// <inheritdoc />
    public IReadOnlyCollection<CardDefinition> All => _all;

    /// <summary>The card with this id, and nothing for a name.</summary>
    /// <remarks>See the class remarks: a name does not identify a VCard card, so it is not looked up here.</remarks>
    public CardDefinition? Find(string name) =>
        string.IsNullOrWhiteSpace(name) ? null : _byId.GetValueOrDefault(name.Trim());

    /// <summary>The catalogue card behind a definition id, or null.</summary>
    public VCardCard? Card(string id) => id is null ? null : _catalogue.Find(id) ?? (_byId.TryGetValue(id, out var d) ? _catalogue.Find(d.Id) : null);

    /// <inheritdoc />
    public IReadOnlyList<string> VersionsOf(string cardId) =>
        Card(cardId) is { } card ? VCardVersions.Of(card).Select(version => version.Finish).ToArray() : Array.Empty<string>();

    /// <summary>Every card printed under this name, in catalogue order; empty for a name the catalogue lacks.</summary>
    public IReadOnlyList<VCardCard> CardsNamed(string name) =>
        name is not null && _byName.TryGetValue(name.Trim(), out var cards) ? cards : Array.Empty<VCardCard>();

    /// <summary>
    /// The most copies of a card a deck may hold in this format (5.1.1.3, 5.1.1.4), or null for an unknown id.
    /// </summary>
    public int? MaxCopiesOf(string id) => Card(id) is { } card ? Format.MaxCopiesFor(card.Kind) : null;

    /// <summary>The deck line that names exactly this card: <c>Name (SET) NUMBER</c>.</summary>
    public static string LineName(VCardCard card)
    {
        ArgumentNullException.ThrowIfNull(card);
        return card.CollectorNumber is { Length: > 0 } number
            ? $"{card.Name} ({card.SetCode}) {number}"
            : card.Id;
    }

    /// <summary>
    /// A starter deck of this module as deck text in the form an editor writes, or null for an unknown deck id.
    /// </summary>
    /// <param name="deckId">A key of <see cref="VCardStarterDecks.Decks"/>.</param>
    /// <param name="name">The name the text gives the deck.</param>
    public string? StarterDeckText(string deckId, string name)
    {
        if (deckId is null || !VCardStarterDecks.Decks().TryGetValue(deckId, out var list)) return null;
        // Written as DeckList.WriteText writes a deck: the same header, the same line ends.
        var text = new StringBuilder();
        text.AppendLine("NAME: " + name);
        text.AppendLine("FORMAT: " + Format.Name);
        text.AppendLine("COMMANDER: NONE");
        text.AppendLine();
        // In the order an editor writes a deck (most copies first, then by line), so the text is the one a save gives.
        foreach (var (line, count) in list.Select(entry => (Line: LineName(_catalogue.Require(entry.Id)), entry.Count))
                     .OrderByDescending(entry => entry.Count).ThenBy(entry => entry.Line, StringComparer.Ordinal))
            text.AppendLine(count.ToString(CultureInfo.InvariantCulture) + " " + line);
        // The versions its copies come in, as a save writes them (DeckBuilder.ToDeckFile).
        if (VCardStarterDecks.Finishes(deckId) is { } finishes)
            foreach (var (id, count) in list.Where(entry => finishes.ContainsKey(entry.Id)).OrderBy(entry => entry.Id, StringComparer.Ordinal))
                text.AppendLine(CopyVersions.Write(new CopyVersions.Line(count, id, finishes[id])));
        return text.ToString();
    }
}

/// <summary>Which rule of the deck-building chapter a deck breaks.</summary>
public enum VCardDeckRule
{
    /// <summary>5.1.0.1: exactly the format's number of cards.</summary>
    DeckSize,

    /// <summary>A card with no playable printing (a data promise of the validator, not a numbered rule).</summary>
    NoPlayablePrinting,

    /// <summary>5.1.0.2: at least one Power Level 8 VTuber.</summary>
    PowerLevel8,

    /// <summary>5.1.1.1: at most two Elements over Mascots, VTubers and Worlds.</summary>
    Elements,

    /// <summary>5.1.1.3 and 5.1.1.4: copies of one card.</summary>
    Copies,

    /// <summary>The deck names an id the catalogue lacks.</summary>
    UnknownCard,

    /// <summary>The validator refused the deck for a reason none of the above names; its sentence is kept.</summary>
    Other,
}

/// <summary>
/// One reason a VCard deck is not legal yet, with the numbers an editor shows it with.
/// </summary>
/// <param name="Rule">Which rule.</param>
/// <param name="Message">The validator's own sentence for this rule, unchanged.</param>
/// <param name="Count">Cards in the deck (size), or copies of the card (copies).</param>
/// <param name="Limit">The format's number: the deck size, the PL8 minimum, the element maximum or the copy cap.</param>
/// <param name="CardId">The card concerned, for copies and unplayable cards.</param>
/// <param name="CardName">Its printed name.</param>
/// <param name="Kind">Its kind, for copies.</param>
/// <param name="Elements">The Elements the deck uses, in deck order, for the element rule.</param>
public sealed record VCardDeckProblem(
    VCardDeckRule Rule,
    string Message,
    int Count = 0,
    int Limit = 0,
    string CardId = "",
    string CardName = "",
    VCardCardKind? Kind = null,
    IReadOnlyList<string>? Elements = null);

/// <summary>
/// Every rule a VCard deck breaks, each one as <see cref="VCardDeckValidator"/> judges it.
/// </summary>
/// <remarks>
/// <para>
/// <b>The validator decides, rule by rule.</b> <see cref="VCardDeckValidator.Validate"/> stops at the first rule a
/// deck breaks, which is what a lobby needs. An editor wants every open point at once, so each rule is asked of the
/// validator on its own: the deck is handed over under a copy of the format in which every OTHER limit is opened
/// (the size set to the deck's own size, no Power Level 8 minimum, any number of Elements and copies). What the
/// validator still refuses is that one rule. No rule is computed here; the numbers beside a problem (the Elements a
/// deck uses, the copies of a card) are only what the sentence talks about.
/// </para>
/// <para>
/// <b>The verdict on the whole deck stays the validator's.</b> A deck is legal exactly when
/// <see cref="VCardDeckValidator.Validate"/> under the real format returns nothing. Should the validator ever refuse
/// a deck for a reason the probes do not isolate, that refusal is returned as <see cref="VCardDeckRule.Other"/> with
/// its sentence, so an editor never calls a deck ready that a room would refuse.
/// </para>
/// </remarks>
public static class VCardDeckCheck
{
    /// <summary>Every open point of a deck given as card ids with copies, in rule order.</summary>
    public static IReadOnlyList<VCardDeckProblem> Check(VCardFormat format, VCardCatalog catalogue,
        IEnumerable<(string Id, int Count)> deck)
    {
        ArgumentNullException.ThrowIfNull(format);
        ArgumentNullException.ThrowIfNull(catalogue);
        ArgumentNullException.ThrowIfNull(deck);
        var cards = new List<VCardCard>();
        var unknown = new List<VCardDeckProblem>();
        foreach (var (id, count) in deck)
        {
            if (count <= 0) continue;
            if (catalogue.Find(id) is not { } card)
            {
                unknown.Add(new VCardDeckProblem(VCardDeckRule.UnknownCard,
                    $"The deck names '{id}', which the catalogue does not contain.", Count: count, CardId: id, CardName: id));
                continue;
            }
            for (var copy = 0; copy < count; copy++) cards.Add(card);
        }
        if (unknown.Count > 0)
        {
            // A deck with a card nobody can resolve is refused by the rules before any other question
            // (VCardRules.ValidateDeckForConfiguration); the remaining cards are still judged for the editor.
            return unknown.Concat(Check(format, cards)).ToArray();
        }
        return Check(format, cards);
    }

    /// <summary>Every open point of a deck given as one entry per copy, in rule order.</summary>
    public static IReadOnlyList<VCardDeckProblem> Check(VCardFormat format, IReadOnlyList<VCardCard> deck)
    {
        ArgumentNullException.ThrowIfNull(format);
        ArgumentNullException.ThrowIfNull(deck);
        var problems = new List<VCardDeckProblem>();
        var open = format with
        {
            DeckSize = deck.Count,
            MinimumPowerLevel8Count = 0,
            MaxElementsPerDeck = int.MaxValue,
            MaxCopies = int.MaxValue,
            MaxMascotCopies = int.MaxValue,
        };

        // 5.1.0.1 alone: the real size, every other limit open.
        if (VCardDeckValidator.Validate(open with { DeckSize = format.DeckSize }, deck) is { } size)
            problems.Add(new VCardDeckProblem(VCardDeckRule.DeckSize, size, Count: deck.Count, Limit: format.DeckSize));

        // A card without a playable printing, one card at a time so each one is named.
        var playable = new List<VCardCard>(deck.Count);
        foreach (var group in deck.GroupBy(card => card.Id, StringComparer.Ordinal))
        {
            var card = group.First();
            if (VCardDeckValidator.Validate(open with { DeckSize = 1 }, new[] { card }) is { } unplayable)
                problems.Add(new VCardDeckProblem(VCardDeckRule.NoPlayablePrinting, unplayable, Count: group.Count(),
                    CardId: card.Id, CardName: card.Name, Kind: card.Kind));
            else
                playable.AddRange(group);
        }

        // The rules after it, each on its own, over the cards the validator would get past the playability check.
        var rest = open with { DeckSize = playable.Count };
        if (VCardDeckValidator.Validate(rest with { MinimumPowerLevel8Count = format.MinimumPowerLevel8Count }, playable) is { } pl8)
            problems.Add(new VCardDeckProblem(VCardDeckRule.PowerLevel8, pl8, Limit: format.MinimumPowerLevel8Count));

        if (VCardDeckValidator.Validate(rest with { MaxElementsPerDeck = format.MaxElementsPerDeck }, playable) is { } elements)
        {
            // The Elements the sentence lists, picked by the validator itself (Neutral is exempt, 5.1.1.2).
            var used = VCardDeckValidator.CountedElements(playable).ToArray();
            problems.Add(new VCardDeckProblem(VCardDeckRule.Elements, elements, Count: used.Length,
                Limit: format.MaxElementsPerDeck, Elements: used));
        }

        foreach (var group in playable.GroupBy(card => card.Id, StringComparer.Ordinal))
        {
            var copies = group.ToArray();
            var probe = rest with { DeckSize = copies.Length, MaxCopies = format.MaxCopies, MaxMascotCopies = format.MaxMascotCopies };
            if (VCardDeckValidator.Validate(probe, copies) is { } tooMany)
                problems.Add(new VCardDeckProblem(VCardDeckRule.Copies, tooMany, Count: copies.Length,
                    Limit: format.MaxCopiesFor(copies[0].Kind), CardId: copies[0].Id, CardName: copies[0].Name, Kind: copies[0].Kind));
        }

        // The validator's verdict on the whole deck is the one that counts.
        var verdict = VCardDeckValidator.Validate(format, deck);
        if (verdict is null) return Array.Empty<VCardDeckProblem>();
        if (problems.Count == 0) problems.Add(new VCardDeckProblem(VCardDeckRule.Other, verdict));
        return problems;
    }
}
