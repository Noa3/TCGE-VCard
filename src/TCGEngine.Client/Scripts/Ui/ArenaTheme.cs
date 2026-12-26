// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Ui;

/// <summary>
/// The colours, sizes and fonts every screen uses.
/// </summary>
/// <remarks>
/// <para>
/// <b>Oriented at Arena, without any of its assets.</b> The resemblance is structural - a dark
/// neutral table, warm card faces, one accent for "you", a clear danger colour for loss of life -
/// and every value here is a plain number or a Godot colour. No Arena texture, font or layout file
/// is copied or traced.
/// </para>
/// <para>
/// <b>Why a class and not a .tres theme resource.</b> A resource file would be the tidier answer in a
/// finished project. This one is code because the values are read together with the widgets that use
/// them, and because a contrast mistake is then visible where the widget is rather than two files
/// away. If the palette grows past a screenful it should move to a resource.
/// </para>
/// </remarks>
public static class ArenaTheme
{
    // The table. Dark and desaturated so the cards are the brightest thing on screen.
    public static readonly Color TableDark = new("0d1117");
    public static readonly Color TableMid = new("161b22");
    public static readonly Color TableLight = new("21262d");

    // Card faces. Warm off-white, readable at a glance.
    public static readonly Color CardFace = new("f2ede3");
    public static readonly Color CardBorder = new("3d444d");
    public static readonly Color CardBack = new("1f2937");

    // Text.
    public static readonly Color TextPrimary = new("e6edf3");
    public static readonly Color TextMuted = new("8b949e");
    public static readonly Color TextOnCard = new("1a1a1a");

    // Meaning. One accent for "this is yours", one for danger, one for the active player.
    public static readonly Color Accent = new("58a6ff");
    public static readonly Color Danger = new("f85149");
    public static readonly Color Success = new("3fb950");
    public static readonly Color Warning = new("d29922");

    // The five colours of the cost symbols, used for the mana pips and the identity band.
    public static readonly Color[] ManaColours =
    {
        new("c7c7c7"), // Colorless
        new("f8f2d0"), // White
        new("a1c9e8"), // Blue
        new("b98fd6"), // Black
        new("e08a72"), // Red
        new("7fbf7f"), // Green
    };

    public const int FontSmall = 13;
    public const int FontNormal = 15;
    public const int FontLarge = 20;
    public const int FontTitle = 28;

    public const int CardWidth = 180;
    public const int CardHeight = 252;
    public const int HandOverlap = 96;

    /// <summary>The colour a land type paints its environment in.</summary>
    /// <remarks>
    /// Keyed by the printed land type, not by card colour: a Forest is green whether the card that
    /// searched for it was green, and a Mystic Vale is blue without being a basic land at all. The
    /// environment follows the board, not the deck.
    /// </remarks>
    public static Color EnvironmentFor(string landType) => landType switch
    {
        "Forest" => new Color("2f4f2f"),
        "Plains" => new Color("6b6040"),
        "Island" => new Color("1e3a5f"),
        "Mountain" => new Color("5c2f22"),
        "Swamp" => new Color("33301f"),
        _ => TableMid,
    };
}
