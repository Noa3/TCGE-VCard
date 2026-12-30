// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;


using TCGEngine.Client.Model;


using TCGEngine.Server;





namespace TCGEngine.Client.Presentation;





/// <summary>Persistent browser and draft form; all room changes still require server confirmation.</summary>


public partial class LobbyScreen : Control


{


    public event Action<ClientMessage>? CommandRequested;


    public event Action? SignOutRequested;
    /// <summary>Raised when the player wants the main menu back; a saved account stays saved.</summary>
    public event Action? MainMenuRequested;
    public event Action? DeckBuilderRequested;
    public event Action? InviteFriendRequested;
    public bool InvitationAvailable { get; init; }



    /// <summary>Raised when the player wants to see the replays this server holds.</summary>

    public event Action? ReplaysRequested;



    /// <summary>

    /// Raised when the player asks for the illustrations of one deck.

    /// </summary>

    /// <remarks>

    /// <para>

    /// <b>The deck id, not a command.</b> Fetching pictures is not a thing the server does, so this

    /// does not go through <see cref="CommandRequested"/> and produces no request id and waits for

    /// no confirmation. The client has the card list - the server sends it with the deck views -

    /// and everything else happens on this machine.

    /// </para>

    /// </remarks>

    public event Action<string>? DeckPicturesRequested;

    /// <summary>
    /// The deck whose pictures were asked for, for a check that presses the button.
    /// </summary>
    /// <remarks>
    /// A headless check cannot see whether a button is wired, only whether pressing it raises the
    /// event - and reading a property the event sets is the only way to say that without building
    /// the whole client around the press. It records nothing else; the real handler is in App.
    /// </remarks>
    public string? DeckPicturesForCheck { get; private set; }

    /// <summary>
    /// Hands the screen its model, for a check that never connects.
    /// </summary>
    /// <remarks>
    /// <b>The model is the screen's whole input.</b> Apply takes one, and every deck the screen
    /// shows comes from it. A check that wants to see the deck buttons without a server builds a
    /// model and says so here; without it the buttons would be checked on an empty screen, which
    /// is the state a client is in only before its first welcome.
    /// </remarks>
    public void SetModelForCheck(ClientModel model) => _model = model;

    /// <summary>Opens the deck list, for a check that wants to look inside it.</summary>
    public void BrowseDecksForCheck() => ShowDecks();

    /// <summary>Presses the image button of one deck, if the list is open.</summary>
    public void PressDeckPictures(string deckId)
    {
        if (FindChild("DeckPictures", true, false) is Button knopf && knopf.Disabled is false)
        {
            knopf.EmitSignal(BaseButton.SignalName.Pressed);
            DeckPicturesForCheck = deckId;
        }
    }


    private Button _signOut=null!;


    private ClientModel _model = null!;


    private readonly Dictionary<string,RoomRow> _rows = new();


    private LineEdit _search = null!, _roomName = null!, _password = null!;


    private OptionButton _filter = null!, _format = null!, _game = null!, _seats = null!, _clock = null!, _mulligan = null!;


    private FrontendToggle _private = null!;


    private Button _refresh = null!, _create = null!, _resetFilters = null!;


    private Label _count = null!, _empty = null!, _notice = null!, _decks = null!;


    private VBoxContainer _list = null!;


    private PanelContainer _browser = null!, _form = null!, _emptyShelf = null!;
    public VBoxContainer ChatHost { get; private set; } = null!;

    /// <summary>The lobby chat's player list, as a lobby commonly shows one beside its chat.</summary>
    private VBoxContainer _players = null!;
    private Label _playersCount = null!, _playersHint = null!;

    /// <summary>Raised when a player row asks to start a private line with that name.</summary>
    public event Action<string>? WhisperRequested;

    /// <summary>Raised when the player list is due again. The screen polls; the app owns the connection.</summary>
    public event Action? LobbyUsersRequested;

    private double _usersRefresh = 10;
    private string _shownUsers = string.Empty;
    private bool _shownWhispers;


    private ConfirmationDialog _joinDialog = null!;


    private LineEdit _joinPassword = null!;


    private string? _dialogRoom, _pending;


    private ulong _deadline;


    private int _reserve;


    private string[] _formats = Array.Empty<string>();


    public int VisibleRoomCount => _rows.Values.Count(row => row.Panel.Visible);





    public override void _Ready()


    {


        Name="LobbyScreen"; SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);


