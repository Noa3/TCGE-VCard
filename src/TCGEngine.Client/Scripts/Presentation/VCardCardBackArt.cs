// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using System.Text;

namespace TCGEngine.Client.Presentation;

/// <summary>Which seat colour a VCard card back carries on its edge.</summary>
public enum VCardBackTone
{
    /// <summary>Silver edge: a back that belongs to no seat in particular (a preview, a card not on the table).</summary>
    Neutral,

    /// <summary>The viewer's own stage colour (cyan).</summary>
    Near,

    /// <summary>The opponent's stage colour (pink).</summary>
    Far,
}

/// <summary>
/// The VCard card back as SVG text: an original, code-drawn design for the hidden side of a VCard card.
/// </summary>
/// <remarks>
/// <para>
/// <b>What it shows.</b> A navy card with two stage-light beams falling from the top corners onto a small lit
/// stage, a big four-point star in the light (the sparkle the VCard stage floor uses), a few small sparkles, a row
/// of light sticks along the bottom and a rounded edge in the seat's colour - cyan for the viewer's cards, pink for
/// the opponent's, silver when the back belongs to no seat. No text, no publisher logo, no card art.
/// </para>
/// <para>
/// <b>Why SVG text.</b> The design is drawn by code and rasterised at run time (Godot's SVG reader), so the
/// repository holds no image file for it and the shape stays reviewable as numbers. This class is pure (no Godot
/// types), so managed tests can read what the back contains; <c>VCardCardBack</c> turns it into a texture.
/// </para>
/// <para>
/// <b>Crop.</b> A compact card body is square and shows the middle of the back only; the star and the stage sit in
/// that middle so the compact back still reads as the same design.
/// </para>
/// </remarks>
public static class VCardCardBackArt
{
    /// <summary>The drawing's size: the inside of the card face's physical frame (CardFace, 240x336 minus 7 a side).</summary>
    public const int Width = 226, Height = 322;

    /// <summary>The edge colour of each tone, as hex (the stage colours of <c>VCardStageStyle</c>).</summary>
    public static string EdgeColor(VCardBackTone tone) => tone switch
    {
        VCardBackTone.Near => "5fd6ff",
        VCardBackTone.Far => "ff5f93",
        _ => "d6dfe9",
    };

