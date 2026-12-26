// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The Active VTuber's picture inside the seat badge, from the player's local picture store.
/// </summary>
/// <remarks>
/// <para>
/// <b>Only what the table shows anyway.</b> The badge reads the same stored print the stage's card face shows
/// (<see cref="CardArtworkFiles"/> under the picture folder of <see cref="PictureGame"/>, which the match screen sets
/// to the game it reads card pictures for), and only for a card the view discloses on the seat's Active Spot. No
/// download happens here; without a stored print the badge shows the element emblem.
/// </para>
/// <para>
/// <b>Off the main thread, small, once.</b> The file is read on a worker (as <see cref="CardArtworkCache"/> does),
/// decoded on the main thread, cut to the face - the top of the print's art window, the window the compact faces
/// use (<see cref="CardFace.VCardArtWindow"/>) - and kept as one 128-pixel texture per seat. A missing picture is
/// looked for again at most every five seconds, so a picture downloaded during the match appears without a restart.
/// </para>
/// </remarks>
public partial class VCardSeatBadge
{
    private const int PortraitSide = 128;
    private readonly CardArtworkFiles _files = new();
    private CardImageKey? _wantedPicture, _loadedPicture, _readKey;
    private Task<byte[]?>? _read;
    private ulong _retryAt;
    private ImageTexture? _portrait;

    /// <summary>The game whose picture folder is read (the match screen's artwork game); null reads nothing.</summary>
    public string? PictureGame { get; set; }

    /// <summary>The stored print currently shown, for checks; null while the emblem is drawn.</summary>
    public CardImageKey? LoadedPicture => PortraitSource == VCardPortraitSource.Picture ? _loadedPicture : null;

    private void RequestPicture(CardImageKey? key)
    {
        _wantedPicture = key;
        if (key is null || string.IsNullOrWhiteSpace(PictureGame) || _loadedPicture == key || _read is not null) { UpdateProcessing(); return; }
        if (_readKey == key && Time.GetTicksMsec() < _retryAt) return;
        _readKey = key;
        var game = PictureGame!; var wanted = key.Value; var root = CardImageLoader.CaptureRootPreparation(); var files = _files;
        _read = Task.Run(() =>
        {
            try { return files.Read(System.IO.Path.Combine(root(), game), wanted); }
            catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException or ArgumentException) { return null; }
        });
        UpdateProcessing();
    }

    private void PollPicture()
    {
        if (_read is not { IsCompleted: true } read) return;
        _read = null;
        var bytes = read.Status == TaskStatus.RanToCompletion ? read.Result : null;
        _ = read.Exception; // Observe a fault; a picture that cannot be read leaves the emblem.
        if (bytes is not null && _readKey == _wantedPicture && Cut(bytes) is { } texture)
        {
            ReleasePicture();
            _portrait = texture; _loadedPicture = _readKey;
            QueueRedraw();
        }
        else _retryAt = Time.GetTicksMsec() + 5000;
        // The VTuber on stage may have changed while the file was read.
        if (_wantedPicture != _loadedPicture && _wantedPicture != _readKey) RequestPicture(_wantedPicture);
        UpdateProcessing();
    }

    private static ImageTexture? Cut(byte[] bytes)
    {
        using var image = new Image();
        if (image.LoadPngFromBuffer(bytes) != Error.Ok || image.IsEmpty()) return null;
        var size = new Vector2(image.GetWidth(), image.GetHeight());
        var window = CardFace.VCardArtWindow(size, new Rect2(0, 0, 1, 1));
        var region = new Rect2I((int)window.Position.X, (int)window.Position.Y, Math.Max(1, (int)window.Size.X), Math.Max(1, (int)window.Size.Y));
        region = region.Intersection(new Rect2I(0, 0, image.GetWidth(), image.GetHeight()));
        if (region.Size.X < 8 || region.Size.Y < 8) return null;
        using var face = image.GetRegion(region);
        face.Resize(PortraitSide, PortraitSide, Image.Interpolation.Lanczos);
        face.Convert(Image.Format.Rgba8);
        return ImageTexture.CreateFromImage(face);
    }

    private void ReleasePicture()
    {
        _portrait?.Dispose(); _portrait = null; _loadedPicture = null;
    }
}
