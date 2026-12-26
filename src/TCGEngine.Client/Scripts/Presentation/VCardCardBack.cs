// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The VCard card back as textures: <see cref="VCardCardBackArt"/> rasterised once per tone and shared by every
/// surface that shows a VCard back (the card face's back, the piles, the opponent's hand, face-down VTubers).
/// </summary>
/// <remarks>
/// The textures are created on first use and live as long as the program; every user borrows them and none
/// disposes them, like the imported back artwork the other games use (<see cref="CardFace.SetBackPresentation"/>).
/// A player's own chosen back (<see cref="CardBackStore"/>) still wins wherever the client shows one: callers pass
/// it first and fall back to these.
/// </remarks>
public static class VCardCardBack
{
    /// <summary>The marker <see cref="CardFace.BackArtworkPath"/> carries while a face shows the VCard back.</summary>
    public const string ArtworkPath = CardBackSelection.VCardArtwork;

    // Rasterised at twice the face's size so the back stays crisp on the large card display.
    private const float Scale = 2f;
    private static readonly Dictionary<VCardBackTone, ImageTexture> Textures = new();

    /// <summary>The back of a tone, rasterised on first use.</summary>
    public static Texture2D Texture(VCardBackTone tone)
    {
        if (Textures.TryGetValue(tone, out var cached) && GodotObject.IsInstanceValid(cached)) return cached;
        using var image = new Image();
        var error = image.LoadSvgFromString(VCardCardBackArt.Svg(tone), Scale);
        if (error != Error.Ok || image.IsEmpty()) throw new InvalidOperationException("The VCard card back could not be drawn: " + error);
        image.GenerateMipmaps();
        var texture = ImageTexture.CreateFromImage(image);
        Textures[tone] = texture;
        return texture;
    }

    /// <summary>The back for a seat as the viewer sees it: cyan for the viewer's own cards, pink for the opponent's.</summary>
    public static Texture2D ForSeat(bool near) => Texture(near ? VCardBackTone.Near : VCardBackTone.Far);

    /// <summary>True for a texture this class made, for checks.</summary>
    public static bool IsVCardBack(Texture2D? texture) =>
        texture is not null && Textures.Values.Any(made => ReferenceEquals(made, texture));

    /// <summary>The tone of a texture this class made, or null for any other texture.</summary>
    public static VCardBackTone? ToneOf(Texture2D? texture) =>
        texture is null ? null : Textures.Where(pair => ReferenceEquals(pair.Value, texture)).Select(pair => (VCardBackTone?)pair.Key).FirstOrDefault();
}
