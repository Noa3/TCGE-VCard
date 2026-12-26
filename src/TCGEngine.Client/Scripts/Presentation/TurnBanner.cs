// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Current server state with a passive turn guide. The guide never offers actions.</summary>
public partial class TurnBanner : PanelContainer
{
    private Label _turn = null!, _phase = null!, _active = null!, _priority = null!, _clock = null!, _next = null!;
    private ColorRect _accent = null!;
    private HBoxContainer _phaseBand = null!;
    private static readonly string[] StageNames = ["Beginning", "Main1", "Combat", "Main2", "Ending"];
    private readonly ColorRect[] _phaseMarks = new ColorRect[StageNames.Length];
    private readonly Label[] _phaseLabels = new Label[StageNames.Length];
    private int _shownBand = -1;
    private bool _clockWarning;
    private bool _clockCaptionCurrent;
    private PlayerView? _view;
    private MatchPresentationProfile _profile = MatchPresentationProfile.Generic;
    private double _remaining = -1;
    private int _limit;
    public string PhaseCaption => _phase.Text;
    public string PriorityCaption => _priority.Text;
    public string ActiveCaption => _active.Text;
    private bool _compact;

    /// <summary>
    /// Table mode keeps the turn, the step and whose input is awaited; the tutor lines step aside.
    /// </summary>
    /// <remarks>Nothing is withheld: the same captions stay in the tooltips of the lines that remain.</remarks>
    public bool Compact
    {
        get => _compact;
        set
        {
            if (_compact == value) return;
            _compact = value;
            if (!IsNodeReady()) return;
            ApplyFrame(); RefreshCaptions(); RefreshClock();
        }
    }

