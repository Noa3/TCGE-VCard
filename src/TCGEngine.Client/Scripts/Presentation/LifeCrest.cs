// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>Draws only an already-authorized score; hidden scores clear the pulse immediately.</summary>
public partial class LifeCrest : Control
{
    private ShaderMaterial _glass = null!;
    private StyleBoxFlat _deltaPlate = null!;
    private static readonly Vector2 DeltaOrigin = new(98, 26);
    private static Texture2D? _frameTexture;
    private static int _frameUsers;
    private bool _frameLease;
    private Label _score = null!, _delta = null!;
    private float _age = 2;
    private bool _reduced;
    private int? _previous;
    internal Color PublicTint { get; private set; }
    public string DisplayedScore => _score.Text;
    public string DisplayedDelta => _delta.Text;
    public bool Animating => IsProcessing() && !_reduced;

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(166, 112); MouseFilter = MouseFilterEnum.Ignore;
        _glass = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/life-glass.gdshader") };
        var glass = new ColorRect { Name = "Glass", Material = _glass, Color = Colors.White, Position = new Vector2(46, 17), Size = new Vector2(74,74), MouseFilter = MouseFilterEnum.Ignore };
        _fallbackGlass = glass; AddChild(glass);
        _frameTexture ??= GD.Load<Texture2D>("res://Assets/UI/life-crest.png");
        _frameUsers++; _frameLease = true;
        var frame = new TextureRect { Name = "Frame", Texture = _frameTexture,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Position = new Vector2(25, -2), Size = new Vector2(116,116), MouseFilter = MouseFilterEnum.Ignore };
        _fallbackFrame = frame; AddChild(frame);
        AddCrestSigil();
        _score = new Label { Name = "Score", Position = new Vector2(25, 56), Size = new Vector2(116,42),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
        _score.AddThemeFontSizeOverride("font_size", 38); _score.AddThemeColorOverride("font_color", MatchStyle.Text);
        _score.AddThemeColorOverride("font_outline_color", new Color(UiLook.Now.HudOutline)); _score.AddThemeConstantOverride("outline_size", 4); AddChild(_score);
        _delta = new Label { Name = "Delta", Position = DeltaOrigin, Size = new Vector2(68,30), Visible = false,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
        _deltaPlate = MatchStyle.Box(MatchStyle.Ink, MatchStyle.Gold, 2);
        _deltaPlate.ContentMarginTop = 1; _deltaPlate.ContentMarginBottom = 1;
        _delta.AddThemeStyleboxOverride("normal", _deltaPlate);
        _delta.AddThemeFontSizeOverride("font_size", 20); _delta.AddThemeConstantOverride("outline_size", 2);
        _delta.AddThemeColorOverride("font_outline_color", new Color(UiLook.Now.HudOutline)); AddChild(_delta);
        SetProcess(false);
    }

    public void Apply(int? score, Color tint, bool priority, bool reduced, bool reset)
    {
        Dress();
        var delta = reset ? 0 : PlayerHudPresentation.Delta(_previous, score);
        _previous = score; _score.Text = score?.ToString() ?? "?"; _reduced = reduced;
        _score.AddThemeFontSizeOverride("font_size", _score.Text.Length > 6 ? 15 : _score.Text.Length > 3 ? 24 : 32);
        PublicTint = tint;
        _glass.SetShaderParameter("tint", tint); _glass.SetShaderParameter("priority", priority ? 1f : 0f);
        if (reset || !score.HasValue) ClearPulse();
        else if (delta != 0)
        {
            _age = 0; _delta.Text = $"{delta:+0;-0}";
            // Publish the new pulse atomically, without borrowing the previous caption's faded pose.
            _delta.Position = DeltaOrigin; _delta.Modulate = Colors.White; _delta.Visible = true;
            _glass.SetShaderParameter("pulse", reduced ? 0f : 1f);
            // Fit the exact signed difference, including the Int32-to-Int32 extreme, without clipping digits.
            var font = _delta.GetThemeFont("font");
            var fontSize = 20;
            while (fontSize > 9 && font.GetStringSize(_delta.Text, fontSize: fontSize).X > 60) fontSize--;
            _delta.AddThemeFontSizeOverride("font_size", fontSize);
            var color = delta < 0 ? MatchStyle.Danger : MatchStyle.Mint;
            _deltaPlate.BorderColor = color;
            _delta.AddThemeColorOverride("font_color", color); _glass.SetShaderParameter("pulse_color", color);
            SetProcess(true);
        }
        SetReducedMotion(reduced);
    }

    public void SetReducedMotion(bool reduced)
    {
        _reduced = reduced;
        if (reduced) { _glass.SetShaderParameter("pulse", 0f); _delta.Position = DeltaOrigin; _delta.Modulate = Colors.White; }
    }

    private void ClearPulse()
    {
        _age = 2; _delta.Text = ""; _delta.Visible = false; _glass.SetShaderParameter("pulse", 0f); SetProcess(false);
    }

    public override void _Process(double delta)
    {
        _age += (float)delta;
        if (_age >= 1.5f) { ClearPulse(); return; }
        if (_reduced) return; // Static delta remains readable, without movement, flash or fade.
        var fade = 1 - Mathf.SmoothStep(.6f, 1.5f, _age);
        // Stay below the disconnect-status lane and above the score while the complete badge fades.
        _delta.Position = DeltaOrigin - new Vector2(_age * 6, 0); _delta.Modulate = new Color(1,1,1,fade);
        _glass.SetShaderParameter("pulse", Math.Max(0, 1 - _age * 2.5f));
    }

    public override void _ExitTree()
    {
        _glass?.Dispose();
        _deltaPlate?.Dispose();
        // All crests share the wrapper, including overlapping old/new match scenes.
        if (_frameLease)
        {
            _frameLease = false;
            if (--_frameUsers == 0) { _frameTexture?.Dispose(); _frameTexture = null; }
        }
    }
}
