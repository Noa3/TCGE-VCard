// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Client.Model;
using TCGEngine.Server;

namespace TCGEngine.Client.Presentation;

/// <summary>Persistent waiting-room presentation. The server remains the owner of every room mutation.</summary>
public partial class RoomScreen : Control
{
    public event Action<ClientMessage>? CommandRequested;
    public event Action? TakeSeatRequested;
    public event Action? CardBackRequested;

    /// <summary>Asks for the deck import dialog.</summary>
    /// <remarks>
    /// Next to the card back button because it is the same kind of thing: a local file the
    /// player owns, brought into a game that runs somewhere else. The room screen only
    /// says it was asked for - it has no connection and no dialog.
    /// </remarks>
    public event Action? DeckImportRequested;
    public event Action<int>? BotDeckImportRequested;

    /// <summary>Raised when the player wants to build a deck rather than import one.</summary>
    public event Action? DeckBuilderRequested;
    private LobbyView _room = LobbyView.Empty;
    private ClientModel? _model;
    private string _requestSessionId = string.Empty;
    private readonly Dictionary<string, (Type Kind, ulong Sent)> _pending = new();
    private readonly List<SeatCard> _cards = new();
    private string[] _decks = Array.Empty<string>();
    private (string Id, string Name)[] _offeredDecks = Array.Empty<(string Id, string Name)>();
    private bool _dirtyName;
    private bool _readyEmphasized = true;
    private MarginContainer _margin = null!;
    private TextureRect _picture = null!;
    public VBoxContainer ChatHost { get; private set; } = null!;
    private GridContainer _seats = null!;
    private Label _eyebrow = null!, _title = null!, _meta = null!, _summary = null!, _notice = null!, _deckHint = null!;
    private VBoxContainer _rename = null!, _personal = null!;
    private LineEdit _name = null!;
    private OptionButton _deck = null!;
    private Button _saveName = null!, _ready = null!, _start = null!, _bot = null!, _join = null!, _leave = null!, _importDeck = null!;
    private SeatView? Mine => _model is null || _model.SessionId.Length == 0 ? null
        : _room.Seats.FirstOrDefault(s => s.Occupied && s.SessionId == _model.SessionId);
    private bool Host => _model is not null && _model.SessionId.Length > 0 && _room.HostSessionId == _model.SessionId;
    private bool BeforeMatch => _room.LobbyId.Length > 0 && !_room.Started;
    // A room that does not require per-seat deck assignments (a bridged server seats only after a deck)
    // must not block Start on deck ids the client cannot see for other seats.
    private bool HasAssignedDecks => !_room.RequiresDeckAssignments || _room.Seats.Where(seat => seat.Occupied)
        .All(seat => !string.IsNullOrWhiteSpace(seat.DeckId));
    private bool Busy<T>() => _pending.Values.Any(p => p.Kind == typeof(T));
    private bool CanEditSetup => BeforeMatch && !Busy<StartMatchMessage>();

    /// <summary>
    /// Whether a bot may be set into this seat: a free seat, and where the server keeps seats for bots
    /// (a bridged table, <see cref="BotSeatModes.Reserved"/>) only one of those.
    /// </summary>
    private bool BotFits(SeatView seat) => !seat.Occupied && _model is not null && _model.BotSeatMode != BotSeatModes.None
        && (seat.BotSeat || _model.BotSeatMode == BotSeatModes.Any && !_room.Seats.Any(other => other.BotSeat));

    /// <summary>Whether a person may take this seat: free, and not kept for a bot.</summary>
    private static bool PersonFits(SeatView seat) => !seat.Occupied && !seat.BotSeat;

    /// <summary>
    /// The host of a room who has no seat yet: a bridged table's creator, whom the bridge seats only with a deck
    /// (that server seats a player holding one). Choosing a deck here is what takes the seat; a join without a deck is refused.
    /// </summary>
    private bool UnseatedHost => Host && BeforeMatch && Mine is null;

