// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// A screen that covers everything the moment something heavy is opened, says what is being prepared and keeps moving while frames are drawn.
/// </summary>
/// <remarks>
/// A button press runs on the UI thread; whatever it builds there is not drawn before it returns. So the curtain is shown first, one frame is
/// drawn, and only then the work starts (<see cref="Run"/>). It takes every press while it is up, is removed after the new screen's first frames,
/// and removes itself with a message when the work throws or takes longer than <see cref="Limit"/>.
/// </remarks>
public partial class LoadingCurtain : CanvasLayer
{
    /// <summary>The longest the curtain stays when nothing ends it.</summary>
    public const double Limit = 90, SlowAfter = 3.5;
    private Control _root = null!;
    private Label _message = null!, _slow = null!;
    private ProgressBar _bar = null!;
    private TextureRect _plate = null!;
    private bool _pictured;
    private double _age;
    private ulong _shownMs;

    /// <summary>The curtain of the running application; null before it exists.</summary>
    public static LoadingCurtain? Current { get; private set; }

    public bool Active { get; private set; }

    /// <summary>What is being prepared is a table with music of its own: the menus' song fades out while the curtain is up.</summary>
    public bool LeadsToTable { get; private set; }

    /// <summary>Milliseconds from <see cref="Show"/> to the end of the first frame that drew it; -1 before that. For measurements.</summary>
    public long FirstDrawMs { get; private set; } = -1;

    public int TimesShown { get; private set; }

    /// <summary>The curtain was removed because the work failed or ran out of time; carries the readable reason.</summary>
    public event Action<string>? Failed;

    public override void _Ready()
    {
        Current = this; Layer = 120; Visible = false; ProcessMode = ProcessModeEnum.Always;
        _root = GetNode<Control>("Root"); _message = GetNode<Label>("Root/Center/Box/Message"); _slow = GetNode<Label>("Root/Center/Box/Slow");
        _bar = GetNode<ProgressBar>("Root/Center/Box/Bar"); _plate = GetNode<TextureRect>("Root/Center/Box/Plate");
        _message.AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled; _slow.AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled;
        SetProcess(false);
    }

    public override void _ExitTree() { if (Current == this) Current = null; }

    /// <summary>Covers the screen now; the first drawn frame follows at the end of this one.</summary>
    public void Show(string messageKey)
    {
        if (Active) return;
        LeadsToTable = messageKey is "curtain.lesson" or "curtain.table";
        Active = true; Visible = true; TimesShown++; _age = 0; _reached = -1; FirstDrawMs = -1; _shownMs = Time.GetTicksMsec();
        if (!_pictured)
        {
            // The same dark ground as the menus, out of focus; a missing picture leaves the plain night.
            _pictured = true; var ground = _root.GetNode<Control>("Ground");
            var picture = FrontendStyle.Picture("menu-ground"); ground.AddChild(picture); picture.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        }
        _root.Theme = UiLook.ControlTheme; _plate.Texture = FrontendStyle.EditionArt("name-plate"); _plate.Visible = _plate.Texture is not null;
        _message.Text = UiLocalization.Text(messageKey); _slow.Text = ""; _root.Modulate = Colors.White;
        // Moving is the sign of life; a player who asked for stillness gets a bar that only fills as the work reports.
        _bar.Indeterminate = !UiMotion.Reduced; _bar.Value = 0;
        SetProcess(true); Fit();
        // Shown again before a frame was drawn (always so without a display), it still waits for the first one.
        if (_awaitsFrame) return;
        _awaitsFrame = true;
        RenderingServer.Singleton.Connect(RenderingServer.SignalName.FramePostDraw, Callable.From(OnDrawn), (uint)GodotObject.ConnectFlags.OneShot);
    }

    /// <summary>The words keep their size on a phone while the window changes from the menus' scale to the table's.</summary>
    private void Fit()
    {
        var center = _root.GetNode<Control>("Center"); var window = GetWindow();
        center.PivotOffset = center.Size / 2;
        center.Scale = Vector2.One * DeviceUi.OverTable(window);
    }

