// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class CardFace
{
    private static readonly (string Name, Color Ink, SealGlyph Glyph)[] ColourSeals = {
        ("White", new("e9d9a3"), SealGlyph.Sun), ("Blue", new("69a9d6"), SealGlyph.Wave),
        ("Black", new("ad8dc5"), SealGlyph.Crescent), ("Red", new("df8770"), SealGlyph.Ember),
        ("Green", new("83b689"), SealGlyph.Leaf),
    };
    private static readonly (string Name, Color Ink, SealGlyph Glyph)[] NeutralSeal = {
        ("", new("a4b4bd"), SealGlyph.Crystal),
    };

    private void DrawColourSealPlaceholder(Rect2 destination)
    {
        // The decorative inlay uses only currently disclosed colors, in canonical order.
        var colors = ColourSeals.Where(c => Card!.Farben.Contains(c.Name, StringComparer.OrdinalIgnoreCase)).ToArray();
        var seals = colors.Length == 0 ? NeutralSeal : colors;
        var wash = seals.Aggregate(new Color(0, 0, 0, 0), (sum, seal) => sum + seal.Ink) / seals.Length;
        DrawEngravedField(destination, wash, new Color("17272b"));
        var centre = destination.Position + new Vector2(destination.Size.X * .5f, destination.Size.Y * .37f);
        var radius = destination.Size.Y * .25f;
        if (seals.Length == 1)
            DrawColourSeal(centre, radius, wash, seals[0].Glyph);
        else
            DrawColourTablet(centre, radius, wash, seals);
    }

    private void DrawEngravedField(Rect2 destination, Color tint, Color gutter)
    {
        DrawRect(destination, gutter);
        // Borrowed by all drawn CardFaces and released with the existing frame resources.
        _engraving ??= GD.Load<Texture2D>("res://Assets/Cards/card-face-engraving.png");
        if (_engraving is { } field)
            DrawTextureRect(field, destination.Grow(-3), false, Colors.White.Lerp(tint, .58f));
    }

    private void DrawColourSeal(Vector2 centre, float radius, Color tint, SealGlyph glyph)
    {
        var bevel = MatchStyle.Gold.Lerp(tint, .46f);
        DrawCircle(centre + new Vector2(0, 2), radius + 4, MatchStyle.Ink);
        DrawCircle(centre, radius + 3, bevel.Darkened(.39f));
        DrawArc(centre, radius + 3, Mathf.Pi, Mathf.Tau, 40, bevel.Lightened(.39f), 2, true);
        DrawCircle(centre, radius - 5, tint.Darkened(.78f));
        DrawArc(centre, radius - 3, -Mathf.Pi / 2 + .09f, Mathf.Tau - Mathf.Pi / 2 - .09f, 40, tint, 5, true);
        DrawSealGlyph(centre, radius, tint, glyph);
    }

    // Original procedural motif: no remote artwork, per-card textures or gameplay identity lookup.
    private void DrawDuelPlaceholder(Rect2 destination)
    {
        return;
    }
}
