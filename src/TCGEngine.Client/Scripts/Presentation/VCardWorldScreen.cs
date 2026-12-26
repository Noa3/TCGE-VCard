// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// What the big screens of the VCard house show while a World is in play (<c>Scenes/Match/VCardWorlds/world-screen.tscn</c>,
/// drawn once into a texture): the World's stored picture, or its name over the emblem of its element.
/// </summary>
/// <remarks>The name is the card's own printed name, as on the card; the emblem is drawn here, no picture of the publisher's.</remarks>
public partial class VCardWorldScreen : Control
{
    private TextureRect _picture = null!;
    private Label _name = null!;
    private ColorRect _tint = null!;
    private string _element = "Neutral";
    private Color _tone = Colors.White;

    public bool ShowsPicture => _picture.Texture is not null;

    public override void _Ready()
    {
        _picture = GetNode<TextureRect>("Picture"); _name = GetNode<Label>("Name"); _tint = GetNode<ColorRect>("Tint");
    }

    public void Show(string name, string element, Texture2D? picture, Color tint)
    {
        _element = element; _tone = tint;
        _picture.Texture = picture;
        _name.Text = name.ToUpperInvariant();
        _name.Visible = picture is null;
        _tint.Color = tint with { A = picture is null ? .0f : .16f };
        QueueRedraw();
    }

    public override void _Draw()
    {
        var size = Size;
        // A deep gradient of the World's light, brightest behind the emblem.
        for (var i = 0; i < 12; i++)
            DrawRect(new Rect2(0, size.Y * i / 12f, size.X, size.Y / 12f + 1), _tone.Darkened(.45f + .04f * Math.Abs(i - 4)));
        if (ShowsPicture) return;
        // Rings of the element's light behind its emblem, in the upper part; the name sits below.
        var centre = new Vector2(size.X / 2, size.Y * .40f);
        for (var i = 5; i >= 1; i--) DrawCircle(centre, 22 * i, _tone.Lightened(.2f) with { A = .10f + .04f * (5 - i) });
        DrawEmblem(centre, 64, _tone.Lightened(.6f));
    }

    private void DrawEmblem(Vector2 at, float r, Color colour)
    {
        Vector2[] Shape(params (float X, float Y)[] points) => points.Select(p => at + new Vector2(p.X, p.Y) * r).ToArray();
        Vector2[] Ring(int count, Func<int, float> radius, float turn = 0) =>
            Enumerable.Range(0, count).Select(i => at + Vector2.FromAngle(turn + i * Mathf.Tau / count) * r * radius(i)).ToArray();
        switch (_element.ToLowerInvariant())
        {
            case "water": DrawColoredPolygon(Shape((0, -1), (.42f, -.18f), (.62f, .25f), (.45f, .7f), (0, .9f), (-.45f, .7f), (-.62f, .25f), (-.42f, -.18f)), colour); break;
            case "electric": DrawColoredPolygon(Shape((.15f, -1), (-.55f, .12f), (-.05f, .12f), (-.25f, 1), (.55f, -.2f), (.05f, -.2f)), colour); break;
            case "grass": DrawColoredPolygon(Shape((0, -1), (.55f, -.45f), (.62f, .2f), (.2f, .75f), (0, 1), (-.2f, .75f), (-.62f, .2f), (-.55f, -.45f)), colour);
                DrawLine(at + new Vector2(0, -.8f) * r, at + new Vector2(0, .95f) * r, _tone.Darkened(.6f), 4); break;
            case "fire": DrawColoredPolygon(Shape((0, -1), (.3f, -.45f), (.6f, -.1f), (.55f, .55f), (0, .95f), (-.55f, .55f), (-.6f, -.1f), (-.25f, -.3f), (-.1f, -.6f)), colour); break;
            case "platinum": DrawColoredPolygon(Shape((0, -1), (.75f, 0), (0, 1), (-.75f, 0)), colour);
                DrawColoredPolygon(Shape((0, -.55f), (.4f, 0), (0, .55f), (-.4f, 0)), _tone.Darkened(.5f)); break;
            case "divine": DrawColoredPolygon(Ring(16, i => i % 2 == 0 ? 1f : .45f, -Mathf.Pi / 2), colour);
                DrawArc(at, r * 1.15f, 0, Mathf.Tau, 48, colour, 4); break;
            case "chaos": for (var i = 0; i < 3; i++) DrawArc(at, r * (.35f + .3f * i), i * 2.1f, i * 2.1f + 4.4f, 32, colour, 9 - 2 * i); break;
            default: DrawColoredPolygon(Ring(8, i => i % 2 == 0 ? 1f : .22f, -Mathf.Pi / 2), colour); break;
        }
    }
}
