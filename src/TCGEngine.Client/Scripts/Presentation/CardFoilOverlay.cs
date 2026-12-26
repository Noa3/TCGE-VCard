// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>A mouse-transparent, illustration-only layer with an owned per-face material.</summary>
public partial class CardFoilOverlay : ColorRect
{
    private ShaderMaterial? _owned;
    internal bool Animated { get; private set; }
    public override void _Ready()
    {
        _owned = (ShaderMaterial)Material.Duplicate();
        Material = _owned;
    }
    internal void Configure(bool active, bool animate, int treatment, Rect2 area, Rect2 protectedImage)
    {
        Visible = active; Position = area.Position; Size = area.Size; Animated = active && animate;
        SetProcess(Animated);
        _owned?.SetShaderParameter("animate", Animated);
        _owned?.SetShaderParameter("finish_mode", treatment);
        _owned?.SetShaderParameter("sleeve_only", true);
        var relative = new Rect2((protectedImage.Position - area.Position) / area.Size, protectedImage.Size / area.Size);
        _owned?.SetShaderParameter("protected_region", new Vector4(relative.Position.X, relative.Position.Y, relative.End.X, relative.End.Y));
    }
    private Vector2 _lastView;

    public override void _Process(double delta)
    {
        if (!Animated || !IsVisibleInTree() || _owned is null) return;
        var view = ((GetLocalMousePosition() / Size.Max(Vector2.One)) - Vector2.One * .5f).Clamp(-Vector2.One, Vector2.One);
        if (view.DistanceSquaredTo(_lastView) < .0001f) return;
        _lastView = view;
        _owned.SetShaderParameter("view_shift", view);
    }

    public override void _ExitTree()
    {
        Material = null; _owned?.Dispose(); _owned = null;
    }
}
