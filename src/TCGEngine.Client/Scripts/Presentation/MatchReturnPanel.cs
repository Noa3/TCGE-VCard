// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Lies over the table while the connection is gone: says that the game is coming back by itself, and lets the player try at once or leave.
/// Nothing behind it can be pressed meanwhile.
/// </summary>
public partial class MatchReturnPanel : CanvasLayer
{
    private readonly Label _state = FrontendStyle.Text("", 18, null, true);
    private readonly Button _retry = FrontendStyle.Action("connect.return.now", true), _leave = FrontendStyle.Action("connect.return.leave");
    private readonly ProgressBar _bar = new() { ShowPercentage = false, CustomMinimumSize = new Vector2(0, 8), MouseFilter = Control.MouseFilterEnum.Ignore };
    private Control _box = null!;
    private double _age;
    private string _shown = "";

    /// <summary>After this many seconds the panel says that the other end may be gone for good.</summary>
    public const double LongAfter = 45;

    public event Action? RetryRequested, LeaveRequested;

    /// <summary>The words shown now, for checks.</summary>
    public string State => _state.Text;

    public override void _Ready()
    {
        Name = "MatchReturn"; Layer = FrontendStyle.DialogLayer + 10; ProcessMode = ProcessModeEnum.Always;
        var veil = new ColorRect { Name = "Veil", Color = new Color(0, 0, 0, .55f), MouseFilter = Control.MouseFilterEnum.Stop, Theme = UiLook.ControlTheme };
        AddChild(veil); veil.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; veil.AddChild(center); center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var surface = FrontendStyle.Surface(28, featured: true); surface.CustomMinimumSize = new Vector2(560, 0); center.AddChild(surface); _box = surface;
        var column = FrontendStyle.Column(16); surface.AddChild(column);
        column.AddChild(FrontendStyle.Heading("connect.return.title", 26, true));
        _state.Name = "MatchReturnState"; _state.AutoTranslateMode = AutoTranslateModeEnum.Disabled; column.AddChild(_state);
        // A track, so that the moving part does not look like something left over.
        foreach (var (part, colour) in new[] { ("background", new Color(UiLook.Now.LeadBright, .16f)), ("fill", new Color(UiLook.Now.LeadBright)) })
        {
            var box = new StyleBoxFlat { BgColor = colour }; box.SetCornerRadiusAll(4); _bar.AddThemeStyleboxOverride(part, box);
        }
        _bar.Visible = _bar.Indeterminate = !UiMotion.Reduced; column.AddChild(_bar);
        var actions = FrontendStyle.Row(10); column.AddChild(actions);
        _leave.Name = "MatchReturnLeave"; _leave.CustomMinimumSize = new Vector2(0, 54); _leave.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _retry.Name = "MatchReturnNow"; _retry.CustomMinimumSize = new Vector2(0, 54); _retry.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        actions.AddChild(_leave); actions.AddChild(_retry);
        _retry.Pressed += () => RetryRequested?.Invoke(); _leave.Pressed += () => LeaveRequested?.Invoke(); BackKey.Leaves(_leave, BackKey.Dialog);
        _retry.GrabFocus(true);
        Say();
    }

    private void Say()
    {
        var text = UiLocalization.Text(_age > LongAfter ? "connect.return.long" : "connect.return.trying");
        if (text != _shown) _state.Text = _shown = text;
    }

    public override void _Process(double delta)
    {
        _age += delta; Say();
        _box.PivotOffset = _box.Size / 2; _box.Scale = Vector2.One * DeviceUi.OverTable(GetWindow());
    }

    // The keys belong to the two buttons; none may reach the table, whose main button also listens to Space.
    public override void _Input(InputEvent @event)
    {
        if (@event is not (InputEventKey or InputEventShortcut or InputEventJoypadButton)) return;
        if (@event.IsPressed() && !@event.IsEcho())
        {
            var other = _leave.HasFocus() ? _retry : _leave;
            if (@event.IsActionPressed("ui_accept")) (_leave.HasFocus() ? LeaveRequested : RetryRequested)?.Invoke();
            else if (@event.IsActionPressed("ui_focus_next") || @event.IsActionPressed("ui_focus_prev") || @event.IsActionPressed("ui_left") || @event.IsActionPressed("ui_right"))
                other.GrabFocus();
        }
        GetViewport()?.SetInputAsHandled();
    }
}
