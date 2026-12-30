// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Watches a recorded match step by step on the real match screen, as one seat saw it.
/// </summary>
/// <remarks>
/// <para>
/// <b>The match screen, not a second table.</b> A <see cref="MatchScreen"/> in <see cref="MatchScreen.ReplayMode"/>
/// draws every position, so a replay looks like the match did: the same table, cards, stack, history and menu. Its
/// side rail carries the replay's controls instead of the actions.
/// </para>
/// <para>
/// <b>Prepared once, then moved through.</b> <see cref="ReplayTimeline"/> plays the recording on a background thread
/// and keeps every position; stepping, jumping by turns and scrubbing only read a kept position. A step forward is
/// applied as the next view of a match (its card movements play); any other move starts the screen afresh.
/// </para>
/// <para>
/// <b>One seat at a time.</b> Each seat's positions are that seat's own view: its hand open, the others' hidden. The
/// recording itself holds every seat's cards; the viewer chooses which seat it looks through, starting with the
/// player's own seat when the name says which one that is.
/// </para>
/// </remarks>
public partial class ReplayViewer : Control
{
    /// <summary>Raised when the player closes the replay.</summary>
    public event Action? Closed;

    /// <summary>The recording as its file holds it.</summary>
    public string RecordingJson { get; init; } = string.Empty;

    /// <summary>What the recording is called where it came from (its file name).</summary>
    public string RecordingName { get; init; } = string.Empty;

    /// <summary>The name the player plays under, to open the replay through their own seat; null when unknown.</summary>
    public string? PlayerName { get; init; }

    private static readonly double[] StepSeconds = [1.6, .8, .4, .2];
    private static readonly string[] SpeedCaptions = ["0.5×", "1×", "2×", "4×"];

    private CancellationTokenSource _work = new();
    private MatchReplay? _replay;
    private ReplayTimeline? _timeline;
    private MatchScreen _screen = null!;
    private PanelContainer _loading = null!;
    private Label _loadingText = null!;
    private VBoxContainer _controls = null!;
    private Label _position = null!, _lastStep = null!, _notice = null!;
    private HSlider _slider = null!;
    private Button _first = null!, _previousTurn = null!, _previous = null!, _next = null!, _nextTurn = null!, _last = null!;
    private Button _play = null!;
    private OptionButton _speed = null!, _seat = null!;
    private PlayerView? _shown;
    private int _frame = -1;
    private bool _playing, _settingControls, _retired;
    private double _playClock, _seekClock;
    private int? _seekTarget;
    private int _generation;
    private int _progress, _progressTotal;
    private string? _loadingKey;

    /// <summary>The position shown, counted in frames from the dealt start; -1 before the first is shown.</summary>
    public int Frame => _frame;

    /// <summary>The timeline being shown, once prepared.</summary>
    public ReplayTimeline? Timeline => _timeline;

    /// <summary>The match screen drawing the positions.</summary>
    public MatchScreen Board => _screen;

