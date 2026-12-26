// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// One lit area on screen - a card's face or the picture strip of a deck row. It follows the pointer as if the card were
/// tilted in the hand, wanders slowly on a phone and stands still with reduced motion.
/// </summary>
internal sealed partial class VCardHoloLight : Control
{
    /// <summary>Where the light stands when nothing moves it.</summary>
    internal static readonly Vector2 Rest = new(-.25f, -.35f);
    private const float GlintTime = .75f;

    private ShaderMaterial? _light;
    private VCardHoloLook _look;
    private Vector2 _tilt = Rest;
    private float _glint = 1;
    private Texture2D? _print;
    private Rect2 _region;

    internal Vector2 Tilt => _tilt;
    internal bool Glinting => _glint < 1;
    internal VCardHoloLook Look => _look;

    public VCardHoloLight() { MouseFilter = MouseFilterEnum.Ignore; TextureFilter = TextureFilterEnum.LinearWithMipmaps; SetProcess(false); }

    /// <summary>Lights the area with a look. <paramref name="print"/> is drawn by the light itself; null lays it over what is there.</summary>
    internal bool Show(VCardHoloLook look, Rect2 area, Texture2D? print, Rect2 region, Vector2 typeEdges, bool row = false)
    {
        if (look != _look || _light is null)
        {
            Material = null; _light?.Dispose();
            _light = look == VCardHoloLook.None ? null : VCardHoloSettings.Material(look, table: false);
            Material = _light; _look = _light is null ? VCardHoloLook.None : look;
        }
        Visible = _light is not null; SetProcess(Visible);
        if (_light is null) return false;
        Position = area.Position; Size = area.Size; _print = print; _region = region;
        _light.SetShaderParameter("strength", VCardHoloLooks.Strength(VCardHoloSettings.Level));
        _light.SetShaderParameter("drift", VCardHoloSettings.Phone && !VCardHoloSettings.Still ? 1f : 0f);
        _light.SetShaderParameter("has_print", print is not null);
        if (print is not null)
        {
            var whole = print.GetSize();
            _light.SetShaderParameter("region", new Vector4(region.Position.X / whole.X, region.Position.Y / whole.Y, region.Size.X / whole.X, region.Size.Y / whole.Y));
        }
        // A face without a print is lit in part, a row like a cut from a card of its own width.
        var card = print is null ? CardFace.FaceSize : area.Size;
        _light.SetShaderParameter("size", row ? area.Size / 110 : new Vector2(1, card.Y / card.X));
        _light.SetShaderParameter("place", row || print is not null ? new Vector4(0, 0, 1, 1)
            : new Vector4(area.Position.X / card.X, area.Position.Y / card.Y, area.Size.X / card.X, area.Size.Y / card.Y));
        _light.SetShaderParameter("type_edges", typeEdges);
        _light.SetShaderParameter("row", row);
        _light.SetShaderParameter("tilt", _tilt);
        QueueRedraw();
        return true;
    }

    /// <summary>One short glint across the area; none with reduced motion.</summary>
    internal void Glint() { if (!VCardHoloSettings.Still) _glint = 0; }

    public override void _Draw()
    {
        if (_print is not null && IsInstanceValid(_print)) DrawTextureRectRegion(_print, new Rect2(Vector2.Zero, Size), _region);
        else if (_print is null) DrawRect(new Rect2(Vector2.Zero, Size), Colors.White);
    }

    public override void _Process(double delta)
    {
        if (_light is null || !IsVisibleInTree()) return;
        if (_glint < 1)
        {
            _glint = VCardHoloSettings.Still ? 1 : Math.Min(1, _glint + (float)delta / GlintTime);
            _light.SetShaderParameter("glint", _glint);
        }
        var target = VCardHoloSettings.Still ? Rest : Lean(GetLocalMousePosition(), Size);
        var tilt = VCardHoloSettings.Still ? Rest : _tilt.Lerp(target, 1 - Mathf.Exp(-11 * (float)delta));
        if (tilt.DistanceSquaredTo(_tilt) < .000004f) return;
        _tilt = tilt;
        _light.SetShaderParameter("tilt", _tilt);
    }

    /// <summary>The lean of a card towards the pointer, -1..1 a side; a pointer far away only turns it.</summary>
    internal static Vector2 Lean(Vector2 pointer, Vector2 size)
    {
        var reach = size * .62f;
        var lean = (pointer - size / 2) / new Vector2(Math.Max(1, reach.X), Math.Max(1, reach.Y));
        return lean.LengthSquared() > 1 ? lean.Normalized() : lean;
    }

    public override void _ExitTree()
    {
        // A reparented control comes back with a fresh material on its next Show.
        Material = null; _light?.Dispose(); _light = null; _look = VCardHoloLook.None; _print = null;
    }
}