    private void ApplyFrame()
    {
        // The compact banner sits inside the prompt card; a second frame would be a box in a box.
        if (_compact) MatchStyle.AddBox(this, "panel", Colors.Transparent, Colors.Transparent, 2);
        else MatchStyle.AddBox(this, "panel", new Color(UiLook.Now.TurnPlate), MatchStyle.Gold.Darkened(.5f), 8);
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ApplyFrame();
        var column = new VBoxContainer { Name = "State", MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 4); AddChild(column);
        _turn = Text(column, "TurnNumber", 12, MatchStyle.Gold);
        _phaseBand = new HBoxContainer { Name = "PhaseBand", Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        _phaseBand.AddThemeConstantOverride("separation", 2); column.AddChild(_phaseBand);
        for (var i = 0; i < _phaseMarks.Length; i++)
        {
            var cell = new VBoxContainer { Name = StageNames[i], MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            cell.AddThemeConstantOverride("separation", 0); _phaseBand.AddChild(cell);
            var label = _phaseLabels[i] = Text(cell, "Caption", 11, MatchStyle.Muted);
            // Reserve the shaped text width; trimming a suffix turns both numbered mains into the same label.
            label.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.MouseFilter = MouseFilterEnum.Ignore;
            label.Text = "match.turn.stage." + StageNames[i].ToLowerInvariant();
            _phaseMarks[i] = new ColorRect { Name = "Marker", Visible = false, MouseFilter = MouseFilterEnum.Ignore,
                Color = MatchStyle.Gold, CustomMinimumSize = new Vector2(0, 3) };
            cell.AddChild(_phaseMarks[i]);
        }
        _phase = Text(column, "Phase", 24, MatchStyle.Text);
        _phase.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _phase.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        _phase.MaxLinesVisible = 2;
        _next = Text(column, "Next", 13, MatchStyle.Muted);
        _next.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _next.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        _next.MaxLinesVisible = 2; _next.Visible = false;
        _active = Text(column, "ActivePlayer", 13, MatchStyle.Muted);
        _accent = new ColorRect { Color = MatchStyle.Gold.Darkened(.4f), CustomMinimumSize = new Vector2(0,1), MouseFilter = MouseFilterEnum.Ignore }; column.AddChild(_accent);
        _priority = Text(column, "Priority", 14, MatchStyle.Mint);
        _priority.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _priority.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        _priority.MaxLinesVisible = 2;
        _clock = Text(column, "Clock", 11, MatchStyle.Muted);
        _clockCaptionCurrent = false;
    }
    private static Label Text(VBoxContainer column, string name, int size, Color color)
    {
        var label = new Label { Name = name, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = MouseFilterEnum.Pass };
        label.AddThemeFontSizeOverride("font_size",size); label.AddThemeColorOverride("font_color", color); column.AddChild(label); return label;
    }
    public void Apply(PlayerView view, MatchPresentationProfile profile)
    {
        _view = view; _profile = profile;
        RefreshCaptions();
        var inputPlayer = profile.PriorityTable ? PlayerHudPresentation.PublicInputPlayer(view) : view.PriorityPlayer;
        _priority.AddThemeColorOverride("font_color", inputPlayer == view.Viewer ? MatchStyle.Mint : MatchStyle.Muted);
        var accent = profile.PriorityTable ? MatchStyle.Gold : new Color(profile.Accent);
        _turn.AddThemeColorOverride("font_color", accent); _accent.Color = accent.Darkened(.4f);
    }
    // Orientation, not a stop selector. The exact translated step remains in the heading.
    private void UpdatePhaseBand(int stage)
    {
        if (stage == _shownBand) return;
        _shownBand = stage; _phaseBand.Visible = stage >= 0;
        ((VBoxContainer)_phaseBand.GetParent()).AddThemeConstantOverride("separation", stage >= 0 ? 2 : 4);
        for (var i = 0; i < _phaseMarks.Length; i++)
        {
            _phaseMarks[i].Visible = i == stage;
            _phaseLabels[i].AddThemeColorOverride("font_color", i == stage ? MatchStyle.Gold : MatchStyle.Muted);
        }
    }

    public void SetClock(double remaining, int limit)
    {
        var disabled = remaining < 0 || limit <= 0;
        var refresh = !_clockCaptionCurrent || disabled != (_remaining < 0 || _limit <= 0)
            || (!disabled && (int)remaining != (int)_remaining);
        _remaining = remaining; _limit = limit;
        if (refresh) RefreshClock();
        var warning = remaining >= 0 && remaining < 10 && limit > 0;
        if (warning != _clockWarning)
        {
            _clockWarning = warning;
            _clock.AddThemeColorOverride("font_color", warning ? MatchStyle.Danger : MatchStyle.Muted);
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationTranslationChanged && IsNodeReady())
        {
            // SetClock may run before the deferred language refresh in this frame.
            _clockCaptionCurrent = false;
            Callable.From(RefreshLanguage).CallDeferred();
        }
    }

    private void RefreshLanguage()
    {
        if (!IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion()) return;
        RefreshCaptions(); RefreshClock();
    }

    private void RefreshCaptions()
    {
        if (_view is null) return;
        var captions = PlayerHudPresentation.TurnStatus(_view, _profile, UiLocalization.Text);
        UpdatePhaseBand(captions.Stage);
        _turn.Text = captions.Turn; _phase.Text = captions.Phase; _phase.TooltipText = captions.Phase;
        _phase.Visible = captions.Phase.Length != 0;
        _next.Text = captions.Next; _next.TooltipText = captions.Next; _next.Visible = !_compact && captions.Next.Length != 0;
        _phase.AddThemeFontSizeOverride("font_size", _phase.Text.Length > 16 ? 18 : 24);
        _active.Text = captions.Active; _active.TooltipText = captions.Active;
        _active.Visible = !_compact; _accent.Visible = !_compact;
        _priority.Text = captions.Priority; _priority.TooltipText = captions.Priority;
        if (_compact) _turn.TooltipText = captions.Active;
    }

    private void RefreshClock()
    {
        _clock.Text = _remaining < 0 || _limit <= 0
            ? UiLocalization.Text("match.turn.clock_none")
            : UiLocalization.Text("match.turn.clock", FormattableString.Invariant($"{(int)_remaining / 60}:{(int)_remaining % 60:00}"));
        // "No turn limit" is the absence of a clock; only a running one earns a line in the compact banner.
        _clock.Visible = !_compact || _remaining >= 0 && _limit > 0;
        _clockCaptionCurrent = true;
    }

    public override void _ExitTree() => _view = null;
}
