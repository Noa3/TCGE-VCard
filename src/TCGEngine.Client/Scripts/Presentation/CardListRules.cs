// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Which cards of a long list are drawn at a scroll position (no Godot types, so it is tested without the engine). The
/// list is as high as all its cards; tiles exist only for the ones in sight and a row beyond each edge.
/// </summary>
/// <param name="Columns">Tiles side by side.</param>
/// <param name="Pool">Tiles that are kept; card <c>n</c> is always shown by tile <c>n % Pool</c>, so a tile in sight never changes its card.</param>
/// <param name="From">The first card with a tile.</param>
/// <param name="To">The first card behind <paramref name="From"/> without one.</param>
/// <param name="TopRow">The first row in sight.</param>
/// <param name="Height">The height of the whole list.</param>
public readonly record struct CardListWindow(int Columns, int Pool, int From, int To, int TopRow, float Height)
{
    public static CardListWindow At(int cards, float width, float sight, float offset, float tileWidth, float tileHeight, float gap)
    {
        var columns = Math.Clamp((int)((width + gap) / (tileWidth + gap)), 1, 8);
        var pitch = tileHeight + gap;
        var rows = (cards + columns - 1) / columns;
        // A row that is cut at both edges makes one more than fit; one beyond each edge is what the keyboard moves on to.
        var kept = (int)MathF.Ceiling(Math.Max(0, sight) / pitch) + 3;
        var top = Math.Clamp((int)(Math.Max(0, offset) / pitch), 0, Math.Max(0, rows - 1));
        var from = Math.Max(0, Math.Min(top - 1, rows - kept));
        return new(columns, kept * columns, from * columns, Math.Min(cards, (from + kept) * columns), top, rows == 0 ? 0 : rows * pitch - gap);
    }
}

/// <summary>The first letters of a list sorted by name, each with its first card: the marks of the rail beside it.</summary>
public static class CardListLetters
{
    /// <summary>What stands for a name that does not begin with a letter of the alphabet.</summary>
    public const string Other = "#";

    public static IReadOnlyList<(string Letter, int First)> Of(IEnumerable<string> names)
    {
        var letters = new List<(string Letter, int First)>(); var seen = new HashSet<string>(StringComparer.Ordinal); var index = 0;
        foreach (var name in names)
        {
            var letter = LetterOf(name);
            if (seen.Add(letter)) letters.Add((letter, index));
            index++;
        }
        return letters;
    }

    /// <summary>The mark whose cards a card belongs to.</summary>
    public static int MarkOf(IReadOnlyList<(string Letter, int First)> letters, int card)
    {
        var mark = 0;
        for (var i = 0; i < letters.Count && letters[i].First <= card; i++) mark = i;
        return mark;
    }

    private static string LetterOf(string name) => name.Length > 0 && char.ToUpperInvariant(name[0]) is >= 'A' and <= 'Z' and var letter
        ? letter.ToString() : Other;
}

/// <summary>What a finger on a card of a list wants.</summary>
public enum CardTouch { Undecided, Scroll, Carry }

/// <summary>
/// Tells a finger that rolls a list from one that takes a card out of it. A list rolls up and down, so a card is taken
/// sideways; held still for a moment it can be taken in any direction.
/// </summary>
public static class CardTouchRule
{
    /// <summary>A finger trembles this far without meaning it, in the interface's units.</summary>
    public const float Slop = 12;

    /// <summary>How long a finger rests on a card to take it, in seconds.</summary>
    public const double Hold = .4;

    /// <param name="x">How far the finger moved sideways.</param>
    /// <param name="y">How far it moved up or down.</param>
    /// <param name="rolls">Whether the list is longer than its window. One that is not has no use for a swipe.</param>
    public static CardTouch Of(float x, float y, bool rolls)
    {
        x = Math.Abs(x); y = Math.Abs(y);
        // A little farther than the list's own slop. A thumb's swipe is an arc, but it goes up more than it goes aside.
        const float far = Slop * 1.25f;
        if (!rolls) return x * x + y * y >= far * far ? CardTouch.Carry : CardTouch.Undecided;
        if (x >= far && x > y) return CardTouch.Carry;
        return y >= Slop ? CardTouch.Scroll : CardTouch.Undecided;
    }
}
