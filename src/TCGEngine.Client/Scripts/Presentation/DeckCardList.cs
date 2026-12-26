// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// A player's own list of card restrictions: a house rule, a club list, an imported Forbidden / Limited list.
/// </summary>
/// <remarks>
/// <para>
/// <b>Kept by the client, judged by the rules.</b> This type stores a list, edits it and reads the two file
/// shapes players pass around. It never decides whether a deck obeys the list: an <c>Apply</c> overload per game hands
/// the list to the game's own format object, and the deck editor then asks that game's deck source exactly as it does
/// for a built-in format.
/// </para>
/// <para>
/// <b>One file shape.</b> A list is written as the JSON object the rules module's list reader takes, and read back
/// through that reader, so a file made here is one the rules module accepts as it is.
/// </para>
/// <para>
/// <b>A game offers what its module can enforce.</b> One game knows any number of copies per card, another only
/// banned cards; <see cref="LevelsFor"/> says which, and the editor does not offer a level the game would ignore.
/// </para>
/// </remarks>
public sealed record DeckCardList
{
    private static readonly (string Field, int Copies)[] Groups = { ("forbidden", 0), ("limited", 1), ("semiLimited", 2) };

    /// <summary>The list's own name, as its author wrote it.</summary>
    public string Name { get; init; } = "";

    /// <summary>
    /// Copies of a card the list does not mention. <c>null</c> leaves that to the format; 0 makes the list a
    /// whitelist, 1 a list of one copy each.
    /// </summary>
    public int? DefaultLimit { get; init; }

    /// <summary>Allowed copies by card name or card number.</summary>
    public IReadOnlyDictionary<string, int> Limits { get; init; } = new Dictionary<string, int>(StringComparer.Ordinal);

    /// <summary>How many cards the list holds at exactly this many copies.</summary>
    public int CountAt(int copies) => Limits.Count(entry => entry.Value == copies);

    /// <summary>The copy counts a list can set for one card of this game; empty for a game without lists.</summary>
    public static IReadOnlyList<int> LevelsFor(string? gameId) =>
        Array.Empty<int>();

    /// <summary>
    /// The copy counts the editor offers for one card of this list in a game: what the game's module can
    /// enforce and, where the list holds unnamed cards below the format's cap, the cap itself - under a
    /// whitelist that is how a card is allowed.
    /// </summary>
    public IReadOnlyList<int> LevelsIn(string? gameId, int? formatCap)
    {
        var levels = LevelsFor(gameId);
        return levels.Contains(1) && DefaultLimit is { } fallback && formatCap is { } cap && fallback < cap && !levels.Contains(cap)
            ? levels.Append(cap).ToArray() : levels;
    }

    /// <summary>What of a list a game's rules module does not apply.</summary>
    /// <param name="Entries">Entries whose number the module has no rule for.</param>
    /// <param name="Default">The list sets a number for the cards it does not name, and the module does not read it.</param>
    public readonly record struct Ignored(int Entries, bool Default);

    /// <summary>
    /// What a game's module leaves out of this list, so that the editor can say so instead of showing it as
    /// in force.
    /// </summary>
    public Ignored IgnoredBy(string? gameId)
    {
        var levels = LevelsFor(gameId);
        // A module that limits a card to one copy takes any number, and a default with it.
        if (levels.Contains(1)) return new Ignored(0, false);
        return new Ignored(Limits.Count(entry => !levels.Contains(entry.Value)), DefaultLimit is not null);
    }

    // ---------------------------------------------------------------- one card

    /// <summary>The list's own number for a card, or <c>null</c> when the list does not name it.</summary>
    /// <remarks>The card number is asked before the name, the order the rules module resolves an entry in.</remarks>
    public int? EntryFor(CardDefinition card)
    {
        ArgumentNullException.ThrowIfNull(card);
        return Limits.TryGetValue(card.Id, out var byNumber) ? byNumber
            : Limits.TryGetValue(card.Name, out var byName) ? byName : null;
    }

    /// <summary>
    /// The list with this card set to <paramref name="copies"/>, or taken off the list for <c>null</c>. The
    /// entry is written under the printed name, which covers every printing of the card.
    /// </summary>
    public DeckCardList With(CardDefinition card, int? copies)
    {
        ArgumentNullException.ThrowIfNull(card);
        if (copies is < 0) throw new ArgumentOutOfRangeException(nameof(copies));
        var limits = new Dictionary<string, int>(Limits, StringComparer.Ordinal);
        limits.Remove(card.Id);
        limits.Remove(card.Name);
        if (copies is { } allowed) limits[card.Name] = allowed;
        return this with { Limits = limits };
    }

    /// <summary>The list without the entry written under exactly this key; the same list when there is none.</summary>
    public DeckCardList Without(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (!Limits.ContainsKey(key)) return this;
        var limits = new Dictionary<string, int>(Limits, StringComparer.Ordinal);
        limits.Remove(key);
        return this with { Limits = limits };
    }