        FrontendStyle.AddBackdrop(this);
        _browser=FrontendStyle.Surface(24); AddChild(_browser);


        var left=FrontendStyle.Column(9); _browser.AddChild(left);


        var (masthead, heading, _) = FrontendStyle.Banner("menu-backdrop");
        masthead.CustomMinimumSize = new Vector2(0, 118);
        left.AddChild(masthead);
        heading.AddChild(FrontendStyle.Heading("lobby.heading.title",34,true));
        heading.AddChild(FrontendStyle.Text("lobby.heading.subtitle",16,FrontendStyle.Sage,true));
        var navigation = FrontendStyle.Row(8); left.AddChild(navigation);
        var workshop = FrontendStyle.Action("lobby.workshop.open");
        workshop.Name = "OpenDeckWorkshop";
        UiActionGlyphs.Apply(workshop, UiActionGlyph.Decks);
        navigation.AddChild(workshop);
        workshop.Pressed += () => { if (CanUseLobbyButton(workshop)) DeckBuilderRequested?.Invoke(); };
        var invite = FrontendStyle.Action("hosting.invite_friend");
        invite.Name = "InviteFriend";
        invite.Visible = InvitationAvailable;
        invite.Disabled = !InvitationAvailable;
        navigation.AddChild(invite);
        invite.Pressed += () => { if (InvitationAvailable && CanUseLobbyButton(invite)) InviteFriendRequested?.Invoke(); };


        var search=FrontendStyle.Row(10); left.AddChild(search);


        _search=FrontendStyle.Input("RoomSearch","lobby.search.placeholder"); _search.ClearButtonEnabled=true; search.AddChild(_search);


        _filter=FrontendStyle.Choice("RoomFilter"); _filter.CustomMinimumSize=new Vector2(300,42); _filter.SizeFlagsHorizontal=SizeFlags.ShrinkEnd; _filter.AddItem(TCGEngine.Client.Localization.UiLocalization.Text("lobby.format.all")); _filter.SetItemMetadata(0, ""); search.AddChild(_filter);


        var state=FrontendStyle.Row(); left.AddChild(state);


        _count=FrontendStyle.Text("lobby.rooms.loading",15,MatchStyle.Muted); _count.SizeFlagsHorizontal=SizeFlags.ExpandFill; state.AddChild(_count);


        _resetFilters = FrontendStyle.Action("deck_filters.reset");
        _resetFilters.Name = "ResetRoomFilters";
        _resetFilters.Visible = false;
        _resetFilters.Pressed += ResetRoomFilters;
        state.AddChild(_resetFilters);

        _refresh=FrontendStyle.Action("lobby.refresh"); _refresh.Name="RefreshLobbies"; state.AddChild(_refresh);
        UiActionGlyphs.Apply(_refresh, UiActionGlyph.Refresh);


        var scroll=FrontendStyle.Scroll("RoomsScroll"); left.AddChild(scroll);


        _list=FrontendStyle.Column(12); _list.SizeFlagsHorizontal=SizeFlags.ExpandFill; scroll.AddChild(_list);


        _empty = FrontendStyle.Text("", 18, MatchStyle.Text, true);
        // An empty shelf invites to open a table instead of leaving a hole.
        var (inviting, invitation, _) = FrontendStyle.Banner(UiLook.Now.TablePicture, 24);
        _emptyShelf = inviting; _emptyShelf.CustomMinimumSize = new Vector2(0, 190);
        _empty.HorizontalAlignment = HorizontalAlignment.Left;
        invitation.AddChild(_empty);
        _list.AddChild(_emptyShelf);


        _count.MouseFilter = MouseFilterEnum.Pass;
        _count.TooltipText = "lobby.rooms.server_note";


        _signOut=FrontendStyle.Action("lobby.sign_out.sign_out"); _signOut.Name="SignOut"; _signOut.Visible=false;
        _signOut.SizeFlagsHorizontal = SizeFlags.ShrinkBegin; left.AddChild(_signOut);


        _signOut.Pressed+=()=> { if (CanUseLobbyButton(_signOut)) SignOutRequested?.Invoke(); };


        _search.TextChanged+=_=>FilterRows(); _filter.ItemSelected+=_=>FilterRows();


        _refresh.Pressed+=()=> { if (CanUseLobbyButton(_refresh)) Request(new ListLobbiesMessage { RequestId=NewId() }); };


