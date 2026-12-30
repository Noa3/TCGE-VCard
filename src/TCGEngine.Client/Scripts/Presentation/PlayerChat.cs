// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;
using TCGEngine.Server;

namespace TCGEngine.Client.Presentation;

/// <summary>Plain Label text only: never markup, hyperlinks, commands or remotely loaded media.</summary>
public partial class PlayerChat : PanelContainer
{
    // _transcript holds the plain text of every line (what tests and screen readers read); _shown draws it, with the
    // operator's name in gold. Player text only ever goes in through AddText, never as markup.
    private Label _transcript = null!, _status = null!;
    private RichTextLabel _shown = null!;
    private LineEdit _input = null!;
    private ScrollContainer _scroll = null!;
    private Button _latest = null!;
    private bool _followTail = true, _updatingScroll;
    private int _tailFrames;
    private Node? _layoutParent;
    private readonly Dictionary<Control, MouseFilterEnum> _idleMouseFilters = new();

    private void RefreshParentLayout()
    {
        var parent = GetParent();
        if (parent is Container)
        {
            _layoutParent = parent;
            SizeFlagsHorizontal = SizeFlags.ExpandFill;
            SizeFlagsVertical = SizeFlags.ExpandFill;
            // Shared tables reserve a usable action row before sharing spare height
            // with chat. Keep a readable transcript line, not a rigid empty block.
            _scroll.CustomMinimumSize = new Vector2(0, parent.GetParent() is PanelContainer
                && parent.GetParent().GetParent() is MatchScreen ? 24 : 110);
            _status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            return; // Embedded layouts own position and size.
        }
        if (_layoutParent == parent)
        {
            if (parent is not MatchScreen)
            {
                // Container minima settle after wrapping changes; retry the requested size then.
                var desired = new Vector2(330, 260).Max(GetCombinedMinimumSize());
                if (Size != desired) Size = desired;
            }
            return;
        }
        _layoutParent = parent;
        // The same room panel survives rematches; reset presentation, not its draft or ACK state.
        if (parent is MatchScreen) return;
        _scroll.CustomMinimumSize = new Vector2(300, 150);
        _status.AutowrapMode = TextServer.AutowrapMode.Off;
        Position = new Vector2(16, 120);
        Size = new Vector2(330, 260);
    }

    private void LayoutDuelChat()
    {
        if (GetParent() is not MatchScreen screen) return;
        var opponent = screen.GetNodeOrNull<Control>("Opponent");
        var player = screen.GetNodeOrNull<Control>("Player");
        if (opponent is null || player is null || !opponent.IsVisibleInTree() || !player.IsVisibleInTree()) return;
        // The HUDs are containers: use their settled runtime bounds, not scene offsets.
        var top = opponent.Position.Y + opponent.Size.Y + 8;
        var bottom = player.Position.Y - 8;
        var width = Math.Max(0, Math.Min(opponent.Size.X, player.Size.X));
        var height = bottom - top;
        if (width < 150 || height < 110) return;
        _scroll.CustomMinimumSize = Vector2.Zero;
        _status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        Position = new Vector2(opponent.Position.X, top);
        Size = new Vector2(width, Math.Min(260, height));
    }
    private double _idle;
    private bool _faded;
    private bool _typing;
    private string? _pending;
    private string _sentDraft = "";
    private double _waiting;
    private int _fadeSeconds = 15;
    private float _idleAlpha = .12f;
    internal bool RefreshPreferences { get; set; } = true;
    public void ApplyPreferences(ClientPreferences preferences)
    {
        _fadeSeconds = Math.Clamp(preferences.ChatIdleSeconds, 5, 120);
        _idleAlpha = 1 - Math.Clamp(preferences.ChatIdleTransparencyPercent, 0, 95) / 100f;
    }
    private double _preferenceRefresh;
    public string? RoomId { get; set; }
    /// <summary>Counts transcript changes, so a collapsed chat can show that something new arrived.</summary>
    public int Revision { get; private set; }
    /// <summary>Puts the caret into the message field, as pressing Enter over the table does.</summary>
    public void FocusInput() { Wake(); RaiseChat(); _typing = true; _input.GrabFocus(); }