    public override void _Ready()
    {
        Name = "RoomScreen";
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        FrontendStyle.AddBackdrop(this);
        _margin = new MarginContainer(); _margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); AddChild(_margin);
        _margin.AddThemeConstantOverride("margin_top", 28); _margin.AddThemeConstantOverride("margin_bottom", 28);
        var page = Column(16); _margin.AddChild(page);
        var (masthead, heading, picture) = FrontendStyle.Banner("menu-backdrop"); page.AddChild(masthead);
        masthead.CustomMinimumSize = new Vector2(0, 148); _picture = picture;
        _eyebrow = FrontendStyle.Text("room.heading.eyebrow", 13, FrontendStyle.Brass);
        heading.AddChild(_eyebrow);
        _title = FrontendStyle.Heading("", 36); _title.Name = "RoomTitle"; _title.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        _title.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; heading.AddChild(_title);
        _meta = Wrapped("", 16, FrontendStyle.Sage); heading.AddChild(_meta);
        var scroll = new ScrollContainer
        {
            Name = "RoomScroll", SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true,
            VerticalScrollMode = ScrollContainer.ScrollMode.Reserve,
        };
        page.AddChild(scroll);
        var body = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 24); scroll.AddChild(body);
        var seating = Column(14); seating.SizeFlagsHorizontal = SizeFlags.ExpandFill; body.AddChild(seating);
        _seats = new GridContainer { Name = "Seats", Columns = 3, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkBegin };
        _seats.AddThemeConstantOverride("h_separation", 14); _seats.AddThemeConstantOverride("v_separation", 14); seating.AddChild(_seats);
        var side = FrontendStyle.Surface(20, featured: true);
        side.CustomMinimumSize = new Vector2(320, 0); side.SizeFlagsVertical = SizeFlags.ShrinkBegin; body.AddChild(side);
        var setup = Column(14); setup.CustomMinimumSize = new Vector2(280, 0); setup.SizeFlagsHorizontal = SizeFlags.ExpandFill; side.AddChild(setup);
        _summary = FrontendStyle.Heading("", 24, true); _summary.Name = "RoomSummary"; setup.AddChild(_summary);
        CreateMulliganFeedback(setup);
        CreateOpeningHandAssistFeedback(setup);
        _deckReadiness = Wrapped("", 15, Colors.White); _deckReadiness.Name = "RoomDeckReadiness"; setup.AddChild(_deckReadiness);
        _title.MouseFilter = _summary.MouseFilter = _deckReadiness.MouseFilter = MouseFilterEnum.Pass;
        _notice = Wrapped(UiLocalization.Text("room.notice.choose_deck"), 16, Colors.White); _notice.Name = "RoomNotice"; setup.AddChild(_notice);
        _personal = Column(9); setup.AddChild(_personal);
        _personal.AddChild(MatchStyle.Label("room.deck.own_label", 13, MatchStyle.Muted));
        _deck = new OptionButton { Name = "RoomDeck", CustomMinimumSize = new Vector2(0, 44), FitToLongestItem = false, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, AutoTranslateMode = AutoTranslateModeEnum.Disabled };
        FrontendStyle.StyleField(_deck);
        _deck.AddThemeFontSizeOverride("font_size", 17); _personal.AddChild(_deck);
        _deck.ItemSelected += index =>
        {
            if (index >= 0 && index < _decks.Length && _decks[index] != Mine?.DeckId)
                Submit(new ChooseDeckMessage { LobbyId = _room.LobbyId, DeckId = _decks[index] });
        };
        _deckHint = Wrapped("", 14, MatchStyle.Danger); _personal.AddChild(_deckHint);
        CreateVCardPictures(_personal);
        AddGameSetupChoice(_personal);
        var backs = Button("room.cardback.open", "CardBackSettings"); setup.AddChild(backs);
        backs.Pressed += () => { if (IsInsideTree()) CardBackRequested?.Invoke(); };

        _importDeck = Button("room.deck.import", "DeckImportSettings"); setup.AddChild(_importDeck);
        _importDeck.Pressed += () => { if (IsInsideTree() && CanEditSetup) DeckImportRequested?.Invoke(); };

        var buildDeck = Button("room.deck.build", "DeckBuilderSettings"); setup.AddChild(buildDeck);
        buildDeck.Pressed += () => { if (IsInsideTree()) DeckBuilderRequested?.Invoke(); };
        _rename = Column(8); setup.AddChild(_rename);
        _rename.AddChild(MatchStyle.Label("room.rename.label", 13, MatchStyle.Muted));
        _name = new LineEdit { Name = "RoomName", PlaceholderText = "lobby.form.room_name_placeholder", MaxLength = MatchRoom.MaxNameLength, CustomMinimumSize = new Vector2(0, 42) };
        FrontendStyle.StyleField(_name);
        _name.AddThemeFontSizeOverride("font_size", 16); _rename.AddChild(_name);
        _name.TextChanged += text => { _dirtyName = text != _room.Name; RefreshActions(); };
        _saveName = Button("room.rename.save", "RenameRoom"); _rename.AddChild(_saveName);
        void Rename() { if (_dirtyName && _name.Text.Trim().Length > 0) Submit(new SetLobbyNameMessage { LobbyId = _room.LobbyId, Name = _name.Text.Trim() }); }
        _saveName.Pressed += Rename; _name.TextSubmitted += _ => Rename();
        _bot = Button("room.bot.add", "AddRoomBot"); _bot.SizeFlagsHorizontal = SizeFlags.ShrinkBegin; seating.AddChild(_bot);
        _bot.Pressed += () =>
        {
            var free = _room.Seats.FirstOrDefault(BotFits);
            if (free is null) return;
            _botAwaitingDeck = free.Index;
            Submit(new SetSeatBotMessage { LobbyId = _room.LobbyId, Seat = free.Index, IsBot = true });
        };
        ChatHost = new VBoxContainer { Name = "ChatHost", CustomMinimumSize = new Vector2(0, 200), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        seating.AddChild(ChatHost);
        var actionBar = FrontendStyle.Surface(10); page.AddChild(actionBar);
        var footer = FrontendStyle.Row(12); actionBar.AddChild(footer);
        _leave = Button("room.leave", "LeaveRoom"); footer.AddChild(_leave);
        _leave.Pressed += () => Submit(new LeaveLobbyMessage()); BackKey.Leaves(_leave);
        footer.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _join = Button("room.seat.join", "JoinRoomSeat", true); footer.AddChild(_join);
        _join.Pressed += () => { if (IsInsideTree() && CanEditSetup && Mine is null && _room.Seats.Any(PersonFits)) TakeSeatRequested?.Invoke(); };
        _ready = Button("room.ready.confirm", "ReadyRoom", true); footer.AddChild(_ready);
        _ready.Pressed += () => { if (Mine is { } mine) Submit(new SetReadyMessage { LobbyId = _room.LobbyId, Ready = !mine.Ready }); };
        _start = Button("room.start.action", "StartRoom", true); footer.AddChild(_start);
        _start.Pressed += () => Submit(new StartMatchMessage { LobbyId = _room.LobbyId });
        Resized += Relayout; _seats.Resized += Relayout; Relayout(); SetProcess(false);
    }

    private bool OneArrangement => _model is not null && TableShape.OneArrangement(TableShape.Of(_model.TableLimits, _room.GameFormat));

    public void Apply(ClientModel model, string responseId = "")
    {
        // ClientModel is mutable; retain the request owner's last applied identity separately.
        if (_requestSessionId != model.SessionId) _pending.Clear();
        _requestSessionId = model.SessionId;
        var changedRoom = _room.LobbyId != model.Room.LobbyId;
        _model = model; _room = model.Room;
        if (changedRoom) { _pending.Clear(); _dirtyName = false; _notice.Text = ""; _notice.Modulate = Colors.White; }
        if (_pending.Remove(responseId, out var completed))
        {
            if (completed.Kind == typeof(SetLobbyNameMessage)) _dirtyName = false;
            _notice.Text = UiLocalization.Text("room.confirmed"); _notice.Modulate = Colors.White;
        }
        if (!_dirtyName && (!_name.HasFocus() || completed.Kind == typeof(SetLobbyNameMessage) || changedRoom)) _name.Text = _room.Name;
        _eyebrow.AddThemeColorOverride("font_color", FrontendStyle.Accent(_room.GameFormat, _room.GameId));
        _title.Text = _room.Name; _title.TooltipText = _room.Name;
        _picture.Texture = FrontendStyle.MenuArt(FrontendStyle.GamePicture(_room.GameId, _room.GameFormat));
        var format = _room.GameFormat.Length == 0 ? "constructed" : _room.GameFormat;
        var formatLabel = FormatLabels.LabelKey(format) is { } labelKey ? UiLocalization.Text(labelKey) : format;
        _eyebrow.Visible = !UiLook.VCardOnly;
        _meta.Text = (OneArrangement ? UiLocalization.Text("room.meta.summary_plain", formatLabel) : UiLocalization.Text("room.meta.summary", formatLabel, _room.Seats.Count))
            + "   ·   " + (_room.Private ? UiLocalization.Text("room.meta.private") : UiLocalization.Text("room.meta.public"))
            + (_room.RequiresPassword ? "   ·   " + UiLocalization.Text("room.meta.password_protected") : "")
            + (_room.Teams ? "   ·   " + UiLocalization.Text("room.meta.teams") : "");
        var ready = _room.Seats.Count(s => s.Occupied && s.Ready);
        var vacant = _room.Seats.Count(s => !s.Occupied);
        _summary.Text = _room.Started ? UiLocalization.Text("room.readiness.playing")
            : !HasAssignedDecks ? UiLocalization.Text("room.readiness.decks_missing")
            : StartReady ? UiLocalization.Text("room.readiness.all_ready") : UiLocalization.Text("room.readiness.waiting", ready, _room.Seats.Count);
        _summary.AddThemeColorOverride("font_color", _room.Started ? MatchStyle.Text
            : !HasAssignedDecks ? MatchStyle.Gold : StartReady ? MatchStyle.Mint : MatchStyle.Text);
        _summary.TooltipText = vacant > 0 ? UiLocalization.Text("room.summary.seats_free", vacant) : UiLocalization.Text("room.summary.all_seated");
        RefreshMulliganFeedback();
        RefreshOpeningHandAssistFeedback();
        if (changedRoom || _pending.Count == 0 && _notice.Modulate == Colors.White)
            _notice.Text = Mine is null ? UiLocalization.Text("room.notice.not_seated")
                : !HasAssignedDecks ? UiLocalization.Text("room.decks.assign_help")
                : StartReady ? (Host ? UiLocalization.Text("room.notice.ready_host") : UiLocalization.Text("room.notice.ready_guest"))
                : Mine.Ready ? UiLocalization.Text("room.notice.ready_waiting") : UiLocalization.Text("room.notice.deck_ready_prompt");
        while (_cards.Count > _room.Seats.Count) { var last = _cards[^1]; _cards.RemoveAt(_cards.Count - 1); _seats.RemoveChild(last); last.QueueFree(); }
        while (_cards.Count < _room.Seats.Count)
        {
            var card = new SeatCard();
            card.ImportRequested += seat =>
            {
                if (IsInsideTree() && Host && CanEditSetup && _room.Seats.Any(s => s.Index == seat && s.Occupied && s.IsBot))
                    BotDeckImportRequested?.Invoke(seat);
            };
            card.BotDeckChosen += (seat, deckId) => Submit(new ChooseDeckMessage { LobbyId = _room.LobbyId, DeckId = deckId, Seat = seat });
            card.RemoveRequested += seat => Submit(new SetSeatBotMessage { LobbyId = _room.LobbyId, Seat = seat, IsBot = false });
            _cards.Add(card); _seats.AddChild(card);
        }
        var offered = model.AvailableDecks.Where(d => !model.DeckLegalities.TryGetValue(d, out var info) || info.ProblemFuer(format) is null)
            // The two first VCard lists stay loadable by id for replays; a room offers the four starters instead, unless a seat still holds one.
            .Where(d => _room.GameId != TCGEngine.Games.VCard.VCardOffer.GameId || !VCardDeckLabels.IsRetired(d) || _room.Seats.Any(seat => seat.DeckId == d))
            .ToArray();
        if (!_decks.SequenceEqual(offered))
        {
            _decks = offered; _deck.Clear(); foreach (var d in offered) _deck.AddItem(d);
        }
        _offeredDecks = new (string Id, string Name)[offered.Length];
        for (var i = 0; i < offered.Length; i++)
        {
            var saved = _room.Seats.FirstOrDefault(seat => seat.DeckId == offered[i])?.DeckName;
            var name = string.IsNullOrWhiteSpace(saved) ? model.DeckDisplayName(offered[i]) : saved;
            if (name == offered[i] && VCardDeckLabels.Key(offered[i]) is { } starter) name = UiLocalization.Text(starter);
            _deck.SetItemText(i, name);
            _offeredDecks[i] = (offered[i], name);
        }
        for (var i = 0; i < _cards.Count; i++) { _cards[i].PlayerWords = OneArrangement; _cards[i].Apply(_room.Seats[i], _model.SessionId, _room.HostSessionId, BeforeMatch, _offeredDecks,
            FrontendStyle.GamePicture(_room.GameId, _room.GameFormat)); }
        RefreshActions(); Relayout();
        DealBotDeck();
    }

    private int _botAwaitingDeck = -1;

    /// <summary>
    /// Gives the bot this host has just seated one of the offered decks, another one than the host's own where there is a
    /// choice. A bot without a deck holds up the start, and the choice on its seat stays open for a different one.
    /// </summary>
    private void DealBotDeck()
    {
        if (_botAwaitingDeck < 0 || _model?.BotSeatMode != BotSeatModes.Any || Busy<SetSeatBotMessage>() || Busy<ChooseDeckMessage>()) return;
        var seat = _room.Seats.FirstOrDefault(s => s.Index == _botAwaitingDeck);
        if (seat is null || !Host || !CanEditSetup || !seat.IsBot) { _botAwaitingDeck = -1; return; }
        _botAwaitingDeck = -1;
        if (!string.IsNullOrWhiteSpace(seat.DeckId)) return;
        var taken = _room.Seats.Where(s => s.Occupied).Select(s => s.DeckId).ToHashSet(StringComparer.Ordinal);
        if ((_decks.FirstOrDefault(deck => !taken.Contains(deck)) ?? _decks.FirstOrDefault()) is { } deck)
            Submit(new ChooseDeckMessage { LobbyId = _room.LobbyId, DeckId = deck, Seat = seat.Index });
    }

    // What only one game's rooms ask a player before the match and show at the seats; its own file fills these in.
    partial void AddGameSetupChoice(VBoxContainer parent);
    partial void RefreshGameSetupChoice();

    private bool Allowed(ClientMessage command) => command is LeaveLobbyMessage ? _room.LobbyId.Length > 0 : CanEditSetup && command switch
    {
        SetLobbyNameMessage => Host && _name.Text.Trim().Length > 0,
        SetSeatBotMessage bot => Host && (bot.IsBot ? _room.Seats.Any(BotFits)
            : _room.Seats.Any(seat => seat.Index == bot.Seat && seat.Occupied && seat.IsBot)),
        StartMatchMessage => Host && StartReady && _pending.Count == 0,
        SetReadyMessage ready => CanSetReadiness(ready.Ready) && !Busy<ChooseDeckMessage>(),
        ChooseDeckMessage d => (Mine is { Connected: true } || UnseatedHost && d.Seat is null) && _decks.Contains(d.DeckId) && !Busy<SetReadyMessage>(),
        LeaveLobbyMessage => true,
        _ => false,
    };

    private void Submit(ClientMessage command)
    {
        if (!IsInsideTree() || !Allowed(command) || _pending.Values.Any(p => p.Kind == command.GetType()) || CommandRequested is null) return;
        command = command with { RequestId = Guid.NewGuid().ToString("N") };
        _pending.Add(command.RequestId, (command.GetType(), Time.GetTicksMsec()));
        _notice.Text = command is StartMatchMessage ? "room.start.pending" : "room.request.pending"; _notice.Modulate = Colors.White;
        RefreshActions(); CommandRequested.Invoke(command);
    }

    public void Reject(string requestId, string reason)
    {
        if (!_pending.Remove(requestId)) return;
        _notice.Text = reason; _notice.Modulate = MatchStyle.Danger; RefreshActions();
    }

    public override void _Process(double delta) => ExpirePending(Time.GetTicksMsec());
    internal void ExpirePending(ulong now)
    {
        foreach (var id in _pending.Where(p => now >= p.Value.Sent && now - p.Value.Sent >= 12000).Select(p => p.Key).ToArray())
            Reject(id, UiLocalization.Text("room.request.timeout"));
    }

    private void RefreshActions()
    {
        if (_model is null) return;
        var mine = Mine;
        _rename.Visible = Host && BeforeMatch; _name.Editable = CanEditSetup && !Busy<SetLobbyNameMessage>();
        _saveName.Disabled = !Host || !CanEditSetup || !_dirtyName || _name.Text.Trim().Length == 0 || Busy<SetLobbyNameMessage>();
        _personal.Visible = mine is not null || UnseatedHost;
        _ready.Visible = mine is not null;
        RefreshReadyFeedback();
        var primaryReady = mine?.Ready != true;
        if (_readyEmphasized != primaryReady)
        {
            _readyEmphasized = primaryReady;
            FrontendStyle.StyleAction(_ready, primaryReady);
        }
        _ready.Disabled = !CanEditSetup || !CanSetReadiness(mine?.Ready != true) || Busy<SetReadyMessage>() || Busy<ChooseDeckMessage>();
        _start.Visible = Host; _start.Disabled = !BeforeMatch || !StartReady || _pending.Count > 0;
        _start.TooltipText = !HasAssignedDecks ? "room.decks.assign_help"
            : StartReady ? "room.decks.recheck_help" : "room.start.wait_help";
        _bot.Visible = Host && BeforeMatch && _model.BotSeatMode != BotSeatModes.None;
        var reservedWithoutDeck = _model.BotSeatMode == BotSeatModes.Reserved && mine is null;
        _bot.Disabled = !CanEditSetup || Busy<SetSeatBotMessage>() || !_room.Seats.Any(BotFits) || reservedWithoutDeck;
        // On a server that keeps seats for bots (a server behind a bridge) the button says why it is off: the seats
        // were fixed when the room was made, or the bot has no deck yet - until it gets its own, it plays the host's.
        _bot.TooltipText = _model.BotSeatMode != BotSeatModes.Reserved ? ""
            : reservedWithoutDeck ? "room.bot.reserved_needs_deck" : "";
        _join.Visible = BeforeMatch && mine is null; _join.Disabled = !CanEditSetup || !_room.Seats.Any(PersonFits);
        _leave.Disabled = Busy<LeaveLobbyMessage>();
        _deck.Disabled = !CanEditSetup || mine is not { Connected: true } && !UnseatedHost || _decks.Length == 0 || Busy<ChooseDeckMessage>() || Busy<SetReadyMessage>();
        _importDeck.Disabled = !CanEditSetup;
        _importDeck.TooltipText = Busy<StartMatchMessage>() ? "room.start.pending" : "";
        foreach (var card in _cards) card.SetSetupLocked(!CanEditSetup);
        var selected = Array.IndexOf(_decks, mine?.DeckId ?? "");
        if (_deck.Selected != selected) _deck.Select(selected);
        if (selected < 0) _deck.Text = _decks.Length == 0 ? UiLocalization.Text("room.deck.none_available") : UiLocalization.Text("room.deck.choose");
        _deck.TooltipText = selected >= 0 ? _deck.GetItemText(selected) : _deck.Text;
        RefreshVCardPictures();
        _deckHint.Text = _decks.Length == 0 ? UiLocalization.Text("room.deck.hint_none_available") : "";
        _deckHint.Visible = _deckHint.Text.Length > 0;
        RefreshDeckReadiness();
        RefreshGameSetupChoice();
        SetProcess(_pending.Count > 0);
    }

    private void Relayout()
    {
        if (_margin is null || _seats is null) return;
        var margin = (int)Math.Max(28, (Size.X - 1600) / 2);
        _margin.AddThemeConstantOverride("margin_left", margin); _margin.AddThemeConstantOverride("margin_right", margin);
        _seats.Columns = Math.Clamp((int)((_seats.Size.X + 14) / 250), 1, Math.Min(3, Math.Max(1, _cards.Count)));
    }

    private static VBoxContainer Column(int spacing) { var box = new VBoxContainer(); box.AddThemeConstantOverride("separation", spacing); return box; }
    private static Button Button(string text, string name, bool primary = false) { var button = FrontendStyle.Action(text, primary); button.Name = name; return button; }
    private static Label Wrapped(string text, int size, Color color) { var label = MatchStyle.Label(text, size, color); label.AutowrapMode = TextServer.AutowrapMode.WordSmart; return label; }
    private static Label Ellipsis(string text, int size) { var label = MatchStyle.Label(text, size); label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; return label; }

    private partial class SeatCard : PanelContainer
    {
        partial void AddGameNote(VBoxContainer parent);
        public event Action<int>? ImportRequested;
        public event Action<int, string>? BotDeckChosen;
        public event Action<int>? RemoveRequested;
        private int _index;
        private readonly Button _import = Button("room.bot.upload_deck", "BotDeckImport");
        private readonly Button _remove = Button("room.bot.remove", "RemoveRoomBot");
        private readonly Label _botDeckLabel = MatchStyle.Label("room.bot.deck_choice_label", 13, MatchStyle.Muted);
        private readonly OptionButton _botDeckChoice = new OptionButton
        {
            Name = "BotDeckChoice", CustomMinimumSize = new Vector2(0, 38),
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, AutoTranslateMode = AutoTranslateModeEnum.Disabled,
        };
        private (string Id, string Name)[] _offeredDecks = Array.Empty<(string Id, string Name)>();
        private readonly Label _seat = MatchStyle.Label("", 13, MatchStyle.Muted);
        private readonly Label _role = MatchStyle.Label("", 13, MatchStyle.Gold);
        private readonly Label _player = Ellipsis("", 24);
        private readonly TextureRect _picture;
        private readonly Label _deckName = Ellipsis("", 15);
        private readonly Label _state = MatchStyle.Label("", 16, Colors.White);
        public SeatCard()
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill; CustomMinimumSize = new Vector2(0, 230);
            FrontendStyle.Skin(this, 18, inset: true);
            _player.MouseFilter = _deckName.MouseFilter = MouseFilterEnum.Pass;
            _player.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
            _deckName.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
            var content = Column(10); AddChild(content);
            var header = new HBoxContainer(); content.AddChild(header); header.AddChild(_seat);
            header.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill }); header.AddChild(_role);
            // The name stands on a plate with the game's picture; an empty seat keeps the plate dark.
            var (plate, name, picture) = FrontendStyle.Banner("menu-ground", 16);
            plate.CustomMinimumSize = new Vector2(0, 92); _picture = picture;
            FrontendStyle.Inscribe(_player); name.AddChild(_player);
            content.AddChild(plate); content.AddChild(_deckName);
            AddGameNote(content);
            content.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill }); content.AddChild(_state);
            FrontendStyle.StyleField(_botDeckChoice);
            content.AddChild(_botDeckLabel); content.AddChild(_botDeckChoice);
            _botDeckChoice.TooltipText = "room.bot.deck_choice_help";
            _botDeckChoice.ItemSelected += index =>
            {
                if (index >= 0 && index < _offeredDecks.Length)
                    BotDeckChosen?.Invoke(_index, _offeredDecks[index].Id);
            };
            content.AddChild(_import); _import.Pressed += () => ImportRequested?.Invoke(_index);
            // Taking a bot back before the start; the server says whether it can (a computer player already seated there cannot).
            content.AddChild(_remove); _remove.Pressed += () => RemoveRequested?.Invoke(_index);
        }
        public void SetSetupLocked(bool locked) { _import.Disabled = locked; _botDeckChoice.Disabled = locked; _remove.Disabled = locked; }

        /// <summary>A table of one fixed arrangement counts people, not seats.</summary>
        public bool PlayerWords { get; set; }

        public void Apply(SeatView seat, string session, string host, bool beforeMatch, (string Id, string Name)[] offeredDecks, string picture)
        {
            _picture.Texture = FrontendStyle.MenuArt(seat.Occupied ? picture : "menu-ground");
            _index = seat.Index; _import.Name = $"BotDeckImport{seat.Index}"; _botDeckChoice.Name = $"BotDeckChoice{seat.Index}"; _remove.Name = $"RemoveRoomBot{seat.Index}";
            var hostViewing = beforeMatch && session.Length > 0 && session == host;
            var botSeat = hostViewing && seat.Occupied && seat.IsBot;
            _import.Visible = botSeat;
            _remove.Visible = botSeat;
            _offeredDecks = offeredDecks;
            _botDeckLabel.Visible = botSeat && offeredDecks.Length > 0;
            _botDeckChoice.Visible = botSeat && offeredDecks.Length > 0;
            if (botSeat && offeredDecks.Length > 0)
            {
                _botDeckChoice.Clear();
                foreach (var (_, name) in offeredDecks) _botDeckChoice.AddItem(name);
                var selected = Array.IndexOf(offeredDecks.Select(d => d.Id).ToArray(), seat.DeckId);
                if (_botDeckChoice.Selected != selected) _botDeckChoice.Select(selected);
                if (selected < 0) _botDeckChoice.Text = UiLocalization.Text("room.bot.deck_choice_none");
            }
            var mine = session.Length > 0 && seat.SessionId == session && seat.Occupied;
            // A free seat the server keeps for a bot (a bridged server's computer seat) says so: it is not an open seat for a person.
            var botVacancy = !seat.Occupied && seat.BotSeat;
            Name = $"Seat{seat.Index}"; _seat.Text = UiLocalization.Text(PlayerWords ? "room.player.label" : "room.seat.label", seat.Index + 1);
            _role.Text = (mine ? UiLocalization.Text("room.role.you") : "")
                + (seat.Occupied && seat.SessionId == host ? (mine ? " · " + UiLocalization.Text("room.role.host") : UiLocalization.Text("room.role.host"))
                    : seat.IsBot || botVacancy ? UiLocalization.Text("room.role.bot") : "");
            _player.Text = seat.Occupied ? seat.DisplayName : botVacancy ? UiLocalization.Text("room.seat.bot_vacant")
                : UiLocalization.Text("room.seat.vacant");
            if (seat.Occupied) OperatorLook.Name(_player, seat.DisplayName, OperatorColour.IsOperator(seat.Role));
            _player.TooltipText = _player.Text;
            _deckName.Text = seat.Occupied ? string.IsNullOrWhiteSpace(seat.DeckId) ? UiLocalization.Text("room.deck.none_assigned")
                : !string.IsNullOrWhiteSpace(seat.DeckName) ? seat.DeckName
                : VCardDeckLabels.Key(seat.DeckId) is { } starter ? UiLocalization.Text(starter) : seat.DeckId
                : botVacancy ? UiLocalization.Text("room.seat.bot_hint")
                : UiLocalization.Text("room.seat.invite_hint"); _deckName.TooltipText = _deckName.Text;
            _deckName.AddThemeColorOverride("font_color", MatchStyle.Muted);
            _state.Text = botVacancy ? UiLocalization.Text("room.seat.bot_open")
                : !seat.Occupied ? UiLocalization.Text("room.seat.open")
                : seat.HeldForDisconnect || !seat.Connected && !seat.IsBot ? UiLocalization.Text("room.seat.disconnected")
                : seat.Ready ? UiLocalization.Text("room.seat.ready") : UiLocalization.Text("room.seat.not_ready");
            _state.Modulate = !seat.Occupied ? MatchStyle.Muted : seat.HeldForDisconnect || !seat.Connected && !seat.IsBot ? MatchStyle.Danger : seat.Ready ? MatchStyle.Mint : MatchStyle.Gold;
            FrontendStyle.Skin(this, 18, featured: mine, inset: !seat.Occupied);
        }
    }
}
