// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The dark veil: dims the screen except the lit rectangles, and lets a click through only where the plan says.
/// </summary>
public partial class LessonVeil : Control
{
    private Rect2[] _holes = [], _through = [];

    /// <summary>The colour of the rims around the lit areas; each game gives its own.</summary>
    public Color RimColor { get; set; } = new(0.37f, 0.84f, 1f);

    /// <summary>How dark the veil is outside the lit areas (0 to 1).</summary>
    public float Shade { get; set; } = .72f;

    /// <summary>Raised when the learner clicks the veil itself, outside every lit area: a click the step does not ask for.</summary>
    public event Action? MissedClick;
    private ShaderMaterial? _material;
    private Rims _rims = null!;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/lesson-veil.gdshader") };
        _material.SetShaderParameter("shade", new Color(0.008f, 0.03f, 0.07f, Shade));
        Material = _material;
        // The rims are drawn by a child without the veil's shader, which would otherwise dim them as well.
        _rims = new Rims { Name = "Rims", MouseFilter = MouseFilterEnum.Ignore, UseParentMaterial = false, Color = RimColor };
        AddChild(_rims);
        _rims.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    private sealed partial class Rims : Control
    {
        public Rect2[] Holes { get; set; } = [];
        public Color Color { get; set; }

        private readonly StyleBoxFlat _rim = new() { DrawCenter = false, AntiAliasing = true };

        public override void _Draw()
        {
            // The corners follow the veil's lit areas (radius in lesson-veil.gdshader).
            _rim.BorderColor = Color with { A = .85f }; _rim.SetBorderWidthAll(2); _rim.SetCornerRadiusAll(12);
            foreach (var hole in Holes) DrawStyleBox(_rim, GetGlobalTransform().AffineInverse() * hole);
        }
    }

    /// <summary>The lit areas, the clickable ones among them, and whether the screen is dimmed at all.</summary>
    /// <param name="bright">A dragged card and the card being read: bright wherever they are, without a rim of their own.</param>
    public void Show(Rect2[] holes, Rect2[] clickThrough, bool dim, params Rect2?[] bright)
    {
        _holes = holes; _through = clickThrough;
        Visible = dim;
        if (_material is null) return;
        var packed = new Vector4[8];
        var open = holes.Concat(bright.OfType<Rect2>()).ToArray();
        for (var i = 0; i < Math.Min(8, open.Length); i++)
        {
            var local = GetGlobalTransform().AffineInverse() * open[i];
            packed[i] = new Vector4(local.Position.X, local.Position.Y, local.Size.X, local.Size.Y);
        }
        _material.SetShaderParameter("holes", packed);
        _material.SetShaderParameter("hole_count", Math.Min(8, open.Length));
        _material.SetShaderParameter("veil_size", Size);
        // A rim is drawn above the table; one that ran across the card being read would cross out its text.
        _rims.Holes = holes.Where(hole => !bright.OfType<Rect2>().Any(read => read.Intersects(hole) && !read.Encloses(hole) && read.Size.X > 300)).ToArray();
        _rims.QueueRedraw();
        QueueRedraw();
    }

    /// <summary>The lit areas the veil let through, for checks.</summary>
    public IReadOnlyList<Rect2> ClickThrough => _through;

    /// <summary>The lit areas, for checks.</summary>
    public IReadOnlyList<Rect2> Holes => _holes;

    /// <summary>A point inside a click-through area is not the veil's: the control underneath gets it.</summary>
    public override bool _HasPoint(Vector2 point)
    {
        var global = GetGlobalTransform() * point;
        return !_through.Any(rect => rect.HasPoint(global));
    }

    public override void _GuiInput(InputEvent input)
    {
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) MissedClick?.Invoke();
    }

    // A full-size base for the shader to dim; the cyan rims around the lit areas are the child's.
    public override void _Draw() => DrawRect(new Rect2(Vector2.Zero, Size), Colors.White);
}
