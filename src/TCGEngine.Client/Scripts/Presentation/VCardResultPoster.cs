// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The poster behind the VCard result rings: the two VTubers that were on stage when the match ended, side by side with a
/// slanted light between them. The winner stands in full colour, the other one steps back into the dark.
/// </summary>
/// <remarks>
/// <para>
/// <b>Only what the view disclosed.</b> The pictures are the revealed cards on the two Active Spots of the final view. A
/// seat without one, or without a stored print, keeps its coloured light; nothing is fetched here.
/// </para>
/// <para>
/// <b>Read once, off the main thread.</b> The node polls its reads only until they are done and then rests.
/// </para>
/// </remarks>
public partial class VCardResultPoster : Control
{
    private sealed class Side
    {
        public VCardSeatBadgePresentation.ResultRing Ring = null!;
        public CardImageKey? Key;
        public Task<byte[]?>? Read;
        public ImageTexture? Picture;
    }

    private static readonly Color Ink = new(VCardSeatBadgePresentation.InkHex);
    private readonly CardArtworkFiles _files = new();
    private readonly List<Side> _sides = new();
    private float _progress = 1;

    /// <summary>How far the two halves have slid together, 0 to 1.</summary>
    public float Progress { get => _progress; set { _progress = value; QueueRedraw(); } }

    /// <summary>How many of the two pictures are shown, for checks.</summary>
    public int Pictures => _sides.Count(side => side.Picture is not null);

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore; ShowBehindParent = true; ClipContents = true;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        Resized += QueueRedraw; SetProcess(_sides.Any(side => side.Read is not null));
    }

    /// <summary>Shows the rings' VTubers. <paramref name="game"/> names the picture folder; null shows the lights alone.</summary>
    public void Present(IReadOnlyList<VCardSeatBadgePresentation.ResultRing> rings, string? game)
    {
        while (_sides.Count > rings.Count) { _sides[^1].Picture?.Dispose(); _sides.RemoveAt(_sides.Count - 1); }
        for (var i = 0; i < rings.Count; i++)
        {
            if (i == _sides.Count) _sides.Add(new Side());
            var side = _sides[i]; side.Ring = rings[i];
            if (side.Key == rings[i].Picture) continue;
            side.Picture?.Dispose(); side.Picture = null; side.Read = null; side.Key = rings[i].Picture;
            if (side.Key is not { } wanted || string.IsNullOrWhiteSpace(game)) continue;
            var root = CardImageLoader.CaptureRootPreparation(); var files = _files;
            side.Read = Task.Run(() =>
            {
                try { return files.Read(System.IO.Path.Combine(root(), game), wanted); }
                catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException or ArgumentException) { return null; }
            });
        }
        SetProcess(_sides.Any(side => side.Read is not null)); QueueRedraw();
    }

    public override void _Process(double delta)
    {
        foreach (var side in _sides)
        {
            if (side.Read is not { IsCompleted: true } read) continue;
            side.Read = null; _ = read.Exception; // A picture that cannot be read leaves the light.
            if (read.Status != TaskStatus.RanToCompletion || read.Result is not { } bytes) continue;
            using var image = new Image();
            if (image.LoadPngFromBuffer(bytes) != Error.Ok || image.IsEmpty()) continue;
            image.Convert(Image.Format.Rgba8); image.GenerateMipmaps();
            side.Picture = ImageTexture.CreateFromImage(image); QueueRedraw();
        }
        if (_sides.All(side => side.Read is null)) SetProcess(false);
    }

    public override void _Draw()
    {
        if (_sides.Count == 0 || Size.X < 40 || Size.Y < 40) return;
        var font = GetThemeDefaultFont(); var ease = Mathf.SmoothStep(0, 1, _progress);
        var width = Size.X / _sides.Count; var slant = _sides.Count == 1 ? 0 : Size.Y * .12f;
        for (var i = 0; i < _sides.Count; i++)
        {
            var side = _sides[i]; var seat = new Color(VCardSeatBadgePresentation.SeatHex(side.Ring.Side));
            var first = i == 0; var last = i == _sides.Count - 1;
            var from = i * width - (first ? 0 : slant); var to = (i + 1) * width + (last ? 0 : slant);
            var shift = (1 - ease) * 60 * (i * 2 < _sides.Count ? -1 : 1);
            Vector2[] shape =
            [
                new((first ? 0 : i * width + slant) + shift, 0), new(to + shift, 0),
                new((last ? Size.X : (i + 1) * width - slant) + shift, Size.Y), new(from + shift, Size.Y),
            ];
            var lead = side.Ring.IsWinner || _sides.All(other => !other.Ring.IsWinner);
            Color[] light = [seat.Darkened(.55f), seat.Darkened(.55f), Ink, Ink];
            DrawPolygon(shape, light);
            if (side.Picture is { } picture)
            {
                var size = picture.GetSize(); var place = new Rect2(from + shift, 0, to - from, Size.Y);
                var window = CardFace.VCardArtWindow(size, place);
                var uvs = shape.Select(point => (window.Position + (point - place.Position) / place.Size * window.Size) / size).ToArray();
                var tone = (lead ? Colors.White : new Color(.36f, .42f, .52f)) with { A = ease };
                Color[] tones = [tone, tone, tone, tone];
                DrawPolygon(shape, tones, uvs, picture);
            }
            // The foot sinks into the plate, so the rings and their numbers stand on a calm ground.
            var clear = Ink with { A = 0 }; var low = Size.Y * .38f;
            Vector2[] foot = [new(from + shift, low), new(to + shift, low), new(to + shift, Size.Y), new(from + shift, Size.Y)];
            Color[] sink = [clear, clear, Ink, Ink];
            DrawPolygon(foot, sink);
            // The VTuber on stage names the half; a seat that ended with none keeps the player's own name plate.
            var plate = side.Ring.VTuber.Length > 0 ? side.Ring.VTuber : side.Ring.Name;
            if (plate.Length > 0)
            {
                var text = plate.ToUpperInvariant(); var measured = font.GetStringSize(text, fontSize: 17).X;
                var at = new Vector2(first ? 16 : Size.X - 16 - measured, 28);
                if (_sides.Count > 2) at.X = i * width + 16;
                DrawStringOutline(font, at, text, HorizontalAlignment.Left, -1, 17, 7, Ink with { A = .9f });
                DrawString(font, at, text, HorizontalAlignment.Left, -1, 17, lead ? Colors.White : new Color("b7c4d2"));
            }
        }
        for (var i = 1; i < _sides.Count; i++)
        {
            Vector2 top = new(i * width + slant, 0), end = new(i * width - slant, Size.Y);
            DrawLine(top, end, new Color(VCardSeatBadgePresentation.NearHex) with { A = .25f * ease }, 12, true);
            DrawLine(top, end, Colors.White with { A = .9f * ease }, 2.5f, true);
        }
        DrawRect(new Rect2(Vector2.Zero, Size), Colors.White with { A = .16f }, false, 1);
    }

    public override void _ExitTree()
    {
        foreach (var side in _sides) side.Picture?.Dispose();
        _sides.Clear();
    }
}