    /// <summary>The SVG document of the back for a tone.</summary>
    public static string Svg(VCardBackTone tone)
    {
        var edge = EdgeColor(tone);
        var s = new StringBuilder();
        s.Append(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{Width}\" height=\"{Height}\" viewBox=\"0 0 {Width} {Height}\">");
        s.Append("<defs>");
        s.Append("<radialGradient id=\"bg\" cx=\"50%\" cy=\"58%\" r=\"70%\"><stop offset=\"0\" stop-color=\"#0f3358\"/><stop offset=\"0.55\" stop-color=\"#071a2b\"/><stop offset=\"1\" stop-color=\"#030c17\"/></radialGradient>");
        s.Append("<linearGradient id=\"beam\" x1=\"0\" y1=\"0\" x2=\"0\" y2=\"1\"><stop offset=\"0\" stop-color=\"#ffffff\" stop-opacity=\"0.30\"/><stop offset=\"1\" stop-color=\"#ffffff\" stop-opacity=\"0\"/></linearGradient>");
        s.Append(CultureInfo.InvariantCulture, $"<radialGradient id=\"pool\" cx=\"50%\" cy=\"50%\" r=\"50%\"><stop offset=\"0\" stop-color=\"#{edge}\" stop-opacity=\"0.55\"/><stop offset=\"1\" stop-color=\"#{edge}\" stop-opacity=\"0\"/></radialGradient>");
        s.Append("<radialGradient id=\"core\" cx=\"50%\" cy=\"50%\" r=\"50%\"><stop offset=\"0\" stop-color=\"#ffffff\" stop-opacity=\"0.9\"/><stop offset=\"1\" stop-color=\"#ffffff\" stop-opacity=\"0\"/></radialGradient>");
        s.Append("</defs>");

        // Navy ground and a quiet diagonal lattice, like the stage floor's panels.
        s.Append(CultureInfo.InvariantCulture, $"<rect x=\"0\" y=\"0\" width=\"{Width}\" height=\"{Height}\" rx=\"12\" fill=\"url(#bg)\"/>");
        s.Append("<g stroke=\"#1b4a73\" stroke-width=\"0.6\" opacity=\"0.45\">");
        for (var i = -Height; i < Width + Height; i += 22)
        {
            s.Append(CultureInfo.InvariantCulture, $"<line x1=\"{i}\" y1=\"0\" x2=\"{i + Height}\" y2=\"{Height}\"/>");
            s.Append(CultureInfo.InvariantCulture, $"<line x1=\"{i + Height}\" y1=\"0\" x2=\"{i}\" y2=\"{Height}\"/>");
        }
        s.Append("</g>");

        // Two stage lights in the top corners and their beams, crossing on the stage.
        s.Append("<polygon points=\"14,10 34,10 150,250 86,250\" fill=\"url(#beam)\"/>");
        s.Append("<polygon points=\"192,10 212,10 140,250 76,250\" fill=\"url(#beam)\"/>");
        foreach (var x in new[] { 24, 202 })
            s.Append(CultureInfo.InvariantCulture, $"<circle cx=\"{x}\" cy=\"14\" r=\"6\" fill=\"#d6dfe9\"/><circle cx=\"{x}\" cy=\"14\" r=\"3\" fill=\"#ffffff\"/>");

        // The lit stage: an ellipse with its LED edge in the seat colour, and the light pool on it.
        s.Append("<ellipse cx=\"113\" cy=\"236\" rx=\"74\" ry=\"18\" fill=\"#0a2440\"/>");
        s.Append(CultureInfo.InvariantCulture, $"<ellipse cx=\"113\" cy=\"236\" rx=\"74\" ry=\"18\" fill=\"none\" stroke=\"#{edge}\" stroke-width=\"2\"/>");
        s.Append("<ellipse cx=\"113\" cy=\"232\" rx=\"58\" ry=\"14\" fill=\"url(#pool)\"/>");

        // The big four-point star in the light, centred so a square crop keeps it, and its glow.
        s.Append("<circle cx=\"113\" cy=\"161\" r=\"46\" fill=\"url(#core)\" opacity=\"0.35\"/>");
        s.Append(Star(113, 161, 50, 9, "#ffffff"));
        s.Append(Star(113, 161, 30, 5, "#" + edge));
        foreach (var (x, y, r) in new[] { (52, 98, 9), (176, 112, 7), (64, 196, 6), (168, 204, 8), (96, 70, 5), (150, 64, 4) })
            s.Append(Star(x, y, r, Math.Max(1.5, r / 4.0), "#d6dfe9"));

        // Light sticks held up along the bottom: the audience in front of the stage.
        for (var i = 0; i < 9; i++)
        {
            var x = 26 + i * 21.75; var tilt = (i % 2 == 0 ? -1 : 1) * 9;
            var colour = i % 3 == 1 ? "#d6dfe9" : "#" + edge;
            s.Append(CultureInfo.InvariantCulture,
                $"<line x1=\"{x:0.##}\" y1=\"300\" x2=\"{x + tilt * .45:0.##}\" y2=\"276\" stroke=\"{colour}\" stroke-width=\"3.2\" stroke-linecap=\"round\" opacity=\"0.85\"/>");
        }

        // The edge: a rounded line in the seat colour inside a thin silver rule.
        s.Append(CultureInfo.InvariantCulture, $"<rect x=\"3\" y=\"3\" width=\"{Width - 6}\" height=\"{Height - 6}\" rx=\"10\" fill=\"none\" stroke=\"#d6dfe9\" stroke-width=\"1.2\" opacity=\"0.8\"/>");
        s.Append(CultureInfo.InvariantCulture, $"<rect x=\"8\" y=\"8\" width=\"{Width - 16}\" height=\"{Height - 16}\" rx=\"8\" fill=\"none\" stroke=\"#{edge}\" stroke-width=\"3\"/>");
        s.Append("</svg>");
        return s.ToString();
    }

    /// <summary>A four-point sparkle: two thin crossed diamonds.</summary>
    private static string Star(double x, double y, double r, double w, string fill) =>
        string.Create(CultureInfo.InvariantCulture,
            $"<path d=\"M{x:0.##},{y - r:0.##} L{x + w:0.##},{y - w:0.##} L{x + r:0.##},{y:0.##} L{x + w:0.##},{y + w:0.##} L{x:0.##},{y + r:0.##} L{x - w:0.##},{y + w:0.##} L{x - r:0.##},{y:0.##} L{x - w:0.##},{y - w:0.##} Z\" fill=\"{fill}\"/>");
}
