// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using System.Text;

namespace TCGEngine.Server;

/// <summary>One letter of a text after folding, with the place it came from.</summary>
internal readonly record struct FoldedUnit(char C, int Start, int End, bool Real);

/// <summary>
/// A text as a string of folded letters. Repeated letters are one element with a count, so a word with its letters stretched is
/// the same element string as the word itself; the count is checked against the entry afterwards.
/// </summary>
internal sealed class Stream
{
    public readonly List<FoldedUnit> Units;
    public readonly char[] C;
    public readonly int[] Run, First, Last;
    /// <summary>How many letters in a row, with nothing between them, the letter at this unit belongs to.</summary>
    public readonly int[] Group;
    public int Count => C.Length;

    public Stream(List<FoldedUnit> units, string text)
    {
        Units = units;
        Group = new int[units.Count];
        for (var i = 0; i < units.Count;)
        {
            var j = i + 1;
            while (j < units.Count && units[j].Start == units[j - 1].End) j++;
            for (var k = i; k < j; k++) Group[k] = j - i;
            i = j;
        }
        var chars = new List<char>(); var runs = new List<int>(); var first = new List<int>(); var last = new List<int>();
        for (var i = 0; i < units.Count; i++)
        {
            // The same letter twice in a row is one element with a count. Across a space only in a spelled-out word
            // ("n i g g e r"): the s that ends "as" and the s that starts "shit" are two letters of two words.
            var joins = chars.Count > 0 && chars[^1] == units[i].C && units[i].C != Folding.Wildcard
                && (!Folding.HasSpace(text, units[i - 1].End, units[i].Start) || (Group[i - 1] == 1 && Group[i] == 1));
            if (joins) { runs[^1]++; last[^1] = i; }
            else { chars.Add(units[i].C); runs.Add(1); first.Add(i); last.Add(i); }
        }
        C = chars.ToArray(); Run = runs.ToArray(); First = first.ToArray(); Last = last.ToArray();
    }

    // The element-level view an entry uses for its "group" of one: an element's unit group is read from its first/last unit.
    public int GroupOf(int element, bool end) => Group[end ? Last[element] : First[element]];
}

/// <summary>
/// Reading a text the way a person does: letters, whatever their form. In invariant-globalization builds
/// <c>string.Normalize</c> may do nothing, so every fold is a table here.
/// </summary>
internal static class Folding
{
    /// <summary>Stands for a hidden letter ("f*ck"); the list holds a variant of each longer entry with one vowel as this.</summary>
    public const char Wildcard = '\u0001';

    private static readonly Dictionary<char, string> Accents = BuildAccents();
    private static readonly Dictionary<char, char> LookAlikes = BuildLookAlikes();

    private static Dictionary<char, string> BuildAccents()
    {
        var map = new Dictionary<char, string>();
        void Add(string from, string to) { foreach (var c in from) map[c] = to; }
        Add("àáâãäåāăąǎǟǡǻȁȃȧ", "a"); Add("æǣǽ", "ae"); Add("çćĉċč", "c"); Add("ďđ", "d"); Add("èéêëēĕėęěȅȇȩ", "e");
        Add("ĝğġģǧǵ", "g"); Add("ĥħȟ", "h"); Add("ìíîïĩīĭįıǐȉȋ", "i"); Add("ĵǰ", "j"); Add("ķǩ", "k"); Add("ĺļľŀł", "l");
        Add("ñńņňǹ", "n"); Add("òóôõöøōŏőǒǫȍȏȫȭȯȱ", "o"); Add("œ", "oe"); Add("ŕŗřȑȓ", "r"); Add("śŝşšș", "s"); Add("ß", "ss");
        Add("ţťŧț", "t"); Add("ùúûüũūŭůűųǔǖǘǚǜȕȗ", "u"); Add("ŵ", "w"); Add("ýÿŷȳ", "y"); Add("źżž", "z");
        return map;
    }

