// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class CardFace
{
    /// <summary>
    /// The VCard art window before a picture is loaded: the element's colour fading into the brand navy, a
    /// four-point sparkle like the ones on the printed cards' surround. Original procedural drawing; no remote artwork.
    /// </summary>
    private void DrawVCardPlaceholder(Rect2 destination)
    {
        var card = Card!;
        var kind = card.Types.Contains("Support", StringComparer.Ordinal) ? "support"
            : card.Types.Contains("World", StringComparer.Ordinal) ? "world"
            : card.Types.Contains("Mascot", StringComparer.Ordinal) ? "mascot" : "vt";
        var glow = kind switch
        {
            "support" => VCardStageStyle.Support,
            "world" => VCardStageStyle.World,
            _ => VCardStageStyle.ElementColor(VCardElements.ElementOf(card)) ?? VCardStageStyle.Silver,
        };

        // Element light at the top, navy below: the colour of the printed frame over the brand surround.
        var top = glow.Darkened(.18f); var bottom = VCardStageStyle.Navy;
        DrawPolygon([destination.Position, new Vector2(destination.End.X, destination.Position.Y), destination.End,
            new Vector2(destination.Position.X, destination.End.Y)], [top, top, bottom, bottom]);

        // Two soft diagonal light streaks, the stage-light motif of the board.
        foreach (var offset in new[] { .18f, .46f })
        {
            var x = destination.Position.X + destination.Size.X * offset;
            DrawPolygon([new Vector2(x, destination.Position.Y), new Vector2(x + destination.Size.X * .12f, destination.Position.Y),
                new Vector2(x + destination.Size.X * .34f, destination.End.Y), new Vector2(x + destination.Size.X * .22f, destination.End.Y)],
                [Colors.White with { A = .10f }, Colors.White with { A = .10f }, Colors.White with { A = 0 }, Colors.White with { A = 0 }]);
        }

        var centre = destination.GetCenter() + new Vector2(0, destination.Size.Y * .04f);
        var radius = destination.Size.Y * .30f;
        if (kind == "mascot")
        {
            // The Mascot's pedestal: a ring the sparkle stands on.
            DrawArc(centre + new Vector2(0, radius * .55f), radius * .9f, Mathf.Pi * 1.05f, Mathf.Pi * 1.95f, 32,
                Colors.White with { A = .55f }, 2, true);
        }
        else if (kind == "world")
        {
            // A World is a place: a horizon line behind the sparkle.
            DrawLine(new Vector2(destination.Position.X + 8, centre.Y + radius * .35f),
                new Vector2(destination.End.X - 8, centre.Y + radius * .35f), glow.Lightened(.3f) with { A = .7f }, 2, true);
        }
        Sparkle(centre, radius, Colors.White with { A = .92f });
        Sparkle(centre + new Vector2(radius * 1.35f, -radius * .55f), radius * .28f, Colors.White with { A = .6f });
        Sparkle(centre + new Vector2(-radius * 1.5f, radius * .4f), radius * .2f, Colors.White with { A = .45f });
    }

    /// <summary>
    /// The art window of a stored VCard print (the surround already cropped away by
    /// <see cref="VCardArtworkFraming"/>): the picture between the name bar and the text box, cut to the
    /// destination's shape and kept to its top, where the faces are.
    /// </summary>
    internal static Rect2 VCardArtWindow(Vector2 imageSize, Rect2 destination)
    {
        var window = new Rect2(imageSize * new Vector2(.06f, .085f), imageSize * new Vector2(.88f, .60f));
        var ratio = destination.Size.X / destination.Size.Y;
        var crop = window.Size.X / window.Size.Y > ratio
            ? new Vector2(window.Size.Y * ratio, window.Size.Y)
            : new Vector2(window.Size.X, window.Size.X / ratio);
        return new Rect2(new Vector2(window.Position.X + (window.Size.X - crop.X) / 2, window.Position.Y), crop);
    }

    /// <summary>A four-point sparkle: a soft core and two crossed tapering rays.</summary>
    private void Sparkle(Vector2 centre, float radius, Color color)
    {
        var thin = radius * .16f;
        DrawPolygon([centre + new Vector2(0, -radius), centre + new Vector2(thin, 0), centre + new Vector2(0, radius), centre + new Vector2(-thin, 0)],
            [color, color, color, color]);
        DrawPolygon([centre + new Vector2(-radius, 0), centre + new Vector2(0, -thin), centre + new Vector2(radius, 0), centre + new Vector2(0, thin)],
            [color, color, color, color]);
        DrawCircle(centre, radius * .2f, color);
    }
}
