// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class CardFace
{
    private enum SealGlyph { Sun, Wave, Crescent, Ember, Leaf, Crystal }

    // The silhouettes are cut in seal-radius units; broad planes and open notches read at hand scale.
    private static readonly Vector2[] SunDisc = {
        new(-.13f, -.32f), new(.13f, -.32f), new(.32f, -.13f), new(.32f, .13f),
        new(.13f, .32f), new(-.13f, .32f), new(-.32f, .13f), new(-.32f, -.13f),
    };
    private static readonly Vector2[][] SunRays = Enumerable.Range(0, 8).Select(i =>
        new Vector2[] { new(.43f, -.095f), new(.66f, -.105f), new(.79f, 0), new(.66f, .105f), new(.43f, .095f) }
            .Select(p => p.Rotated(i * Mathf.Pi / 4)).ToArray()).ToArray();
    private static readonly Vector2[] WaveCut = {
        new(-.77f, .31f), new(-.58f, .11f), new(-.44f, .08f), new(-.35f, -.12f),
        new(-.27f, -.36f), new(-.05f, -.61f), new(.23f, -.64f), new(.46f, -.54f),
        new(.63f, -.37f), new(.72f, -.20f), new(.49f, -.26f), new(.30f, -.31f),
        new(.16f, -.24f), new(.10f, -.10f), new(.20f, .04f), new(.40f, .10f),
        new(.58f, .06f), new(.77f, .19f), new(.61f, .39f), new(.39f, .48f),
        new(.15f, .48f), new(-.12f, .36f), new(-.34f, .39f), new(-.56f, .49f), new(-.72f, .43f),
    };
    private static readonly Vector2[] WavePlane = {
        new(-.67f, .35f), new(-.38f, .20f), new(-.12f, .16f), new(.23f, .28f),
        new(.48f, .29f), new(.70f, .19f), new(.56f, .34f), new(.28f, .41f),
        new(-.12f, .31f), new(-.39f, .35f), new(-.55f, .42f),
    };
    private static readonly Vector2[] CrescentCut = {
        new(.51f, -.57f), new(.21f, -.74f), new(-.15f, -.74f), new(-.46f, -.56f),
        new(-.67f, -.30f), new(-.74f, 0), new(-.67f, .30f), new(-.46f, .56f),
        new(-.15f, .74f), new(.21f, .73f), new(.51f, .57f), new(.19f, .54f),
        new(-.07f, .36f), new(-.23f, .12f), new(-.23f, -.12f), new(-.07f, -.36f), new(.19f, -.54f),
    };
    private static readonly Vector2[] CrescentPlane = {
        new(.21f, -.74f), new(-.15f, -.74f), new(-.46f, -.56f), new(-.67f, -.30f),
        new(-.74f, 0), new(-.59f, -.19f), new(-.37f, -.44f), new(-.10f, -.62f),
    };
    private static readonly Vector2[] EmberCut = {
        new(.12f, -.76f), new(.24f, -.39f), new(.34f, -.13f), new(.53f, -.32f),
        new(.65f, .13f), new(.52f, .47f), new(.24f, .68f), new(.12f, .72f),
        new(.21f, .44f), new(.12f, .23f), new(-.02f, .08f), new(-.24f, .41f),
        new(-.15f, .72f), new(-.38f, .62f), new(-.57f, .40f), new(-.64f, .09f),
        new(-.54f, -.17f), new(-.38f, -.40f), new(-.32f, -.14f), new(-.14f, -.30f),
    };
    private static readonly Vector2[] EmberPlane = {
        new(.12f, -.76f), new(-.14f, -.30f), new(-.32f, -.14f), new(-.52f, .23f),
        new(-.34f, .13f), new(.01f, -.23f),
    };
    private static readonly Vector2[] LeafCut = {
        new(.56f, -.62f), new(.61f, -.30f), new(.51f, .08f), new(.28f, .35f),
        new(-.04f, .49f), new(-.33f, .47f), new(-.58f, .69f), new(-.66f, .58f),
        new(-.44f, .35f), new(-.48f, .12f), new(-.34f, -.17f), new(-.10f, -.40f), new(.23f, -.55f),
    };
    private static readonly Vector2[] LeafPlane = {
        new(-.58f, .69f), new(-.33f, .47f), new(-.04f, .49f), new(.28f, .35f),
        new(.51f, .08f), new(.61f, -.30f), new(.56f, -.62f), new(.25f, -.14f),
    };
    private static readonly Vector2[] CrystalCut = {
        new(0, -.76f), new(.45f, -.37f), new(.45f, .34f),
        new(.10f, .73f), new(-.45f, .37f), new(-.50f, -.26f),
    };
    private static readonly Vector2[] CrystalPlane = {
        new(0, -.76f), new(.45f, -.37f), new(.45f, .34f), new(.10f, .73f), new(.10f, -.13f),
    };
    private static readonly Vector2[] CrystalFacet = {
        new(0, -.76f), new(.10f, -.13f), new(-.50f, -.26f),
    };

    private void DrawSealGlyph(Vector2 centre, float radius, Color tint, SealGlyph glyph)
    {
        var face = tint.Lightened(.34f);
        var light = tint.Lightened(.58f);
        var plane = tint.Lightened(.13f);
        switch (glyph)
        {
            case SealGlyph.Sun:
                foreach (var ray in SunRays) DrawSealPlane(ray, centre, radius, face);
                DrawSealPlane(SunDisc, centre, radius, light);
                break;
            case SealGlyph.Wave:
                DrawSealPlane(WaveCut, centre, radius, face);
                DrawSealPlane(WavePlane, centre, radius, plane);
                break;
            case SealGlyph.Crescent:
                DrawSealPlane(CrescentCut, centre, radius, face);
                DrawSealPlane(CrescentPlane, centre, radius, light);
                break;
            case SealGlyph.Ember:
                DrawSealPlane(EmberCut, centre, radius, face);
                DrawSealPlane(EmberPlane, centre, radius, light);
                break;
            case SealGlyph.Leaf:
                DrawSealPlane(LeafCut, centre, radius, face);
                DrawSealPlane(LeafPlane, centre, radius, plane);
                DrawLine(centre + new Vector2(-.43f, .42f) * radius, centre + new Vector2(.35f, -.38f) * radius,
                    tint.Darkened(.60f), radius * .07f, true);
                break;
            case SealGlyph.Crystal:
                DrawSealPlane(CrystalCut, centre, radius, face);
                DrawSealPlane(CrystalPlane, centre, radius, plane);
                DrawSealPlane(CrystalFacet, centre, radius, light);
                break;
        }
    }

    private void DrawSealPlane(Vector2[] cut, Vector2 centre, float radius, Color ink)
    {
        var points = new Vector2[cut.Length];
        for (var i = 0; i < points.Length; i++) points[i] = centre + cut[i] * radius;
        DrawColoredPolygon(points, ink);
    }

    // A horizontal tablet gives every disclosed color the same space, without squeezing five
    // little pictograms into a single rim or letting a blended tint stand in for the colors.
    private void DrawColourTablet(Vector2 centre, float radius, Color wash,
        (string Name, Color Ink, SealGlyph Glyph)[] seals)
    {
        const float spacing = .98f;
        var halfSpan = (seals.Length - 1) * spacing / 2;
        var edge = halfSpan + .54f;
        Vector2[] tablet = {
            new(-edge, -.32f), new(-edge + .22f, -.58f), new(edge - .22f, -.58f), new(edge, -.32f),
            new(edge, .32f), new(edge - .22f, .58f), new(-edge + .22f, .58f), new(-edge, .32f),
        };
        var bevel = MatchStyle.Gold.Lerp(wash, .32f);
        DrawSealPlane(tablet, centre + new Vector2(0, 2), radius, MatchStyle.Ink);
        DrawSealPlane(tablet, centre, radius, MatchStyle.Ink.Lerp(wash, .10f));
        var rim = tablet.Append(tablet[0]).Select(p => centre + p * radius).ToArray();
        DrawPolyline(rim, bevel.Darkened(.29f), 2, true);
        DrawPolyline(rim[..4], bevel.Lightened(.28f), 1.5f, true);
        for (var i = 0; i < seals.Length; i++)
        {
            var slot = centre + new Vector2((i * spacing - halfSpan) * radius, 0);
            if (i != 0)
            {
                var seam = slot - new Vector2(radius * spacing / 2, 0);
                var tip = new Vector2(0, radius * .23f);
                DrawLine(seam - tip, seam + tip, bevel.Darkened(.50f), 1.5f, true);
            }
            DrawSealGlyph(slot, radius * .55f, seals[i].Ink, seals[i].Glyph);
        }
    }
}