    // Cyrillic and Greek letters that read as a Latin one. Only used inside a word that is read this way throughout.
    private static Dictionary<char, char> BuildLookAlikes()
    {
        var map = new Dictionary<char, char>();
        void Add(string from, string to) { for (var i = 0; i < from.Length; i++) map[from[i]] = to[i]; }
        Add("авекмнорстухіјѕёԁ", "abekmhopctyxijsed");
        Add("αβεικνορτυχηςω", "abeikvoptuxnsw");
        return map;
    }

    public static bool IsLatin(char c) => c is >= 'a' and <= 'z' or Wildcard;

    private static bool IsCyrillicOrGreek(int cp) => cp is >= 0x0370 and <= 0x03FF or >= 0x0400 and <= 0x052F;

    /// <summary>Full-width, circled, squared and mathematical letters and digits to plain ASCII; other values unchanged.</summary>
    private static int Plain(int cp)
    {
        if (cp is >= 0xFF01 and <= 0xFF5E) return cp - 0xFEE0;
        if (cp == 0x3000) return ' ';
        if (cp is >= 0x24B6 and <= 0x24CF) return 'A' + (cp - 0x24B6);
        if (cp is >= 0x24D0 and <= 0x24E9) return 'a' + (cp - 0x24D0);
        if (cp is >= 0x1F130 and <= 0x1F149) return 'A' + (cp - 0x1F130);
        if (cp is >= 0x1F150 and <= 0x1F169) return 'A' + (cp - 0x1F150);
        if (cp is >= 0x1F170 and <= 0x1F189) return 'A' + (cp - 0x1F170);
        if (cp is >= 0x1D400 and <= 0x1D6A3) { var i = (cp - 0x1D400) % 52; return i < 26 ? 'A' + i : 'a' + i - 26; }
        if (cp is >= 0x1D7CE and <= 0x1D7FF) return '0' + (cp - 0x1D7CE) % 10;
        return cp;
    }

    private static char Canon(char c) => c == 'l' ? 'i' : c;

    private static bool IsKana(int cp) => cp is >= 0x3041 and <= 0x3096;

    private const string HalfKatakana = "ヲァィゥェォャュョッーアイウエオカキクケコサシスセソタチツテトナニヌネノハヒフヘホマミムメモヤユヨラリルレロワン";

    /// <summary>Folds a text into its letters. Everything that is no letter is left out; the units remember where they were.</summary>
    public static Stream Fold(string text, bool wildcards)
    {
        var runes = new List<(int Cp, int Start, int End)>(text.Length);
        var at = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            var length = rune.Utf16SequenceLength;
            runes.Add((Plain(rune.Value), at, at + length));
            at += length;
        }

