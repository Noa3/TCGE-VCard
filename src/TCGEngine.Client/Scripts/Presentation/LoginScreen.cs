// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class LoginScreen : Control
{
    /// <summary>The online tile's help: it names the bridged servers only in a build that can join them.</summary>
    private const string OnlineHelpKey =
        "frontend.menu.online_play_help";

    /// <summary>The quick-match tiles of the games that put one at the top of the menu, before the shared ones.</summary>
    partial void AddGameTiles();
    /// <summary>The tile of the game with a duel table, below the others.</summary>
    partial void AddDuelTile();
    private const int GameTileHeight = 156, GameTileTitle = 42, WorkshopTileHeight = 100;
    /// <summary>Disables or enables what <see cref="AddGameTiles"/> added, with the rest of the menu.</summary>
    partial void SetGameTilesBusy(bool busy);
    public event Action<string,string,bool>? ConnectRequested;
    public event Action<string,string,string>? RegisterRequested;
    public event Action<string,string,string>? AccountRequested;
    public event Action? CancelRequested;
    public event Action? DeckBuilderRequested;
    public event Action? QuickVCardRequested;
    /// <summary>Raised by the menu's own way out; the application closes exactly as for the window button.</summary>
    public event Action? QuitRequested;

    /// <summary>
    /// Raised when the player asks for a lesson instead of a server.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>On the login screen, and that is the point.</b> A lesson needs no room, no account and
    /// no server, so putting its entry on the connect form would make it look like it needs one.
    /// A player who has never run a server can learn the game, and the button is on the screen
    /// they land on.
    /// </para>
    /// </remarks>
    public event Action? LessonRequested;

    /// <summary>
    /// Raised when the player asks to run a server here instead of connecting to one.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Next to the lesson button and for the same reason.</b> Both are things a player can do
    /// without a server, and this is the screen a player lands on who does not have one. A
    /// "host a game" entry hidden behind a successful connection is a feature that needs the
    /// thing it is meant to replace.
    /// </para>
    /// </remarks>
    public event Action? HostRequested;

    /// <summary>
    /// Raised when the player asks for the replays: this device's own need no server, so the entry is here too.
    /// </summary>
    public event Action? ReplaysRequested;
    private LineEdit _loginPassword=null!;
    private Button _accountModeButton=null!,_guestModeButton=null!,_cancel=null!;
    private Control _accountFields=null!;
    private Label _transport=null!,_footer=null!,_rememberHint=null!,_nameTitle=null!;
    private bool _accountMode;
    public bool IsAccountMode=>_accountMode;
    public bool RememberAccount => _remember.ButtonPressed && Net.RememberedAccountSecret.Supported;
    private LineEdit _address = null!, _name = null!, _password = null!;
    private OptionButton _preset = null!;
    private Label _presetNote = null!;
    private Control _addressField = null!;
    private bool _applyingPreset;
    private CheckBox _remember = null!;
    private Button _connect = null!, _register = null!, _registrationToggle = null!;
    private Button _lesson = null!;
    private Button _host = null!;
    private Button _quickVCard = null!;
    private Label _notice = null!;
    private VBoxContainer _menu = null!, _side = null!;
    private PanelContainer _online = null!, _noticeBox = null!;
    private Button _openOnline = null!, _closeOnline = null!;
    private Control _registration = null!;
    private Texture2D? _art;
    // The parts of the online window a game's own tidy-up (TidyOnlineForGame) arranges again.
    private VBoxContainer _fields = null!;
    private Control _modes = null!, _nameField = null!;
    private HFlowContainer _actions = null!;
    private Label _rememberNote = null!;
    private bool _busy;
    private ulong _deadline;

    public override void _Ready()
    {
        Name="LoginScreen"; SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var ground = new ColorRect { Color = FrontendStyle.Night, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(ground); ground.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var picture = FrontendStyle.Picture("menu-backdrop"); _art = picture.Texture;
        AddChild(picture); picture.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        // The menu is read on the picture's quiet side; the wash keeps it readable on a wide window too.
        var shade = FrontendStyle.Wash([new Color(UiLook.Now.MenuShade + "e6"), new Color(UiLook.Now.MenuShade + "9c"), new Color(UiLook.Now.MenuShade + "00")], [0f, .36f, .62f],
            Vector2.Zero, Vector2.Right);
        AddChild(shade); shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        if (UiLook.Edition?.AmbienceScene is { } ambience && ResourceLoader.Exists(ambience) && GD.Load<PackedScene>(ambience) is { } ambient)
        {
            var air = ambient.Instantiate<Control>(); air.Name = "Ambience"; AddChild(air); air.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }
        switch (UiLook.Edition?.EntryMenu)
        {
            case "vcard": BuildVCardMenu(); break;
            default: BuildMenu(); break;
        }

        // Joining somebody else's server is the one entry that needs a form: it opens beside the menu when it is asked for.
        _side = FrontendStyle.Column(12); _side.Alignment = BoxContainer.AlignmentMode.End; _side.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_side);
        _online = FrontendStyle.Surface(30, featured: true); _online.Name = "OnlinePanel"; _online.Visible = false;
        _online.SizeFlagsVertical = SizeFlags.ExpandFill; _side.AddChild(_online);
        var contents=FrontendStyle.Column(12); _online.AddChild(contents);
        var title = FrontendStyle.Row(10); contents.AddChild(title);
        var caption = FrontendStyle.Heading("frontend.menu.online", 26, true); caption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.AddChild(caption);
        _closeOnline = FrontendStyle.Action(""); _closeOnline.Name = "CloseOnline"; _closeOnline.CustomMinimumSize = new Vector2(42, 42);
        FrontendStyle.StyleQuiet(_closeOnline); UiActionGlyphs.Apply(_closeOnline, UiActionGlyph.Close);
        _closeOnline.TooltipText = "common.close"; title.AddChild(_closeOnline);
        _closeOnline.Pressed += CloseOnline; BackKey.Leaves(_closeOnline);
        var scroll=FrontendStyle.Scroll("LoginFields"); contents.AddChild(scroll);
        var fields=FrontendStyle.Column(10); fields.SizeFlagsHorizontal=SizeFlags.ExpandFill; scroll.AddChild(fields); _fields=fields;
        var modes=FrontendStyle.Row(6);fields.AddChild(modes); _modes=modes;
        _guestModeButton=FrontendStyle.Action("login.mode_guest");_guestModeButton.Name="GuestMode";
        _accountModeButton=FrontendStyle.Action("login.mode_account");_accountModeButton.Name="AccountMode";
        foreach(var button in new[]{_guestModeButton,_accountModeButton}){button.ToggleMode=true;button.SizeFlagsHorizontal=SizeFlags.ExpandFill;modes.AddChild(button);}
        _guestModeButton.Pressed+=()=>SetAccountMode(false);_accountModeButton.Pressed+=()=>SetAccountMode(true);
        // Which kind of server to play on is chosen before the address is read: a decision the player
        // makes, not a socket string to remember. The default entry is this repository's own server.
        _preset = FrontendStyle.Choice("ServerPreset");
        foreach (var target in Net.ConnectTargets.All)
        {
            _preset.AddItem(Localization.UiLocalization.Text(target.DisplayKey));
            _preset.SetItemMetadata(_preset.ItemCount - 1, target.Id);
        }
        fields.AddChild(FrontendStyle.Field("login.field_preset", _preset));
        _preset.ItemSelected += index => ApplyPreset(PresetIdAt((int)index));
        _address=FrontendStyle.Input("ServerAddress",Net.ConnectTargets.TcgEngineAddress); _addressField=FrontendStyle.Field("login.field_address",_address); fields.AddChild(_addressField);
        // What the chosen server means, in one line under the address. Hidden for the targets that
        // need no explaining, so a form nobody touched is exactly the form it always was.
        _presetNote = FrontendStyle.Text("", 14, MatchStyle.Gold, true); _presetNote.Name = "ServerPresetNote";
        _presetNote.MaxLinesVisible = 3; _presetNote.Visible = false; fields.AddChild(_presetNote);
        // A typed address wins over the picker: the choice moves to "custom" instead of fighting the player.
        _address.TextChanged+=_=>{ UpdateTransport(); if (!_applyingPreset) ApplyPreset(Net.ConnectTargets.CustomId); };
        ApplyPreset(Net.ConnectTargets.Default.Id);
        _name=FrontendStyle.Input("DisplayName",Localization.UiLocalization.Text("login.name_placeholder_guest"));var nameField=FrontendStyle.Field("login.field_name",_name);fields.AddChild(nameField);_nameTitle=nameField.GetChild<Label>(0); _nameField=nameField;
        _accountFields=FrontendStyle.Column(8);fields.AddChild(_accountFields);
        _loginPassword=FrontendStyle.Input("AccountPassword",Localization.UiLocalization.Text("login.password_placeholder"),true);_loginPassword.MaxLength=1024;
        _accountFields.AddChild(FrontendStyle.Field("login.field_password",_loginPassword));
        _rememberNote=FrontendStyle.Text("login.remember_password_note",14,MatchStyle.Muted,true); _accountFields.AddChild(_rememberNote);
        _transport=FrontendStyle.Text("",14,MatchStyle.Gold,true);_transport.Name="AccountTransport";_accountFields.AddChild(_transport);
        _loginPassword.TextSubmitted+=_=>SubmitConnect();
        _remember=FrontendStyle.Toggle("RememberConnection","login.remember_guest"); fields.AddChild(_remember);
        _rememberHint=FrontendStyle.Text("login.remember_hint_guest",14,MatchStyle.Muted,true);fields.AddChild(_rememberHint);
        _registrationToggle=FrontendStyle.Action("login.create_account_toggle");_registrationToggle.Name="RegistrationToggle"; fields.AddChild(_registrationToggle);
        _registration=FrontendStyle.Column(10); _registration.Visible=false; fields.AddChild(_registration);
        _registration.AddChild(FrontendStyle.Text("login.registration_notice",14,MatchStyle.Muted,true));
        _password=FrontendStyle.Input("RegistrationPassword",Localization.UiLocalization.Text("login.registration_password_placeholder"),true); _registration.AddChild(_password);
        _register=FrontendStyle.Action("login.create_account_button");_register.Name="RegisterAccount"; _registration.AddChild(_register);
        _register.Pressed+=SubmitRegistration;
        _registrationToggle.Pressed+=ToggleRegistration;
        var actions=new HFlowContainer(); actions.AddThemeConstantOverride("h_separation", 6); contents.AddChild(actions); _actions=actions;
        _connect=FrontendStyle.Action("login.connect_guest", true); _connect.Name="ConnectServer";_connect.SizeFlagsHorizontal=SizeFlags.ExpandFill; actions.AddChild(_connect);
        UiActionGlyphs.Apply(_connect, UiActionGlyph.Online);
        _cancel=FrontendStyle.Action("login.cancel_button");_cancel.Name="CancelLogin";_cancel.Visible=false;actions.AddChild(_cancel);
        _cancel.Pressed+=()=>CancelAttempt(Localization.UiLocalization.Text("login.cancel_message"));
        _footer=FrontendStyle.Text("login.footer_guest",13,MatchStyle.Muted,true);contents.AddChild(_footer);

        // What went wrong is told below the form, and in the same place when the form is closed.
        _noticeBox = new PanelContainer { Visible = false, MouseFilter = MouseFilterEnum.Ignore }; _side.AddChild(_noticeBox);
        _notice=FrontendStyle.Text("",15,MatchStyle.Muted,true); _notice.Name="LoginNotice"; _noticeBox.AddChild(_notice);
        _notice.MaxLinesVisible=4;
        _connect.Pressed+=SubmitConnect; _address.TextSubmitted+=_=>SubmitConnect(); _name.TextSubmitted+=_=>SubmitConnect();
        Resized+=Reflow;
        _menu.MinimumSizeChanged+=()=>CallDeferred(nameof(Reflow));
        _side.MinimumSizeChanged+=()=>CallDeferred(nameof(Reflow));
        SetAccountMode(false);Reflow(); SetProcess(false);
        TidyOnlineForGame();
    }

    /// <summary>A game with its own idea of the online window arranges the controls above again (names and events stay).</summary>
    partial void TidyOnlineForGame();
    /// <summary>Called after anything that changes what the online window shows, so a game's arrangement follows.</summary>
    partial void RefreshGameOnline();
    /// <summary>Sizes the scrolling part of the window after a layout pass.</summary>
    partial void FitOnline();
    /// <summary>A game may put a refusal beside its field instead of in the notice under the window; it sets <paramref name="handled"/>.</summary>
    partial void PlaceNotice(string text, bool error, ref bool handled);
    /// <summary>Whether registration reads the password from the sign-in field (a window with one password field only).</summary>
    private bool _onePassword;

    private void ToggleRegistration()
    {
        if (_busy) return;
        var show=!_registration.Visible;SetAccountMode(true);_registration.Visible=show;_accountFields.Visible=!show;_registrationToggle.Text=show?"login.back_to_login":"login.create_account_toggle";_connect.Disabled=show;if(show)(_onePassword?_loginPassword:_password).GrabFocus();
        RefreshGameOnline();
    }
    private Control? _tagline;

    /// <summary>What a player can do from here, as pictures of where it leads; none of it needs a server.</summary>
    private void BuildMenu()
    {
        _menu = FrontendStyle.Column(12); _menu.MouseFilter = MouseFilterEnum.Ignore; AddChild(_menu);
        var mark = FrontendStyle.Text("TCGENGINE", 20, FrontendStyle.Brass);
        FrontendStyle.Inscribe(mark, 700, 7); _menu.AddChild(mark);
        var heading = FrontendStyle.Heading("login.tagline_heading", 50, true);
        heading.AddThemeConstantOverride("line_spacing", -6); _menu.AddChild(heading); _tagline = heading;
        _menu.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });

        AddGameTiles();
        // Every game gets the same tile: none of them is the other's side dish.
        _quickVCard = new MenuTile("QuickVCardMatch", "vcard/tile-quick", "frontend.menu.vcard", "frontend.menu.vcard_help", GameTileTitle)
            { CustomMinimumSize = new Vector2(0, GameTileHeight), TooltipText = "quick_vcard.help" };
        _menu.AddChild(_quickVCard);
        _quickVCard.Pressed += () => { if (Ready(_quickVCard)) QuickVCardRequested?.Invoke(); };
        AddDuelTile();
        var workshop = new MenuTile("OpenDeckWorkshop", "tile-decks", "frontend.menu.decks", "frontend.menu.decks_help", 26)
            { CustomMinimumSize = new Vector2(0, WorkshopTileHeight) };
        _menu.AddChild(workshop);
        workshop.Pressed += () => DeckBuilderRequested?.Invoke();

        var tiles = FrontendStyle.Row(12); _menu.AddChild(tiles);
        _openOnline = FrontendStyle.Tile("frontend.menu.online", UiActionGlyph.Online, OnlineHelpKey);
        _openOnline.Name = "OpenOnline"; _openOnline.ToggleMode = true; tiles.AddChild(_openOnline);
        _openOnline.Pressed += () => { if (_online.Visible) CloseOnline(); else OpenOnline(); };
        // Eine Lektion braucht keinen Raum, kein Konto und keinen Server - deshalb steht sie hier
        // im Menue und nicht hinter dem Verbinden-Formular.
        _lesson = FrontendStyle.Tile("frontend.menu.learn", UiActionGlyph.Learn, "frontend.menu.learn_help");
        _lesson.Name = "OpenLesson"; tiles.AddChild(_lesson);
        _lesson.Pressed += () => LessonRequested?.Invoke();
        // Die Alternative zum Verbinden: nicht "wohin verbinde ich mich", sondern "dann laeuft hier einer".
        _host = FrontendStyle.Tile("frontend.menu.host", UiActionGlyph.Host, "frontend.menu.host_help");
        _host.Name = "StartLocalServer"; tiles.AddChild(_host);
        _host.Pressed += () => HostRequested?.Invoke();
        var replays = FrontendStyle.Tile("frontend.menu.replays", UiActionGlyph.History, "frontend.menu.replays_help");
        replays.Name = "OpenReplays"; tiles.AddChild(replays);
        replays.Pressed += () => { if (Ready(replays)) ReplaysRequested?.Invoke(); };

        _menu.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        var settings = FrontendStyle.Row(12); _menu.AddChild(settings);
        var language = Localization.UiLocalization.LanguageChoice();
        FrontendStyle.StyleField(language);
        language.CustomMinimumSize = new Vector2(220, 42); language.TooltipText = "settings.language";
        settings.AddChild(language);
        settings.AddChild(DonateButton());
        settings.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        var quit = FrontendStyle.Action("frontend.menu.quit"); quit.Name = "QuitClient";
        FrontendStyle.StyleQuiet(quit); UiActionGlyphs.Apply(quit, UiActionGlyph.Quit);
        settings.AddChild(quit);
        quit.Pressed += () => { if (IsInsideTree() && !IsQueuedForDeletion() && quit.IsVisibleInTree()) QuitRequested?.Invoke(); };
    }

    // A retained signal of a hidden, replaced or waiting menu must not start anything.
    private bool Ready(Button entry) => !_busy && IsInsideTree() && !IsQueuedForDeletion() && IsVisibleInTree()
        && !entry.Disabled && entry.IsVisibleInTree();

    /// <summary>Opens the connection form beside the menu.</summary>
    public void OpenOnline(bool focus = true)
    {
        _openOnline.ButtonPressed = true;
        if (!_online.Visible) { _online.Visible = true; Reflow(); UiMotion.Reveal(_online); }
        if (focus && IsInsideTree()) _preset.GrabFocus();
    }

    /// <summary>Closes the form again; a running attempt keeps it open, because it is cancelled there.</summary>
    public void CloseOnline()
    {
        _openOnline.ButtonPressed = _busy;
        if (_busy || !_online.Visible) return;
        UiMotion.Stop(_online); _online.Visible = false;
        if (IsInsideTree() && _openOnline.IsVisibleInTree()) _openOnline.GrabFocus();
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!_online.Visible || _busy || !IsVisibleInTree() || !@event.IsActionPressed("ui_cancel")) return;
        CloseOnline(); GetViewport().SetInputAsHandled();
    }

    /// <summary>
    /// The connect target the picker shows. The id rides on the item itself, so a caption that is
    /// translated (and a list that is later reordered) cannot change what the choice means.
    /// </summary>
    public string SelectedServerId
    {
        get
        {
            var selected = _preset.Selected;
            if (selected < 0) return Net.ConnectTargets.CustomId;
            var metadata = _preset.GetItemMetadata(selected);
            return metadata.VariantType == Variant.Type.String ? metadata.ToString() : PresetIdAt(selected);
        }
    }

    /// <summary>
    /// Restores a screen to a saved or default destination. The remembered address always wins over a
    /// label, and an address that is not one of the offered servers simply lands on "custom" — which is
    /// honest, because the field then shows exactly what will be dialled.
    /// </summary>
    public void Configure(string address,string name,bool remember)
    { _address.Text=address; _name.Text=name; _remember.ButtonPressed=remember;ApplyPreset(Net.ConnectTargets.ForAddress(address).Id); }

    /// <summary>
    /// Shows one connect target: its address in the field, its note under the field, and its name rule.
    /// A target without an address is the custom one, which means the typed text is left alone.
    /// </summary>
    private void ApplyPreset(string id)
    {
        var target = Net.ConnectTargets.Resolve(id);
        _applyingPreset = true;
        // The official server has a name and no address a player could need; a custom one starts empty instead of with its stand-in.
        _addressField.Visible = target.Id != Net.ConnectTargets.OfficialId;
        if (target.Address is { } address) _address.Text = address;
        else if (Net.OfficialServer.IsAlias(_address.Text)) _address.Text = "";
        _applyingPreset = false;
        // The key goes in, not the translated text, so a language switch re-reads it like every other
        // caption here. No note means a hidden label: a hidden control asks a container for no room,
        // so the default target leaves the form the size it has always been.
        // Inside the Android app the bridge runs in this process, so the note must not ask for a command.
        _presetNote.Text = target.NoteKey ?? "";
        _presetNote.Visible = target.NoteKey is not null;
        _preset.Select(PresetIndex(target.Id));
        UpdateTransport();
    }

    private static string PresetIdAt(int index) =>
        index >= 0 && index < Net.ConnectTargets.All.Count ? Net.ConnectTargets.All[index].Id : Net.ConnectTargets.CustomId;

    private static int PresetIndex(string id)
    {
        for (var index = 0; index < Net.ConnectTargets.All.Count; index++)
            if (Net.ConnectTargets.All[index].Id == id) return index;
        return Net.ConnectTargets.All.Count - 1;
    }

    public void SetAccountMode(bool account)
    {
        if(_busy)return;
        if (_accountMode != account) _remember.ButtonPressed = false;
        _accountMode=account;_loginPassword.Text="";_password.Text="";_registration.Visible=false;
        _accountFields.Visible=account;_remember.Visible=!account || Net.RememberedAccountSecret.Supported;_rememberHint.Visible=true;
        if (_remember is FrontendToggle remember) remember.LabelKey=account?"login.remember_account":"login.remember_guest"; else _remember.Text=account?"login.remember_account":"login.remember_guest";
        _rememberHint.Text=account?"login.remember_hint_account":"login.remember_hint_guest";
        _guestModeButton.ButtonPressed=!account;_accountModeButton.ButtonPressed=account;
        _registrationToggle.Text="login.create_account_toggle";_connect.Disabled=false;_connect.Text=account?"login.connect_account":"login.connect_guest";
        _footer.Text=account?"login.footer_account":"login.footer_guest";
        _name.PlaceholderText=Localization.UiLocalization.Text(account?"login.account_name_placeholder":"login.name_placeholder_guest");_nameTitle.Text=account?"login.name_title_account":"login.field_name";UpdateTransport();
        RefreshGameOnline();
    }
    private void UpdateTransport()
    {
        if(_transport is null)return;
        try{Net.AccountClient.Endpoint(_address.Text,"login");_transport.Text="login.transport_tls";}
        catch(Net.AccountRequestException){_transport.Text="login.transport_requires_tls";}
        RefreshGameOnline();
    }
    private void CancelAttempt(string message)
    {
        _loginPassword.Text="";_password.Text="";CancelRequested?.Invoke();SetBusy(false);ShowNotice(message,true);_connect.GrabFocus();
    }
    private bool ValidateAddress()
    {
        if (Uri.TryCreate(_address.Text,UriKind.Absolute,out var uri) && uri.Scheme is "ws" or "wss" && uri.Host.Length>0 && uri.UserInfo.Length==0 && uri.Fragment.Length==0) return true;
        ShowNotice("login.invalid_address",true); _address.GrabFocus(); return false;
    }
    /// <summary>
    /// Refuses a display name the chosen server cannot use, before anything is dialed. A server with a
    /// guest-name rule enforces it, so a name with an umlaut or a space would cost a connect attempt to
    /// learn; this says it in the player's language in the notice that already carries the other
    /// reasons a connect was not attempted.
    /// </summary>
    private bool ValidateServerName()
    {
        if (!Net.ConnectTargets.Resolve(SelectedServerId).RequiresGuestName) return true;
        if (Net.ConnectTargets.IsUsableGuestName(_name.Text.Trim())) return true;
        var key = "";
        GuestNameNotice(ref key);
        if (key.Length == 0) return true;
        ShowNotice(key,true); _name.GrabFocus(); return false;
    }

    /// <summary>The notice key for a refused guest name; a game with such a server names its own.</summary>
    partial void GuestNameNotice(ref string key);
    private void SubmitConnect()
    {
        if (_busy || !ValidateAddress()) return;
        if(_registration.Visible){ if(_onePassword) SubmitRegistration(); return; }
        if (!ValidateServerName()) return;
        if(_accountMode)
        {
            try{Net.AccountClient.Endpoint(_address.Text,"login");}
            catch(Net.AccountRequestException ex){ShowNotice(ex.Message,true);_address.GrabFocus();return;}
            if(string.IsNullOrEmpty(_loginPassword.Text)){ShowNotice("login.password_required",true);_loginPassword.GrabFocus();return;}
            var password=_loginPassword.Text;_loginPassword.Text="";SetBusy(true,"login.busy_checking_account");AccountRequested?.Invoke(_address.Text,_name.Text,password);
        }
        else{SetBusy(true,"login.busy_connecting"); ConnectRequested?.Invoke(_address.Text,_name.Text,_remember.ButtonPressed);}
    }
    private void SubmitRegistration()
    {
        if (_busy || !ValidateAddress()) return;
        try{Net.AccountClient.Endpoint(_address.Text,"accounts");}
        catch(Net.AccountRequestException ex){ShowNotice(ex.Message,true);_address.GrabFocus();return;}
        var field=_onePassword?_loginPassword:_password;
        if (string.IsNullOrWhiteSpace(field.Text)) { ShowNotice("login.registration_password_required",true); return; }
        var password=field.Text; field.Text="";
        SetBusy(true,"login.busy_sending_registration"); RegisterRequested?.Invoke(_address.Text,_name.Text,password);
    }
    public void SetBusy(bool busy,string message="")
    {
        _busy=busy; _deadline=Time.GetTicksMsec()+12000; SetProcess(busy);
        SetGameTilesBusy(busy);
        if (_quickVCard is not null) _quickVCard.Disabled = busy;
        _connect.Disabled=busy||_registration.Visible; _register.Disabled=busy; _registrationToggle.Disabled=busy;
        _cancel.Visible=busy;_guestModeButton.Disabled=busy;_accountModeButton.Disabled=busy;_loginPassword.Editable=!busy;
        _address.Editable=!busy; _name.Editable=!busy; _password.Editable=!busy; _remember.Disabled=busy;
        // The choice is part of the destination, so it locks with the destination.
        _preset.Disabled=busy;
        _closeOnline.Disabled=busy;
        if (busy) OpenOnline(focus: false);
        _connect.Text=busy?"login.busy_generic":_accountMode?"login.connect_account":"login.connect_guest";
        RefreshGameOnline();
        if (message.Length>0) ShowNotice(message,false);
    }
    public void ShowNotice(string text,bool error)
    {
        var handled=false; PlaceNotice(text,error,ref handled);
        if (handled) { _noticeBox.Visible=false; return; }
        _notice.Text=text; _notice.AddThemeColorOverride("font_color",error?MatchStyle.Danger:MatchStyle.Text);
        FrontendStyle.SkinPill(_noticeBox, error?MatchStyle.Danger:FrontendStyle.Brass); _noticeBox.Visible=text.Length>0;
    }
    public override void _Process(double delta)
    { if (_busy && Time.GetTicksMsec()>=_deadline) CancelAttempt("login.timeout_retry"); }
    private void Reflow()
    {
        if (Size.X<=0 || Size.Y<=0) return;
        // The design height is 900; a wider window only shows more of the picture.
        var edge = Size.X >= 980 ? 72 : 20;
        var width = Mathf.Min(Size.X - edge * 2, 640);
        // On a low screen (a phone on its side) the tagline gives way, so that language and quit stay on it.
        if (_tagline is not null) _tagline.Visible = Size.Y >= 880;
        _menu.Position = new Vector2(edge, 40);
        _menu.Size = new Vector2(width, Mathf.Max(0, Size.Y - 80));
        // Beside the menu where there is room for both; over it on a narrow window.
        var side = Mathf.Min(Size.X - edge * 2, 520);
        _side.Position = new Vector2(Size.X - edge - side, 40);
        _side.Size = new Vector2(side, Mathf.Max(0, Size.Y - 80));
        FitOnline();
    }
    public override void _ExitTree()
    {
        _password.Text="";_loginPassword.Text="";
    }
}
