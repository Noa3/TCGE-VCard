// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using System.Text;

namespace TCGEngine.Server;

/// <summary>How a word is treated. A pattern may carry several levels when two sections hold it.</summary>
[Flags]
public enum WordLevel
{
    None = 0,
    /// <summary>Replaced by asterisks; the message goes on.</summary>
    Mask = 1,
    /// <summary>The message or name is refused.</summary>
    Block = 2,
    /// <summary>Refused in names only.</summary>
    Name = 4,
}

/// <summary>The answer of <see cref="TextPolicy.Judge"/>.</summary>
public enum NameVerdict
{
    Ok,
    /// <summary>A word of either level is in the name.</summary>
    Blocked,
    /// <summary>The name poses as staff (Admin, Moderator, System, Operator, Betreiber, ...).</summary>
    Reserved,
    /// <summary>The name is, or looks like, an operator's.</summary>
    Impersonation,
}

/// <summary>One place in a text that the list holds. The range is in the characters of the text as given.</summary>
public readonly record struct WordHit(WordLevel Level, int Start, int End);

/// <summary>
/// The list of blocked words, and the way a text is read against it (see <c>blocked-words.txt</c> for the file's format).
/// </summary>
/// <remarks>
/// <para><b>Entries are literals.</b> Nothing in the file is compiled into a pattern: an entry is folded
/// (<see cref="Folding"/>) into a short string and all of them go into one Aho-Corasick automaton, so reading a text costs time in
/// proportion to its length, whatever the file holds and however a text is written. There is no timeout because nothing can run
/// away.</para>
/// <para><b>What is seen through.</b> Case, accents, full-width and look-alike letters, digits and signs used for letters,
/// separators and repeated letters. A repeated letter is only forgiven where the entry has it once: "nigger" asks for its two
/// g, so the country Niger is not a hit, while "niggger" is.</para>
/// </remarks>
public sealed class TextPolicy
{
    private static readonly TextPolicy BuiltIn = LoadBuiltIn();
    private static volatile WordListFiles? _source;

    /// <summary>The list in use: the file the operator named when there is one (read again when it changes), else the shipped one.</summary>
    public static TextPolicy Active => _source?.Current ?? BuiltIn;

    /// <summary>The list that ships with the server.</summary>
    public static TextPolicy Shipped => BuiltIn;

    internal static void Use(WordListFiles? source) => _source = source;

    private readonly Pattern[] _patterns;
    private readonly Node[] _nodes;
    private readonly HashSet<string> _allowed;

    private readonly string[] _reservedLatin, _reservedCjk;

    /// <summary>Number of different entries (a wildcard variant is not counted).</summary>
    public int EntryCount { get; }

    internal TextPolicy(WordList shipped, WordList? own)
    {
        var allow = new HashSet<string>(StringComparer.Ordinal);
        foreach (var list in new[] { shipped, own })
            if (list is not null)
                foreach (var word in list.Allow) allow.Add(Folding.Key(word));
        _allowed = allow;

        var byKey = new Dictionary<string, Pattern>(StringComparer.Ordinal);
        var sources = new HashSet<string>(StringComparer.Ordinal);
        foreach (var list in new[] { shipped, own })
        {
            if (list is null) continue;
            foreach (var (level, raw) in list.Entries)
            {
                if (level == WordLevel.None) continue;
                var made = Pattern.From(raw, level);
                if (made is null || allow.Contains(made[0].Source)) continue;
                sources.Add(made[0].Source);
                foreach (var pattern in made)
                {
                    var key = pattern.Key;
                    if (byKey.TryGetValue(key, out var seen)) seen.Level |= pattern.Level;
                    else byKey.Add(key, pattern);
                }
            }
        }
        var reservedLatin = new List<string>(); var reservedCjk = new List<string>();
        foreach (var list in new[] { shipped, own })
            if (list is not null)
                foreach (var word in list.Reserved)
                {
                    if (allow.Contains(Folding.Key(word))) continue;
                    var letters = new string(Folding.Fold(word, false).C);
                    (word.Any(ch => ch >= 0x2E80) ? reservedCjk : reservedLatin).Add(letters);
                }
        _reservedLatin = reservedLatin.Distinct().ToArray(); _reservedCjk = reservedCjk.Distinct().ToArray();
        EntryCount = sources.Count;
        _patterns = byKey.Values.ToArray();
        _nodes = Automaton.Build(_patterns);
    }

