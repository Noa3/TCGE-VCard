// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class CardFace
{
    private static Texture2D? _brass;
    private static Texture2D? _engraving;
    private static int _frameTextureUsers;
    private bool _hasFrameTexture;
    internal static int FrameTextureUsers => _frameTextureUsers;
    private readonly StyleBoxFlat _edge = new() {
        BgColor = new Color("101d26"), BorderColor = new Color(UiLook.Now.CardEdge),
        BorderWidthLeft = 1, BorderWidthTop = 1, BorderWidthRight = 1, BorderWidthBottom = 1,
        CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6, CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6,
        ShadowColor = new Color(0,0,0,.55f), ShadowSize = 5, ShadowOffset = new Vector2(2,4)
    };

    private void DrawPhysicalFrame(Color border)
    {
        _brass ??= GD.Load<Texture2D>("res://Assets/Environment/Stone/brass-albedo.png");
        if (!_hasFrameTexture) { _hasFrameTexture = true; _frameTextureUsers++; }
        // UI hands receive the same dark sleeve / metal reveal as the physical board cards.
        // The board viewport clips the external shadow; its actual mesh casts the 3D shadow.
        DrawStyleBox(_edge, new Rect2(new Vector2(-3,-3), RenderSize + new Vector2(6,10)));
        DrawRect(new Rect2(Vector2.Zero, RenderSize), new Color("14212b"));
        var palette = CardFramePalette.For(_explicitImageSource ? _imageGame : _artworkContext?.ArtworkGameId, Card, Revealed);
        DrawRect(new Rect2(new Vector2(7,7), RenderSize-new Vector2(14,14)), new Color(palette.Surface));
        if (Revealed && Card is not null && !PreservesPrintedLayout)
        {
            DrawCollectorFrame(palette, border);
            return;
        }
        // Keep the original plates around anonymous backs and intact printed faces.
        var rects = new[] {
            new Rect2(1,1,RenderSize.X-2,4), new Rect2(1,RenderSize.Y-5,RenderSize.X-2,4),
            new Rect2(1,5,4,RenderSize.Y-10), new Rect2(RenderSize.X-5,5,4,RenderSize.Y-10)
        };
        var metal = new Color(UiLook.Now.CardMetal.R, UiLook.Now.CardMetal.G, UiLook.Now.CardMetal.B);
        foreach (var rect in rects) DrawTextureRectRegion(_brass, rect, new Rect2(rect.Position * 2, rect.Size * 2), metal);
        DrawRect(new Rect2(new Vector2(6,6), RenderSize-new Vector2(12,12)), border, false, 1.2f);
        DrawLine(new Vector2(8,8),new Vector2(RenderSize.X-8,8),new Color("fff2d7"),1);
        DrawLine(new Vector2(8,RenderSize.Y-8),RenderSize-new Vector2(8,8),new Color("6e6e66"),1);
        foreach (var x in new[] { 9f, RenderSize.X-9 })
        foreach (var y in new[] { 9f, RenderSize.Y-9 })
        { DrawCircle(new Vector2(x,y), 2.4f, new Color("263844")); DrawCircle(new Vector2(x-.5f,y-.5f),1.1f,border); }
        if (Playable || Selected || Targetable)
            DrawRect(new Rect2(new Vector2(1,1),RenderSize-new Vector2(2,2)),border,false,2.4f);
    }

    private void DrawCollectorFrame(CardFramePalette palette, Color interaction)
    {
        var height = RenderSize.Y;
        var surface = new Color(palette.Surface);
        var accent = new Color(palette.Accent);
        var darkMetal = new Color("242728").Lerp(accent, .32f);
        var lightMetal = new Color("d6b980").Lerp(accent.Lightened(.40f), .58f);
        var innerShade = accent.Darkened(.27f);
        var bounds = new Rect2(Vector2.Zero, RenderSize);

        // Broad chamfers read at tabletop scale. The existing brass adds only restrained grain.
        DrawRect(bounds.Grow(-2), darkMetal, false, 4);
        var top = new Rect2(2, 2, 236, 4);
        DrawTextureRectRegion(_brass!, top, new Rect2(360, 472, 472, 8), lightMetal);
        DrawRect(top, lightMetal with { A = .65f });
        DrawLine(new Vector2(5, 6), new Vector2(235, 6), lightMetal, 2);
        DrawLine(new Vector2(6, height - 6), new Vector2(234, height - 6), lightMetal.Darkened(.20f), 2);
        DrawLine(new Vector2(6, 9), new Vector2(6, height - 9), lightMetal.Darkened(.14f), 2);
        DrawLine(new Vector2(234, 9), new Vector2(234, height - 9), innerShade, 2);

        var compact = DisplayMode == CardDisplayMode.Compact;
        // Title and footer are pale stock rather than foil; no texture crosses small type or stats.
        DrawRect(new Rect2(10, 9, 220, compact ? 24 : 30), surface.Lightened(.17f));
        DrawRect(new Rect2(10, height - 39, 220, 28), surface.Lightened(.11f));
        DrawRect(new Rect2(8, 38, 2, height - 54), accent);
        DrawRect(new Rect2(230, 38, 2, height - 54), accent);
        DrawLine(new Vector2(12, height - 9), new Vector2(228, height - 9), innerShade, 1);

        if (compact || !HasCachedImage)
        {
            var aperture = compact ? new Rect2(12, 37, 216, 153) : new Rect2(15, 44, 210, 114);
            DrawRect(aperture.Grow(2), innerShade);
            DrawLine(new Vector2(aperture.Position.X, aperture.End.Y + 2), aperture.End + new Vector2(0, 2), lightMetal, 1);
        }
        if (Playable || Selected || Targetable)
            DrawRect(bounds.Grow(-1), interaction, false, 2.4f);
    }

    public override void _ExitTree()
    {
        _backArtwork = null; // Release only this borrow; other live surfaces share the imported resource.
        if (_hasManaAssets) { _hasManaAssets = false; ManaSymbolAssets.Release(); }
        ReleaseArtwork();
        _edge.Dispose();
        // ResourceLoader shares the wrapper: disposing on each card exit would
        // invalidate cards still drawing. Release it with the last actual user,
        // before renderer shutdown instead of a late managed finalizer.
        if (!_hasFrameTexture) return;
        _hasFrameTexture = false;
        if (--_frameTextureUsers == 0)
        {
            _brass?.Dispose(); _brass = null;
            _engraving?.Dispose(); _engraving = null;
        }
    }
}
