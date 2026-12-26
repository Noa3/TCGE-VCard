// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class CardFace
{
    private Texture2D? _backArtwork;
    public string BackArtworkPath { get; private set; } = CardBackSelection.DefaultArtwork;

    /// <summary>Room presentation only; never derive a back from card identity or retained details.</summary>
    public bool SetBackPresentation(MatchPresentationProfile profile)
    {
        // A back drawn by code is not loaded from an asset (CardBackSelection).
        var path = CardBackSelection.ArtworkPath(profile.Id);
        if (BackArtworkPath == path && _backArtwork is not null) return false;
        // Imported assets are borrowed Godot resources, shared by the normal resource cache.
        _backArtwork = LoadBackArtwork(path);
        BackArtworkPath = path; QueueRedraw(); return true;
    }

    private static Texture2D LoadBackArtwork(string path) =>
        path == VCardCardBack.ArtworkPath ? VCardCardBack.Texture(VCardBackTone.Neutral) :
        GD.Load<Texture2D>(path) ?? throw new InvalidOperationException("Missing card-back artwork: " + path);

    private void DrawBackArtwork()
    {
        _backArtwork ??= LoadBackArtwork(BackArtworkPath);
        var target = new Rect2(new Vector2(7, 7), RenderSize - new Vector2(14, 14));
        var source = new Vector2(_backArtwork.GetWidth(), _backArtwork.GetHeight());
        // Preserve emblem proportions on compact square bodies instead of squashing the portrait.
        var scale = Math.Max(target.Size.X / source.X, target.Size.Y / source.Y);
        var sample = target.Size / scale;
        DrawTextureRectRegion(_backArtwork, target, new Rect2((source - sample) / 2, sample));
    }
}