    /// <summary>Parses a list as the file holds it. Throws <see cref="FormatException"/> naming line numbers, never the text.</summary>
    public static TextPolicy Parse(string shipped, string? own = null) =>
        new(WordList.Parse(shipped), own is null ? null : WordList.Parse(own));

    /// <summary>The shipped list plus an operator's additions and exceptions.</summary>
    public static TextPolicy Parse(WordList own) => new(WordList.Shipped, own);

    private static TextPolicy LoadBuiltIn() => new(WordList.Shipped, null);

    // ------------------------------------------------------------------ names

    /// <summary>
    /// Whether a name may be used by somebody who is not an operator (<paramref name="operators"/> are the account names that are).
    /// A name is refused for a blocked word of either level, for posing as staff, and for looking like an operator's name.
    /// </summary>
    /// <param name="ownerMayUseOwnName">The exact name of an operator is let through (the operator's own account).</param>
    public NameVerdict Judge(string? name, IReadOnlyCollection<string>? operators = null, bool ownerMayUseOwnName = false)
    {
        if (string.IsNullOrWhiteSpace(name)) return NameVerdict.Ok;
        var trimmed = name.Trim();
        if (NameHoldsWord(trimmed)) return NameVerdict.Blocked;
        var stream = Folding.Fold(trimmed, false);
        var full = new string(stream.C);
        var plainEnds = TrimmedEnds(stream);
        var tokens = Tokens(stream);
        foreach (var word in _reservedLatin)
            if (full == word || plainEnds == word || tokens.Contains(word)) return NameVerdict.Reserved;
        foreach (var word in _reservedCjk)
            if (full.Contains(word, StringComparison.Ordinal)) return NameVerdict.Reserved;
        if (operators is not null)
            foreach (var op in operators)
            {
                if (ownerMayUseOwnName && string.Equals(op.Trim(), trimmed, StringComparison.OrdinalIgnoreCase)) continue;
                var opStream = Folding.Fold(op.Trim(), false);
                var opFull = new string(opStream.C);
                if (opFull.Length == 0) continue;
                if (full == opFull || tokens.Contains(opFull)
                    || (opFull.Length >= 4 ? full.Contains(opFull, StringComparison.Ordinal) : plainEnds == opFull))
                    return NameVerdict.Impersonation;
            }
        return NameVerdict.Ok;
    }

    // The letters with the decoration taken off both ends: digits, signs and x (xXAdminXx, Admin2000).
    private static string TrimmedEnds(Stream s)
    {
        var from = 0; var to = s.Units.Count;
        while (from < to && (!s.Units[from].Real || s.Units[from].C == 'x')) from++;
        while (to > from && (!s.Units[to - 1].Real || s.Units[to - 1].C == 'x')) to--;
        var sb = new StringBuilder();
        for (var i = from; i < to; i++) if (sb.Length == 0 || sb[^1] != s.Units[i].C) sb.Append(s.Units[i].C);
        return sb.ToString();
    }

    private static HashSet<string> Tokens(Stream s)
    {
        var tokens = new HashSet<string>(StringComparer.Ordinal);
        var sb = new StringBuilder();
        for (var i = 0; i < s.Units.Count; i++)
        {
            if (i > 0 && s.Units[i].Start != s.Units[i - 1].End) { if (sb.Length > 0) tokens.Add(sb.ToString()); sb.Clear(); }
            if (sb.Length == 0 || sb[^1] != s.Units[i].C) sb.Append(s.Units[i].C);
        }
        if (sb.Length > 0) tokens.Add(sb.ToString());
        return tokens;
    }

    // ------------------------------------------------------------------ reading a text

