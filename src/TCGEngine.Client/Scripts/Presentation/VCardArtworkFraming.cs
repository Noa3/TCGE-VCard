// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Turns a downloaded VCard print into the card itself: decodes PNG or JPEG, cuts away the brand's navy
/// surround and stores the result as PNG, the only format the image store accepts.
/// </summary>
/// <remarks>
/// <para>
/// <b>Measured, not guessed.</b> The publisher's files are about 588x800 pixels with the card set into a
/// navy patterned surround. Scanning five prints from two sets (a Rising Stars and an Awakened Worlds
/// VTuber, a Mascot, a Support, a World) for the first bright frame pixel gave 45 to 52 pixels at the
/// sides, 39 to 52 at the top and 41 to 50 at the bottom; the cut below keeps the smallest of those, so no
/// card loses its edge and at most a few pixels of navy remain in the notched corners.
/// </para>
/// <para>
/// <b>Only a file that looks like such a print is cut.</b> A picture of another shape, or one whose corner
/// is not the dark surround (a player's own scan, a future file without the surround), is stored as it
/// came; cropping it would cut into the card.
/// </para>
/// </remarks>
public static class VCardArtworkFraming
{
    private const float Left = 45f / 588f, Right = 45f / 588f, Top = 38f / 800f, Bottom = 40f / 800f;

    /// <summary>PNG bytes of the card, or null when the bytes are neither a PNG nor a JPEG Godot can read.</summary>
    public static byte[]? Prepare(byte[] bytes)
    {
        using var image = new Image();
        var isPng = bytes.Length > 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47;
        var isJpeg = bytes.Length > 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF;
        var loaded = isPng ? image.LoadPngFromBuffer(bytes) : isJpeg ? image.LoadJpgFromBuffer(bytes) : Error.FileUnrecognized;
        if (loaded != Error.Ok || image.GetWidth() < 64 || image.GetHeight() < 64)
            return null;
        // The provider read the size from the header before this ran; a decoded picture that is larger anyway
        // means the header lied, and such a file is not kept.
        if (image.GetWidth() > TCGEngine.Games.VCard.VCardCardImageProvider.MaximumSide
            || image.GetHeight() > TCGEngine.Games.VCard.VCardCardImageProvider.MaximumSide)
            return null;

        if (HasSurround(image))
        {
            var width = image.GetWidth(); var height = image.GetHeight();
            var region = new Rect2I((int)MathF.Round(width * Left), (int)MathF.Round(height * Top),
                (int)MathF.Round(width * (1 - Left - Right)), (int)MathF.Round(height * (1 - Top - Bottom)));
            using var card = image.GetRegion(region);
            return card.SavePngToBuffer();
        }
        return isPng ? bytes : image.SavePngToBuffer();
    }

    /// <summary>A print's shape (about 0.73 wide per high) and a dark corner where the surround is.</summary>
    private static bool HasSurround(Image image)
    {
        var aspect = image.GetWidth() / (float)image.GetHeight();
        if (aspect is < .70f or > .77f) return false;
        var corners = new[] { image.GetPixel(3, 3), image.GetPixel(image.GetWidth() - 4, 3),
            image.GetPixel(3, image.GetHeight() - 4), image.GetPixel(image.GetWidth() - 4, image.GetHeight() - 4) };
        return corners.All(colour => colour.A > .9f && colour.Luminance < .35f);
    }
}
