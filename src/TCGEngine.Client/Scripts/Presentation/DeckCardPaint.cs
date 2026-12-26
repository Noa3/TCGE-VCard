// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// What the deck workshop draws for a card that is shown without its picture: a colour for what the card is,
/// its printed cost, one line of types and its combat numbers.
/// </summary>
/// <remarks>
/// A catalogue has tens of thousands of cards and pictures only for the few a player downloaded. A tile or a
/// deck row therefore has to tell cards apart by drawn data alone; the picture stays with the inspected card.
/// </remarks>
internal static class DeckCardPaint
{
    private static readonly Color White = new("e9e2c4"), Blue = new("5aa3e0"), Black = new("9186a8"), Red = new("e0735c"),
        Green = new("6dbb7a"), Gold = new("d9b65c"), Colorless = new("a9b3b8"), Land = new("a38a6b");

    private static Font? _boldBase;
    private static FontVariation? _bold;

    /// <summary>The emboldened face of the control's theme font, shared by every tile and row.</summary>
    internal static Font Bold(Control control)
    {
        var font = control.GetThemeFont("font");
        if (_bold is null || !ReferenceEquals(_boldBase, font))
        {
            _boldBase = font;
            _bold = new FontVariation { BaseFont = font, VariationEmbolden = .28f };
        }
        return _bold;
    }

    /// <summary>The colour of the bar at the left edge of a tile or row.</summary>
    internal static Color Stripe(string? gameId, CardDefinition card)
    {
        // VCard: the colour of the printed frame - the Element's, a Support's or a World's.
        if (DeckSections.IsVCard(gameId))
        {
            if (VCardWorkshopText.KindOf(card) == "Support") return VCardStageStyle.Support;
            if (VCardWorkshopText.ElementOf(card) is { } element && VCardElements.Of(element) is { } colours) return new Color(colours.Accent);
            return VCardStageStyle.Silver;
        }
        if (DeckSections.HasExtraDeck(gameId))
        {
            return new Color("d8c27a");
        }
        return DeckCatalogueQuery.CostColors(card) switch
        {
            "W" => White, "U" => Blue, "B" => Black, "R" => Red, "G" => Green,
            "" => Colorless,
            _ => Gold,
        };
    }

    /// <summary>The printed mana cost as single symbols, or nothing for a game or card without one.</summary>
    internal static string[] CostSymbols(string? gameId, CardDefinition card) =>
        Array.Empty<string>();

    /// <summary>
    /// Attack and defence, or power and toughness, of a card that fights, as the two numbers alone: a tile
    /// has room for them and for the types only in this short form, and the inspected card spells them out.
    /// </summary>
    /// <remarks>
    /// A Link Monster has no defence. The card data carries its link markers in that slot, so the number there
    /// is not shown as one.
    /// </remarks>
    internal static string? Stats(CardDefinition card) =>
        null;

    /// <summary>The types of a card on one line.</summary>
    internal static string TypeLine(CardDefinition card) => string.Join(" · ", card.Types);

    /// <summary>
    /// The second line of a tile. A card of a game with versions names its kind, its element and always its set and number: one name
    /// stands for up to twelve cards, and only the number tells the player which one the tile adds.
    /// </summary>
    internal static string TypeLine(string? gameId, CardDefinition card, bool printing) =>
        DeckSections.IsVCard(gameId) ? VCardWorkshopText.TileLine(card, Localized) :
        printing && card.SetCode.Length > 0
            ? $"{card.SetCode} {card.CollectorNumber} · {CardTypeWords.Line(gameId, card.Types)}".Replace("  ", " ")
            : CardTypeWords.Line(gameId, card.Types);

    /// <summary>The combat numbers a tile shows: a game's level where it has one, else <see cref="Stats(CardDefinition)"/>.</summary>
    internal static string? Stats(string? gameId, CardDefinition card) =>
        DeckSections.IsVCard(gameId) ? VCardWorkshopText.Stats(card) :
        Stats(card);

    /// <summary>What a deck row shows after the name: a level and number where a game has them, nothing for other games.</summary>
    internal static string RowTag(string? gameId, CardDefinition card) =>
        DeckSections.IsVCard(gameId) ? VCardWorkshopText.RowTag(card) :
        "";

    private static string Localized(string key, object[] args) => TCGEngine.Client.Localization.UiLocalization.Text(key, args);

    /// <summary>The longest beginning of <paramref name="text"/> that fits, ending in an ellipsis when cut.</summary>
    internal static string Fit(Font font, string text, int size, float width)
    {
        if (width <= 0 || text.Length == 0) return "";
        if (font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X <= width) return text;
        var low = 0; var high = text.Length;
        while (low < high)
        {
            var middle = (low + high + 1) / 2;
            if (font.GetStringSize(text[..middle].TrimEnd() + "…", HorizontalAlignment.Left, -1, size).X <= width) low = middle;
            else high = middle - 1;
        }
        return low == 0 ? "" : text[..low].TrimEnd() + "…";
    }

    /// <summary>The width <see cref="DrawCost"/> needs for these symbols.</summary>
    internal static float CostWidth(string[] symbols, float diameter) =>
        symbols.Length == 0 ? 0 : symbols.Length * (diameter + 1) - 1;

    /// <summary>
    /// Draws cost symbols ending at <paramref name="right"/>. A symbol without a bundled glyph is drawn as a
    /// disc with its text, as the card face does.
    /// </summary>
    internal static void DrawCost(CanvasItem canvas, Font font, string[] symbols, float right, float top, float diameter)
    {
        var x = right - CostWidth(symbols, diameter);
        foreach (var symbol in symbols)
        {
            var box = new Rect2(x, top, diameter, diameter);
            if (ManaSymbolAssets.Get(symbol) is { } texture) canvas.DrawTextureRect(texture, box, false);
            else
            {
                canvas.DrawCircle(box.GetCenter(), diameter / 2, new Color("c8c4bc"));
                canvas.DrawString(font, new Vector2(x + 1, top + diameter - 4), symbol[1..^1], HorizontalAlignment.Center, diameter - 2, 10, MatchStyle.Ink);
            }
            x += diameter + 1;
        }
    }
}
