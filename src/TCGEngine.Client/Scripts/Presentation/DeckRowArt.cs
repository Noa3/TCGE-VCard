// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The narrow picture strips behind the deck's rows, cut from the stored prints of the deck's cards.
/// </summary>
/// <remarks>
/// <b>Local files only, one at a time.</b> A strip is read and cut on a worker, at most one a frame, so
/// opening a deck never waits for its pictures; a card without a stored print simply keeps its plain row. The strips are
/// small copies of their own: a hundred different cards would otherwise push the catalogue's faces out of
/// <see cref="CardArtworkCache"/>.
/// </remarks>
public partial class DeckRowArt : Node
{
    /// <summary>The size a strip is kept in; its shape decides how much of the picture it shows.</summary>
    public Vector2I StripSize { get; init; } = new(440, 64);
    /// <summary>For a list that is rolled: the card that came into sight last is read first, and the oldest strip makes room.</summary>
    public bool NewestFirst { get; init; }
    private const int Most = 160;
    private readonly CardArtworkFiles _files = new();
    private readonly Dictionary<(string Game, CardImageKey Key), ImageTexture?> _strips = new();
    private readonly LinkedList<(string Game, CardImageKey Key)> _wanted = new();
    private readonly Dictionary<(string Game, CardImageKey Key), long> _asked = new();
    private long _asks;
    private ((string Game, CardImageKey Key) Address, Task<Image?> Read)? _reading;

    /// <summary>A strip that was asked for has arrived.</summary>
    public event Action? Arrived;

    public override void _Ready() { SetProcess(_wanted.Count > 0); CardArtworkCache.PrintsChanged += LookAgain; }

    /// <summary>The strip of a card, or null while it is on its way or when no print is stored.</summary>
    public Texture2D? Of(string? game, CardDefinition card)
    {
        if (game is not "vcard") return null;
        var address = (game, new CardImageKey(card.Name, card.SetCode, card.CollectorNumber));
        if (NewestFirst) _asked[address] = ++_asks;
        if (_strips.TryGetValue(address, out var strip)) return strip;
        if (_strips.Count >= Most)
        {
            if (!NewestFirst) return null;
            // The one that was out of sight longest. A tile may still hold the texture for a frame, so it is let go, not disposed.
            var oldest = _strips.Keys.MinBy(key => _asked.GetValueOrDefault(key));
            _strips.Remove(oldest); _asked.Remove(oldest); _wanted.Remove(oldest);
        }
        _strips.Add(address, null); _wanted.AddLast(address); SetProcess(true);
        return null;
    }

    // Prints arrive one by one while a deck's pictures are downloaded: only the rows still without one look again.
    private void LookAgain(string game)
    {
        foreach (var address in _strips.Where(entry => entry.Value is null && entry.Key.Game == game).Select(entry => entry.Key))
            if (!_wanted.Contains(address)) _wanted.AddLast(address);
        if (_wanted.Count > 0 && IsInsideTree()) SetProcess(true);
    }

    public override void _Process(double delta)
    {
        if (_reading is { } reading)
        {
            if (!reading.Read.IsCompleted) return;
            _reading = null; _ = reading.Read.Exception; // A print that cannot be read leaves the plain row.
            if (reading.Read.Status == TaskStatus.RanToCompletion && reading.Read.Result is { } cut)
            {
                if (_strips.TryGetValue(reading.Address, out var before))
                { if (!NewestFirst) before?.Dispose(); _strips[reading.Address] = ImageTexture.CreateFromImage(cut); Arrived?.Invoke(); }
                cut.Dispose();
            }
        }
        if ((NewestFirst ? _wanted.Last : _wanted.First) is not { } wanted) { SetProcess(false); return; }
        var next = wanted.Value; _wanted.Remove(wanted);
        var root = CardImageLoader.CaptureRootPreparation(); var files = _files; var size = StripSize;
        _reading = (next, Task.Run(() =>
        {
            try { return files.Read(System.IO.Path.Combine(root(), next.Game), next.Key) is { } bytes ? Cut(next.Game, bytes, size) : null; }
            catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException or ArgumentException) { return null; }
        }));
    }

    // On the worker: decoding a print takes longer than a frame of a list that is being rolled.
    private static Image? Cut(string game, byte[] bytes, Vector2I size)
    {
        using var image = new Image();
        if (image.LoadPngFromBuffer(bytes) != Error.Ok || image.IsEmpty()) return null;
        // The band of the picture where a face usually is: a little above the middle of the art box.
        var (left, width, middle) = game == "vcard" ? (.07f, .86f, .30f) : (.08f, .84f, .27f);
        var w = (int)(image.GetWidth() * width); var h = Math.Max(8, w * size.Y / size.X);
        var region = new Rect2I((int)(image.GetWidth() * left), Math.Clamp((int)(image.GetHeight() * middle) - h / 2, 0, Math.Max(0, image.GetHeight() - h)), w, h)
            .Intersection(new Rect2I(0, 0, image.GetWidth(), image.GetHeight()));
        if (region.Size.X < 16 || region.Size.Y < 4) return null;
        var strip = image.GetRegion(region);
        strip.Resize(size.X, size.Y, Image.Interpolation.Lanczos); strip.Convert(Image.Format.Rgba8);
        return strip;
    }

    public override void _ExitTree()
    {
        CardArtworkCache.PrintsChanged -= LookAgain;
        foreach (var strip in _strips.Values) strip?.Dispose();
        _strips.Clear(); _wanted.Clear(); _asked.Clear();
    }
}