    /// <summary>
    /// Rewrites every key to the printed name of the card it resolves to, and names the keys that resolve to
    /// nothing. Where two keys name the same card, the lower number stays.
    /// </summary>
    /// <remarks>
    /// The rules module matches an entry by card number or by the exact printed name. A list typed by hand or
    /// taken from another program says "alpha dragon" or a number with leading zeros; resolved once here, it
    /// says what the module will match, and what could not be resolved is shown instead of silently allowed.
    /// </remarks>
    public (DeckCardList List, IReadOnlyList<string> Unresolved) Canonical(Func<string, CardDefinition?> find)
    {
        ArgumentNullException.ThrowIfNull(find);
        var limits = new Dictionary<string, int>(StringComparer.Ordinal);
        var unresolved = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var (key, copies) in Limits)
        {
            var card = find(key);
            if (card is null) unresolved.Add(key);
            var name = card?.Name ?? key;
            limits[name] = limits.TryGetValue(name, out var known) ? Math.Min(known, copies) : copies;
        }
        return (this with { Limits = limits }, unresolved.ToArray());
    }

    // ---------------------------------------------------------------- files

    /// <summary>Reads a list from the JSON shape of the rules module.</summary>
    /// <exception cref="InvalidDataException">The text is not such a list; the message says why.</exception>
    public static DeckCardList FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        try
        {
            var module = (Name: "", Limits: new Dictionary<string, int>());
            throw new InvalidDataException("This edition reads no card lists.");
            using var document = JsonDocument.Parse(json);
            int? fallback = document.RootElement.TryGetProperty("defaultLimit", out var value)
                && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var copies) && copies >= 0 ? copies : null;
            return new DeckCardList
            {
                Name = module.Name, DefaultLimit = fallback,
                Limits = new Dictionary<string, int>(module.Limits, StringComparer.Ordinal),
            };
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or ArgumentException or FormatException)
        {
            throw new InvalidDataException(ex.Message, ex);
        }
    }

    /// <summary>Writes the list in the JSON shape of the rules module, sorted so that two saves of one list are equal.</summary>
    public string ToJson()
    {
        using var stream = new MemoryStream();
        var options = new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        using (var writer = new Utf8JsonWriter(stream, options))
        {
            writer.WriteStartObject();
            writer.WriteString("name", Name);
            if (DefaultLimit is { } fallback) writer.WriteNumber("defaultLimit", fallback);
            var sorted = Limits.OrderBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.Key, StringComparer.Ordinal).ToArray();
            foreach (var (field, copies) in Groups)
            {
                var keys = sorted.Where(entry => entry.Value == copies).Select(entry => entry.Key).ToArray();
                if (keys.Length == 0) continue;
                writer.WriteStartArray(field);
                foreach (var key in keys) writer.WriteStringValue(key);
                writer.WriteEndArray();
            }
            var others = sorted.Where(entry => entry.Value > 2).ToArray();
            if (others.Length > 0)
            {
                writer.WriteStartObject("limits");
                foreach (var (key, copies) in others) writer.WriteNumber(key, copies);
                writer.WriteEndObject();
            }
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    /// <summary>
    /// Reads the <c>lflist.conf</c> shape of the simulators of a game with copy limits: one list per <c>!name</c> section, one
    /// <c>number copies --comment</c> line per card, <c>$whitelist</c> for a list that allows only what it names.
    /// </summary>
    /// <remarks>
    /// Keys are the card numbers without leading zeros; <see cref="Canonical"/> turns them into names. A line
    /// that is neither a comment nor an entry is counted, not guessed at.
    /// </remarks>
    public static LflistImport FromLflist(string text, string fallbackName)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(fallbackName);
        var lists = new List<DeckCardList>();
        var skipped = 0;
        string? name = null;
        var whitelist = false;
        Dictionary<string, int>? limits = null;

        void Close()
        {
            // Three copies is no restriction in an ordinary list; in a whitelist it is what allows the card.
            var kept = limits?.Where(entry => whitelist || entry.Value < 3)
                .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);
            if (kept is { Count: > 0 })
                lists.Add(new DeckCardList { Name = name ?? fallbackName, DefaultLimit = whitelist ? 0 : null, Limits = kept });
            name = null; whitelist = false; limits = null;
        }

        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            if (line[0] == '!')
            {
                Close();
                name = line[1..].Trim() is { Length: > 0 } title ? title : fallbackName;
                continue;
            }
            if (line[0] == '$')
            {
                if (line.StartsWith("$whitelist", StringComparison.OrdinalIgnoreCase)) whitelist = true;
                continue;
            }
            var comment = line.IndexOf("--", StringComparison.Ordinal);
            var parts = (comment >= 0 ? line[..comment] : line).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2 || parts[0].Length > 12 || !parts[0].All(char.IsAsciiDigit)
                || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var copies))
            {
                skipped++;
                continue;
            }
            var number = parts[0].TrimStart('0');
            (limits ??= new Dictionary<string, int>(StringComparer.Ordinal))[number.Length == 0 ? "0" : number] = copies;
        }
        Close();
        return new LflistImport(lists, skipped);
    }

    // ---------------------------------------------------------------- applied through the rules modules



}

/// <summary>What an <c>lflist.conf</c> text held: its lists, and how many lines were neither comment nor entry.</summary>
public sealed record LflistImport(IReadOnlyList<DeckCardList> Lists, int SkippedLines);
