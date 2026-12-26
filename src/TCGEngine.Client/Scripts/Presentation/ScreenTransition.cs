// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Fades from the screen that was shown last to the one that replaced it. The new screen is there and usable at once;
/// this only paints the last picture of the old one over it while it fades away.
/// </summary>
public partial class ScreenTransition : TextureRect
{
    private float _age, _duration;
    private ulong _capturedFrame = ulong.MaxValue;
    private Type? _from;

    /// <summary>Which screen is shown now; a refresh of the same one does not fade.</summary>
    public Func<Type?> Shown { get; init; } = () => null;
    public bool Running => Visible;
    public int TotalStarted { get; private set; }

    public override void _Ready()
    {
        Name = "ScreenTransition"; MouseFilter = MouseFilterEnum.Ignore; FocusMode = FocusModeEnum.None;
        ExpandMode = ExpandModeEnum.IgnoreSize; StretchMode = StretchModeEnum.Scale; ZIndex = 200;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false; SetProcess(false);
    }

    /// <summary>Call before the old screen is taken down: the picture is the one the player is looking at.</summary>
    public void Begin(float seconds = UiMotion.Screen)
    {
        if (!UiMotion.Enabled || !IsInsideTree()) { End(); return; }
        // One user action can pass through several screens in one frame; the player saw only the first of them.
        if (Engine.GetProcessFrames() == _capturedFrame && Running) { _duration = Math.Max(_duration, seconds); return; }
        // A headless run renders with the dummy server: its viewport texture has no image, and asking for one logs
        // 'Parameter "t" is null' (texture_2d_get) before it returns nothing. There is no picture to fade from.
        if (DisplayServer.GetName() == "headless") { End(); return; }
        using var picture = GetViewport().GetTexture()?.GetImage();
        if (picture is null || picture.IsEmpty()) { End(); return; }
        End();
        Texture = ImageTexture.CreateFromImage(picture);
        _capturedFrame = Engine.GetProcessFrames(); _from = Shown();
        _age = 0; _duration = seconds; Modulate = Colors.White; Visible = true; TotalStarted++;
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        if (_age == 0 && _from is not null && Shown() == _from) { End(); return; }
        // Building the new screen can take longer than the whole fade; that time must not eat it.
        _age += Math.Min((float)delta, 1 / 30f);
        if (_age >= _duration) { End(); return; }
        var left = 1 - _age / _duration;
        Modulate = new Color(1, 1, 1, left * left * (3 - 2 * left));
    }

    private void End()
    {
        Visible = false; SetProcess(false);
        var picture = Texture; Texture = null; picture?.Dispose();
    }

    public override void _ExitTree() => End();
}
