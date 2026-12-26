// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.RegularExpressions;
using TCGEngine.Core;

namespace TCGEngine.Core;

/// <summary>
/// Reads and writes decks as plain text files in the deck-list format players already use
/// (deck sites, deck editors and the other tools of the hobby).
///
/// The format is a header block followed by one line per card:
///
/// <code>
/// NAME: Aggro Green
/// FORMAT: Standard
/// LEADER-HEADER: NONE
///
/// 4 Forest (SET) 123
/// 2 Island (SET) 42
/// 1 Mountain (SET) 22
/// </code>
///
/// LEADER-HEADER stands for <see cref="LeaderHeader"/>, the header line that names the deck's leader.
///
/// Why text and not JSON: decks are a player artefact. They get pasted between tools, edited in a
/// text editor, and diffed in version control. Requiring JSON would put a build step between a
/// player and their decklist, and the file would carry machine ids nobody reads. So the text form is
/// the canonical one, and the engine resolves printed names to its own card ids on load.
///
/// What this deliberately does not do: it does not silently drop a card it cannot resolve. A
/// decklist naming a card the pool does not have is reported as an error, because a deck that loads
/// with 20 of its 60 cards is worse than one that refuses to load.
/// </summary>
public static partial class DeckList
{
    /// <summary>The longest line a deck file may hold; no card line is that long.</summary>
    public const int MaxLineLength = 300;

    /// <summary>
    /// Takes a finish mark off the end of a card line: <c>*F*</c> for a foil copy, <c>*E*</c> for an etched one, in
    /// either case, as Moxfield and this program write it. Returns the finish and the line without the mark; a line
    /// without one comes back unchanged, with <see cref="CardFinish.None"/>.
    /// </summary>
    public static string TakeFinishMark(string line, out string rest)
    {
        ArgumentNullException.ThrowIfNull(line);
        var trimmed = line.TrimEnd();
        if (trimmed.Length >= 5 && trimmed[^1] == '*' && trimmed[^3] == '*' && char.IsWhiteSpace(trimmed[^4]))
        {
            var finish = char.ToUpperInvariant(trimmed[^2]) switch { 'F' => CardFinish.Foil, 'E' => CardFinish.Etched, _ => null };
            if (finish is not null)
            {
                rest = trimmed[..^3].TrimEnd();
                return finish;
            }
        }
        rest = line;
        return CardFinish.None;
    }

    /// <summary>One parsed deck file, before names have been resolved against the pool.</summary>
    public sealed partial record Parsed(
        string Name,
        string Format,
        string? Leader,
        IReadOnlyList<Entry> Cards,
        IReadOnlyList<string> Warnings)
    {
        public int Total => Cards.Sum(c => c.Count);

        /// <summary>
        /// The deck's Signature Spell as its <c>SIGNATURE:</c> line names it, or null when the file names none. Like the
        /// leader it is one of the deck's cards.
        /// </summary>
        public string? SignatureSpell { get; init; }

        /// <summary>The deck's second leader card as its <c>PARTNER:</c> line names it, or null.</summary>
        public string? Partner { get; init; }

        /// <summary>The finish a <c>*F*</c> or <c>*E*</c> on the <see cref="LeaderHeader"/> line asks for, or none.</summary>
        public string LeaderFinish { get; init; } = CardFinish.None;

        /// <summary>The <c># VERSION:</c> lines (<see cref="CopyVersions"/>): which copies have which version of their card.</summary>
        public IReadOnlyList<CopyVersions.Line> Versions { get; init; } = Array.Empty<CopyVersions.Line>();
    }

    /// <summary>One "4 Forest (SET) 123" line.</summary>
    public sealed record Entry(string Name, int Count, string? SetCode, string? CollectorNumber)
    {
        /// <summary>The finish the line asks for (<c>*F*</c> foil, <c>*E*</c> etched); empty for an ordinary copy.</summary>
        public string Finish { get; init; } = CardFinish.None;
    }

