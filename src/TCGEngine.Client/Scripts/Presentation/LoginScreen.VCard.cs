// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client;

namespace TCGEngine.Client.Presentation;

/// <summary>The entry menu when the application is the VCard edition (<see cref="UiLook.VCardOnly"/>): one game, every way into it.</summary>
/// <remarks>The controls keep the names, events and guards of the shared menu; only what they show is this edition's.</remarks>
public partial class LoginScreen
{
    /// <summary>The player asked for the device options (visuals, sound, display) outside a match.</summary>
    public event Action? OptionsRequested;

    /// <summary>The player asked for the window about the card pictures: how far they are, and the switch.</summary>
    public event Action? PictureLoadingRequested;

    private void BuildVCardMenu()
    {
        _menu = FrontendStyle.Column(12); _menu.MouseFilter = MouseFilterEnum.Ignore; AddChild(_menu);
        var plate = new TextureRect
        {
            Name = "NamePlate", Texture = FrontendStyle.EditionArt("name-plate"), CustomMinimumSize = new Vector2(0, 118),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspect,
            MouseFilter = MouseFilterEnum.Ignore, AccessibilityName = "TCGE VCard",
        };
        _menu.AddChild(plate);
        _menu.AddChild(Spring());
        _quickVCard = Picture("QuickVCardMatch", "vcard/tile-quick", "quick_vcard.title", "frontend.menu.vcard_help", 36, 168);
        _quickVCard.TooltipText = "quick_vcard.help"; _menu.AddChild(_quickVCard);
        _quickVCard.Pressed += () => { if (Ready(_quickVCard)) QuickVCardRequested?.Invoke(); };
        var build = FrontendStyle.Row(12); _menu.AddChild(build);
        _lesson = Picture("OpenLesson", "vcard/tile-lesson-1", "frontend.menu.learn", "", 24, 128);
        _lesson.TooltipText = "frontend.menu.learn_help"; build.AddChild(_lesson);
        _lesson.Pressed += () => LessonRequested?.Invoke();
        var workshop = Picture("OpenDeckWorkshop", "vcard/tile-decks", "frontend.menu.decks", "", 24, 128);
        workshop.TooltipText = "frontend.menu.decks_help"; build.AddChild(workshop);
        workshop.Pressed += () => DeckBuilderRequested?.Invoke();
        var others = FrontendStyle.Row(12); _menu.AddChild(others);
        _openOnline = Picture("OpenOnline", "vcard/tile-online", "frontend.menu.online", "", 24, 128);
        _openOnline.TooltipText = OnlineHelpKey; _openOnline.ToggleMode = true; others.AddChild(_openOnline);
        _openOnline.Pressed += () => { if (_online.Visible) CloseOnline(); else OpenOnline(); };
        var replays = Picture("OpenReplays", "vcard/tile-replays", "frontend.menu.replays", "", 24, 128);
        replays.TooltipText = "frontend.menu.replays_help"; others.AddChild(replays);
        replays.Pressed += () => { if (Ready(replays)) ReplaysRequested?.Invoke(); };
        _menu.AddChild(Spring());
        var settings = FrontendStyle.Row(12); _menu.AddChild(settings);
        var language = Localization.UiLocalization.LanguageChoice();
        FrontendStyle.StyleField(language);
        language.CustomMinimumSize = new Vector2(200, 42); language.TooltipText = "settings.language";
        settings.AddChild(language);
        _host = Quiet("StartLocalServer", "frontend.menu.host", UiActionGlyph.Host); settings.AddChild(_host);
        _host.TooltipText = "frontend.menu.host_help";
        _host.Pressed += () => HostRequested?.Invoke();
        var options = Quiet("OpenOptions", "frontend.menu.options", UiActionGlyph.Menu); settings.AddChild(options);
        options.TooltipText = "frontend.menu.options_help";
        options.Pressed += () => { if (IsInsideTree() && !IsQueuedForDeletion() && options.IsVisibleInTree()) OptionsRequested?.Invoke(); };
        // Two short rows: one row of all of them is wider than the menu and would pull the pictures above along with it.
        settings = FrontendStyle.Row(12); _menu.AddChild(settings);
        var donate = DonateButton(); FrontendStyle.OnPicture(donate); settings.AddChild(donate);
        // In the row's free middle, not in a row of its own: on a phone that one pushed the last row off the screen.
        var middle = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore }; settings.AddChild(middle);
        if (VCardPictureFeed.Allowed)
        {
            var progress = new PictureProgressLine(); middle.AddChild(progress);
            progress.Pressed += () => { if (Ready(progress)) PictureLoadingRequested?.Invoke(); };
        }
        // Which release this is: a report about a fault needs it. The full client names no version and shows none.
        var release = ProjectSettings.GetSetting("application/config/version", "").AsString();
        if (release.Length > 0)
        {
            var version = FrontendStyle.Text(release, 14, MatchStyle.Muted); version.Name = "Version";
            version.AutoTranslateMode = AutoTranslateModeEnum.Disabled; version.VerticalAlignment = VerticalAlignment.Center;
            FrontendStyle.OnPicture(version, framed: false);
            settings.AddChild(version);
        }
        var quit = Quiet("QuitClient", "frontend.menu.quit", UiActionGlyph.Quit); settings.AddChild(quit);
        quit.Pressed += () => { if (IsInsideTree() && !IsQueuedForDeletion() && quit.IsVisibleInTree()) QuitRequested?.Invoke(); };
    }

    // ------------------------------------------------------------------ the online window of this edition

    private enum OnlineState { Guest, SignIn, Create }

    private OnlineState State => _registration.Visible ? OnlineState.Create : _accountMode ? OnlineState.SignIn : OnlineState.Guest;

    private bool _tidyOnline, _serverOpened;
    private string? _serverIssue;
    private Label _nameError = null!, _passwordError = null!, _serverError = null!, _accountHelp = null!, _createHint = null!;
    private Button _openAccount = null!, _backToGuest = null!, _backToSignIn = null!, _serverToggle = null!;
    private VBoxContainer _serverFold = null!;
    private Control _separator = null!;
    private int _fitted = -1;

    /// <summary>
    /// A player who only wants to play types a name and presses one button; an account is a second way beside it with one
    /// main button per state, and the server is folded away where the build names one.
    /// </summary>
    partial void TidyOnlineForGame()
    {
        if (!UiLook.VCardOnly) return;
        _tidyOnline = true; _onePassword = true;
        _modes.Visible = false; _footer.Visible = false; _registrationToggle.Text = "login.create_account_toggle";
        // The way out is named by where it leads.
        _closeOnline.Text = "connect.return.leave"; _closeOnline.TooltipText = ""; _closeOnline.CustomMinimumSize = new Vector2(0, 42);
        UiActionGlyphs.Apply(_closeOnline, UiActionGlyph.Back);

        _nameError = ErrorLine("NameError"); _passwordError = ErrorLine("PasswordError"); _serverError = ErrorLine("ServerError");
        _fields.AddChild(_nameError); _fields.MoveChild(_nameError, _nameField.GetIndex() + 1);
        _accountFields.AddChild(_passwordError); _accountFields.MoveChild(_passwordError, 1);
        _transport.Visible = false;
        _createHint = FrontendStyle.Text("login.play.create_hint", 13, MatchStyle.Muted, true); _createHint.Name = "CreateAccountHint";
        _accountFields.AddChild(_createHint); _accountFields.MoveChild(_createHint, 1);
        _name.TextChanged += _ => { _nameError.Visible = false; };
        _loginPassword.TextChanged += _ => { _passwordError.Visible = false; };

        // One password field serves sign-in and creation; the registration part keeps only its button, as a main button.
        foreach (var node in new Control[] { _password }.Concat(_registration.GetChildren().OfType<Label>())) node.Visible = false;
        var create = FrontendStyle.Action("login.create_account_button", true); create.Name = "RegisterAccount";
        UiActionGlyphs.Apply(create, UiActionGlyph.Online);
        _registration.RemoveChild(_register); _register.QueueFree(); _register = create; _registration.AddChild(create);
        create.Pressed += SubmitRegistration;

        _separator = new HSeparator(); _fields.AddChild(_separator);
        _openAccount = Link("OpenAccount", "login.play.account_open"); _openAccount.Pressed += () => { if (!_busy) SetAccountMode(true); };
        _accountHelp = FrontendStyle.Text("login.play.account_help", 14, MatchStyle.Muted, true); _accountHelp.Name = "AccountHelp";
        _backToGuest = Link("BackToGuest", "login.play.back_to_guest"); _backToGuest.Pressed += () => { if (!_busy) SetAccountMode(false); };
        BackKey.Leaves(_backToGuest, BackKey.Workshop);
        _backToSignIn = Link("BackToSignIn", "login.play.have_account"); _backToSignIn.Pressed += () => { if (!_busy && _registration.Visible) ToggleRegistration(); };
        BackKey.Leaves(_backToSignIn, BackKey.Dialog);
        FrontendStyle.StyleQuiet(_registrationToggle);
        foreach (var node in new Control[] { _accountHelp, _openAccount, _registrationToggle, _backToSignIn, _backToGuest }) { node.GetParent()?.RemoveChild(node); _fields.AddChild(node); }

        // The server: folded away where the build names one; without one its address is what matters and stays in sight.
        _serverFold = FrontendStyle.Column(10); _serverFold.Name = "ServerFold";
        foreach (var node in new Control[] { (Control)_preset.GetParent(), _addressField, _presetNote, _serverError, _remember, _rememberHint })
        { node.GetParent()?.RemoveChild(node); _serverFold.AddChild(node); }
        _serverToggle = Link("ServerToggle", "login.server.show"); _serverToggle.Pressed += () => { _serverOpened = !_serverOpened; RefreshGameOnline(); };
        _fields.AddChild(_serverToggle); _fields.AddChild(_serverFold);
        if (Net.OfficialServer.Current is null)
        {
            // Beside the name, above the button: the address is part of what is typed.
            _fields.MoveChild(_serverFold, _nameField.GetIndex() + 2);
            _serverToggle.Visible = false;
        }
        _actions.GetParent().RemoveChild(_actions); _fields.AddChild(_actions);
        _fields.MoveChild(_actions, _registration.GetIndex() + 1);
        // The panel is as tall as what it holds, so that nothing but the way out stands in an empty frame.
        _online.SizeFlagsVertical = SizeFlags.ShrinkBegin; _side.Alignment = BoxContainer.AlignmentMode.Begin;
        _fields.MinimumSizeChanged += () => CallDeferred(nameof(Reflow));
        RefreshGameOnline();
    }

    private Label ErrorLine(string name)
    {
        var label = FrontendStyle.Text("", 14, MatchStyle.Danger, true); label.Name = name; label.Visible = false;
        return label;
    }

    private static Button Link(string name, string text)
    {
        var button = FrontendStyle.Action(text); button.Name = name; FrontendStyle.StyleQuiet(button);
        return button;
    }

    partial void RefreshGameOnline()
    {
        if (!_tidyOnline) return;
        var state = State; var official = Net.OfficialServer.Current is not null;
        _nameTitle.Text = state == OnlineState.Guest ? "login.play.name_label" : "login.name_title_account";
        _accountFields.Visible = state != OnlineState.Guest;
        _createHint.Visible = state == OnlineState.Create; _transport.Visible = false;
        // Where "stay signed in" does not exist, it is not offered, and nothing speaks of the Windows account there.
        var stays = Net.RememberedAccountSecret.Supported;
        _rememberNote.Visible = stays;
        _remember.Visible = state == OnlineState.Guest || stays; _rememberHint.Visible = state == OnlineState.Guest || stays;
        var home = state == OnlineState.Guest ? (Node)_serverFold : _fields;
        if (_remember.GetParent() != home)
        {
            _remember.GetParent().RemoveChild(_remember); _rememberHint.GetParent().RemoveChild(_rememberHint);
            home.AddChild(_remember); home.AddChild(_rememberHint);
            if (home == _fields) { var at = _accountFields.GetIndex() + 1; _fields.MoveChild(_remember, at); _fields.MoveChild(_rememberHint, at + 1); }
        }
        _connect.Visible = state != OnlineState.Create;
        if (!_busy) _connect.Text = state == OnlineState.Guest ? "login.play.guest_button" : "login.connect_account";
        _registration.Visible = state == OnlineState.Create; _actions.Visible = state != OnlineState.Create || _busy;
        _separator.Visible = true;
        _openAccount.Visible = state == OnlineState.Guest; _accountHelp.Visible = state != OnlineState.SignIn;
        _registrationToggle.Visible = state == OnlineState.SignIn; _backToGuest.Visible = state == OnlineState.SignIn; _backToSignIn.Visible = state == OnlineState.Create;
        foreach (var button in new[] { _openAccount, _backToGuest, _backToSignIn, _serverToggle, _registrationToggle }) button.Disabled = _busy;

        // An encrypted line is a rule of accounts, not of guests: said beside the server, where it is put right.
        var untrusted = state != OnlineState.Guest && _transport.Text == "login.transport_requires_tls";
        var issue = _serverIssue ?? (untrusted ? "login.transport_requires_tls" : "");
        _serverError.Text = issue; _serverError.Visible = issue.Length > 0;
        var shown = !official || _serverOpened || SelectedServerId != Net.ConnectTargets.OfficialId || issue.Length > 0;
        _serverFold.Visible = shown; _serverToggle.Text = shown && official ? "login.server.hide" : "login.server.show";
        _fitted = -1; CallDeferred(nameof(Reflow));
    }

    partial void PlaceNotice(string text, bool error, ref bool handled)
    {
        if (!_tidyOnline) return;
        _nameError.Visible = _passwordError.Visible = false; _serverIssue = null;
        if (error && text.Length > 0)
        {
            var field = LoginIssue.FieldOf(text); var plain = LoginIssue.Plain(text);
            switch (field)
            {
                case LoginIssueField.Name: _nameError.Text = plain; _nameError.Visible = handled = true; break;
                case LoginIssueField.Password: _passwordError.Text = plain; _passwordError.Visible = handled = _accountFields.Visible; break;
                case LoginIssueField.Server: _serverIssue = plain; handled = true; break;
            }
        }
        RefreshGameOnline();
    }

    /// <summary>The scroll area is as tall as its content, up to what the window leaves it.</summary>
    partial void FitOnline()
    {
        if (!_tidyOnline) return;
        var scroll = (ScrollContainer)_fields.GetParent();
        var limit = Mathf.Max(160, (int)Size.Y - 80 - 150);
        var wanted = Mathf.Min((int)_fields.GetCombinedMinimumSize().Y + 4, limit);
        if (wanted == _fitted) return;
        _fitted = wanted; scroll.CustomMinimumSize = new Vector2(0, wanted);
    }

    private static Control Spring() => new() { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };

    private static MenuTile Picture(string name, string picture, string title, string detail, int size, int height) =>
        new(name, picture, title, detail, size) { CustomMinimumSize = new Vector2(0, height) };

    private static Button Quiet(string name, string text, UiActionGlyph glyph)
    {
        var button = FrontendStyle.Action(text); button.Name = name;
        FrontendStyle.StyleQuiet(button); FrontendStyle.OnPicture(button); UiActionGlyphs.Apply(button, glyph);
        return button;
    }
}