    /// <summary>
    /// Starts a private line with one player, as a lobby's player list commonly does.
    /// </summary>
    /// <remarks>
    /// The command is the server's, not this client's: the server parses <c>/w name text</c> and delivers
    /// <c>WHISPER_FROM</c>/<c>WHISPER_TO</c>. Nothing is sent here - the player still writes the
    /// sentence - so a name clicked by mistake costs a cleared field, not a private message.
    /// </remarks>
    public void WhisperTo(string name)
    {
        Wake(); RaiseChat(); _typing = true;
        _input.Text = $"/w {name} ";
        _input.GrabFocus();
        _input.CaretColumn = _input.Text.Length;
    }
    public event Action<SendChatMessage>? SendRequested;
    public event Action? BroughtForward;

    public override void _EnterTree() => Dress();

    // One chat travels from the lobby to the room and to the table; its frame is the one of the screen it stands on.
    private void Dress()
    {
        for (var screen = GetParent(); screen is not null; screen = screen.GetParent())
            if (screen is LobbyScreen or RoomScreen) { FrontendStyle.Skin(this, 14); return; }
        AddThemeStyleboxOverride("panel", MatchStyle.Box(new Color(UiLook.Now.ChatPlate), MatchStyle.Muted, 10));
    }

    public override void _Ready()
    {
        Name = "PlayerChat"; MouseFilter = MouseFilterEnum.Stop;
        Position = new Vector2(16, 120); Size = new Vector2(330, 260);
        Dress();
        var body = new VBoxContainer { Name = "ChatBody" }; AddChild(body);
        var header = new HBoxContainer(); body.AddChild(header);
        var title = MatchStyle.Label(RoomId is null ? "lobby.chat.title" : "room.chat.title", 13, MatchStyle.Gold);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill; header.AddChild(title);
        _latest = new Button { Name = "ChatLatest", Text = "chat.latest", TooltipText = "chat.latest_help",
            MouseDefaultCursorShape = CursorShape.PointingHand };
        _latest.AddThemeFontSizeOverride("font_size", 11);
        _latest.AddThemeStyleboxOverride("normal", MatchStyle.Box(MatchStyle.Panel, margin: 2));
        _latest.AddThemeStyleboxOverride("disabled", MatchStyle.Box(MatchStyle.Panel, margin: 2));
        header.AddChild(_latest);
        _latest.Pressed += () => { Wake(); _followTail = true; _tailFrames = 3; };
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(300, 150), SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = ScrollContainer.ScrollMode.Reserve };
        _scroll = scroll;
        var scrollbar = scroll.GetVScrollBar();
        scrollbar.Changed += () => { if (_followTail) _tailFrames = 3; };
        scrollbar.ValueChanged += _ => { if (!_updatingScroll && _tailFrames == 0) _followTail = AtTail(); };
        void ReadingInput(InputEvent e)
        {
            if (e is InputEventMouseButton { Pressed: true } || e is InputEventPanGesture ||
                e is InputEventKey { Pressed: true, Keycode: Key.Up or Key.Down or Key.Pageup or Key.Pagedown or Key.Home or Key.End })
            { _tailFrames = 0; _followTail = false; Wake(); }
        }
        scroll.GuiInput += ReadingInput; scrollbar.GuiInput += ReadingInput;
        body.AddChild(scroll);
        _transcript = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore, AutoTranslateMode = AutoTranslateModeEnum.Disabled, Visible = false }; scroll.AddChild(_transcript);
        _shown = new RichTextLabel { Name = "ChatLines", BbcodeEnabled = false, FitContent = true, ScrollActive = false, SelectionEnabled = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore,
            AutoTranslateMode = AutoTranslateModeEnum.Disabled };
        _shown.AddThemeColorOverride("default_color", new Color(.875f, .875f, .875f)); scroll.AddChild(_shown);
        _status = MatchStyle.Label("chat.status.idle_help", 12, MatchStyle.Muted); body.AddChild(_status);
        _input = new LineEdit { MaxLength = 500, PlaceholderText = "chat.message_placeholder", Name = "ChatInput" }; body.AddChild(_input);

        _input.FocusExited += () => _typing = false;
        _input.TextChanged += _ => Wake();
        _input.FocusEntered += () => { _typing = true; Wake(); RaiseChat(); };
        GuiInput += e => { if (e is InputEventMouseButton { Pressed: true }) { Wake(); RaiseChat(); } };
        SetProcess(true);
    }

    private void RaiseChat() { if (GetParent() is not Container) MoveToFront(); BroughtForward?.Invoke(); }
    private void RefreshMatchHost()
    {
        Node? ancestor = GetParent();
        while (ancestor is not null && ancestor is not MatchScreen) ancestor = ancestor.GetParent();
        if (ancestor is not MatchScreen screen || screen.CurrentView is not { } view) return;
        var rail = screen.GetNode<VBoxContainer>("Rail/Content");
        Node target = TableLayout.IsShared(view) ? rail : screen;
        if (GetParent() == target) return;
        // Preserve the same draft/channel/ACK state. Shared-table focus can project other seats'
        // piles into the seemingly empty left strip; only the rail is outside the rendered board.
        GetParent().RemoveChild(this); target.AddChild(this);
        if (target == rail) rail.MoveChild(this, rail.GetNode<Control>("Buttons").GetIndex());
    }
    private void Wake() { _idle = 0; Modulate = Colors.White; if (_faded) { _faded = false; SetMouse(this, false); } }
    public void Apply(ChatStateMessage state)
    {
        if (state.RoomId != RoomId) return;
        // A server-written line (sender "System") is server prose: shown in the reader's language when the catalogue knows it;
        // a free throw (/roll, /flip) reads with a die or coin mark instead of "System:" (ChatTranscript).
        var entries = state.Entries.TakeLast(50).ToArray();
        var badge = OperatorLook.Badge();
        var text = string.Join("\n", entries.Select(e => ChatTranscript.Marked(e, badge)));
        if (_transcript.Text == text) return; // Repeated snapshots must not restart scrolling.
        _followTail = _tailFrames > 0 || AtTail();
        _transcript.Text = text; Revision++;
        _shown.Clear();
        for (var i = 0; i < entries.Length; i++)
        {
            if (i > 0) _shown.Newline();
            if (ChatTranscript.OperatorHead(entries[i]) is { } head)
            {
                _shown.PushColor(OperatorLook.Gold); _shown.AddText(OperatorColour.Marked(head, badge)); _shown.Pop();
                _shown.AddText(ChatTranscript.Line(entries[i])[head.Length..]);
            }
            else _shown.AddText(ChatTranscript.Line(entries[i]));
        }
        if (_followTail) _tailFrames = 3;
    }
    private bool AtTail()
    {
        var bar = _scroll.GetVScrollBar();
        return bar.Value >= Math.Max(0, bar.MaxValue - bar.Page) - 2;
    }
    public void SetStatus(string text) => _status.Text = text;
    public bool Accept(ChatAcceptedMessage ack)
    {
        if (_pending != ack.RequestId || ack.RoomId != RoomId) return false;
        _pending = null;
        if (_input.Text == _sentDraft) _input.Text = "";
        _status.Text = ack.Notice is { } notice ? ServerTextLocalization.Localize(notice) : UiLocalization.Text("chat.sent"); Wake(); return true;
    }
    public bool Reject(string id, string reason)
    {
        if (_pending != id) return false;
        _pending = null; _status.Text = reason; Wake(); return true;
    }
    private void Submit(string text)
    {
        Wake();
        if (_pending is not null)
        {
            if (_waiting <= 10) return;
            // The visible draft may have changed while awaiting the original ACK.
            // Retry only the original payload; retain edits for the next message.
            _waiting = 0;
            _status.Text = UiLocalization.Text("chat.status.retrying");
            SendRequested?.Invoke(new SendChatMessage { RequestId = _pending, RoomId = RoomId, Text = _sentDraft });
            return;
        }
        if (string.IsNullOrWhiteSpace(text)) return;
        if (ChatTranscript.IsHelpCommand(text))
        {
            // Answered here with the server's own sentence; nothing is posted (ChatTranscript.IsHelpCommand).
            _status.Text = ServerTextLocalization.Localize(TableRolls.Help);
            _input.Text = "";
            return;
        }
        _pending = Guid.NewGuid().ToString("N"); _sentDraft = text; _waiting = 0;
        _status.Text = UiLocalization.Text("chat.status.waiting");
        SendRequested?.Invoke(new SendChatMessage { RequestId = _pending, RoomId = RoomId, Text = text });
    }
    public override void _Input(InputEvent e)
    {
        // Global input still reaches hidden controls; reparenting is reversible, native deletion is not.
        if (!IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion() || !IsVisibleInTree()) return;
        if (e is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode == Key.Escape && _typing)
        {
            _typing = false; _input.ReleaseFocus(); Wake(); GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode is Key.Enter or Key.KpEnter && _typing && _input.HasFocus())
        {
            Submit(_input.Text); GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode is Key.Enter or Key.KpEnter && !_typing
            && GetViewport().GuiGetFocusOwner() is not LineEdit and not TextEdit and not BaseButton)
        {
            _typing = true; Wake(); RaiseChat(); _input.GrabFocus(); GetViewport().SetInputAsHandled();
        }
    }
    public override void _Process(double delta)
    {
        RefreshMatchHost();
        RefreshParentLayout();
        LayoutDuelChat();
        // Wrapping and container sizes settle after the snapshot. Never move a reader who scrolled up.
        if (_tailFrames > 0)
        {
            _tailFrames--; _updatingScroll = true;
            _scroll.ScrollVertical = (int)Math.Ceiling(_scroll.GetVScrollBar().MaxValue);
            _updatingScroll = false;
        }
        _latest.Disabled = AtTail();
        _idle += delta;
        if (RefreshPreferences && (_preferenceRefresh += delta) >= 2)
        { _preferenceRefresh = 0; ApplyPreferences(ClientPreferences.Load()); }
        if (_pending is not null && (_waiting += delta) > 10)
        { _status.Text = UiLocalization.Text("chat.status.timeout"); }
        var fade = GetParent() is not Container && _idleAlpha < 1 && !_input.HasFocus() && _idle > _fadeSeconds;
        Modulate = new Color(1, 1, 1, fade ? _idleAlpha : 1);
        // The inactive panel is visible but cannot swallow board clicks.
        if (_faded != fade) { _faded = fade; SetMouse(this, fade); }
    }
    private void SetMouse(Node node, bool ignore)
    {
        if (!ignore)
        {
            // Child labels and containers must resume their own routing, not all become Stop.
            foreach (var (control, filter) in _idleMouseFilters)
                if (IsInstanceValid(control)) control.MouseFilter = filter;
            _idleMouseFilters.Clear();
            return;
        }
        if (node is Control child)
        {
            _idleMouseFilters.TryAdd(child, child.MouseFilter);
            child.MouseFilter = MouseFilterEnum.Ignore;
        }
        foreach (var descendant in node.GetChildren(includeInternal: true)) SetMouse(descendant, ignore);
    }

    public override void _Notification(int what)
    {
        if (what != NotificationTranslationChanged || !IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion()) return;
        // The status line is set with UiLocalization.Text, so it does not switch on its own; its
        // current wording depends only on the pending/waiting state, which this reconstructs.
        if (_pending is not null) _status.Text = UiLocalization.Text(_waiting > 10 ? "chat.status.timeout" : "chat.status.waiting");
    }
}
