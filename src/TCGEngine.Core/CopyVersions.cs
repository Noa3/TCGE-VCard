// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;

namespace TCGEngine.Core;

/// <summary>
/// A deck source whose cards come in versions of their own - another rarity, another edition - that a player may pick for
/// the copies of a deck.
/// </summary>
/// <remarks>
/// <b>Cosmetic.</b> A version says how a copy looks and never what it does: no rule, no bot and no deck check reads it.
/// It travels where a foil finish travels (<see cref="CardView.Finish"/>), so only with a card a player may see.
/// </remarks>
public interface ICopyVersions
{
    /// <summary>
    /// The versions this card exists in beside its ordinary copy, as finish values (<see cref="CardFinish.IsVersion"/>),
    /// in the order an editor offers them; empty for a card without any and for an unknown id.
    /// </summary>
    IReadOnlyList<string> VersionsOf(string cardId);
}

/// <summary>
/// The lines of a deck text that say which copies have which version: <c># VERSION: 3 &lt;game&gt;:aw-228 secret-rare</c>.
/// </summary>
/// <remarks>
/// Written as comments on purpose. Every reader of deck texts skips a line that starts with <c>#</c>, so a program or a
/// server from before the versions reads the same deck and shows ordinary copies, instead of refusing the card line.
/// </remarks>
public static class CopyVersions
{
    /// <summary>How such a line starts.</summary>
    public const string Header = "# VERSION:";

    /// <summary>One line: how many copies of which card have which version (a finish value).</summary>
    public readonly record struct Line(int Count, string CardId, string Finish);

    /// <summary>Reads one line of a deck text; false for every other line, a comment included.</summary>
    public static bool TryRead(string text, out Line line)
    {
        line = default;
        if (text is null || text.Length > 200 || !text.StartsWith(Header, StringComparison.OrdinalIgnoreCase)) return false;
        var parts = text[Header.Length..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 3 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var count) || count < 1) return false;
        var finish = CardFinish.VersionPrefix + parts[2].ToLowerInvariant();
        if (!CardFinish.IsVersion(finish)) return false;
        line = new Line(count, parts[1], finish);
        return true;
    }

    /// <summary>The text of one line, without a line end.</summary>
    public static string Write(Line line) =>
        $"{Header} {line.Count.ToString(CultureInfo.InvariantCulture)} {line.CardId} {line.Finish[CardFinish.VersionPrefix.Length..]}";

    /// <summary>
    /// The copies per version one card of a deck gets from these lines: only versions the card exists in, and never more
    /// than the deck has copies. In the order of the source; the copies left over are ordinary.
    /// </summary>
    public static IReadOnlyList<(string Finish, int Count)> Keep(ICopyVersions source, string cardId, int copies, IEnumerable<Line> lines)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(lines);
        var asked = lines.Where(line => string.Equals(line.CardId, cardId, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (asked.Length == 0) return Array.Empty<(string, int)>();
        var offered = source.VersionsOf(cardId);
        var kept = new Dictionary<string, int>(StringComparer.Ordinal);
        var left = copies;
        foreach (var line in asked)
        {
            if (left <= 0) break;
            if (!offered.Contains(line.Finish, StringComparer.Ordinal)) continue;
            var count = Math.Min(left, line.Count);
            kept[line.Finish] = kept.GetValueOrDefault(line.Finish) + count;
            left -= count;
        }
        return offered.Where(kept.ContainsKey).Select(finish => (finish, kept[finish])).ToArray();
    }

    /// <summary>
    /// Puts the versions of a whole deck where a seat's finishes are kept: a card whose copies are all alike into
    /// <paramref name="finishes"/>, one whose copies differ into <paramref name="mixed"/>, one entry per copy.
    /// </summary>
    public static void Collect(ICopyVersions source, IReadOnlyDictionary<string, int> copiesOf, IReadOnlyList<Line> lines,
        IDictionary<string, string> finishes, IDictionary<string, IReadOnlyList<string>> mixed)
    {
        ArgumentNullException.ThrowIfNull(copiesOf);
        if (lines is not { Count: > 0 }) return;
        foreach (var (id, copies) in copiesOf)
        {
            var kept = Keep(source, id, copies, lines);
            if (kept.Count == 0) continue;
            var ordinary = copies - kept.Sum(copy => copy.Count);
            if (ordinary == 0 && kept.Count == 1) finishes[id] = kept[0].Finish;
            else mixed[id] = Enumerable.Repeat(CardFinish.None, ordinary)
                .Concat(kept.SelectMany(copy => Enumerable.Repeat(copy.Finish, copy.Count))).ToArray();
        }
    }
}
