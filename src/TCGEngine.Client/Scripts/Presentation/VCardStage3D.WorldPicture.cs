// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The World's own picture for the big screens, from the player's local picture store: the same stored print the World
/// card on the table shows (<see cref="CardArtworkFiles"/> under <see cref="PictureGame"/>), cut to its art window. Read on
/// a worker, decoded on the main thread, never downloaded; without it the screens show the World's name and emblem.
/// </summary>
public partial class VCardStage3D
{
    private const int ScreenPictureHeight = 336;
    private readonly CardArtworkFiles _pictureFiles = new();
    private Task<byte[]?>? _pictureRead;
    private CardImageKey? _pictureKey, _pictureReading;
    private ImageTexture? _picture;
    private double _pictureRetryAt;

    /// <summary>The stored print the screens show, for checks; null while they show the name.</summary>
    public CardImageKey? WorldPictureKey => _picture is null ? null : _pictureKey;

    private static CardImageKey PictureKeyOf(CardView card) => new(card.Name, card.SetCode ?? "", card.CollectorNumber ?? "");

    private void RequestWorldPicture()
    {
        if (_wantedCard is not { } card || string.IsNullOrWhiteSpace(PictureGame) || _pictureRead is not null) return;
        var key = PictureKeyOf(card);
        if (_pictureKey == key && _picture is not null) return;
        if (_pictureReading == key && _worldClock < _pictureRetryAt) return;
        _pictureReading = key;
        var game = PictureGame!; var root = CardImageLoader.CaptureRootPreparation(); var files = _pictureFiles;
        _pictureRead = Task.Run(() =>
        {
            try { return files.Read(System.IO.Path.Combine(root(), game), key); }
            catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException or ArgumentException) { return null; }
        });
        UpdateProcess();
    }

    private void PollWorldPicture()
    {
        if (_pictureRead is not { IsCompleted: true } read) return;
        _pictureRead = null;
        var bytes = read.Status == TaskStatus.RanToCompletion ? read.Result : null;
        _ = read.Exception;
        if (bytes is not null && _pictureReading is { } key && Cut(bytes) is { } texture)
        {
            ReleaseWorldPicture();
            _picture = texture; _pictureKey = key;
            if (_shown is not null && _shiftSwapped || _shiftAt < 0) ShowScreen();
        }
        else _pictureRetryAt = _worldClock + 5;
    }

    private static ImageTexture? Cut(byte[] bytes)
    {
        using var image = new Image();
        if (image.LoadPngFromBuffer(bytes) != Error.Ok || image.IsEmpty()) return null;
        var window = CardFace.VCardArtWindow(new Vector2(image.GetWidth(), image.GetHeight()), new Rect2(0, 0, 1, 1));
        var region = new Rect2I((int)window.Position.X, (int)window.Position.Y, Math.Max(1, (int)window.Size.X), Math.Max(1, (int)window.Size.Y))
            .Intersection(new Rect2I(0, 0, image.GetWidth(), image.GetHeight()));
        if (region.Size.X < 8 || region.Size.Y < 8) return null;
        using var art = image.GetRegion(region);
        art.Resize(Math.Max(8, region.Size.X * ScreenPictureHeight / region.Size.Y), ScreenPictureHeight, Image.Interpolation.Lanczos);
        art.Convert(Image.Format.Rgba8);
        return ImageTexture.CreateFromImage(art);
    }

    private void ReleaseWorldPicture()
    {
        // The screen may still show it this frame; the texture goes when nothing holds it.
        _picture = null; _pictureKey = null; _pictureReading = null;
    }
}