    /// <summary>Whether the replay steps on its own.</summary>
    public bool Playing => _playing;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        _screen = GD.Load<PackedScene>("res://Scenes/Match/MatchScreen.tscn").Instantiate<MatchScreen>();
        _screen.Name = "ReplayBoard";
        AddChild(_screen);
        // Set once the screen is ready, so its rail drops the live buttons already while the recording loads.
        _screen.ReplayMode = true;
        _screen.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        BuildControls();
        _screen.AttachReplayControls(_controls);
        BuildLoading();
        _ = Prepare(null, 0);
    }

    public override void _ExitTree()
    {
        _retired = true;
        _playing = false;
        _work.Cancel();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationTranslationChanged && _shown is not null && _timeline is not null) Describe(_shown);
    }

    public override void _Process(double delta)
    {
        if (_loading.Visible && _loadingKey == "replay.viewer.preparing")
            _loadingText.Text = UiLocalization.Text("replay.viewer.preparing", Volatile.Read(ref _progress), Volatile.Read(ref _progressTotal));
        if (_timeline is null) return;
        if (_seekTarget is { } target && (_seekClock += delta) >= .05)
        {
            _seekTarget = null; _seekClock = 0;
            Show(target, jump: true);
        }
        if (!_playing) return;
        _playClock += delta;
        if (_playClock < StepSeconds[Math.Clamp(_speed.Selected, 0, StepSeconds.Length - 1)]) return;
        _playClock = 0;
        if (_frame < _timeline.Frames.Count - 1) Show(_frame + 1, jump: false);
        if (_frame >= _timeline.Frames.Count - 1) SetPlaying(false);
    }

    /// <remarks>
    /// Read before the controls see the keys: a transport button or the slider keeps the focus after a click, and the
    /// arrows would then move the focus and Space would press that button instead of stepping and playing.
    /// </remarks>
    public override void _Input(InputEvent @event)
    {
        if (_timeline is null || _retired || !IsVisibleInTree() || _screen.MenuOpen || _screen.HistoryOpen) return;
        if (@event is not InputEventKey { Pressed: true } key || key.CtrlPressed || key.AltPressed || key.MetaPressed) return;
        if (GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit) return;
        switch (key.Keycode)
        {
            case Key.Right: StepBy(1); break;
            case Key.Left: StepBy(-1); break;
            case Key.Pagedown: Jump(_timeline.NextTurn(_frame)); break;
            case Key.Pageup: Jump(_timeline.PreviousTurn(_frame)); break;
            case Key.Home: Jump(0); break;
            case Key.End: Jump(_timeline.Frames.Count - 1); break;
            case Key.Space when !key.Echo: SetPlaying(!_playing); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }

    /// <summary>One step forward or back; a step forward is shown as the next view of the match.</summary>
    public void StepBy(int steps)
    {
        if (_timeline is null) return;
        SetPlaying(false);
        var target = Math.Clamp(_frame + steps, 0, _timeline.Frames.Count - 1);
        if (target != _frame) Show(target, jump: steps != 1);
    }

    /// <summary>Moves to a position without playing the way there.</summary>
    public void Jump(int frame)
    {
        if (_timeline is null) return;
        SetPlaying(false);
        Show(Math.Clamp(frame, 0, _timeline.Frames.Count - 1), jump: true);
    }

    /// <summary>Starts or stops stepping on its own; at the last position a start begins again from the first.</summary>
    public void SetPlaying(bool playing)
    {
        if (_timeline is null) playing = false;
        if (playing && _frame >= _timeline!.Frames.Count - 1) Show(0, jump: true);
        _playing = playing; _playClock = 0;
        if (!IsInstanceValid(_play)) return;
        _play.Text = playing ? "replay.viewer.pause" : "replay.viewer.play";
        UiActionGlyphs.Apply(_play, playing ? UiActionGlyph.Stop : UiActionGlyph.Start);
    }

    /// <summary>Looks through another seat's eyes, at the same step.</summary>
    public void ChooseSeat(int seat)
    {
        if (_replay is null || seat < 0 || seat >= _replay.Config.Players.Count || _timeline?.Seat == seat) return;
        _ = Prepare(seat, Math.Max(_frame, 0));
    }

    private async Task Prepare(int? seat, int keepFrame)
    {
        var generation = ++_generation;
        _work.Cancel(); _work.Dispose(); _work = new CancellationTokenSource();
        var token = _work.Token;
        SetPlaying(false);
        Volatile.Write(ref _progress, 0);
        ShowLoading("replay.viewer.preparing_rules");
        var json = RecordingJson; var playerName = PlayerName; var known = _replay;
        Prepared result;
        try
        {
            result = await Task.Run(() => PrepareCore(json, known, seat, playerName, token), token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Whatever went wrong, the player is told and can close; a loading panel must never stay forever.
            result = new Prepared(known, null, "replay.viewer.not_playable", exception.GetType().Name + ": " + exception.Message);
        }
        if (_retired || generation != _generation || !IsInsideTree()) return;
        _replay = result.Replay ?? _replay;
        if (result.Timeline is not { } timeline)
        {
            ShowLoading(result.ProblemKey ?? "replay.viewer.not_playable", result.Detail, finished: true);
            return;
        }
        _timeline = timeline;
        _loading.Visible = false;
        _controls.Visible = true;
        _screen.SetArtworkGame(timeline.GameId);
        _screen.SetGameFormat(timeline.Format);
        FillSeats(timeline);
        _settingControls = true;
        _slider.MaxValue = Math.Max(timeline.Frames.Count - 1, 0);
        _settingControls = false;
        var first = timeline.View(0);
        _screen.SetLeaderZones(first.Zones.Any(zone => zone.Zone.Kind == ZoneKind.CommandZone && zone.Count > 0));
        _frame = -1;
        Show(Math.Clamp(keepFrame, 0, timeline.Frames.Count - 1), jump: true);
    }

    private sealed record Prepared(MatchReplay? Replay, ReplayTimeline? Timeline, string? ProblemKey, string? Detail);

    /// <summary>Reads the recording, builds the game's rules and plays it back; on the background thread.</summary>
    private Prepared PrepareCore(string json, MatchReplay? known, int? seat, string? playerName, CancellationToken token)
    {
        var refusal = ReplayRefusal.None;
        var replay = known ?? ReplayTimeline.Read(json, out refusal);
        if (replay is null)
            return new(null, null, refusal == ReplayRefusal.TooLarge ? "replay.viewer.too_large" : "replay.viewer.unreadable", null);
        token.ThrowIfCancellationRequested();
        var rules = ReplayTimeline.Supports(replay.GameId) ? ReplayTimeline.CreateRules(replay.GameId) : null;
        if (rules is null) return new(replay, null, "replay.viewer.unsupported", replay.GameId);
        token.ThrowIfCancellationRequested();
        var chosen = seat ?? OwnSeat(replay, playerName);
        Volatile.Write(ref _progress, 0);
        Volatile.Write(ref _progressTotal, replay.Entries.Count);
        CallDeferred(nameof(ShowBuildProgress));
        var timeline = ReplayTimeline.Build(replay, rules, chosen, out _, out var detail,
            step => Volatile.Write(ref _progress, step), token);
        return timeline is null
            ? new(replay, null, ReplayTimeline.IsVersionMismatch(detail) ? "replay.viewer.version" : "replay.viewer.not_playable", detail)
            : new(replay, timeline, null, null);
    }

    /// <summary>The seat that carries the player's name when exactly one does, else the first seat a person played.</summary>
    private static int OwnSeat(MatchReplay replay, string? playerName)
    {
        var seats = ReplayTimeline.Describe(replay);
        if (!string.IsNullOrWhiteSpace(playerName))
        {
            var named = seats.Where(seat => string.Equals(seat.DisplayName, playerName, StringComparison.Ordinal)).ToArray();
            if (named.Length == 1) return named[0].Index;
        }
        return seats.FirstOrDefault(seat => !seat.IsBot)?.Index ?? 0;
    }

    private void ShowBuildProgress()
    {
        if (_retired || !_loading.Visible) return;
        _loadingKey = "replay.viewer.preparing";
    }

    private void ShowRulesLoading()
    {
        if (_retired || !_loading.Visible) return;
        ShowLoading("replay.viewer.preparing_rules");
    }

    private void Show(int frame, bool jump)
    {
        if (_timeline is null || _retired) return;
        var view = _timeline.View(frame);
        if (jump || _frame < 0 || frame != _frame + 1) _screen.ResetForSeek();
        _screen.Apply(view);
        _frame = frame;
        _shown = view;
        Describe(view);
    }

    /// <summary>Captions and control states for the shown position.</summary>
    private void Describe(PlayerView view)
    {
        var timeline = _timeline!;
        var frame = timeline.Frames[_frame];
        var last = _frame >= timeline.Frames.Count - 1;
        _position.Text = UiLocalization.Text("replay.viewer.position", frame.Step, timeline.RecordedSteps, frame.TurnNumber);
        _lastStep.Text = frame.Kind == ReplayStepKind.Start ? UiLocalization.Text("replay.viewer.kind.start")
            : UiLocalization.Text(KindKey(frame.Kind), ActorName(view, frame.Actor));
        _notice.Text = !last ? string.Empty
            : timeline.Stopped ? UiLocalization.Text("replay.viewer.stopped", frame.Step, timeline.RecordedSteps)
            : view.Outcome is not null ? OutcomeText(view)
            : UiLocalization.Text("replay.viewer.unfinished");
        _notice.TooltipText = last && timeline.Stopped ? timeline.StopDetail ?? string.Empty : string.Empty;
        _notice.Visible = _notice.Text.Length > 0;
        _settingControls = true;
        _slider.Value = _frame;
        _settingControls = false;
        _first.Disabled = _previousTurn.Disabled = _previous.Disabled = _frame == 0;
        _next.Disabled = _nextTurn.Disabled = _last.Disabled = last;
    }

    private static string KindKey(ReplayStepKind kind) => kind switch
    {
        ReplayStepKind.Passed => "replay.viewer.kind.passed",
        ReplayStepKind.PlayedCard => "replay.viewer.kind.played_card",
        ReplayStepKind.UsedAbility => "replay.viewer.kind.used_ability",
        ReplayStepKind.Attacked => "replay.viewer.kind.attacked",
        ReplayStepKind.Blocked => "replay.viewer.kind.blocked",
        ReplayStepKind.AssignedDamage => "replay.viewer.kind.assigned_damage",
        ReplayStepKind.Answered => "replay.viewer.kind.answered",
        ReplayStepKind.Conceded => "replay.viewer.kind.conceded",
        _ => "replay.viewer.kind.other",
    };

    private static string ActorName(PlayerView view, int? actor) => actor is not { } seat
        ? UiLocalization.Text("replay.viewer.someone")
        : view.Players.FirstOrDefault(player => player.Id.Value == seat)?.DisplayName
            ?? UiLocalization.Text("room.seat.fallback_name", seat + 1);

    private static string OutcomeText(PlayerView view)
    {
        if (view.Outcome == MatchOutcome.Draw) return UiLocalization.Text("replay.viewer.draw");
        var winners = view.Players.Where(player => !player.HasLost).Select(player => player.DisplayName).ToArray();
        return winners.Length > 0 && winners.Length < view.Players.Count
            ? UiLocalization.Text("replay.viewer.winner", string.Join(", ", winners))
            : UiLocalization.Text("replay.viewer.finished");
    }

    private void FillSeats(ReplayTimeline timeline)
    {
        _settingControls = true;
        _seat.Clear();
        foreach (var seat in timeline.Seats)
            _seat.AddItem(UiLocalization.Text("replay.viewer.seat_item", seat.Index + 1, seat.DisplayName));
        _seat.Select(timeline.Seat);
        _settingControls = false;
    }

    private void BuildControls()
    {
        _controls = new VBoxContainer { Name = "ReplayControls", Visible = false };
        _controls.AddThemeConstantOverride("separation", 6);
        var title = MatchStyle.Label("replay.viewer.title", 16, MatchStyle.Gold); title.Name = "ReplayTitle";
        _controls.AddChild(title);
        var name = MatchStyle.Label(RecordingName, 12, MatchStyle.Muted); name.Name = "ReplayName";
        name.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        name.ClipText = true; name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; name.TooltipText = RecordingName;
        name.MouseFilter = MouseFilterEnum.Pass;
        _controls.AddChild(name);
        _position = Caption("ReplayPosition", 14, MatchStyle.Text);
        _lastStep = Caption("ReplayLastStep", 13, MatchStyle.Muted);
        _slider = new HSlider { Name = "ReplaySlider", MinValue = 0, MaxValue = 0, Step = 1, TooltipText = "replay.viewer.slider_help",
            CustomMinimumSize = new Vector2(0, 24) };
        _slider.ValueChanged += value =>
        {
            if (_settingControls || _timeline is null) return;
            SetPlaying(false);
            _seekTarget = (int)value; _seekClock = 0;
        };
        _slider.DragEnded += _ =>
        {
            if (_seekTarget is not { } target) return;
            _seekTarget = null;
            Show(target, jump: true);
        };
        _controls.AddChild(_slider);
        var transport = new HBoxContainer { Name = "ReplayTransport" };
        transport.AddThemeConstantOverride("separation", 4);
        _controls.AddChild(transport);
        _first = Transport(transport, "ReplayFirst", "|◀", "replay.viewer.first", () => Jump(0));
        _previousTurn = Transport(transport, "ReplayPreviousTurn", "◀◀", "replay.viewer.previous_turn",
            () => { if (_timeline is not null) Jump(_timeline.PreviousTurn(_frame)); });
        _previous = Transport(transport, "ReplayPrevious", "◀", "replay.viewer.previous", () => StepBy(-1));
        _next = Transport(transport, "ReplayNext", "▶", "replay.viewer.next", () => StepBy(1));
        _nextTurn = Transport(transport, "ReplayNextTurn", "▶▶", "replay.viewer.next_turn",
            () => { if (_timeline is not null) Jump(_timeline.NextTurn(_frame)); });
        _last = Transport(transport, "ReplayLast", "▶|", "replay.viewer.last",
            () => { if (_timeline is not null) Jump(_timeline.Frames.Count - 1); });
        var playRow = new HBoxContainer { Name = "ReplayPlayRow" };
        playRow.AddThemeConstantOverride("separation", 6);
        _controls.AddChild(playRow);
        _play = MatchStyle.Button("replay.viewer.play", true); _play.Name = "ReplayPlay";
        _play.TooltipText = "replay.viewer.play_help"; _play.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _play.CustomMinimumSize = new Vector2(0, 36);
        UiActionGlyphs.Apply(_play, UiActionGlyph.Start);
        _play.Pressed += () => { if (_timeline is not null) SetPlaying(!_playing); };
        playRow.AddChild(_play);
        _speed = new OptionButton { Name = "ReplaySpeed", TooltipText = "replay.viewer.speed", AutoTranslateMode = AutoTranslateModeEnum.Disabled };
        foreach (var caption in SpeedCaptions) _speed.AddItem(caption);
        _speed.Select(1);
        playRow.AddChild(_speed);
        _notice = Caption("ReplayNotice", 13, MatchStyle.Gold);
        _notice.MouseFilter = MouseFilterEnum.Pass;
        var seatTitle = MatchStyle.Label("replay.viewer.seat", 13, MatchStyle.Muted);
        _controls.AddChild(seatTitle);
        _seat = new OptionButton { Name = "ReplaySeat", TooltipText = "replay.viewer.seat_help", AutoTranslateMode = AutoTranslateModeEnum.Disabled,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, FitToLongestItem = false, ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        _seat.ItemSelected += index => { if (!_settingControls) ChooseSeat((int)index); };
        _controls.AddChild(_seat);
        var close = MatchStyle.Button("replay.viewer.close"); close.Name = "ReplayClose";
        UiActionGlyphs.Apply(close, UiActionGlyph.Close);
        close.Pressed += () => { if (!_retired) Closed?.Invoke(); }; BackKey.Leaves(close, BackKey.Workshop);
        _controls.AddChild(close);
        _controls.AddChild(new HSeparator { MouseFilter = MouseFilterEnum.Ignore });
    }

    private Label Caption(string name, int size, Color color)
    {
        var label = MatchStyle.Label("", size, color);
        label.Name = name;
        label.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _controls.AddChild(label);
        return label;
    }

    private static Button Transport(HBoxContainer row, string name, string symbol, string tooltip, Action pressed)
    {
        var button = MatchStyle.Button(symbol);
        button.Name = name; button.TooltipText = tooltip;
        button.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        // Six of them share the rail's width: narrow margins and a smaller symbol keep the row inside it.
        button.CustomMinimumSize = new Vector2(34, 34);
        button.AddThemeFontSizeOverride("font_size", 14);
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
            if (button.GetThemeStylebox(state) is StyleBoxFlat box) box.ContentMarginLeft = box.ContentMarginRight = 2;
        button.Pressed += pressed;
        row.AddChild(button);
        return button;
    }

    private void BuildLoading()
    {
        _loading = FrontendStyle.Surface(24, featured: true);
        _loading.Name = "ReplayLoading";
        _loading.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
        _loading.GrowHorizontal = GrowDirection.Both; _loading.GrowVertical = GrowDirection.Both;
        _loading.CustomMinimumSize = new Vector2(520, 0);
        var column = FrontendStyle.Column(12); _loading.AddChild(column);
        column.AddChild(FrontendStyle.Heading("replay.viewer.title", 24));
        _loadingText = FrontendStyle.Text("", 16, MatchStyle.Text, true);
        _loadingText.Name = "ReplayLoadingText"; _loadingText.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        column.AddChild(_loadingText);
        var close = FrontendStyle.Action("replay.viewer.close"); close.Name = "ReplayLoadingClose";
        UiActionGlyphs.Apply(close, UiActionGlyph.Close);
        close.Pressed += () => { if (!_retired) Closed?.Invoke(); }; BackKey.Leaves(close, BackKey.Workshop);
        column.AddChild(close);
        AddChild(_loading);
    }

    private void ShowLoading(string key, string? detail = null, bool finished = false)
    {
        _loadingKey = finished ? null : key;
        _loadingText.Text = UiLocalization.Text(key);
        _loadingText.TooltipText = detail ?? string.Empty;
        _loadingText.MouseFilter = detail is null ? MouseFilterEnum.Ignore : MouseFilterEnum.Pass;
        _loading.Visible = true;
        _loading.MoveToFront();
        if (finished) _controls.Visible = false;
    }
}
