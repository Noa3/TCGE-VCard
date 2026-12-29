// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Server;

using TCGEngine.Core;
using TCGEngine.Games.VCard;

/// <summary>
/// One uploaded deck, resolved into the card ids a match deals.
/// </summary>
/// <remarks>
/// <b>Ids, not names.</b> A deck file names cards the way they are printed; the engine addresses
/// them by id. This record carries the resolved ids so a room can deal the deck without ever
/// touching a card pool - which is what lets a read-only pool deal a deck it was never told about.
/// <see cref="Leader"/> is the resolved definition id of the deck's leader, or null when the
/// file named none - so a caller can keep the explicit leader metadata without re-resolving a
/// name.
/// </remarks>
public sealed partial record ParsedDeckUpload(
    string Name,
    string Format,
    string? Leader,
    IReadOnlyList<string> CardIds)
{
    /// <summary>
    /// The resolved definition id of the deck's Signature Spell, or null when the text names none. Like
    /// <see cref="Leader"/> it is one of <see cref="CardIds"/>, held once.
    /// </summary>
    public string? SignatureSpell { get; init; }

    /// <summary>The resolved definition id of the deck's second leader card, or null; one of <see cref="CardIds"/>.</summary>
    public string? Partner { get; init; }

    /// <summary>
    /// The finish of the deck's copies by card id, for every printing whose copies share one finish that is not
    /// ordinary: what the file asked for where the printing was offered in it, and a printing's only finish where it
    /// has no ordinary copy.
    /// </summary>
    /// <remarks>Cosmetic, shown to every player; never a reason to refuse a deck.</remarks>
    public IReadOnlyDictionary<string, string> Finishes { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>
    /// The finish of each copy by card id, for every printing whose copies differ (two foil copies beside two
    /// ordinary ones): one entry per copy, ordinary ones first.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> MixedFinishes { get; init; } =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

    /// <summary>The lines whose foil or etched mark the copies do not get, as the editor lists them; said to the uploader.</summary>
    public IReadOnlyList<string> FinishesNotKept { get; init; } = Array.Empty<string>();

    /// <summary>The lines whose printing the catalogue does not list, as the file writes them; another printing of the same card is dealt.</summary>
    public IReadOnlyList<string> PrintingsReplaced { get; init; } = Array.Empty<string>();
}

/// <summary>
/// Reads an uploaded deck-list text into the card ids of one game, generically and without side
/// effects.
/// </summary>
/// <remarks>
/// <para>
/// <b>Generic, from the text's shape rather than the game's.</b> The grammar used here is the
/// deck-list grammar every tool writes - a count, a card name, optional set and number markers, and
/// the known section headers. Reading a deck through it does not route the deck to one game: which
/// cards exist, and what a name means, is answered entirely by the <see cref="IDeckSource"/> the
/// caller hands in. Every game's source reads the same lines.
/// </para>
/// <para>
/// <b>Fail closed, never merge.</b> A warning, an unreadable line, an unknown card, an oversized
/// input or a sideboard/extra section is a refusal with a reason - not a shorter deck. A deck that
/// quietly loses a line is a game that starts with cards nobody chose and a player finds out
/// mid-match. Sideboard and extra sections are refused rather than folded into the main deck, for
/// the same reason: the deck a seat is dealt has to be the deck the file named.
/// </para>
/// <para>
/// <b>Read-only.</b> Nothing is registered and no pool is mutated. The result is a value; the caller
/// decides what to do with it.
/// </para>
/// </remarks>
public static partial class UploadedDeckParser
{
    /// <summary>The largest deck text that is read at all. Matches the store's own cap.</summary>
    public const int MaxDeckCharacters = 100_000;

    /// <summary>
    /// The most cards a single uploaded deck may resolve to. A backstop against a line whose count
    /// is a plausible-looking number that would allocate an unbounded list.
    /// </summary>
    public const int MaxCards = 2_000;

    /// <summary>
    /// Reads <paramref name="text"/> into card ids for the game behind <paramref name="source"/>.
    /// </summary>
    /// <param name="name">The name to use when the file names none.</param>
    /// <returns>
    /// True with a deck, or false with the reason the deck cannot be dealt. Never a partial deck.
    /// </returns>
    public static bool TryParse(
        IDeckSource source,
        string name,
        string text,
        out ParsedDeckUpload? deck,
        out string? error)
    {
        deck = null;
        error = null;

        if (source is null)
        {
            error = "No card source for this deck.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            error = "The deck is empty.";
            return false;
        }

        if (text.Length > MaxDeckCharacters)
        {
            error = $"The deck is larger than {MaxDeckCharacters} characters.";
            return false;
        }

        DeckFormats.Parsed parsed;
        if (source is VCardDeckSource)
        {
            // VCard decks are this engine's own files, read by the reader the deck workshop writes for.
            if (!TryReadVCard(text, string.IsNullOrWhiteSpace(name) ? "Imported deck" : name.Trim(), out parsed, out error))
                return false;
        }
        else
        {
            error = "This server reads no deck text of that game.";
            return false;
        }


        // Every warning is fatal. An unread line, an invalid count and an empty file are all the
        // same answer here: the deck is not what the file said, so it is not dealt.
        if (parsed.Warnings.Count > 0)
        {
            error = parsed.Warnings[0];
            return false;
        }

        if (text.Split('\n').Any(line => line.Trim().StartsWith("FORMAT:", StringComparison.OrdinalIgnoreCase))
            && !parsed.Format.Equals(source.FormatName, StringComparison.OrdinalIgnoreCase))
        {
            error = "The deck's explicit format does not match the room format.";
            return false;
        }

        // A sideboard or extra section is refused, never merged into the main deck. The cards a
        // seat is dealt have to be the main deck the file described.
        if (parsed.Sideboard.Count > 0)
        {
            error = "The deck carries a sideboard or extra section, which is not supported here.";
            return false;
        }

        // Counted in long, with the bound checked as we go. The parsed total is a Sum of ints and
        // would overflow on its own - which is exactly the "overflow count" this refuses.
        long total = 0;
        foreach (var entry in parsed.Cards)
        {
            if (entry.Count < 1)
            {
                error = $"The deck names '{entry.Name}' with an invalid count.";
                return false;
            }

            total += entry.Count;
            if (total > MaxCards)
            {
                error = $"The deck holds more than {MaxCards} cards.";
                return false;
            }
        }

        if (total < 1)
        {
            error = "The deck contains no cards.";
            return false;
        }

        var lookup = new Lookup(source);
        var cardIds = new List<string>((int)total);
        var replaced = new List<string>();
        var asked = new Dictionary<string, List<(string Finish, int Count, string Line)>>(StringComparer.Ordinal);
        void Ask(string id, string finish, int count, string line)
        {
            if (!asked.TryGetValue(id, out var list)) asked[id] = list = new();
            list.Add((finish, count, line));
        }

        foreach (var entry in parsed.Cards)
        {
            if (!lookup.TryResolve(entry, out var id, out var standIn))
            {
                error =
                    VCardRefusal(source, entry) ??
                    (entry.SetCode is not null || entry.CollectorNumber is not null
                    ? $"The deck names an unavailable or ambiguous printing: '{entry.Name}' ({entry.SetCode}) {entry.CollectorNumber}."
                    : $"The deck names a card this game does not have: '{entry.Name}'.");
                return false;
            }

            for (var i = 0; i < entry.Count; i++)
                cardIds.Add(id!);
            if (standIn)
                replaced.Add(entry.Name + (entry.SetCode is null ? string.Empty : $" ({entry.SetCode})")
                    + (entry.CollectorNumber is null ? string.Empty : $" {entry.CollectorNumber}"));
            // The printing as the catalogue names it, not as the reader lowered the line's set.
            Ask(id!, entry.Finish, entry.Count, entry.SetCode is null && entry.CollectorNumber is null ? entry.Name
                : lookup.Definition(id!) is { } printed ? $"{printed.Name} ({printed.SetCode}) {printed.CollectorNumber}".TrimEnd()
                : entry.Name + (entry.SetCode is null ? string.Empty : $" ({entry.SetCode})")
                    + (entry.CollectorNumber is null ? string.Empty : $" {entry.CollectorNumber}"));
        }

        // The leader is resolved to its definition id and included once - the same behaviour the
        // deck editor has, so a deck that also lists its leader in the body is not dealt two copies,
        // and the caller keeps the leader as an id rather than a name.
        string? leaderId = null;
        if (parsed.Leader is { Length: > 0 } leaderName)
        {
            if (!lookup.TryResolve(leaderName, out leaderId))
            {
                error = $"The deck names a card this game does not have: '{leaderName}'.";
                return false;
            }

            if (lookup.LeaderPrintingConflicts(leaderId!, parsed.Cards))
            {
                error = $"The deck names a card this game does not have: '{leaderName}'.";
                return false;
            }
            if (!cardIds.Contains(leaderId!))
                cardIds.Add(leaderId!);
            if (parsed.LeaderFinish.Length > 0)
                Ask(leaderId!, parsed.LeaderFinish, 1, DeckList.LeaderHeader + " " + leaderName);
        }

        // The Signature Spell the same way: resolved to its id and dealt once. Only a format with one
        // takes it; any other refuses the deck rather than dealing it without the designation it names.
        string? signatureId = null;
        string? partnerId = null;

        // A headerless list adopts its selected source, not the shared grammar's default format.
        // Matching explicit headers use that same canonical identity, regardless of casing.
        // A finish is checked against the printings that exist, not taken from the file: every player sees it.
        // Decided line by line as in the editor, and only for a game whose printings have finishes.
        var finishes = new Dictionary<string, string>(StringComparer.Ordinal);
        var mixed = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        var notKept = new List<string>();
        var copiesOf = cardIds.GroupBy(id => id, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        notKept.AddRange(asked.Values.SelectMany(lines => lines).Where(line => CardFinish.Sanitize(line.Finish).Length > 0).Select(line => line.Line));

        // The versions of the copies, only those the catalogue lists as playable for the card.
        if (source is ICopyVersions versions) CopyVersions.Collect(versions, copiesOf, parsed.Versions, finishes, mixed);

        deck = new ParsedDeckUpload(parsed.Name, source.FormatName, leaderId, cardIds)
        {
            SignatureSpell = signatureId,
            Partner = partnerId,
            Finishes = finishes,
            MixedFinishes = mixed,
            FinishesNotKept = notKept,
            PrintingsReplaced = replaced,
        };
        return true;
    }

    /// <summary>
    /// A name-to-id index over one game, built once per parse and never stored.
    /// </summary>
    /// <remarks>
    /// <b>Exact id first, the game's own lookup second, the game's list by name third.</b> A deck
    /// file may print a card id or a printed name, and a game's own <c>Find</c> is the authority on
    /// the latter - it knows about printings and normalisation. That lookup is trusted only when the
    /// id it returns is one this game actually offers; a source whose <c>Find</c> disagrees with its
    /// own <c>All</c> falls through to a plain name scan rather than producing an id the room cannot
    /// deal.
    /// </remarks>
    private sealed class Lookup
    {
        private readonly IDeckSource _source;
        private readonly Dictionary<string, CardDefinition> _byId = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _byName = new(StringComparer.OrdinalIgnoreCase);
        private readonly DeckPrintingLookup _printings;

        public Lookup(IDeckSource source)
        {
            _source = source;
            _printings = new DeckPrintingLookup(source.All, source.SetNamesFor);

            foreach (var definition in source.All)
            {
                if (string.IsNullOrEmpty(definition.Id))
                    continue;

                _byId.TryAdd(definition.Id, definition);
                _byName.TryAdd(definition.Name, definition.Id);

            }
        }

        public CardDefinition? Definition(string id) => _byId.GetValueOrDefault(id);

        public bool TryResolve(DeckFormats.Entry entry, out string? id, out bool standIn)
        {
            standIn = false;
            if (entry.SetCode is null && entry.CollectorNumber is null)
                return TryResolve(entry.Name, out id);

            id = _printings.FindOrStandIn(entry.Name, entry.SetCode, entry.CollectorNumber, _source.StandInFor, out standIn)?.Id;
            return id is not null;
        }

        public bool LeaderPrintingConflicts(string leaderId, IEnumerable<DeckFormats.Entry> entries) =>
            _printings.ConflictsWithLeader(leaderId,
                entries.Select(entry => TryResolve(entry, out var id, out _) && id is not null ? _byId[id] : null));

        public bool TryResolve(string printed, out string? id)
        {
            id = null;

            if (string.IsNullOrWhiteSpace(printed))
                return false;

            var wanted = printed.Trim();

            // An exact id, because a deck that carries ids must keep them.
            if (_byId.TryGetValue(wanted, out var exact))
            {
                id = exact.Id;
                return true;
            }

            // The game's own name lookup, trusted only for an id this game actually offers.
            var found = _source.Find(wanted);
            if (found is not null && _byId.ContainsKey(found.Id))
            {
                id = found.Id;
                return true;
            }

            // A VCard name stands for several cards (an evolution line shares it); only an id or set and number
            // name one, so the first card of a name is never taken for it.
            if (_source is VCardDeckSource)
                return false;

            // The game's own list by name, for a source whose lookup was not the authority.
            return _byName.TryGetValue(wanted, out id);
        }
    }
}