    /// <summary>How far the work is. <paramref name="counted"/>: it knows its number of steps, so the bar fills instead of running to and fro.</summary>
    public void SetProgress(float fraction) => SetProgress(fraction, false);

    public void SetProgress(float fraction, bool counted)
    {
        // Work that gets on is not stuck, however slow the device is.
        if (fraction > _reached) { _reached = fraction; _age = Math.Min(_age, SlowAfter); }
        if (counted && _bar.Indeterminate) _bar.Indeterminate = false;
        if (counted || UiMotion.Reduced) _bar.Value = Mathf.Clamp(fraction, 0, 1) * 100;
    }

    private float _reached;

    public void SetMessage(string key) { if (Active) _message.Text = UiLocalization.Text(key); }

    private bool _awaitsFrame;
    private void OnDrawn() { _awaitsFrame = false; if (Active && FirstDrawMs < 0) FirstDrawMs = (long)(Time.GetTicksMsec() - _shownMs); }

    public override void _Process(double delta)
    {
        // A long build holds the frames up and then reports itself in one step: that is work, not a curtain nobody ends.
        _age += Math.Min(delta, SlowAfter);
        Fit();
        if (_age > SlowAfter && _slow.Text.Length == 0) _slow.Text = UiLocalization.Text("curtain.slow");
        if (_age > Limit) End(UiLocalization.Text("curtain.timeout"));
    }

    // While it is up nothing behind it may be pressed, and Escape must not reach the screen that is being replaced.
    public override void _Input(InputEvent @event)
    {
        if (Active && @event is InputEventKey or InputEventShortcut) GetViewport().SetInputAsHandled();
    }

    /// <summary>Takes the curtain away after the new screen has drawn a few frames (immediately when the player asked for stillness).</summary>
    public async void Release(int frames = 3)
    {
        if (!Active || _releasing) return;
        _releasing = true;
        try
        {
            _reached = -1;
            await TableReveal.Play(this);
        }
        catch (Exception exception) { GD.PushWarning($"table: {exception}"); }
        finally { _releasing = false; }
        if (!Active || !IsInsideTree()) return;
        for (var i = 0; i < frames && IsInsideTree(); i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!Active || !IsInsideTree()) return;
        if (UiMotion.Enabled) { var tween = CreateTween(); tween.TweenProperty(_root, "modulate:a", 0f, .16f); await ToSignal(tween, Tween.SignalName.Finished); }
        Hide_();
    }

    private bool _releasing;

    private void Hide_() { Active = false; Visible = false; SetProcess(false); }

    private void End(string failure) { Hide_(); Failed?.Invoke(failure); }

    /// <summary>
    /// Shows the curtain, lets one frame draw it, runs <paramref name="work"/>, and removes the curtain after the result has drawn.
    /// A second call while the curtain is up does nothing. Returns whether the work completed.
    /// </summary>
    public async Task<bool> Run(string messageKey, Func<Action<float>, Task> work)
    {
        if (Active) return false;
        Show(messageKey);
        await Drawn();
        try { await work(SetProgress); }
        catch (Exception exception) { GD.PushWarning($"curtain: {exception}"); if (Active) End(exception.Message); return false; }
        Release();
        return true;
    }

    /// <summary>Completes once the frame that shows the curtain has been drawn. A headless run draws nothing and never reports it, so two frames pass instead.</summary>
    public async Task Drawn()
    {
        if (DisplayServer.GetName() != "headless") { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); return; }
        for (var i = 0; i < 2 && IsInsideTree(); i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>The same for work that must run on the UI thread as one piece: the curtain is drawn first.</summary>
    public Task<bool> RunSync(string messageKey, Action work) => Run(messageKey, _ => { work(); return Task.CompletedTask; });
}