    /// <summary>Every place of the text that the list holds, at any level, in the order of their start.</summary>
    public IReadOnlyList<WordHit> Find(string text, bool nameMode = false)
    {
        if (string.IsNullOrEmpty(text) || _patterns.Length == 0) return Array.Empty<WordHit>();
        var hits = new List<WordHit>();
        var seen = new HashSet<(int, int, WordLevel)>();
        foreach (var wildcards in text.AsSpan().IndexOfAny("*#%?") >= 0 ? new[] { false, true } : new[] { false })
        {
            var stream = Folding.Fold(text, wildcards);
            Scan(text, stream, nameMode, substring: false, hits, seen);
        }
        hits.Sort((a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : a.End.CompareTo(b.End));
        return hits;
    }

    /// <summary>The chat's reading: the text with masked words replaced by asterisks, and whether a blocked word is in it.</summary>
    public string Moderate(string text, out bool blocked)
    {
        blocked = false;
        var hits = Find(text);
        if (hits.Count == 0) return text;
        var chars = text.ToCharArray();
        var changed = false;
        foreach (var hit in hits)
        {
            if ((hit.Level & (WordLevel.Block)) != 0) { blocked = true; continue; }
            if ((hit.Level & WordLevel.Mask) == 0) continue;
            for (var i = hit.Start; i < hit.End; i++) chars[i] = '*';
            changed = true;
        }
        return changed ? new string(chars) : text;
    }

    /// <summary>
    /// Whether a name may be used: no word of any level in it, neither read as written nor with the separators taken out as a whole.
    /// </summary>
    public bool NameHoldsWord(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        if (Find(name, nameMode: true).Count > 0) return true;
        // "Ni gger", "xXHitlerXx": the text as one run of letters. A hit has to be a long refused word (or the whole name)
        // here, or an innocent name that happens to hold a short one would be refused.
        var hits = new List<WordHit>();
        Scan(name, Folding.Fold(name, false), nameMode: true, substring: true, hits, new HashSet<(int, int, WordLevel)>());
        return hits.Count > 0;
    }

    private void Scan(string text, Stream stream, bool nameMode, bool substring, List<WordHit> hits, HashSet<(int, int, WordLevel)> seen)
    {
        var state = 0;
        for (var j = 0; j < stream.Count; j++)
        {
            var c = stream.C[j];
            while (true)
            {
                if (_nodes[state].Next.TryGetValue(c, out var next)) { state = next; break; }
                if (state == 0) break;
                state = _nodes[state].Fail;
            }
            for (var at = _nodes[state].Output >= 0 ? state : _nodes[state].OutputLink; at > 0; at = _nodes[at].OutputLink)
            {
                foreach (var index in _nodes[at].Patterns)
                {
                    var pattern = _patterns[index];
                    var a = j - pattern.Length + 1;
                    if (a < 0) continue;
                    if (!Accepts(text, stream, a, j, pattern, nameMode, substring, out var hit)) continue;
                    if (seen.Add((hit.Start, hit.End, hit.Level))) hits.Add(hit);
                }
            }
        }
    }

    private bool Accepts(string text, Stream s, int a, int b, Pattern p, bool nameMode, bool substring, out WordHit hit)
    {
        hit = default;
        var first = s.First[a];
        var last = s.Last[b];
        var start = s.Units[first].Start;
        var end = s.Units[last].End;

        // A letter the entry has twice is not forgiven once ("niger" is no "nigger").
        for (var k = 0; k < p.Length; k++)
            if (s.Run[a + k] < p.Min[k]) return false;

        var real = false;
        for (var u = first; u <= last && !real; u++) real = s.Units[u].Real;
        if (!real) return false; // "455" is no "ass"

        if (substring)
        {
            // Names without their separators: long refused words anywhere, short ones only as the whole name.
            var whole = a == 0 && b == s.Count - 1;
            if (!whole && !((p.Level & (WordLevel.Block | WordLevel.Name)) != 0 && p.Length >= 6)) return false;
            hit = new WordHit(p.Level, start, end);
            return true;
        }

        // Separators inside a match: punctuation is free, a space only in a spelled-out word ("f u c k") or where the entry has one.
        for (var k = 1; k < p.Length; k++)
        {
            var left = s.Last[a + k - 1];
            var right = s.First[a + k];
            if (!Folding.HasSpace(text, s.Units[left].End, s.Units[right].Start)) continue;
            if (p.Break[k]) continue;
            if (s.Group[left] != 1 || s.Group[right] != 1) return false;
        }

        if (!p.OpenLeft && p.EdgeLeft && Folding.WordBefore(text, start, nameMode)) return false;
        if (!p.OpenRight && p.EdgeRight && Folding.WordAfter(text, end, nameMode)) return false;

        if (_allowed.Count > 0 && _allowed.Contains(Folding.Key(Folding.WordAround(text, start, end)))) return false;

        (start, end) = Folding.Widen(text, start, end, p.OpenLeft, p.OpenRight);
        hit = new WordHit(p.Level, start, end);
        return true;
    }

    // ------------------------------------------------------------------ patterns and the automaton

    internal sealed class Pattern
    {
        public char[] C = Array.Empty<char>();
        public int[] Min = Array.Empty<int>();
        public bool[] Break = Array.Empty<bool>();
        public bool OpenLeft, OpenRight, EdgeLeft, EdgeRight;
        public WordLevel Level;
        public string Source = string.Empty;
        public int Length => C.Length;
        public string Key => $"{new string(C)}|{string.Join(',', Min)}|{string.Join(',', Break.Select(x => x ? 1 : 0))}|{(OpenLeft ? 1 : 0)}{(OpenRight ? 1 : 0)}";

        /// <summary>The entry and, for a longer one, its variants with one vowel written as a mask character ("f*ck").</summary>
        public static List<Pattern>? From(string raw, WordLevel level)
        {
            var text = raw.Trim();
            var openLeft = text.StartsWith('*');
            var openRight = text.EndsWith('*');
            text = text.Trim('*').Trim();
            var units = Folding.Fold(text, wildcards: false);
            if (units.Count == 0) return null;
            var cjk = text.Any(ch => ch >= 0x2E80);
            if (units.Units.Count < (cjk ? 1 : 3)) return null;
            var stream = units;
            var breaks = new bool[stream.Count];
            for (var k = 1; k < stream.Count; k++)
                breaks[k] = Folding.HasSpace(text, stream.Units[stream.Last[k - 1]].End, stream.Units[stream.First[k]].Start);
            var main = new Pattern
            {
                C = stream.C[..stream.Count], Min = stream.Run[..stream.Count], Break = breaks,
                OpenLeft = openLeft, OpenRight = openRight, Level = level,
            };
            main.EdgeLeft = Folding.IsLatin(main.C[0]);
            main.EdgeRight = Folding.IsLatin(main.C[^1]);
            main.Source = new string(main.C) + "|" + string.Join(',', main.Min);
            var all = new List<Pattern> { main };
            if (!cjk && main.Length >= 4)
                for (var k = 1; k < main.Length - 1; k++)
                {
                    if (main.C[k] is not ('a' or 'e' or 'i' or 'o' or 'u') || main.Min[k] != 1) continue;
                    var variant = new Pattern
                    {
                        C = (char[])main.C.Clone(), Min = (int[])main.Min.Clone(), Break = (bool[])main.Break.Clone(),
                        OpenLeft = openLeft, OpenRight = openRight, Level = level, EdgeLeft = main.EdgeLeft, EdgeRight = main.EdgeRight,
                        Source = main.Source,
                    };
                    variant.C[k] = Folding.Wildcard;
                    all.Add(variant);
                }
            return all;
        }
    }

    internal sealed class Node
    {
        public readonly Dictionary<char, int> Next = new();
        public int Fail, Output = -1, OutputLink;
        public readonly List<int> Patterns = new(0);
    }

    internal static class Automaton
    {
        public static Node[] Build(Pattern[] patterns)
        {
            var nodes = new List<Node> { new() };
            for (var index = 0; index < patterns.Length; index++)
            {
                var at = 0;
                foreach (var c in patterns[index].C)
                {
                    if (!nodes[at].Next.TryGetValue(c, out var next))
                    {
                        next = nodes.Count; nodes.Add(new Node()); nodes[at].Next[c] = next;
                    }
                    at = next;
                }
                nodes[at].Patterns.Add(index); nodes[at].Output = index;
            }
            var queue = new Queue<int>();
            foreach (var child in nodes[0].Next.Values) queue.Enqueue(child);
            while (queue.Count > 0)
            {
                var at = queue.Dequeue();
                foreach (var (c, child) in nodes[at].Next)
                {
                    var fail = nodes[at].Fail;
                    while (fail != 0 && !nodes[fail].Next.ContainsKey(c)) fail = nodes[fail].Fail;
                    nodes[child].Fail = nodes[fail].Next.TryGetValue(c, out var target) && target != child ? target : 0;
                    var link = nodes[child].Fail;
                    nodes[child].OutputLink = nodes[link].Output >= 0 ? link : nodes[link].OutputLink;
                    queue.Enqueue(child);
                }
            }
            return nodes.ToArray();
        }
    }
}
