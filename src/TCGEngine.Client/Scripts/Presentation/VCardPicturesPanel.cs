// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The main menu's window about the card pictures: how many are there, what the loading does now or why it waits, and the switch.
/// </summary>
/// <remarks>
/// The feed (<see cref="VCardPictureFeed"/>) decides and loads; this panel shows its status and writes the two preferences it reads.
/// </remarks>
public partial class VCardPicturesPanel : VBoxContainer
{
    private readonly Label _state, _why;
    private readonly ProgressBar _bar = Bar(10);
    private readonly FrontendToggle _load, _mobile;
    private readonly Button _retry;
    private BackgroundPicturesStatus? _shown;

    /// <summary>Whether the switch for mobile data belongs on this device.</summary>
    private static bool HasMobileData => OS.HasFeature("android") || OS.GetCmdlineUserArgs().Contains("--vcard-pictures-check");

    /// <param name="close">Closes the window the panel stands in.</param>
    public VCardPicturesPanel(Action close)
    {
        Name = "VCardPicturesPanel"; SizeFlagsVertical = SizeFlags.ExpandFill; AddThemeConstantOverride("separation", 12);
        var preferences = ClientPreferences.Load();
        AddChild(FrontendStyle.Heading("pictures.ask.title", 26, true));
        _state = FrontendStyle.Text("", 19, null, true); _state.Name = "PicturesWindowState"; AddChild(_state);
        AddChild(_bar);
        _why = FrontendStyle.Text("", 16, FrontendStyle.Sage, true); _why.Name = "PicturesWindowWhy"; AddChild(_why);
        foreach (var label in new[] { _state, _why }) label.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        _load = FrontendStyle.Toggle("PicturesWindowLoad", "pictures.window.load"); _load.CustomMinimumSize = new Vector2(0, 48);
        _load.SetPressedNoSignal(preferences.PicturesAnswered && preferences.BackgroundPictures);
        AddChild(_load);
        _mobile = FrontendStyle.Toggle("PicturesWindowMobile", "pictures.option.mobile"); _mobile.CustomMinimumSize = new Vector2(0, 48);
        _mobile.TooltipText = "pictures.option.mobile_help"; _mobile.Visible = HasMobileData;
        _mobile.SetPressedNoSignal(preferences.PicturesOnMobileData);
        AddChild(_mobile);
        _load.Toggled += on => Save(p => p with { PicturesAnswered = true, BackgroundPictures = on });
        _mobile.Toggled += on => Save(p => p with { PicturesOnMobileData = on });
        var actions = FrontendStyle.Row(8); AddChild(actions);
        _retry = FrontendStyle.Action("pictures.window.retry"); _retry.Name = "PicturesWindowRetry"; _retry.CustomMinimumSize = new Vector2(220, 52);
        _retry.Visible = false; _retry.Pressed += VCardPictureFeed.Retry; actions.AddChild(_retry);
        var done = FrontendStyle.Action("common.close", true); done.Name = "PicturesWindowClose"; done.CustomMinimumSize = new Vector2(0, 52);
        done.SizeFlagsHorizontal = SizeFlags.ExpandFill; done.Pressed += close; actions.AddChild(done);
    }

    public override void _Ready() => _load.GrabFocus(true);

    public override void _Notification(int what) { if (what == NotificationTranslationChanged) _shown = null; }

    private void Save(Func<ClientPreferences, ClientPreferences> change)
    {
        var error = change(ClientPreferences.Load()).Save();
        if (error != Error.Ok) GD.PushWarning("[Pictures] The choice could not be saved: " + error);
        VCardPictureFeed.Refresh(); _shown = null;
    }

    public override void _Process(double delta)
    {
        var status = VCardPictureFeed.Status;
        // The feed needs a moment after the switch was put on; until then the panel does not claim that it is off.
        var preparing = _load.ButtonPressed && status.Phase == BackgroundPicturesPhase.Off;
        if (status == _shown) return;
        _shown = preparing ? null : status;
        var megabytes = (int)Math.Round(status.Bytes / 1048576.0);
        _state.Text = preparing ? UiLocalization.Text("pictures.state.start")
            : status.Phase == BackgroundPicturesPhase.AllThere ? UiLocalization.Text("pictures.state.all", status.Total)
            : UiLocalization.Text("pictures.state.progress", status.Have, status.Total, megabytes);
        _why.Text = preparing ? "" : UiLocalization.Text(status.Phase switch
        {
            BackgroundPicturesPhase.AllThere => "pictures.window.all",
            BackgroundPicturesPhase.WaitingForWifi => "pictures.window.wifi",
            BackgroundPicturesPhase.NoConnection => "pictures.window.offline",
            BackgroundPicturesPhase.DiskFull => "pictures.window.disk",
            BackgroundPicturesPhase.Off => "pictures.window.off",
            _ => "pictures.window.working",
        });
        _retry.Visible = !preparing && status.Phase is BackgroundPicturesPhase.NoConnection or BackgroundPicturesPhase.DiskFull;
        Fill(_bar, status);
    }

    internal static ProgressBar Bar(int height)
    {
        var bar = new ProgressBar { ShowPercentage = false, MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(0, height) };
        var back = new StyleBoxFlat { BgColor = new Color(MatchStyle.Muted, .25f) }; var fill = new StyleBoxFlat { BgColor = MatchStyle.Gold };
        foreach (var box in new[] { back, fill }) box.SetCornerRadiusAll(height / 2);
        bar.AddThemeStyleboxOverride("background", back); bar.AddThemeStyleboxOverride("fill", fill);
        return bar;
    }

    /// <summary>How far it is; a loading that stands still is drawn paler.</summary>
    internal static void Fill(ProgressBar bar, BackgroundPicturesStatus status)
    {
        bar.MaxValue = Math.Max(1, status.Total); bar.Value = status.Have;
        bar.Modulate = status.Phase is BackgroundPicturesPhase.Working or BackgroundPicturesPhase.AllThere ? Colors.White : new Color(1, 1, 1, .45f);
    }
}
