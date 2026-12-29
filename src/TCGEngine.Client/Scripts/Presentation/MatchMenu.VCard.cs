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

/// <summary>
/// The quiet button of the main menu while pictures are missing: "Card pictures 214 / 990" over a thin bar, and why nothing moves when
/// the loading waits or is switched off. It opens <see cref="VCardPicturesPanel"/>.
/// </summary>
/// <remarks>It never asks for more width than its place in the row has: the words are cut, not the menu widened.</remarks>
public partial class PictureProgressLine : Button
{
    private readonly ProgressBar _bar = VCardPicturesPanel.Bar(3);
    private BackgroundPicturesStatus? _shown;

    public PictureProgressLine()
    {
        Name = "PicturesProgress"; Visible = false; FocusMode = FocusModeEnum.All; AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        CustomMinimumSize = new Vector2(0, 42); SizeFlagsHorizontal = SizeFlags.ExpandFill; TooltipText = "pictures.bar.tooltip";
        ClipText = true; TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        FrontendStyle.StyleQuiet(this); FrontendStyle.OnPicture(this);
        AddThemeFontSizeOverride("font_size", 14);
        _bar.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        _bar.OffsetTop = -5; _bar.OffsetLeft = 8; _bar.OffsetRight = -8; _bar.OffsetBottom = -2;
        AddChild(_bar);
    }

    public override void _Notification(int what) { if (what == NotificationTranslationChanged) _shown = null; }

    public override void _Process(double delta)
    {
        var status = VCardPictureFeed.Status;
        if (status == _shown) return;
        _shown = status;
        Visible = status.Missing > 0 && status.Phase != BackgroundPicturesPhase.AllThere;
        if (!Visible) return;
        Text = UiLocalization.Text(status.BarKey, status.Have, status.Total);
        VCardPicturesPanel.Fill(_bar, status);
    }
}