    /// <summary>
    /// Parses deck-list text. Blank lines and lines starting with '#' or '//' are ignored so a
    /// file can carry comments.
    /// </summary>
    public static Parsed ParseText(string text, string fallbackName = "Imported deck")
    {
        ArgumentNullException.ThrowIfNull(text);

        var name = fallbackName;
        var format = "Unknown";
        string? leader = null;
        string? signatureSpell = null;
        string? partner = null;
        var leaderFinish = CardFinish.None;
        var entries = new List<Entry>();
        var warnings = new List<string>();
        var versions = new List<CopyVersions.Line>();
        var side = new List<Entry>();
        var inSide = false;

        var lineNumber = 0;
        foreach (var raw in text.Split('\n'))
        {
            lineNumber++;
            var line = raw.Trim('\r', ' ', '\t');
            if (CopyVersions.TryRead(line, out var version)) { versions.Add(version); continue; }
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith("//", StringComparison.Ordinal))
                continue;

            if (line.StartsWith("NAME:", StringComparison.OrdinalIgnoreCase))
            {
                name = line[5..].Trim();
                continue;
            }

            if (line.StartsWith("FORMAT:", StringComparison.OrdinalIgnoreCase))
            {
                format = line[7..].Trim();
                continue;
            }

            if (line.StartsWith(LeaderHeader, StringComparison.OrdinalIgnoreCase))
            {
                // A mark on the header is the leader's: taken off, so the name is found, and decided with the
                // marks of its card lines.
                leaderFinish = TakeFinishMark(line[LeaderHeader.Length..].Trim(), out var value);
                value = value.Trim();
                leader = value.Length == 0 || value.Equals("NONE", StringComparison.OrdinalIgnoreCase)
                    ? null
                    : value;
                if (leader is null) leaderFinish = CardFinish.None;
                continue;
            }

            // The second leader card, written beside the leader line.
            if (line.StartsWith(PartnerHeader, StringComparison.OrdinalIgnoreCase))
            {
                var value = line[PartnerHeader.Length..].Trim();
                partner = value.Length == 0 || value.Equals("NONE", StringComparison.OrdinalIgnoreCase) ? null : value;
                continue;
            }

            // The Signature Spell, written beside the leader line.
            if (line.StartsWith(SignatureHeader, StringComparison.OrdinalIgnoreCase))
            {
                var value = line[SignatureHeader.Length..].Trim();
                signatureSpell = value.Length == 0 || value.Equals("NONE", StringComparison.OrdinalIgnoreCase)
                    ? null
                    : value;
                continue;
            }

            // The cards kept beside the deck stand in their own section; a main or set-aside header returns to the deck.
            if (line.Equals(SideHeader, StringComparison.OrdinalIgnoreCase)) { inSide = true; continue; }
            if (line.Equals(MainHeader, StringComparison.OrdinalIgnoreCase) || line.Equals(ExtraHeader, StringComparison.OrdinalIgnoreCase))
            { inSide = false; continue; }

            if (line.Equals("Deck", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("DECK:", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("SIDEBOARD:", StringComparison.OrdinalIgnoreCase))
            {
                // Recognised so a pasted list with a sideboard section does not become a pile of
                // unparseable card lines. The main deck is what the engine plays.
                continue;
            }

            if (TryParseEntry(line, out var entry, out var problem))
                (inSide ? side : entries).Add(entry!);
            else if (problem is not null)
                warnings.Add($"line {lineNumber}: {problem}");
        }

        if (entries.Count == 0)
            warnings.Add("The file contains no card lines.");

        return new Parsed(name, format, leader, entries, warnings)
        {
            SignatureSpell = signatureSpell,
            Partner = partner,
            LeaderFinish = leaderFinish,
            Versions = versions,
            Side = side,
        };
    }

    /// <summary>
    /// The header line that names a deck's Signature Spell, beside the <see cref="LeaderHeader"/> line. Written only for
    /// a deck that has one.
    /// </summary>
    public const string SignatureHeader = "SIGNATURE:";

    /// <summary>The header of the deck's second leader card.</summary>
    public const string PartnerHeader = "PARTNER:";

    /// <summary>
    /// The header line that names a deck's leader, or NONE. Every saved deck carries it, of every game: its words are
    /// the file format's and stay as they are, or no saved deck opens again.
    /// </summary>
    public const string LeaderHeader = "COMMANDER:";

    // A trailing "(SET) 123". Matched without backtracking: the name before it, the blanks around the parentheses and
    // the blanks at the end can share a run of blanks in every way, which a backtracking matcher tries one by one
    // (16 ms for one line of 300 characters, seconds for a pasted text full of them).
    private static readonly Regex SetSuffix = new(@"^(.*?)\s*\(([^\)]+)\)\s*(\S+)?\s*$", RegexOptions.NonBacktracking);

    /// <summary>
    /// Parses one card line. The canonical shape is "4 Forest (LEA) 123", but a set code and
    /// collector number are both optional because plenty of tools omit one or both.
    /// </summary>
    private static bool TryParseEntry(string line, out Entry? entry, out string? problem)
    {
        entry = null;
        problem = null;

        // No card line is that long, and a line no tool writes is not looked at.
        if (line.Length > MaxLineLength)
        {
            problem = $"longer than {MaxLineLength} characters - no card line is that long, so it was not read";
            return false;
        }

        // A copied text export may use "4x Forest"; the suffix does not change the quantity.
        var match = Regex.Match(line, @"^(\d+)[xX]?\s+(.+)$");
        if (!match.Success)
        {
            problem = $"cannot read '{line}' - expected a count followed by a card name, e.g. '4 Forest (LEA) 123'";
            return false;
        }

        if (!int.TryParse(match.Groups[1].Value, out var count) || count < 1)
        {
            problem = $"'{line}' has an invalid count";
            return false;
        }

        var rest = match.Groups[2].Value.Trim();
        var finish = TakeFinishMark(rest, out rest);

        // Pull a trailing "(SET) 123" off the end if present.
        string? setCode = null;
        string? collectorNumber = null;
        var setMatch = SetSuffix.Match(rest);
        if (setMatch.Success)
        {
            rest = setMatch.Groups[1].Value.Trim();
            setCode = setMatch.Groups[2].Value.ToUpperInvariant();
            collectorNumber = setMatch.Groups[3].Success ? setMatch.Groups[3].Value : null;
        }

        if (rest.Length == 0)
        {
            problem = $"'{line}' has no card name";
            return false;
        }

        entry = new Entry(rest, count, setCode, collectorNumber) { Finish = finish };
        return true;
    }

    /// <summary>Writes a deck in the same format <see cref="ParseText"/> reads.</summary>
    /// <param name="signatureSpell">
    /// The deck's Signature Spell, or null. Written as its own header line only when there is one,
    /// so every other deck is written exactly as before.
    /// </param>
    public static string WriteText(
        string name,
        string format,
        IEnumerable<(string Name, int Count)> cards,
        string? leader = null,
        string? signatureSpell = null,
        string? partner = null)
    {
        ArgumentNullException.ThrowIfNull(cards);

        var builder = new System.Text.StringBuilder();
        builder.AppendLine($"NAME: {name}");
        builder.AppendLine($"FORMAT: {format}");
        builder.AppendLine($"{LeaderHeader} {leader ?? "NONE"}");
        if (partner is not null)
            builder.AppendLine($"{PartnerHeader} {partner}");
        if (signatureSpell is not null)
            builder.AppendLine($"{SignatureHeader} {signatureSpell}");
        builder.AppendLine();

        foreach (var (cardName, count) in cards)
            builder.AppendLine($"{count} {cardName}");

        return builder.ToString();
    }
}