        // The chat and the players online sit side by side, as lobbies commonly keep them: the player
        // list is how a private line is started, and the chat is where it lands.
        var chatRow = new HBoxContainer { Name = "LobbyChatRow", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        chatRow.AddThemeConstantOverride("separation", 12);
        left.AddChild(chatRow);

        var playersPanel = FrontendStyle.Surface(12);
        playersPanel.Name = "LobbyPlayersPanel";
        playersPanel.CustomMinimumSize = new Vector2(240, 180);
        playersPanel.SizeFlagsVertical = SizeFlags.ExpandFill;
        chatRow.AddChild(playersPanel);
        var playersColumn = FrontendStyle.Column(6);
        playersPanel.AddChild(playersColumn);
        _playersCount = FrontendStyle.Text("lobby.players.loading", 13, MatchStyle.Gold);
        _playersCount.Name = "LobbyPlayersCount";
        playersColumn.AddChild(_playersCount);
        var playersScroll = FrontendStyle.Scroll("LobbyPlayersScroll");
        playersScroll.SizeFlagsVertical = SizeFlags.ExpandFill;
        playersScroll.CustomMinimumSize = new Vector2(210, 96);
        playersColumn.AddChild(playersScroll);
        _players = new VBoxContainer { Name = "LobbyPlayers" };
        _players.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        playersScroll.AddChild(_players);
        _playersHint = FrontendStyle.Text("lobby.players.whisper_hint", 12, MatchStyle.Muted, true);
        _playersHint.Name = "LobbyPlayersHint";
        playersColumn.AddChild(_playersHint);

        ChatHost = new VBoxContainer
        {
            Name = "ChatHost",
            CustomMinimumSize = new Vector2(0, 180),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        chatRow.AddChild(ChatHost);
        BuildForm(); BuildPasswordDialog(); RefreshJoinDialogLanguage();


        Resized+=Reflow;


        _browser.MinimumSizeChanged+=()=>CallDeferred(nameof(Reflow));


        _form.MinimumSizeChanged+=()=>CallDeferred(nameof(Reflow));


        Reflow(); SetProcess(true);


    }


    public void Apply(ClientModel model,string responseId="")


    {


        _model=model;_signOut.Visible=model.AuthenticatedAccount is not null;


        if (_pending is not null && responseId==_pending) Complete();


        if (!_formats.SequenceEqual(FormatLabels.Shelved(model.AvailableGameFormats)))


        {


            var selected=SelectedId(_game); var filtered=SelectedId(_filter);


            _formats=FormatLabels.Shelved(model.AvailableGameFormats); _game.Clear(); _filter.Clear(); _filter.AddItem(TCGEngine.Client.Localization.UiLocalization.Text("lobby.format.all")); _filter.SetItemMetadata(0,"");


            foreach(var id in _formats)


            { _game.AddItem(FrontendStyle.FormatName(id)); _game.SetItemMetadata(_game.ItemCount-1,id); _filter.AddItem(FrontendStyle.FormatName(id)); _filter.SetItemMetadata(_filter.ItemCount-1,id); }


            SelectId(_game,selected); SelectId(_filter,filtered);
            ApplyRoomCreationPreferences();
            RefreshMulliganChoice();
            RefreshFormatTooltips();


        }

        // The welcome that names the formats also says how this server seats bots; a reconnect to another
        // server can change that without changing the formats.
        RefreshBotSeatsChoice();


        var current=model.Lobbies.Where(r=>r.LobbyId.Length>0).DistinctBy(r=>r.LobbyId).ToArray();


        var ids=current.Select(r=>r.LobbyId).ToHashSet();


        foreach(var id in _rows.Keys.Where(id=>!ids.Contains(id)).ToArray())


        { var row=_rows[id]; _list.RemoveChild(row.Panel); row.Panel.QueueFree(); _rows.Remove(id); }


        foreach(var room in current)


        {


            if (!_rows.TryGetValue(room.LobbyId,out var row))


            { row=new RoomRow(room.LobbyId,OpenRoom); _rows.Add(room.LobbyId,row); _list.AddChild(row.Panel); }


            row.HideArrangement=TableShape.OneArrangement(TableShape.Of(model.TableLimits,room.GameFormat)); row.Apply(room); row.Join.Disabled=_pending is not null;


        }


        if (_dialogRoom is not null && !ids.Contains(_dialogRoom)) { _joinDialog.Hide(); _joinPassword.Text=""; _dialogRoom=null; }


        _create.Disabled=_pending is not null || _game.ItemCount==0;


        ApplyDecks(); FilterRows(); RefreshTableShape();


    }


    /// <summary>
    /// Draws the chat's player list, rebuilding rows only when the names or the whisper capability
    /// changed.
    /// </summary>
    /// <remarks>
    /// The list is the server's main-room roster. A Whisper row is offered only when the server says it
    /// understands <c>/w</c>; the own TCGEngine server answers false, because posting a private
    /// sentence to its one public channel is worse than not offering the button.
    /// </remarks>
    public void ApplyUsers(LobbyUsersMessage message)
    {
        var names = message.Users.Where(name => name.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var operators = (message.Operators ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var key = string.Join("\n", names.Select(name => operators.Contains(name) ? "*" + name : name));
        _playersCount.Text = UiLocalization.Text("lobby.players.count", names.Length);
        _playersHint.Visible = message.SupportsWhispers;
        if (key == _shownUsers && message.SupportsWhispers == _shownWhispers) return;
        _shownUsers = key;
        _shownWhispers = message.SupportsWhispers;

        foreach (var child in _players.GetChildren()) { _players.RemoveChild(child); child.QueueFree(); }
        if (names.Length == 0)
        {
            _players.AddChild(FrontendStyle.Text("lobby.players.empty", 13, MatchStyle.Muted, true));
            return;
        }

        var own = _model?.DisplayName ?? string.Empty;
        foreach (var name in names)
        {
            var row = FrontendStyle.Row(6);
            row.Name = "LobbyPlayerRow";
            var label = FrontendStyle.Text(name, 14, MatchStyle.Text, true);
            OperatorLook.Name(label, name, operators.Contains(name));
            label.CustomMinimumSize = new Vector2(0, 24); // a wrapping label in a scroll list otherwise settles at one pixel high
            label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            label.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
            label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            row.AddChild(label);

            if (message.SupportsWhispers && !string.Equals(name, own, StringComparison.OrdinalIgnoreCase))
            {
                var whisper = FrontendStyle.Action("lobby.players.whisper", true);
                whisper.Name = "WhisperPlayer";
                whisper.TooltipText = "lobby.players.whisper_help";
                whisper.AddThemeFontSizeOverride("font_size", 12);
                whisper.CustomMinimumSize = new Vector2(84, 30);
                var target = name;
                whisper.Pressed += () => WhisperRequested?.Invoke(target);
                row.AddChild(whisper);
            }

            _players.AddChild(row);
        }
    }


    public void ApplyDecks(string? failure=null)


    {


        _decks.Text=failure is not null ? UiLocalization.Text("lobby.decks.unavailable",failure) : _model.DeckLegalities.Count==0


            ? UiLocalization.Text("lobby.decks.offered_unchecked",_model.AvailableDecks.Count)


            : UiLocalization.Text("lobby.decks.offered_checked",_model.AvailableDecks.Count);


    }


    private void ResetRoomFilters()
    {
        if (!CanUseLobbyButton(_resetFilters)) return;
        _search.Text = "";
        _filter.Select(0);
        RefreshFormatTooltips();
        FilterRows();
        _search.GrabFocus();
    }

    private void FilterRows()
    {
        var filter = SelectedId(_filter);
        var term = _search.Text.Trim();
        _resetFilters.Visible = filter.Length != 0 || term.Length != 0;
        var visible = 0;
        foreach (var row in _rows.Values)
        {
            row.Panel.Visible = (filter.Length == 0 || row.Room.GameFormat == filter) && row.Matches(term);
            if (row.Panel.Visible) visible++;
        }

        _count.Text = UiLocalization.Text("lobby.rooms.count", visible, _rows.Count);
        _empty.Visible = _emptyShelf.Visible = visible == 0;
        _empty.Text = UiLocalization.Text(_rows.Count == 0 ? "lobby.rooms.empty_all" : "lobby.rooms.empty_filtered");
    }


    private void OpenRoom(string id, Button source)


    {


        if (_pending is not null || !CanUseLobbyButton(source)
            || !_rows.TryGetValue(id,out var row) || !ReferenceEquals(row.Join, source)) return;


        if (!row.Room.RequiresPassword) { Request(new JoinLobbyMessage { RequestId=NewId(),LobbyId=id }); return; }


        _dialogRoom=id; _joinPassword.Text=""; SetJoinPrompt(row.Room.Name); _joinDialog.PopupCentered(new Vector2I(460,180)); _joinPassword.GrabFocus();


    }


    private void BuildPasswordDialog()


    {


        _joinDialog=new ConfirmationDialog { Name="JoinPasswordDialog",Title=UiLocalization.Text("lobby.room.password.title"),Exclusive=true,DialogHideOnOk=false,OkButtonText=UiLocalization.Text("lobby.room.open"),CancelButtonText=UiLocalization.Text("lobby.room.password.cancel") }; AddChild(_joinDialog);


        _joinPassword=FrontendStyle.Input("JoinPassword",UiLocalization.Text("lobby.room.password.placeholder"),true); CreateJoinDialogBody();


        _joinDialog.Canceled+=()=> { _joinPassword.Text=""; _dialogRoom=null; };


        _joinDialog.Confirmed+=()=> {


            // Keep the dialog visible until eligibility is checked; Godot normally hides it before Confirmed.
            if (_pending is not null || !_joinDialog.Visible || !CanUseLobbyButton(_joinDialog.GetOkButton())) return;
            var id=_dialogRoom; _dialogRoom=null; var password=_joinPassword.Text; _joinPassword.Text="";
            _joinDialog.Hide();


            if (id is not null && _rows.ContainsKey(id)) Request(new JoinLobbyMessage { RequestId=NewId(),LobbyId=id,Password=password });


        };


    }


    private void Request(ClientMessage command)


    {


        if (_pending is not null || !IsInsideTree() || IsQueuedForDeletion() || !IsVisibleInTree()) return;


        _pending=command.RequestId; _deadline=Time.GetTicksMsec()+10000; SetProcess(true); SetWaiting(true);


        Notice(UiLocalization.Text("lobby.request.sent"),false); CommandRequested?.Invoke(command);


    }


    public void Reject(string requestId,string reason)


    { if (_pending!=requestId) return; Complete(); Notice(reason,true); }


    public void ExpirePending(ulong now)


    { if (_pending is not null && now>=_deadline) { Complete(); Notice(UiLocalization.Text("lobby.request.timeout"),true); } }


    public override void _Process(double delta)
    {
        ExpirePending(Time.GetTicksMsec());
        if (!IsVisibleInTree()) return;
        // A lobby server may refresh its user list every ten seconds; a chat roster is not a live
        // feed, and a request per frame would be a load test, not a feature.
        _usersRefresh += delta;
        if (_usersRefresh < 10) return;
        _usersRefresh = 0;
        LobbyUsersRequested?.Invoke();
    }


    private void Complete() { _pending=null; SetWaiting(false); Notice("",false); }


    private void SetWaiting(bool value)


    {


        _refresh.Disabled=value; _create.Disabled=value || _game.ItemCount==0;


        _roomName.Editable=!value; _password.Editable=!value; _private.Disabled=value;


        _format.Disabled=value; _game.Disabled=value; _seats.Disabled=value; _clock.Disabled=value;
        RefreshMulliganChoice();


        foreach(var row in _rows.Values) row.Join.Disabled=value;
        RefreshRoomPreferencesNotice();


    }


    public void Notice(string text,bool error)


    { _notice.Text=text; _notice.AddThemeColorOverride("font_color",error?MatchStyle.Danger:MatchStyle.Muted); }


    public void ReserveReturnOffer() { _reserve=112; Reflow(); }


    private void Reflow()


    {


        if (Size.X<=0 || Size.Y<=0) return;


        var margin=Size.X<1450?24:40; var width=Mathf.Min(Size.X-margin*2,1800); var right=Mathf.Clamp(width*.31f,370,500);


        var height=Mathf.Max(200,Size.Y-margin*2-_reserve); var left=(Size.X-width)/2;


        _browser.Position=new Vector2(left,margin); _browser.Size=new Vector2(width-right-22,height);


        _form.Position=new Vector2(left+width-right,margin); _form.Size=new Vector2(right,height);


    }


    private static string NewId()=>Guid.NewGuid().ToString("n")[..12];


    private static string SelectedId(OptionButton b)=>b.Selected>=0 && b.GetItemMetadata(b.Selected).VariantType==Variant.Type.String?b.GetItemMetadata(b.Selected).AsString():"";


    private static void SelectId(OptionButton b,string id) { for(var i=0;i<b.ItemCount;i++) if (b.GetItemMetadata(i).VariantType==Variant.Type.String && b.GetItemMetadata(i).AsString()==id) { b.Select(i); return; } if(b.ItemCount>0)b.Select(0); }


    public override void _ExitTree() { CancelRoomPreferencesRecovery(); SaveRoomCreationPreferences(); _password.Text=""; _joinPassword.Text=""; }





    private sealed partial class RoomRow


    {


        public PanelContainer Panel { get; }=FrontendStyle.Surface(12);


        public Button Join { get; }=FrontendStyle.Action("lobby.room.open");


        public LobbyView Room { get; private set; }=LobbyView.Empty;
        /// <summary>The seating of a game with one fixed seating is no news in its row.</summary>
        public bool HideArrangement { get; set; }


        private readonly Label _title,_format,_seats,_state;


        private readonly ColorRect _accent;
        private readonly TextureRect _picture;


        public RoomRow(string id,Action<string,Button> open)


        {


            var row=FrontendStyle.Row(14); Panel.AddChild(row);


            _accent=new ColorRect { CustomMinimumSize=new Vector2(4,0),MouseFilter=MouseFilterEnum.Ignore }; row.AddChild(_accent);
            var view=new Control { CustomMinimumSize=new Vector2(148,84),ClipContents=true,SizeFlagsVertical=SizeFlags.ShrinkCenter,MouseFilter=MouseFilterEnum.Ignore }; row.AddChild(view);
            _picture=FrontendStyle.Picture(UiLook.Now.TablePicture);
            foreach(var layer in new Control[] { _picture,FrontendStyle.PictureRim("picture") }) { view.AddChild(layer); layer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); }


            var info=FrontendStyle.Column(6); info.SizeFlagsHorizontal=SizeFlags.ExpandFill; row.AddChild(info);


            _title=FrontendStyle.Text("",20,MatchStyle.Text,true); _title.MaxLinesVisible=2; _title.AutoTranslateMode=AutoTranslateModeEnum.Disabled; info.AddChild(_title);


            _format=FrontendStyle.Text("",14,MatchStyle.Muted,true); _format.Name="RoomFormatSummary"; info.AddChild(_format);
            AddGameNotes(info);


            var status=FrontendStyle.Row(14); info.AddChild(status);


            _seats=FrontendStyle.Text("",15,MatchStyle.Gold); _seats.Name="RoomSeatSummary"; status.AddChild(_seats);


            _state=FrontendStyle.Text("",14,MatchStyle.Muted,true); _state.SizeFlagsHorizontal=SizeFlags.ExpandFill; status.AddChild(_state);


            _title.MouseFilter = _format.MouseFilter = MouseFilterEnum.Pass;
            Join.Name="JoinRoom"; Join.SetMeta("lobby_id",id); Join.SizeFlagsVertical=SizeFlags.ShrinkCenter; Join.CustomMinimumSize=new Vector2(140,44); row.AddChild(Join);


            Join.Pressed+=()=>open(id,Join);


        }


        public bool Matches(string term) => term.Length == 0
            || Room.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
            || Room.GameFormat.Contains(term, StringComparison.OrdinalIgnoreCase)
            || _format.Text.Contains(term, StringComparison.OrdinalIgnoreCase);

        // What only one game's rooms say about themselves; its own file fills these in.
        partial void AddGameNotes(VBoxContainer parent);
        partial void RefreshGameNotes();
        partial void AddGameVariants(ref string format);

        private string GameVariants()
        {
            var variants = string.Empty;
            AddGameVariants(ref variants);
            return variants;
        }

        public void RefreshFormatLanguage()
        {
            _format.Text=FrontendStyle.FormatName(Room.GameFormat)+(HideArrangement?"":"  ·  "+FrontendStyle.ArrangementName(Room.Format))
                +GameVariants();
            _format.TooltipText=_format.Text;
            RefreshAccessLanguage();
            RefreshGameNotes();
        }

        public void Apply(LobbyView room)


        {


            Room=room; _title.Text=room.Name; _title.TooltipText=room.Name; RefreshFormatLanguage();








            _accent.Color=FrontendStyle.Accent(room.GameFormat, room.GameId);
            _picture.Texture=FrontendStyle.MenuArt(FrontendStyle.GamePicture(room.GameId, room.GameFormat));


        }


    }


}