        var units = new List<FoldedUnit>(runes.Count);
        // A word is read through look-alike letters only when every Cyrillic or Greek letter in it has one: a Russian word with
        // a letter that has none stays Russian and can never hit a Latin entry.
        for (var i = 0; i < runes.Count;)
        {
            if (!IsWordCp(runes[i].Cp)) { Single(runes, i, units, false, wildcards, text); i++; continue; }
            var j = i;
            var readable = true;
            while (j < runes.Count && IsWordCp(runes[j].Cp))
            {
                var lower = Lower(runes[j].Cp);
                if (IsCyrillicOrGreek(lower) && !TryCapitalGreek(runes[j].Cp, out _) && !(lower < 0x10000 && LookAlikes.ContainsKey((char)lower)))
                    readable = false;
                j++;
            }
            for (var k = i; k < j; k++) Single(runes, k, units, readable, wildcards, text);
            i = j;
        }
        return new Stream(units, text);
    }

    private static bool IsWordCp(int cp)
    {
        if (cp < 128) return cp is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9';
        return Rune.IsValid(cp) && Rune.IsLetterOrDigit(new Rune(cp));
    }

    private static int Lower(int cp)
    {
        if (cp < 128) return cp is >= 'A' and <= 'Z' ? cp + 32 : cp;
        if (cp < 0x10000) return char.ToLowerInvariant((char)cp);
        return cp;
    }

    // Capital Greek letters that look like a different Latin letter than their small form does (Η is an H, η is an n).
    private static bool TryCapitalGreek(int cp, out char latin)
    {
        latin = cp switch { 0x0397 => 'h', 0x039D => 'n', 0x03A5 => 'y', 0x0396 => 'z', 0x039C => 'm', _ => '\0' };
        return latin != '\0';
    }

    private static void Single(List<(int Cp, int Start, int End)> runes, int index, List<FoldedUnit> units, bool lookAlikes,
        bool wildcards, string text)
    {
        var (cp, start, end) = runes[index];
        if (lookAlikes && TryCapitalGreek(cp, out var capital)) { units.Add(new(Canon(capital), start, end, true)); return; }
        var lower = Lower(cp);
        if (lower < 128)
        {
            var c = (char)lower;
            if (c is >= 'a' and <= 'z') { units.Add(new(Canon(c), start, end, true)); return; }
            var mapped = c switch
            {
                '0' => 'o', '1' => 'i', '3' => 'e', '4' => 'a', '5' => 's', '7' => 't',
                '@' => 'a', '$' => 's', '!' => 'i', '|' => 'i', _ => '\0',
            };
            if (mapped != '\0') { units.Add(new(mapped, start, end, false)); return; }
            if (c is >= '0' and <= '9') { units.Add(new(c, start, end, false)); return; }
            if (wildcards && c is '*' or '#' or '%' or '?' && start > 0 && end < text.Length && char.IsLetter(text, start - 1)
                && char.IsLetter(text, end))
                units.Add(new(Wildcard, start, end, false));
            return;
        }
        if (lower >= 0x10000 || !Rune.IsValid(lower)) return;
        var ch = (char)lower;
        if (Accents.TryGetValue(ch, out var plain))
        {
            foreach (var p in plain) units.Add(new(Canon(p), start, end, true));
            return;
        }
        if (lookAlikes && LookAlikes.TryGetValue(ch, out var latin)) { units.Add(new(Canon(latin), start, end, true)); return; }
        if (lower is >= 0xFF66 and <= 0xFF9D) { units.Add(new(HalfKatakana[lower - 0xFF66], start, end, true)); return; }
        if (IsKana(lower)) { units.Add(new((char)(lower + 0x60), start, end, true)); return; }
        var category = CharUnicodeInfo.GetUnicodeCategory(ch);
        if (category is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark) return;
        if (char.IsLetter(ch)) units.Add(new(ch, start, end, true));
        else if (category == UnicodeCategory.DecimalDigitNumber) units.Add(new((char)('0' + (int)char.GetNumericValue(ch)), start, end, false));
        else if (ch == '€') units.Add(new('e', start, end, false));
    }

    /// <summary>The form an [allow] word is compared in: the folded letters and their counts.</summary>
    public static string Key(string word)
    {
        var s = Fold(word.Trim().Trim('*'), false);
        return new string(s.C) + "|" + string.Join(',', s.Run);
    }

    public static bool HasSpace(string text, int from, int to)
    {
        for (var i = from; i < to && i < text.Length; i++)
            if (char.IsWhiteSpace(text[i]) || text[i] == '\u3000') return true;
        return false;
    }

    private static bool IsWordChar(string text, int index, bool nameMode) =>
        char.IsLetter(text, index) || (!nameMode && char.IsDigit(text, index))
        || CharUnicodeInfo.GetUnicodeCategory(text, index) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark;

    public static bool WordBefore(string text, int start, bool nameMode) => start > 0 && IsWordChar(text, start - 1, nameMode);

    public static bool WordAfter(string text, int end, bool nameMode) => end < text.Length && IsWordChar(text, end, nameMode);

    /// <summary>The range widened to the whole word on the sides where the entry lets the word go on.</summary>
    public static (int Start, int End) Widen(string text, int start, int end, bool left, bool right)
    {
        if (left) while (start > 0 && IsWordChar(text, start - 1, false)) start--;
        if (right) while (end < text.Length && IsWordChar(text, end, false)) end++;
        return (start, end);
    }

    /// <summary>The whole word the range lies in, as it was written.</summary>
    public static string WordAround(string text, int start, int end)
    {
        var from = start; var to = end;
        while (from > 0 && IsWordChar(text, from - 1, false)) from--;
        while (to < text.Length && IsWordChar(text, to, false)) to++;
        return text[from..to];
    }
}
