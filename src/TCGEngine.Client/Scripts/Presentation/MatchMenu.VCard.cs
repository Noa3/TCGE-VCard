// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>The options of the card pictures that load in the background (VCard).</summary>
public partial class MatchMenu
{
    partial void AddPictureRows(VBoxContainer settings)
    {
        if (!VCardPictureFeed.Allowed) return;
        var on = Toggle("MenuBackgroundPictures", _preferences.PicturesAnswered && _preferences.BackgroundPictures);
        Row(settings, "pictures.option.title", on);
        var state = new PictureStateLabel { Name = "MenuPicturesState", Wanted = on.ButtonPressed };
        settings.AddChild(state);
        on.Toggled += value =>
        {
            state.Wanted = value;
            Update(on, p => p with { PicturesAnswered = true, BackgroundPictures = value });
            VCardPictureFeed.Refresh();
        };
        if (!OS.HasFeature("android") && !OS.GetCmdlineUserArgs().Contains("--vcard-pictures-check")) return;
        var mobile = Toggle("MenuPicturesMobile", _preferences.PicturesOnMobileData);
        Row(settings, "pictures.option.mobile", mobile);
        mobile.TooltipText = "pictures.option.mobile_help";
        mobile.Toggled += value => { Update(mobile, p => p with { PicturesOnMobileData = value }); VCardPictureFeed.Refresh(); };
    }
}

/// <summary>The one line under the switch: how far the loading is, or why it waits.</summary>
public partial class PictureStateLabel : Label
{
    private BackgroundPicturesStatus? _shown;
    private bool _wanted;

    /// <summary>Whether the switch is on (the feed needs a moment to start after it was switched on).</summary>
    public bool Wanted { get => _wanted; set { _wanted = value; _shown = null; } }

    public PictureStateLabel()
    {
        AutowrapMode = TextServer.AutowrapMode.WordSmart;
        AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        AddThemeFontSizeOverride("font_size", 13);
        AddThemeColorOverride("font_color", MatchStyle.Muted);
    }

    public override void _Process(double delta)
    {
        var status = VCardPictureFeed.Status;
        if (status == _shown) return;
        _shown = status;
        if (_wanted && status.Phase == BackgroundPicturesPhase.Off) { Text = UiLocalization.Text("pictures.state.start"); return; }
        var (key, arguments) = (_wanted ? status : status with { Phase = BackgroundPicturesPhase.Off }).Line();
        Text = UiLocalization.Text(key, arguments);
    }

    public override void _Ready() => SetProcess(true);
}

/// <summary>The quiet line of the main menu while the pictures load: "Card pictures 214 / 549" over a thin bar.</summary>
public partial class PictureProgressLine : Button
{
    private readonly ProgressBar _bar = new() { ShowPercentage = false, MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(0, 3) };
    private BackgroundPicturesStatus? _shown;

    public PictureProgressLine()
    {
        Name = "PicturesProgress"; Visible = false; FocusMode = FocusModeEnum.All; AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        CustomMinimumSize = new Vector2(0, 34); TooltipText = "pictures.bar.tooltip";
        FrontendStyle.StyleQuiet(this); FrontendStyle.OnPicture(this);
        AddThemeFontSizeOverride("font_size", 14);
        _bar.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        _bar.OffsetTop = -4; _bar.OffsetLeft = 10; _bar.OffsetRight = -10; _bar.OffsetBottom = -2;
        var back = new StyleBoxFlat { BgColor = new Color(MatchStyle.Muted, .25f) }; var fill = new StyleBoxFlat { BgColor = MatchStyle.Gold };
        _bar.AddThemeStyleboxOverride("background", back); _bar.AddThemeStyleboxOverride("fill", fill);
        AddChild(_bar);
    }

    public override void _Process(double delta)
    {
        var status = VCardPictureFeed.Status;
        if (status == _shown) return;
        _shown = status;
        var working = status.Phase is BackgroundPicturesPhase.Working or BackgroundPicturesPhase.WaitingForWifi
            or BackgroundPicturesPhase.NoConnection or BackgroundPicturesPhase.DiskFull;
        Visible = working && status.Total > 0 && status.Have < status.Total;
        if (!Visible) return;
        Text = UiLocalization.Text("pictures.bar", status.Have, status.Total);
        _bar.MaxValue = status.Total; _bar.Value = status.Have;
        _bar.Modulate = status.Phase == BackgroundPicturesPhase.Working ? Colors.White : new Color(1, 1, 1, .45f);
    }
}
