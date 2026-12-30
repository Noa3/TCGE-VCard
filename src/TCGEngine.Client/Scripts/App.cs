// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;




using Godot;




using TCGEngine.Client.Model;




using TCGEngine.Core;




using TCGEngine.Client.Net;




using TCGEngine.Client.Ui;




using TCGEngine.Client.Presentation;




using TCGEngine.Bots;
using TCGEngine.Games.VCard;








using TCGEngine.Server;









namespace TCGEngine.Client;









/// <summary>




/// A connection state change, carried through the same queue as the messages.




/// </summary>




/// <remarks>




/// It is not a <c>ServerMessage</c> because the server did not send it - but it has to reach the




/// main thread by the same path, and inventing a second queue for it is how the two get out of




/// order: "disconnected" processed after "your room was destroyed".




/// </remarks>




public sealed record StateNote(Net.ConnectionState State);




public sealed record ConnectionEnvelope(long Generation, object Payload);









/// <summary>




/// The client: connection, lobby list, room, and table, in one controller.




/// </summary>




/// <remarks>




/// <para>




/// <b>One screen, three states.</b> The state is derived from the model, not stored beside it:




/// not connected shows the address bar, connected and not in a room shows the lobby, in a room




/// without a game shows the room, and with a game shows the table. A separate "current screen"




/// field would be a second source of truth that can disagree with the server's, and it always




/// eventually does.




/// </para>




/// <para>




/// <b>Why the UI is built in code.</b> A .tscn for a screen this size is a second description of




/// the same structure in a format that is hard to diff and easy to merge badly. Code keeps the




/// layout next to the logic that fills it. The cost is that a designer cannot open the client in




/// the editor and drag things, and that cost is real - this is the right trade for a client whose




/// screens are still changing, and the wrong one once they stop.




/// </para>




/// </remarks>




public partial class App : Control




{




    private readonly ClientModel _model = new();




    // object, not ServerMessage: the queue also carries StateNote, which the server did not




    // send. A queue that only holds server messages would need a second one, and two queues




    // drain in an order nobody chose - "disconnected" landing after "your room is gone".




    private readonly ConcurrentQueue<object> _inbox = new();









    private ServerConnection? _connection;




    private long _connectionGeneration;




    private bool _connecting, _closing;




    private string _adresse = ConnectTargets.Default.Address!;




    private string _name = "";









    // Rebuilt when the model changes, not every frame. A UI that rebuilds per frame is a UI that




    // spends its budget on allocation and flickers while the user clicks.




    private Control _screen = null!;
    private ScreenTransition _transition = null!;
    private LoadingCurtain _curtain = null!;
    /// <summary>0: no table is being opened; 1: the curtain is up and the table's scene loads; 2: it is loaded, the next ShowTable builds.</summary>
    private int _tableState;




    private MatchScreen? _matchScreen;




    /// <summary>The server running in this process, or null when there is none.</summary>
    private HostedServer? _server;

    /// <summary>
    /// Whether the server has already been told to stop.
    /// </summary>
    /// <remarks>
    /// A flag rather than a null check, because "there is no server" and "the server is on its
    /// way out" are different states and the second one must not start a second server.
    /// </remarks>
    private bool _serverGestoppt;




    private VBoxContainer _log = null!;









    public override void _Ready()




    {
        ClientEdition.ApplyAtStart();




        Callable.From(CheckAndroidDeckFolderAtStart).CallDeferred();
        StartVCardPictures();
        SetAnchorsPreset(LayoutPreset.FullRect);




        GetTree().AutoAcceptQuit = false; GetTree().QuitOnGoBack = false;




        GetTree().Root.CloseRequested += OnClientCloseRequested;




        ClientPreferences.Load().ApplyDevice(includeWindow: !IsVisualCheck);
        DeviceUi.ScaleMenus(GetTree().Root);
        TouchLists.Attach(GetTree());
        Localization.UiLocalization.Initialize(ClientEdition.CommandLineLanguage ?? ClientPreferences.Load().Language);







        // Die Lektionen werden hier angemeldet, und nicht beim Spiel oder bei der Lobby. Der



        // Katalog ist eine Liste dessen, was ein Spiel anbietet, und ein Client, der nicht weiss



        // welches Spiel er laedt, kann sie nicht fuellen - aber er kann sie abfragen. Ohne diese



        // Zeile ist der Lektions-Knopf eine leere Liste, und eine leere Liste sieht aus wie ein



        // absichtliches "diese Lektion gibt es noch nicht".



        //



        // Einmal beim Start, und nicht bei jedem Aufruf von ShowLesson: das Register ist ein



        // ConcurrentDictionary, aber die Lehren selbst sind zustandsbehaftet und sollen nicht bei



        // jedem Bildschirmwechsel neu gebaut werden.







                BuildChrome();




                ShowConnect();









        // The only place the socket thread touches: it enqueues. Everything else is main thread.




        _ = PumpAsync();




    }









    // ------------------------------------------------------------------ chrome









    private void BuildChrome()




    {




        var background = new ColorRect { Color = new Color(UiLook.Now.Backdrop), MouseFilter = MouseFilterEnum.Ignore };




        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); AddChild(background);




        var root = new VBoxContainer(); root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);




        root.AddThemeConstantOverride("separation", 0); AddChild(root);




        var header = FrontendStyle.Panel(14); header.Name = "WindowTitleState"; header.Visible = false; root.AddChild(header);
        var row = FrontendStyle.Row(22); header.AddChild(row);




        // Status and notices are displayed in the native window title instead of a second HUD.
        _status = FrontendStyle.Text("Offline",15,MatchStyle.Muted); _status.SizeFlagsHorizontal = SizeFlags.ExpandFill;




        _status.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; row.AddChild(_status);




        _log = FrontendStyle.Column(0); _log.CustomMinimumSize = new Vector2(320,0); row.AddChild(_log);




        _screen = new Control { SizeFlagsVertical = SizeFlags.ExpandFill }; root.AddChild(_screen);
        _transition = new ScreenTransition { Shown = () => _screen.GetChildCount() > 0 ? _screen.GetChild(0).GetType() : null }; AddChild(_transition);
        _curtain = GD.Load<PackedScene>("res://Scenes/Frontend/LoadingCurtain.tscn").Instantiate<LoadingCurtain>(); AddChild(_curtain);
        if (PipelineLog.Wanted) AddChild(new PipelineLog { Name = "PipelineLog" });
        // Quietly, some seconds after the menu is up: the first lesson then finds catalogue and table scene loaded. Never in a scripted run.
        if (UiLook.VCardOnly && !IsVisualCheck) GetTree().CreateTimer(6).Timeout += () => VCardLessonScreen.Warm(this);
        if (UiLook.VCardOnly && !IsVisualCheck) AddChild(new VCardMenuMusic { Name = "MenuMusic" });
        _curtain.Failed += reason => { _status.Text = Localization.UiLocalization.Text("curtain.failed", reason); _status.AddThemeColorOverride("font_color", MatchStyle.Danger); };




    }









    private Label _status = null!;









    private static StyleBoxFlat Box(Color farbe, int radius = 6, int border = 0) => new()




    {




        BgColor = farbe,




        CornerRadiusTopLeft = radius,




        CornerRadiusTopRight = radius,




        CornerRadiusBottomLeft = radius,




        CornerRadiusBottomRight = radius,




        BorderWidthBottom = border,




        ContentMarginLeft = 12,




        ContentMarginRight = 12,




        ContentMarginTop = 8,




        ContentMarginBottom = 8,




    };









    // ------------------------------------------------------------------ screens









    /// <summary>A saved connection is taken up by itself once, when the program starts: the menu after a lesson or a match stays a menu.</summary>
    private bool _autoConnectTried;

    private void ShowConnect(bool allowAutoConnect = true)




    {




        allowAutoConnect &= !_autoConnectTried; _autoConnectTried = true;
        CancelEntryAttempt();Clear();




        var saved = IsVisualCheck ? new GespeicherteAnmeldung() : GespeicherteAnmeldung.Laden();




        var login = new LoginScreen(); _loginScreen = login; _screen.AddChild(login);
        Callable.From(StartPlayCheckIfAsked).CallDeferred();




        login.Configure(EntryAddress(saved), EntryName(saved), saved.AutoVerbinden);




        login.ConnectRequested += (address,name,remember) => _ = VerbindenAsync(address,name,remember);




        login.RegisterRequested += (address,name,password) => _ = AccountFromScreenAsync(login,address,name,password,register:true);




        login.AccountRequested += (address,name,password) => _ = AccountFromScreenAsync(login,address,name,password);




        login.CancelRequested += CancelEntryAttempt;



        login.LessonRequested += ShowTutorialPicker;
        login.HostRequested += ShowHostServer;
        login.QuickVCardRequested += ShowQuickVCardSetup;
        login.OptionsRequested += OpenMainMenuOptions;
        login.PictureLoadingRequested += OpenPictureLoading;
        login.DeckBuilderRequested += () => _ = _curtain.RunSync("curtain.workshop", ShowDeckBuilder);
        login.ReplaysRequested += () => _ = _curtain.RunSync("curtain.replays", ShowReplayBrowser);
        login.QuitRequested += OnClientCloseRequested;



        login.SetAccountMode(_preferAccountEntry || saved.Account);
        if (_preferAccountEntry) login.OpenOnline(focus: false);
        login.Configure(EntryAddress(saved), EntryName(saved), saved.AutoVerbinden);
        if (allowAutoConnect && saved.Account && saved.AutoVerbinden && !IsVisualCheck)
            _ = AutoAccountAsync(login, saved);




        _status.Text = Localization.UiLocalization.Text("status.offline"); _status.AddThemeColorOverride("font_color",MatchStyle.Muted);




        if (allowAutoConnect && !saved.Account && !_preferAccountEntry && saved.AutoVerbinden && saved.Name.Length > 0)




        { login.SetBusy(true,"login.busy_connecting"); _ = VerbindenAsync(saved.Adresse,saved.Name,true); }




    }









    /// <summary>



    /// The lesson picker: which lesson, and the way out.



    /// </summary>



    /// <remarks>



    /// <para>



    /// <b>Offline on purpose.</b> A lesson is a MatchEngine and two bots inside the client. It



    /// sends nothing, waits for nothing and needs an account for nothing, so a player who has



    /// never started a server can still learn the game. That is what the button on the login



    /// screen promises and this is what keeps the promise.



    /// </para>



    /// <para>



    /// <b>Its own screen, because there will be more than one lesson.</b> One lesson behind one



    /// button is not a teaching system. Rebuilding this screen for every lesson is the change



    /// that makes an archetype exercise a list entry rather than a new code path - and the



    /// catalogue it reads knows nothing about another game, so adding a lesson in another game module



    /// shows up here without a change here.



    /// </para>



    /// </remarks>



    private void ShowTutorialPicker()



    {



        CancelEntryAttempt();



        Clear();







        // A screen of its own in the menu's look: the lessons are a destination, not a debug list.
        var auswahl = new Control { Name = "TutorialPicker" };
        _screen.AddChild(auswahl); auswahl.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        FrontendStyle.AddBackdrop(auswahl);
        var mitte = new CenterContainer(); auswahl.AddChild(mitte); mitte.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var karte = FrontendStyle.Column(16); karte.CustomMinimumSize = new Vector2(Mathf.Min(1180, GetViewportRect().Size.X - 64), 0);
        mitte.AddChild(karte);
        karte.AddChild(FrontendStyle.Heading("frontend.lessons.title", 46, true));
        karte.AddChild(FrontendStyle.Text("frontend.lessons.intro", 18, new Color(UiLook.Now.Detail), true));
        var bilder = new GridContainer { Columns = 2 }; karte.AddChild(bilder);
        foreach (var abstand in new[] { "h_separation", "v_separation" }) bilder.AddThemeConstantOverride(abstand, 18);
        // A lesson played by the learner on the real table is not a TutorialCatalogue entry
        // (those are watched bot games over another game's pool); it has an entry of its own.
        var progress = VCardLessonProgress.Open(IsVisualCheck);
        // Alone on the page the three lessons stand side by side: a second row would push the way back off a phone.
        const bool sideBySide = true; bilder.Columns = VCardLessons.All.Count;
        foreach (var vcardLesson in VCardLessons.All)
        {
            var key = VCardLessonKey(vcardLesson);
            var vcard = new MenuTile(vcardLesson.Number == 1 ? "OpenVCardLesson" : "OpenVCardLesson" + vcardLesson.Number,
                "vcard/tile-lesson-" + vcardLesson.Number, key + ".title", key + ".summary", sideBySide ? 26 : 32)
                { CustomMinimumSize = new Vector2(0, sideBySide ? 340 : 300), WordsBelow = sideBySide };
            vcard.SetMark(() => Localization.UiLocalization.Text("lesson.vcard.minutes", vcardLesson.Minutes), progress.IsDone(vcardLesson.Id));
            bilder.AddChild(vcard);
            var lessonId = vcardLesson.Id;
            vcard.Pressed += () => ShowVCardLesson(lessonId);
        }
        var zurueck = FrontendStyle.Action("frontend.back");
        zurueck.Name = "TutorialBack";
        UiActionGlyphs.Apply(zurueck, UiActionGlyph.Back);
        zurueck.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        karte.AddChild(zurueck);
        zurueck.Pressed += () => ShowConnect(); BackKey.Leaves(zurueck);
        _status.Text = Localization.UiLocalization.Text("frontend.lessons.status_picker");



        _status.AddThemeColorOverride("font_color", MatchStyle.Mint);



    }








    /// <summary>
    /// The VCard lesson: the learner plays the first round of a real match against the VCard bot, offline, with
    /// the tutorial's veil over the table (<see cref="VCardLessonScreen"/>).
    /// </summary>
    private void ShowVCardLesson(string lessonId = "first-show") =>
        _ = _curtain.Run("curtain.lesson", async progress =>
        {
            await VCardLessonScreen.PrepareAsync(this, progress);
            ShowVCardLessonNow(lessonId);
        });

    /// <summary>The catalogue key of a lesson's words. Written out: an exported edition keeps the texts whose keys its code names.</summary>
    private static string VCardLessonKey(VCardLesson lesson) => lesson.Number switch
    {
        1 => "lesson.vcard",
        2 => "lesson.vcard2",
        _ => "lesson.vcard3",
    };

    private void ShowVCardLessonNow(string lessonId)
    {
        CancelEntryAttempt();
        Clear(UiPalette.VCard);
        var lesson = VCardLessons.ById(lessonId) ?? VCardLessons.First;
        var screen = new VCardLessonScreen
        {
            Lesson = lesson,
            Progress = VCardLessonProgress.Open(IsVisualCheck),
            // Pictures come the way a room's do: a button that opens the download dialog, which shows the plan and
            // waits for the player's consent. A scripted run never offers it.
            OfferPictures = !IsVisualCheck && !VCardPictureFeed.Enabled,
            KeepClear = PictureDock,
        };
        _screen.AddChild(screen);
        PromoteLessonPictures(lesson.LearnerDeck.Concat(lesson.SparringDeck));
        // Back to the picker, as the other lessons do.
        screen.Finished += ShowTutorialPicker;
        screen.NextLessonRequested += ShowVCardLesson;
        screen.BotRequested += () => { ShowConnect(allowAutoConnect: false); ShowQuickVCardSetup(casual: true); };
        screen.PicturesRequested += OpenLessonPictures;
        _status.Text = Localization.UiLocalization.Text("frontend.lessons.status_lesson", Localization.UiLocalization.Text(VCardLessonKey(lesson) + ".title"));
        _status.AddThemeColorOverride("font_color", MatchStyle.Mint);
    }







    /// <summary>



    /// Opens the image downloader for one deck.



    /// </summary>



    /// <remarks>



    /// <para>



    /// <b>Everything here happens on this machine.</b> No message goes out, no request id is



    /// issued and no confirmation is awaited: the card list came with the deck views, and the



    /// provider, the store and the downloader are all local. A button that looked like a server



    /// round trip and was not would teach a player to wait for something that is already



    /// happening.



    /// </para>



    /// <para>



    /// <b>The dialog is the consent.</b> It names the provider, counts what is already there and



    /// what would be fetched, and does not start until the player presses the button. Fetching



    /// fifteen pictures is polite; fetching fifteen thousand because someone pressed the wrong



    /// thing is not, and the count is on the screen before it happens.



    /// </para>



    /// </remarks>



    private void ShowDeckPictures(string deckId) => OpenDeckPictures(deckId);
    /// <summary>
    /// Runs a server in this process and connects to it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The server runs here, not in a second program.</b> The client already references the
    /// server assembly for the wire types, so this costs a port and a thread rather than a binary
    /// that has to be shipped beside the client and a path the player has to be told about. The
    /// same pipeline serves both: the executable calls the same method this does.
    /// </para>
    /// <para>
    /// <b>A port the player did not choose is the one thing that can go wrong, so it is chosen
    /// and reported.</b> 8787 is the default and something may already hold it; the fallback
    /// asks the operating system for a free one and says so, because a server on a port nobody
    /// was told about is a server nobody can connect to from a second machine.
    /// </para>
    /// <para>
    /// <b>The server stops when the client does.</b> A player who closes the window is not asking
    /// for a server that outlives it, and one that did would keep the port until the process
    /// ended by accident.
    /// </para>
    /// </remarks>
    private void ShowHostServer()
    {
        if (_hostStarting || _serverGestoppt || _closing) return;
        CancelEntryAttempt();

        if (_server is not null)
        {
            Zeile(Localization.UiLocalization.Text("hosting.already_running"), MatchStyle.Muted);
            return;
        }

        PrepareHostRuntime();
        ShowHostChoices();
    }

    private async Task HostAsync(ServerOptions options, Func<Task>? initializeMatch = null)
    {
        HostedServer? started = null;
        var connectionGeneration = _connectionGeneration;
        var entryGeneration = _entryGeneration;
        var startupAccepted = false;
        try
        {
            // Catalogue import and Kestrel construction are CPU/IO work, not scene-tree work.
            // Await on the caller's Godot context before touching any controls or connections.
            // The port was probed free a moment ago, and another program - or a second client hosting at the same
            // moment - can take it before Kestrel binds. Only that race is retried, on the next free port, twice.
            for (var attempt = 0; ; attempt++)
            {
                var candidate = options;
                try
                {
                    started = await Task.Run(() => HostedServer.StartAsync(candidate));
                    break;
                }
                catch (Exception ex) when (attempt < 2 && LostPortRace(ex))
                {
                    options = candidate with { Port = FreierPort(candidate.Port + 1) };
                }
            }
            if (_closing || !IsInsideTree() || connectionGeneration != _connectionGeneration || entryGeneration != _entryGeneration)
            {
                await started.StopAsync();
                return;
            }
            _server = started;
            startupAccepted = true;
            _serverGestoppt = false;

            Zeile(
                Localization.UiLocalization.Text("hosting.status.started", _server.Port, options.ReplayDirectory),
                MatchStyle.Mint);

            SetHostProgress("hosting.progress.connecting");
            if (initializeMatch is null)
                await VerbindenAsync($"ws://127.0.0.1:{_server.Port}/ws", OwnServerName(), merken: null);
            else
                await ConnectAsync($"ws://127.0.0.1:{_server.Port}/ws",
                    ClientEdition.DefaultPlayerName + " " + NewId()[..4], ephemeral: true);
            if (!await WaitForHostedSessionAsync())
            {
                if (ReferenceEquals(_server, started)) _server = null;
                await started.StopAsync();
                return;
            }
            if (initializeMatch is not null)
            {
                SetHostProgress("hosting.progress.match");
                await initializeMatch();
            }
            else
            {
                HideHostProgress();
                if (!_closing && IsInsideTree()) ShowHostAddress(options);
            }
        }
        catch (Exception ex)
        {
            if (started is not null)
            {
                if (ReferenceEquals(_server, started)) _server = null;
                await started.StopAsync();
            }
            if (_closing || !IsInsideTree() || (!startupAccepted
                && (connectionGeneration != _connectionGeneration || entryGeneration != _entryGeneration))) return;
            HideHostProgress();
            GD.PushWarning($"The local server or its match did not start: {ex}"); // the notice names no cause; the log does
            Zeile(Localization.UiLocalization.Text("hosting.status.error", ex.Message), MatchStyle.Danger);
            _status.Text = Localization.UiLocalization.Text("hosting.status.failed");
            if (initializeMatch is not null)
            {
                ++_connectionGeneration; _connection?.Dispose(); _model.Disconnected();
            }
            ShowConnect(allowAutoConnect: initializeMatch is null);
            _loginScreen?.ShowNotice(Localization.UiLocalization.Text(initializeMatch is null ? "hosting.status.failed"
                : _quickStartFailureKey ?? "hosting.status.failed"), true);
        }
        finally { _hostStarting = false; HideHostProgress(); }
    }

    /// <summary>Whether a start failed only because its port was taken between the probe and Kestrel's bind.</summary>
    private static bool LostPortRace(Exception failure)
    {
        for (var cause = failure; cause is not null; cause = cause.InnerException)
            if (cause is SocketException { SocketErrorCode: SocketError.AddressAlreadyInUse }
                || cause.GetType().Name == "AddressInUseException")
                return true;
        return false;
    }

    /// <summary>
    /// The given port, or the next free one above it.
    /// </summary>
    /// <remarks>
    /// <b>Trying and reporting, not checking and hoping.</b> A check followed by a bind is a race
    /// that nothing else can win, and the loser is the player who gets an address-in-use error
    /// with no idea which port to use instead.
    /// </remarks>
    private static int FreierPort(int wunsch)
    {
        for (var port = wunsch; port < wunsch + 64; port++)
        {
            try
            {
                var luehrer = new TcpListener(IPAddress.Loopback, port);
                luehrer.Start();
                luehrer.Stop();
                return port;
            }
            catch (SocketException)
            {
                // Belegt. Der naechste.
            }
        }

        return wunsch;
    }

    /// <summary>
    /// Where a server started from this window writes its replays.
    /// </summary>
    /// <remarks>
    /// Under the user's local application data, beside where the client keeps its card images, and
    /// nowhere the executable can be cleaned away. A folder next to the binary is deleted by
    /// anybody who tidies a directory, and cannot be written under Program Files.
    /// </remarks>
    private static string ReplayVerzeichnis() =>
        Path.Combine(
            System.Environment.GetFolderPath(
                System.Environment.SpecialFolder.LocalApplicationData),
            ClientEdition.DataFolderName,
            "replays");

    /// <summary>Stops the server started here, if there is one.</summary>
    private async Task ServerStoppenAsync()
    {
        if (_server is not { } server)
            return;

        _server = null;
        _serverGestoppt = true;

        try
        {
            await server.StopAsync();
            if (!_closing && IsInstanceValid(this) && IsInsideTree()) Zeile(Localization.UiLocalization.Text("hosting.status.stopped"), MatchStyle.Muted);
        }
        catch (Exception ex)
        {
            if (!_closing && IsInstanceValid(this) && IsInsideTree()) Zeile(Localization.UiLocalization.Text("hosting.status.stop_error", ex.Message), MatchStyle.Danger);
            else GD.PushWarning("Owned server shutdown failed: " + ex.GetType().Name);
        }
        finally { _serverGestoppt = false; }
    }

    private void ShowLobby()




    {




        Clear();




        _lobbyScreen = new LobbyScreen { InvitationAvailable = CanInviteHostedServer }; _screen.AddChild(_lobbyScreen);




        _lobbyScreen.CommandRequested += command => _ = SendLobbyCommandAsync(command);
        _lobbyScreen.WhisperRequested += name => _chatPanel?.WhisperTo(name);
        _lobbyScreen.LobbyUsersRequested += () => _ = RequestLobbyUsers();




        _lobbyScreen.SignOutRequested += SignOutFromLobby;
        _lobbyScreen.MainMenuRequested += LeaveLobbyForMenu;
        _lobbyScreen.ReplaysRequested += () => _ = _curtain.RunSync("curtain.replays", ShowReplayBrowser);
        _lobbyScreen.DeckBuilderRequested += () => _ = _curtain.RunSync("curtain.workshop", ShowDeckBuilder);
        _lobbyScreen.InviteFriendRequested += () =>
        {
            if (CanInviteHostedServer && _server is { } server)
                ShowHostAddress(new ServerOptions { Host = server.Host, Port = server.Port });
        };



        _lobbyScreen.DeckPicturesRequested += ShowDeckPictures;




        _lobbyScreen.Apply(_model);
        ShowChat(_lobbyScreen, null);
        _lobbyScreen.ApplyUsers(_model.LobbyUsers ?? new LobbyUsersMessage());
        _ = RequestLobbyUsers();




        _status.Text = Localization.UiLocalization.Text("status.lobby_label") + " · " +
            Localization.UiLocalization.Text(_model.AuthenticatedAccount is null ? "status.account_guest" : "status.account_confirmed") +
            " · " + _model.DisplayName + " · " + AdressLabel();




        _status.AddThemeColorOverride("font_color",MatchStyle.Mint);




    }









    /// <summary>




    /// Asks the room what undo is available, so the table can offer it honestly.




    /// </summary>




    /// <remarks>




    /// <b>The room answers, the client does not count.</b> The room clamps a request to the points it




    /// holds, refuses when the game is over, and refuses when the asker is not the host. A client




    /// that counted its own actions would offer a button the server then refuses — and a player




    /// learns a feature is broken by pressing it.




    /// </remarks>




    /// <summary>




    /// What the undo button says it will do, in the server's own numbers.




    /// </summary>




    /// <remarks>




    /// The action count, not the point count: a point is where the engine can actually restore, and




    /// a room may have many points and very few actions since the last one. "Undo (0 Aktionen)" is




    /// an honest button that does nothing useful; hiding it is better, and




    /// <see cref="ClientModel.UndoMoeglich"/> checks for exactly that.




    /// </remarks>




    /// <summary>
    /// What the undo button would take back, as the player reads it on the button.
    /// </summary>
    /// <remarks>
    /// <b>Public so a live check can read the label.</b> Rollback is opt-in and had therefore never
    /// been run against a real server: every demo room left it off. That is now fixable, but only
    /// if the check can see what the button says - and a label nobody can read is a label nobody
    /// has checked.
    /// </remarks>
    public string? UndoBeschreibung() => _model.Rollback switch
    {
        null => null,
        // No count to name: a point was made just now, or the server takes back turns rather than actions.
        { ActionsSincePoint: <= 0 } => Localization.UiLocalization.Text("match.undo.previous_state"),
        { ActionsSincePoint: 1 } => Localization.UiLocalization.Text("match.undo.one_action"),
        { ActionsSincePoint: var count } => Localization.UiLocalization.Text("match.undo.actions", count),
    };









    // Hier stand FrageUndoAb(): ein Rollback-Aufruf bei JEDER View, gedacht als Abfrage des
    // Knopf-Zustands. Es gab aber keine Abfrage - jede RollbackMessage spult wirklich zurueck,
    // also holte sich der Client nicht den Punktestand, sondern nahm die Partie bei jedem Board
    // einen Schritt zurueck. Gemessen: 48.116 Views, seit_punkt stand fuer immer auf 0, die
    // Partie kam nie ueber die erste Aktion hinaus. Der Zustand reist jetzt mit der View
    // (ViewMessage.Rollback), und damit braucht es den Aufruf nicht mehr.









    /// <summary>




    /// Takes the board back one point, or a named one.




    /// </summary>




    /// <remarks>




    /// <b>A named point, sent with the token the offer carried.</b> A step count is resolved when the




    /// button is pressed, and between the preview and the press the other player has had a turn — so




    /// "one step back" is a different position than the one the player agreed to. Naming the point




    /// makes the room either go there or say it cannot.




    /// </remarks>




    /// <summary>
    /// Takes the board back one point, through exactly the path the undo button uses.
    /// </summary>
    /// <remarks>
    /// Not a simulation of undo. The same method the button calls, so what is measured is the
    /// player's undo and not a lookalike that happens to agree with it.
    /// </remarks>
    public void MacheUndo() => _ = SendeUndoAsync();









    private async Task SendeUndoAsync()




    {




        await SendAsync(new RollbackMessage




        {




            LobbyId = _model.Room.LobbyId,




            Steps = 1,




            Target = _model.UndoZiel,




        }).ConfigureAwait(true);









        _model.RollbackVerbraucht();




    }









    /// <summary>




    /// Asks the server for this seat's rejoin token, once per game.




    /// </summary>




    /// <remarks>




    /// <para>




    /// <b>Collected while connected, because there is no other moment.</b> A token issued at the




    /// moment of a disconnect would have to reach a socket that is already dead. The client collects




    /// it while it can still receive, writes it down, and offers it on the next connection.




    /// </para>




    /// <para>




    /// <b>Once per game, not once per view.</b> A view arrives after every action, so asking each




    /// time would be a request per action at the table. The room returns the same token for the same




    /// seat, so one question is enough.




    /// </para>




    /// </remarks>




    private void HolRueckkehrToken()




    {




        if (IsEphemeralConnection || (IsResultCheck && !ChecksReturnUi) || _tokenGeholt || _model.Game is null || _model.Game.Outcome is not null || _model.MatchOver is not null)




            return;









        if (_model.IsInRoom && _model.MySeat >= 0)




        {




            _tokenGeholt = true;




            _ = SendAsync(new RejoinTokenMessage { RequestId = NewId(), LobbyId = _model.Room.LobbyId });




        }




    }









    private bool _tokenGeholt;









    /// <summary>




    /// Offers to walk back into the game the connection dropped out of.




    /// </summary>




    /// <remarks>




    /// <para>




    /// <b>Offered, never automatic.</b> A client that rejoined without asking would put a player




    /// back into a game they had deliberately left - and "deliberately" is exactly what the client




    /// cannot tell apart from a dropped socket, which is the reason the whole feature exists. The




    /// player says yes or no.




    /// </para>




    /// <para>




    /// <b>And only when the room is still there.</b> The server may have ended the game while the




    /// player was away, or the seat may have been forfeit. The button sends the rejoin and the




    /// server refuses it with a reason; the client does not pre-judge which of those happened,




    /// because it cannot see the room.




    /// </para>




    /// </remarks>




    private void BieteRueckkehrAn()




    {




        if (IsEphemeralConnection || (IsResultCheck && !ChecksReturnUi) || (IsVisualCheck && OS.GetCmdlineUserArgs().Contains("--frontend-visual-check"))) return;




        var gespeichert = GespeicherterRueckkehr.Laden();









        if (!gespeichert.Vorhanden || gespeichert.ServerAddress != _adresse)




            return;









        var rahmen = new PanelContainer();




        rahmen.AddThemeStyleboxOverride("panel", new StyleBoxFlat




        {




            BgColor = ArenaTheme.TableMid,




            BorderColor = ArenaTheme.Accent,




            BorderWidthTop = 1,




            BorderWidthBottom = 1,




            BorderWidthLeft = 1,




            BorderWidthRight = 1,




            ContentMarginLeft = 14,




            ContentMarginRight = 14,




            ContentMarginTop = 10,




            ContentMarginBottom = 10,




        });









        var zeile = new HBoxContainer();




        zeile.AddThemeConstantOverride("separation", 12);




        rahmen.AddChild(zeile);









        var text = new Label




        {




            Text = Localization.UiLocalization.Text("lobby.rejoin_prompt", gespeichert.Seat + 1),




            AutowrapMode = TextServer.AutowrapMode.WordSmart,




        };




        text.AddThemeFontSizeOverride("font_size", ArenaTheme.FontNormal);




        text.AddThemeColorOverride("font_color", ArenaTheme.TextPrimary);




        zeile.AddChild(text);









        var platz = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };




        zeile.AddChild(platz);









        var zurueck = new Button { Name = "RejoinGame", Text = "lobby.rejoin_button" };




        zurueck.Pressed += () => _ = SendeRueckkehrAsync(gespeichert);




        zeile.AddChild(zurueck);









        var verwerfen = new Button { Text = "Verwerfen" };




        verwerfen.Pressed += () =>




        {




            // Forgotten, not merely dismissed: a dismissed dialog that comes back on the next




            // connection is a dialog the player cannot get rid of.




            gespeichert.Vergessen();




            rahmen.QueueFree();




        };




        zeile.AddChild(verwerfen);









        rahmen.Name="ReturnOffer";




        text.Name="ReturnOfferText"; text.SizeFlagsHorizontal=SizeFlags.ExpandFill; text.CustomMinimumSize=new Vector2(280,0);




        _screen.AddChild(rahmen);




        _lobbyScreen?.ReserveReturnOffer();




        rahmen.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);




        rahmen.OffsetLeft=24; rahmen.OffsetRight=-24; rahmen.OffsetTop=-100; rahmen.OffsetBottom=-16;




    }









    private string? _pendingRejoin;




    private async Task SendeRueckkehrAsync(GespeicherterRueckkehr gespeichert)




    {




        if (IsEphemeralConnection || _pendingRejoin is not null || !IsConnected || gespeichert.ServerAddress != _adresse) return;




        _pendingRejoin = NewId();




        var request = _pendingRejoin;




        try




        {




            var returnRequest = new RejoinLobbyMessage




            { RequestId = request, LobbyId = gespeichert.LobbyId, RejoinToken = gespeichert.Token };
            VisualCommandStarted?.Invoke(returnRequest);
            await _connection!.SendAsync(returnRequest);




            await Task.Delay(TimeSpan.FromSeconds(8));




            if (IsInsideTree() && _pendingRejoin == request)




            { _pendingRejoin=null; Zeile(Localization.UiLocalization.Text("match.rejoin.no_confirmation_retry"), ArenaTheme.Warning); }




        }




        catch (Exception ex)




        { _pendingRejoin = null; Zeile(Localization.UiLocalization.Text("match.rejoin.send_failed", ex.Message), ArenaTheme.Danger); }




    }









    private static int ErsteFreie(LobbyView raum)
    {
        // A seat the server kept for a bot (a computer seat another server keeps) is where a bot belongs; any other free
        // seat only where the server keeps none.
        for (var i = 0; i < raum.Seats.Count; i++)
            if (!raum.Seats[i].Occupied && raum.Seats[i].BotSeat)
                return i;
        if (raum.Seats.Any(seat => seat.BotSeat))
            return 0;

        for (var i = 0; i < raum.Seats.Count; i++)




            if (!raum.Seats[i].Occupied)




                return i;




        return 0;




    }









    private static Control Labeled(string text, Control inhalt)




    {




        var spalte = new VBoxContainer();




        spalte.AddThemeConstantOverride("separation", 2);




        var label = new Label { Text = text };




        label.AddThemeFontSizeOverride("font_size", ArenaTheme.FontSmall);




        label.AddThemeColorOverride("font_color", ArenaTheme.TextMuted);




        spalte.AddChild(label);




        spalte.AddChild(inhalt);




        return spalte;




    }














    private static Label Titel(string text, int size)




    {




        var label = new Label { Text = text };




        label.AddThemeFontSizeOverride("font_size", size);




        label.AddThemeColorOverride("font_color", ArenaTheme.TextPrimary);




        return label;




    }



















    private static Label Text(string text, int size = ArenaTheme.FontNormal, Color? farbe = null)




    {




        var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };




        label.AddThemeFontSizeOverride("font_size", size);




        label.AddThemeColorOverride("font_color", farbe ?? ArenaTheme.TextPrimary);




        return label;




    }









    /// <param name="look">The look of the screen that follows; the shared one without it.</param>
    private void Clear(UiPalette? look = null)




    {
        UiLook.Show(look ?? UiPalette.Arena); _screen.Theme = UiLook.ControlTheme;




        _transition.Begin();
        if (!_model.IsInRoom || _model.IsPlaying) CloseCardBackDialog();
        ReleasePictureDownloadSlot();




        if (_chatPanel is not null && IsInstanceValid(_chatPanel))
            _chatPanel.GetParent()?.RemoveChild(_chatPanel);
        ForgetMatchRequests();
        _matchScreen = null;




        _resultScreen = null;




        _roomScreen = null;




        foreach (var child in _screen.GetChildren())




        {




            _screen.RemoveChild(child);




            child.QueueFree();




        }









        _loginScreen = null;




        _lobbyScreen = null;




    }









    private string AdressLabel()




    {




        if (OfficialServer.IsAlias(_adresse)) return Localization.UiLocalization.Text("login.preset_official"); var uri = new Uri(_adresse);




        return $"{uri.Host}:{uri.Port}";




    }









    private static string NewId() => Guid.NewGuid().ToString("n")[..12];




}














// ------------------------------------------------------------------ connection and dispatch









public partial class App




{




    /// <summary>




    /// Connects, remembering the login when asked.




    /// </summary>




    /// <remarks>




    /// The name is stored before the connection is attempted, not after it succeeds: a player who




    /// mistypes a password and gives up still wants their name back next time, and a login that is




    /// only remembered on success is remembered almost never.




    /// </remarks>




    /// <summary>The name somebody plays under on a server of his own: the saved one, if there is one.</summary>
    private static string OwnServerName() => GespeicherteAnmeldung.Laden().Name is { Length: > 0 } saved ? saved : ConnectTargets.OwnServerGuest;

    /// <param name="merken">Whether the connection is the saved one from now on; null leaves the saved one alone, as a server of one's own has to.</param>
    private async Task VerbindenAsync(string adresse, string name, bool? merken)




    {




        CancelEntryAttempt();_preferAccountEntry=false;




        var bereinigt = string.IsNullOrWhiteSpace(name) ? ClientEdition.DefaultPlayerName : name.Trim();









        if (!IsVisualCheck && merken is { } remember) new GespeicherteAnmeldung().Speichern(bereinigt, adresse, remember);









        await ConnectAsync(adresse, bereinigt);




    }









    /// <summary>




    /// Fetches what each offered deck may be played as.




    /// </summary>




    /// <remarks>




    /// <b>Fetched, not hard-coded.</b> The server owns the rule, so the client asks the server. A




    /// client that kept its own copy of "which deck is legal where" would be a second place for the




    /// rule to be wrong, and the wrong one would be the one the player saw first.




    /// </remarks>




    private async Task DeckLegalitaetenHolen()




    {




        var generation = _connectionGeneration;




        try




        {




            using var http = new System.Net.Http.HttpClient(OfficialServer.Handler()) { Timeout = TimeSpan.FromSeconds(5) };




            var json = await http.GetStringAsync($"{AdresseZuHttp()}/decks/details");




            var infos = System.Text.Json.JsonSerializer.Deserialize<List<DeckLegality>>(json,




                new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });









            if (generation != _connectionGeneration || _closing || !IsInstanceValid(this) || !IsInsideTree()) return;




            if (infos is not null) _model.SetDeckLegalities(infos);




            _lobbyScreen?.ApplyDecks();




        }




        catch (Exception ex)




        {




            // Not fatal. Without it the deck list simply says nothing about legality, which is the




            // state it was in before - worse than an answer, not broken.




            if (generation != _connectionGeneration || _closing || !IsInstanceValid(this) || !IsInsideTree()) return;




            _lobbyScreen?.ApplyDecks("Bitte später erneut verbinden.");




            Zeile(Localization.UiLocalization.Text("lobby.deck_legitimacy_unavailable", ex.Message), ArenaTheme.Warning);




        }




    }









    /// <summary>The HTTP base address for the same server the socket talks to.</summary>




    private string AdresseZuHttp()




    {




        // Same server, same port, different scheme: the health and deck endpoints are HTTP and the




        // match is a WebSocket. Deriving one from the other means a private game needs no second




        // address typed in.




        var uri = new Uri(_adresse.Replace("ws://", "http://").Replace("wss://", "https://"));




        return $"{uri.Scheme}://{uri.Authority}";




    }



















    private bool IsConnected => _connection?.IsConnected == true;

    /// <summary>
    /// The notice for a connect attempt that never got a socket. For a server reached through a
    /// bridge on this computer, a player who has not started it would otherwise read only
    /// "connection refused" — so this says the one thing that helps: the command to run. Read through
    /// the catalogue exactly as the plain message was, so it arrives in the player's language.
    /// </summary>
    /// <remarks>
    /// A pure function of the address, and <c>internal</c> so the connect-target check reads this
    /// exact mapping instead of repeating it: a refused loopback port and a refused local bridge are
    /// two different sentences, and only the second one tells the player what to do about it.
    /// </remarks>
    internal static string ConnectFailureNotice(string address, int refusedWith = 0) => Localization.UiLocalization.Text(
        BridgeFailureKey(address) ?? (refusedWith == 503 ? "connect.failed_full" : refusedWith == 429 ? "connect.failed_too_many"
            : OfficialServer.IsAlias(address) ? "connect.failed_official" : "connect.failed_check"));

    /// <summary>The sentence for a refused local bridge of a game that connects through one; null otherwise.</summary>
    private static string? BridgeFailureKey(string address)
    {
        return null;
    }









    private async Task ConnectAsync(string adresse,string name,AccountLoginReceipt? account=null, bool ephemeral=false)




    {




        if (_connecting || _closing) return;




        _connecting = true;_helloRequestId=NewId();_expectedAccount=account?.Name;




        _adresse = string.IsNullOrWhiteSpace(adresse) ? "ws://127.0.0.1:8787/ws" : adresse;




        _name = string.IsNullOrWhiteSpace(name) ? ClientEdition.DefaultPlayerName : name;




        var generation = ++_connectionGeneration;




        _connection?.Dispose(); _model.Disconnected(); _model.SetDeckLegalities(Array.Empty<DeckLegality>()); _tokenGeholt = false; _pendingRejoin = null;




        var connection = new ServerConnection(message => _inbox.Enqueue(new ConnectionEnvelope(generation,message)));




        _connection = connection;
        // A quick host cannot survive this process. Bind its persistence exclusion
        // to this exact connection, never to a temporary setup dialog or game view.
        _ephemeralConnection = ephemeral ? connection : null;




        connection.StateChanged += state => _inbox.Enqueue(new ConnectionEnvelope(generation,new StateNote(state)));




        try




        {




            // The embedded bridge (Android) gets its own budget: a first Kestrel start on a phone is slow.
            using var deadline = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(10));




            await connection.ConnectAsync(_adresse,_name,deadline.Token);




            if (_closing || !IsInsideTree() || generation != _connectionGeneration) return;




            await connection.SendAsync(new HelloMessage { RequestId = _helloRequestId!, DisplayName = _name,AccountTicket=account?.Ticket });




        }




        catch (Exception)




        {




            connection.Dispose();




            if(generation==_connectionGeneration && IsInsideTree() && !_closing)RejectEntry(ConnectFailureNotice(_adresse, connection.RefusedWith));




        }




        finally { if(generation==_connectionGeneration)_connecting=false; }




    }









    private void ReportState(Net.ConnectionState state)




    {




        if (_closing || state is not (Net.ConnectionState.Disconnected or Net.ConnectionState.Failed)) return;




        if(_helloRequestId is not null){RejectEntry(Localization.UiLocalization.Text("connect.ended_before_session"));return;}




        var hadMatch = _model.Game is { Outcome:null } && _model.MatchOver is null && _model.MySeat >= 0;
        if (hadMatch && TryReturnToMatch()) return;




        _model.Disconnected();




        _model.SetDeckLegalities(Array.Empty<DeckLegality>()); _tokenGeholt = false; _pendingRejoin = null;




        ShowConnect(allowAutoConnect:false);




        _status.Text = state == Net.ConnectionState.Failed ? Localization.UiLocalization.Text("status.disconnected_failed") : Localization.UiLocalization.Text("status.disconnected_generic");




        Zeile(hadMatch ? Localization.UiLocalization.Text("connect.lost_retry_match")




            : Localization.UiLocalization.Text("connect.ended_choose_server"), ArenaTheme.Warning);




    }









    private async Task PumpAsync()




    {




        while (IsInsideTree())




        {




            if (_inbox.TryDequeue(out var message))




            {




                if (message is ConnectionEnvelope envelope)




                {




                    if (envelope.Generation != _connectionGeneration || (_closing && envelope.Payload is not RejoinTokenIssuedMessage)) continue;




                    message = envelope.Payload;




                }




                switch (message)




                {




                    case StateNote note: ReportState(note.State); break;




                    case ServerMessage m: Handle(m); break;




                }









                continue;




            }









            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);




        }




    }









    private void Handle(ServerMessage message)




    {




        if (IsVisualCheck) VisualServerMessage?.Invoke(message);
        _quickVCardSetup?.Observe(message);




        switch (message)




        {




            case ChatStateMessage chat:
                if (_chatPanel is not null && IsInstanceValid(_chatPanel)) _chatPanel.Apply(chat);
                break;
            case LobbyUsersMessage users:
                _model.Apply(users);
                _lobbyScreen?.ApplyUsers(users);
                break;
            case ChatAcceptedMessage chatAck:
                if (_chatPanel is not null && IsInstanceValid(_chatPanel)) _chatPanel.Accept(chatAck);
                break;
            case WelcomeMessage w:




                if(_helloRequestId is null)break;




                if(!AccountClient.Confirms(w,_helloRequestId,_expectedAccount))




                {RejectEntry(Localization.UiLocalization.Text("connect.identity_not_confirmed"));break;}
                if(w.Protocol!=WireTransport.Version)
                {RejectEntry(Localization.UiLocalization.Text(w.Protocol<WireTransport.Version?"connect.server_older":"connect.server_newer"));break;}




                PersistConfirmedAccount();
                _helloRequestId=null;_expectedAccount=null;




                ForgetChat();
                _pictureDeckGames = w.AvailableDecksByGame;
                _model.Apply(w);




                ShowLobby();




                if(IsConnected)




                {




                    _ = SendAsync(new ListLobbiesMessage {RequestId=NewId()});




                    _ = DeckLegalitaetenHolen();




                }









                // Right after the welcome, and before anything else: the player is at the lobby list




                // and can see one line of text. Any later and a room that arrives in the meantime




                // has already replaced the screen the offer belonged on.




                BieteRueckkehrAn();




                break;









            case LobbyListMessage l:




                _model.Apply(l);




                _lobbyScreen?.Apply(_model, l.RequestId);




                break;









            case CardBacksMessage backs:




                ReceiveCardBacks(backs);




                break;









            case DeckInventoryMessage inventory:
                ApplyPrivateDeckInventory(inventory);
                break;

            case LobbyStateMessage s:
                if (!_model.AcceptsRoomState(s)) break;
                var returnedToRoom = _pendingRejoin is not null && s.RequestId == _pendingRejoin;




                if (returnedToRoom)




                {




                    _pendingRejoin = null; _tokenGeholt = false;




                    new GespeicherterRueckkehr().Vergessen(); _model.RueckkehrVerbraucht();




                }




                if (s.Lobby.LobbyId != _model.Room.LobbyId || !s.Lobby.Started) _tokenGeholt = false;




                _model.Apply(s);
                // A rejoin reply restores the seat, not its private game projection. Request
                // that projection only after the exact return reply binds the current room.
                if (returnedToRoom && s.Lobby.Started && _model.MySeat >= 0)
                    _ = SendAsync(new RequestViewMessage { RequestId = NewId(), LobbyId = s.Lobby.LobbyId });




                SyncCardBacks();









                if (!_model.IsInRoom)
                {
                    // A quick match has no lobby worth seeing: its server is this window's own and nobody else is on it.
                    var quickMatchEnded = _matchOver is not null && IsEphemeralConnection;
                    _matchOver = null;
                    if (quickMatchEnded) ReturnToMenu(); else ShowLobby();
                }




                else if (_model.IsPlaying)




                    ShowTable();




                else




                    ShowRoom(s.RequestId);




                ShowRoomClosureNotice(s);
                break;









            case RollbackStateMessage r:




                _model.Apply(r);




                ShowTable();




                break;









            case DeckImportedMessage imported:




                DeckImportAntwort(imported);









                // Die Liste, die der Import mitgeschickt hat: ohne sie sieht der Spieler




                // sein Deck erst nach einer neuen Verbindung in der Auswahl.




                if (imported.AvailableDecks.Count > 0)




                {




                    _model.ApplyAvailableDecks(imported.AvailableDecks);
                    _model.ApplyDeckNames(imported.DeckNames);




                    _roomScreen?.Apply(_model);




                }

                // The import changed what /decks/details can answer. Refresh it now rather than
                // waiting for a timeout, so the picture dialog has the new deck's card list.
                _ = RefreshTimedOutImportOffersAsync();









                break;









            // Eine Ablehnung kommt als ActionRejectedMessage, nicht als DeckImportedMessage:




            // der Server hat kein Deck, das er antworten koennte. Ohne diesen Fall bleibt




            // der Dialog auf seiner letzten Meldung stehen - der Spieler hat geklickt und




            // sieht nichts. Genau das war gemessen: ein Deck mit vier Karten, die der




            // Server nicht hat, blieb fuer den Spieler ein Erfolg, der keiner war.









            case RejoinTokenIssuedMessage ausgestellt:




                // The one message that has to be written down the moment it arrives: after the




                // socket dies there is nobody left to ask, and the room has no way to reach this




                // player again. This is the only point at which the token can arrive.




                if (!IsEphemeralConnection && ausgestellt.RejoinToken.Length > 0 && ausgestellt.LobbyId == _model.Room.LobbyId && _model.MySeat >= 0 && _model.MatchOver is null && _model.Game?.Outcome is null)




                {




                    if (!new GespeicherterRueckkehr().Speichern(ausgestellt.LobbyId, ausgestellt.RejoinToken, _model.MySeat, _adresse))




                        Zeile(Localization.UiLocalization.Text("match.rejoin.save_failed_after_restart"), ArenaTheme.Warning);




                }




                break;









            case MatchPresenceMessage presence:
                // Per session, and CanChoose is about this reader - so a client that took
                // the last message it saw would show two players at one table contradictory
                // things. The revision is what makes "last wins" mean "newest wins".
                if (presence.LobbyId == _model.Room.LobbyId)
                {
                    var alt = presence.Presence;
                    if (alt is not null && alt.Revision >= (_model.Presence?.Revision ?? -1))
                    {
                        _model.SetPresence(alt);
                        _matchScreen?.ApplyPresence(alt);
                    }
                }
                break;

            case ViewMessage v:
                _model.Apply(v);




                if (v.View?.Outcome is null) _matchOver = null;




                ShowTable();
                RetireMatchGameplayAfterView(); SettleAfterReturn();
                HolRueckkehrToken();




                FrageReplayAn(v);




                break;









            case MatchOverMessage m:




                _model.Apply(m);




                ForgetFinishedTicket();









                // A game-over SCREEN, not the table again. The previous version re-showed the




                // table, so the two buttons that matter were somewhere under the cards and the




                // only way out was to guess - which is the "I cannot get back to the lobby" that




                // was reported. The way out is now the first thing on screen.




                // The deciding combat is shown before the result replaces its table; a press ends it.
                if (_matchScreen is { VCardShowPlaying: true } table && IsInstanceValid(table))
                    table.AfterVCardShow(() => { if (IsInstanceValid(this) && ReferenceEquals(_matchScreen, table)) ShowGameOver(m); });
                else
                ShowGameOver(m);




                break;









            case ActionRejectedMessage a:
                // Server and rules prose in the reader's language, once for every place that shows it (unknown text stays as sent).
                a = a with { Reason = Localization.ServerTextLocalization.Localize(a.Reason) };
                if (_chatPanel is not null && IsInstanceValid(_chatPanel) && _chatPanel.Reject(a.RequestId, a.Reason)) break;




                if (a.RequestId == _pendingRejoin) _pendingRejoin = null;




                _model.Apply(a);




                CardBackRejected(a.RequestId, a.Reason);




                _roomScreen?.Reject(a.RequestId, a.Reason);




                _lobbyScreen?.Reject(a.RequestId, a.Reason);




                RejectMatchRequest(a.RequestId, a.Reason);




                _resultScreen?.Reject(a.RequestId, a.Reason);




                Zeile(a.Reason, ArenaTheme.Danger);




                break;









            case ErrorMessage e:
                var said = e.Reason;
                e = e with { Reason = Localization.ServerTextLocalization.Localize(e.Reason) };
                if (_chatPanel is not null && IsInstanceValid(_chatPanel) && _chatPanel.Reject(e.RequestId, e.Reason)) break;




                // The window sorts a refusal by the server's own words, which a translation no longer has.
                if(_helloRequestId is not null && e.RequestId==_helloRequestId){RejectEntry(LoginIssue.FieldOf(said)==LoginIssueField.General?e.Reason:said);break;}




                if (e.RequestId == _pendingRejoin) _pendingRejoin = null;




                _model.Apply(e);




                CardBackRejected(e.RequestId, e.Reason);









                // Der Server kann ein Deck nicht lesen, und dann hat er kein Deck, das er




                // zurueckschicken koennte - die Ablehnung kommt deshalb als ErrorMessage,




                // nicht als DeckImportedMessage. Das ist hier der Ort fuer sie, neben dem




                // Kartenruecken, der aus demselben Grund hier steht.




                //




                // Ohne diesen Zweig bleibt der Dialog auf seinem letzten Erfolg stehen und




                // der Spieler glaubt, vier unbekannte Karten seien importiert worden. Genau




                // das war gemessen: der Server nannte sie, der Dialog nicht.




                DeckImportAbgelehnt(e.RequestId, e.Reason);




                _roomScreen?.Reject(e.RequestId, e.Reason);




                _lobbyScreen?.Reject(e.RequestId, e.Reason);




                RejectMatchRequest(e.RequestId, e.Reason);




                _resultScreen?.Reject(e.RequestId, e.Reason);




                Zeile(e.Reason, ArenaTheme.Danger);




                break;




        }




    }









    private void FillRoomList() => _lobbyScreen?.Apply(_model);









    private async Task BeitretenAsync(LobbyView raum)




    {




        if (_connection is null)




            return;









        if (!raum.RequiresPassword)




        {




            await _connection.SendAsync(new JoinLobbyMessage { RequestId = NewId(), LobbyId = raum.LobbyId });




            return;




        }









        // A password room needs the password, and the list deliberately does not carry it. Asking




        // here rather than refusing on the server is the difference between a prompt and a wall.




        var dialog = new ConfirmationDialog { Title = Localization.UiLocalization.Text("room.password_dialog_title"), DialogText = Localization.UiLocalization.Text("room.password_dialog_text", raum.Name) };




        _screen.AddChild(dialog);









        var feld = new LineEdit { Secret = true };




        dialog.AddChild(feld);









        dialog.Confirmed += () => _ = _connection.SendAsync(new JoinLobbyMessage




        {




            RequestId = NewId(),




            LobbyId = raum.LobbyId,




            Password = feld.Text,




        });









        dialog.PopupCentered();




    }









    private void Zeile(string text, Color farbe)




    {




        if (!IsInstanceValid(this) || !IsInsideTree() || _log is null || !IsInstanceValid(_log)) return;




        _loginScreen?.ShowNotice(text, farbe == ArenaTheme.Danger);




        var label = new Label { Text = text, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, CustomMinimumSize = new Vector2(320,0) };




        label.TooltipText = text; label.AddThemeFontSizeOverride("font_size", ArenaTheme.FontSmall);




        label.AddThemeColorOverride("font_color", farbe); _log.AddChild(label);




        while (_log.GetChildCount() > 1)




        { var old = _log.GetChild(0); _log.RemoveChild(old); old.QueueFree(); }




    }









    private async Task SendAsync(ClientMessage message)




    {




        TrackMatchRequest(message);
        if (_connection is null || !_connection.IsConnected)




        {




            Zeile(Localization.UiLocalization.Text("match.request.not_connected"), ArenaTheme.Danger);
            RejectMatchRequest(message.RequestId, "match.request.not_connected");




            return;




        }









        try { if (IsVisualCheck) VisualCommandStarted?.Invoke(message); await _connection.SendAsync(message); }




        catch (Exception ex)




        {




            if (IsInsideTree() && !_closing)




            { var reason = Localization.UiLocalization.Text("match.request.message_not_sent", ex.Message); RejectMatchRequest(message.RequestId, reason); Zeile(reason, ArenaTheme.Danger); }




        }




    }









    /// <summary>




    /// The screen after a match: what happened, and the two ways forward.




    /// </summary>




    /// <remarks>




    /// <b>Leaving and rematching are different and both are offered.</b> Leaving goes back to the




    /// lobby and gives the seat up; rematching starts the same table again with the same decks. A




    /// client that only offers one of them forces a player to want the other one badly enough to




    /// restart the application.




    /// </remarks>




    private MatchOverMessage? _matchOver;
    // Whether this player sat at the table when its game ended: a rematch releases every human seat on the server
    // (MatchRoom.TryRematch), and the room then showed the player as a spectator with an open seat and no deck.
    private bool _seatedAtEnd;
    // The deck that seat played with: re-sitting gives an empty seat, so the same deck is chosen again (once).
    private string _deckAtEnd = "";




    private MatchResultScreen? _resultScreen;









    private void RequestRematch() => _resultScreen?.RequestRematch();









    private async Task SendResultCommandAsync(MatchResultScreen owner, ClientMessage command)




    {




        var connection = _connection;




        if (connection is null || !connection.IsConnected)




        { owner.Reject(command.RequestId, Localization.UiLocalization.Text("result.notice.not_connected")); return; }




        try { await connection.SendAsync(command); }




        catch (Exception ex)




        {




            if (IsInstanceValid(owner) && owner.IsInsideTree()) owner.Reject(command.RequestId, ex.Message);




        }




    }









    private void ShowGameOver(MatchOverMessage m)




    {




        _matchOver = m; _seatedAtEnd = _model.MySeat >= 0; _deckAtEnd = _model.Room.Seats.FirstOrDefault(seat => seat.Index == _model.MySeat)?.DeckId ?? "";




        if (_model.Game is not { } view) return;




        var historySource = _matchScreen;
        VCardPartyMusic? music = null;
        if (_resultScreen is null || !IsInstanceValid(_resultScreen))




        {




            // A table's own music plays the show out on the result screen. It waits here while that screen is built, still playing.
            if (historySource is not null && IsInstanceValid(historySource)) music = historySource.HandOverParty(view, this);
            Clear(UiLook.Of(_model.Room.GameId, _model.Room.GameFormat));




            _resultScreen = GD.Load<PackedScene>("res://Scenes/Match/MatchResultScreen.tscn").Instantiate<MatchResultScreen>();




            _screen.AddChild(_resultScreen);
            _resultScreen.LeavesToMenu = IsEphemeralConnection;




            var owner = _resultScreen;




            owner.CommandRequested += command => _ = SendResultCommandAsync(owner, command);




        }




        var result = _resultScreen;




        result.GetNode<MatchScreen>("Board").SetGameFormat(_model.Room.GameFormat);




        result.GetNode<MatchScreen>("Board").SetArtworkGame(_model.Room.GameId);




        result.GetNode<MatchScreen>("Board").SetCardBacks(_model.CardBacks);




        if (historySource is not null && IsInstanceValid(historySource))
            result.GetNode<MatchScreen>("Board").CopyHistoryFrom(historySource);
        result.Configure(m, view, _model.Room.HostSessionId == _model.SessionId, _model.MySeat >= 0);
        result.PlayOn(music);




        if (m.ReplayJson is { Length: > 0 } replay) _model.GespeichertesReplay = replay;




        _status.Text = Localization.UiLocalization.Text("status.match_over");




        _status.AddThemeColorOverride("font_color", ArenaTheme.TextMuted);




    }










    /// <summary>




    /// Answers the server's replay offer, and says what came of it.




    /// </summary>




    /// <remarks>




    /// <para>




    /// <b>Where the offer actually is.</b> <c>MatchOverMessage</c> carries only the replay JSON;




    /// the offer, the path and the error are fields of <see cref="ViewMessage"/>, and the server




    /// sends them on every view. So this reads the view, not the result screen - which is also




    /// why a client that watched <c>MatchOverMessage</c> alone never saw anything to decide.




    /// </para>




    /// <para>




    /// <b>Why the client has to ask at all.</b> The server holds the replay and offers it; a




    /// client that saved automatically kept a record the player never agreed to, and one that




    /// ignored the offer left a finished game unrecorded for a reason nobody chose.




    /// </para>




    /// <para>




    /// <b>Only the host keeps it.</b> <c>MatchRoom.ConfirmReplay</c> answers for one session and




    /// the file lands on the host's server, so a guest asking would save nothing and then report




    /// a path the player cannot reach. The guest declines, visibly, instead of pretending.




    /// </para>




    /// <para>




    /// <b>And the answer arrives as another view.</b> The handler ends with




    /// <c>room.BroadcastViews()</c>, so this sends and does not wait: a client that blocked here




    /// would wait for a broadcast it has to be reading in order to receive.




    /// </para>




    /// </remarks>




    private void FrageReplayAn(ViewMessage v)




    {




        // Der Gastgeber hat gespeichert oder es ist schiefgegangen: beides sagen, einmal.




        if (_replayGemeldet)




            return;









        if (v.ReplayPath is { Length: > 0 } pfad)




        {




            _replayGemeldet = true;




            _status.Text = Localization.UiLocalization.Text("status.replay_saved", pfad);




            _status.AddThemeColorOverride("font_color", ArenaTheme.TextMuted);









            return;




        }









        if (v.ReplayError is { Length: > 0 } fehler)




        {




            _replayGemeldet = true;




            _status.Text = Localization.UiLocalization.Text("status.replay_save_failed", fehler);









            return;




        }









        // Kein Angebot, nichts entschieden: nicht senden und nicht den Status anfassen.




        if (v.Replay is not { } angebot)




            return;









        // Angebot schon beantwortet - jede weitere View wuerde sonst erneut senden.




        if (_replayBeantwortet)




            return;









        var istHost = _model.Room.HostSessionId == _model.SessionId;









        _replayBeantwortet = true;









        _ = SendAsync(new SaveReplayMessage




        {




            RequestId = NewId(),




            LobbyId = v.LobbyId,




            Save = istHost,




        });









        if (istHost)




        {




            _status.Text = Localization.UiLocalization.Text("status.replay_saving", angebot.Bytes);




            _status.AddThemeColorOverride("font_color", ArenaTheme.TextMuted);









            return;




        }









        _status.Text = Localization.UiLocalization.Text("status.replay_saving_host");




        _status.AddThemeColorOverride("font_color", ArenaTheme.TextMuted);




    }









    /// <summary>Whether the replay offer of this finished match has been answered.</summary>




    private bool _replayBeantwortet;









    /// <summary>Whether the outcome of saving the replay has already been shown.</summary>




    private bool _replayGemeldet;









    private async Task OpenTableBehindCurtain()
    {
        try
        {
            await _curtain.Drawn();
            await ScenePreload.LoadAsync(this, "res://Scenes/Match/MatchScreen.tscn", _curtain.SetProgress);
            foreach (var scene in ArenaTable.ScenesFor(MatchPresentationProfile.For(_model.Room.GameId, _model.Room.GameFormat)))
                await ScenePreload.LoadAsync(this, scene, _curtain.SetProgress);
            if (_tableState != 1 || !IsInsideTree()) return;
            _tableState = 2; ShowTable();
        }
        catch (Exception exception) { GD.PushWarning($"table: {exception}"); }
        // Still 2: nothing was built (the match ended, or the view is gone). The curtain must not stay.
        if (_tableState != 0) { _tableState = 0; _curtain.Release(1); }
    }

    private void ShowTable()




    {
        var builtNow = false;




        if (_model.MatchOver is { } result)




        {
            if (_tableState != 0) { _tableState = 0; _curtain.Release(1); }




            ForgetFinishedTicket();




            ShowGameOver(result);




            return;




        }




        _matchOver = null;




        if (_model.Game is not { } sicht)




            return;









        if (_matchScreen is null || !IsInstanceValid(_matchScreen))




        {
            CloseHostAddress();
            // The table's 3D stage is built in one piece on this thread: the curtain is drawn first, and the progress panel of a
            // hosted start goes away in the same frame, so the player never sees a gap between them.
            if (_tableState == 0)
            {
                _tableState = 1; _curtain.Show("curtain.table"); HideHostProgress();
                _ = OpenTableBehindCurtain();
                return;
            }
            if (_tableState == 1) return;
            _tableState = 0; builtNow = true;




            _transition.Begin(UiMotion.Match);
            Clear(UiLook.Of(_model.Room.GameId, _model.Room.GameFormat));




            _matchScreen = GD.Load<PackedScene>("res://Scenes/Match/MatchScreen.tscn").Instantiate<MatchScreen>();




            _screen.AddChild(_matchScreen);
            RefreshPictureDownloadSlot();




            _matchScreen.Bind(Aktion, Entscheidungen);
            // Players act on the cards themselves. Scripted visual checks keep driving the classic list
            // unless they ask for the table explicitly, so each mode is verified by checks written for it.
            var tableSwitch = OS.GetCmdlineUserArgs().Contains("--table-mode");
            if (!IsVisualCheck || tableSwitch) _matchScreen.FollowInteractionPreference();
            // The switch asks for the table itself; a check profile that still says "classic list" must not answer for it.
            if (IsVisualCheck && tableSwitch) _matchScreen.TableMode = true;




            _matchScreen.ConcedeRequested += () => _ = SendAsync(new ConcedeMessage { RequestId = NewId() });




            _matchScreen.ReconnectPolicyRequested += (revision,wait) => _ = SendAsync(new SetReconnectPolicyMessage




                { RequestId=NewId(), LobbyId=_model.Room.LobbyId, Revision=revision, Wait=wait });
            // Against a server that cannot change its bots' pace the button only shortens what the screen shows.
            _matchScreen.BotSpeedOffered = _model.SupportsBotSpeed;
            _matchScreen.BotSpeedChanged += fast => { if (_model.SupportsBotSpeed) _ = SendAsync(new SetBotSpeedMessage { RequestId = NewId(), Fast = fast }); };




        }




        if (IsConnected && _model.MySeat >= 0) ShowChat(_matchScreen, _model.Room.LobbyId);
        _matchScreen.SetGameFormat(_model.Room.GameFormat);




        _matchScreen.SetArtworkGame(_model.Room.GameId);




        _matchScreen.SetCardBacks(_model.CardBacks);




        _matchScreen.Apply(sicht, _model.TurnSecondsLeft, _model.TurnLimitSeconds,




            _model.UndoMoeglich, UndoBeschreibung(), MacheUndo, clockEligible: _model.TurnClockEligible);




        _matchScreen.ApplyPresence(_model.Presence);
        ContinueEmptyVCardPhase(sicht);
        WantMatchPictures(sicht);
        if (builtNow) _curtain.Release();




    }









    /// <summary>




    /// Sends an action to the server.




    /// </summary>




    /// <remarks>




    /// The client never decides whether an action is legal - the server does, and refuses what it




    /// does not like. Everything the table shows as playable came out of the server's own




    /// <c>LegalActions</c>, so this is a transport and nothing more.




    /// </remarks>




    private void Entscheidung(DecisionId id, string option) => _ = SendAsync(new SubmitDecisionMessage




    {




        RequestId = NewId(),




        DecisionId = id,




        SelectedOptionIds = new[] { option },




    });









    private void Entscheidungen(DecisionId id, IReadOnlyList<string> options) => _ = SendAsync(new SubmitDecisionMessage




    {




        RequestId = NewId(),




        DecisionId = id,




        SelectedOptionIds = options,




    });









    private void Aktion(GameAction aktion) => _ = SendAsync(new SubmitActionMessage




    {




        RequestId = NewId(),




        Action = aktion,




    });




}














// ------------------------------------------------------------------ demo hooks




//




// These are the same calls the buttons make, with the values a person would type. They exist so




// a screenshot can be taken of a real game without a human clicking, and they are deliberately




// thin: a hook that reimplemented the screen would prove nothing about it, because a screenshot




// would then show the hook's work and not the client's.









public partial class App




{




    /// <summary>Connects and says hello, exactly as the Verbinden button does.</summary>




    /// <remarks>




    /// The same <c>ConnectAsync</c> the button calls, and deliberately the same connection: the




    /// first version built a second <c>ServerConnection</c> for the demo, which left




    /// <see cref="_connection"/> null and made every demo command report "not connected" - a bug




    /// in the demo that looked exactly like a bug in the client.




    /// </remarks>




    public void DemoConnect(string adresse, string name) => _ = ConnectAsync(adresse, name);









    /// <summary>




    /// What the server decided, once it has, so a headless run can report it.




    /// </summary>




    /// <remarks>




    /// A property rather than a parse of the screen text, because the claim a probe has to check is




    /// "a match against a bot ran to an end and the server said who won", and reading that off a




    /// label would make the check depend on wording.




    /// </remarks>




    /// <summary>
    /// The rollback state the server last announced, for a live check to read.
    /// </summary>
    /// <remarks>
    /// <b>Public for one reason.</b> Rollback had never been run against a real server because every
    /// demo room left it off - and with it off there is nothing to read and nothing to claim. A
    /// check that cannot see the point count cannot tell an undo that worked from one that merely
    /// did not crash.
    /// </remarks>
    public RollbackStateMessage? RollbackZustand => _model.Rollback;

    /// <summary>Whether the undo button is offered right now.</summary>
    public bool UndoMoeglich => _model.UndoMoeglich;

    public string? Ergebnis




    {




        get




        {




            if (_matchOver is not { } m)




                return null;









            var sieger = m.Winners.Count == 0




                ? "niemand"




                : string.Join(", ", m.Winners);









            return $"{(m.Detail.Length > 0 ? m.Detail : "Partie beendet")} | Sieger: {sieger}";




        }




    }









    /// <summary>Opens a room, as the Erstellen button does.</summary>




    /// <summary>
    /// Creates a room with rollback switched on, so the undo path can be exercised for real.
    /// </summary>
    /// <remarks>
    /// <b>Why a second helper.</b> Rollback is an opt-in room feature and the ordinary demo room
    /// leaves it off, so every run so far exercised a game in a room where undo could not have
    /// worked even in principle - and proved nothing about it. Whether a feature is reachable is a
    /// different question from whether it works, and the second cannot be answered while the first
    /// is false.
    /// </remarks>
    public void DemoCreateRollbackRoom(string name, bool mitRollback = true) => _ = SendAsync(new CreateLobbyMessage
    {
        RequestId = NewId(),
        Name = name,
        Format = LobbyFormat.Duel,
        GameFormat = "constructed",
        MaxPlayers = 2,
        StartingLife = 20,
        Rollback = mitRollback,
    });

    public void DemoCreateRoom(string name) => _ = SendAsync(new CreateLobbyMessage




    {




        RequestId = NewId(),




        Name = name,




        Format = LobbyFormat.Duel,




        GameFormat = "constructed",




        MaxPlayers = 2,




        StartingLife = 20,




    });









    /// <summary>Fills the first free seat with a bot, as the Bot button does.</summary>




    public void DemoAddBot() => _ = SendAsync(new SetSeatBotMessage




    {




        RequestId = NewId(),




        LobbyId = _model.Room.LobbyId,




        Seat = ErsteFreie(_model.Room),




        IsBot = true,




    });









    /// <summary>Marks this seat ready, as the Bereit button does.</summary>




    public void DemoSetReady(bool ready) => _ = SendAsync(new SetReadyMessage




    {




        RequestId = NewId(),




        LobbyId = _model.Room.LobbyId,




        Ready = ready,




    });









    /// <summary>Starts the game, as the Start button does.</summary>




    public void DemoStart() => _ = SendAsync(new StartMatchMessage




    {




        RequestId = NewId(),




        LobbyId = _model.Room.LobbyId,




    });









    /// <summary>




    /// Plays whatever the server says is legal, so the table fills with lands and the stack moves.




    /// </summary>




    /// <remarks>




    /// The same thing a person does: read the view, take an action it offers, wait for the next




    /// view. It never decides what is legal - if the view offers nothing, it stops rather than




    /// inventing a move, because guessing is exactly the bug this architecture must not have.




    /// </remarks>













    public async Task DemoPlay(int maxActions)




    {
        int demoTurn = -1, demoInTurn = 0;




        for (var i = 0; i < maxActions; i++)




        {




            await Task.Delay(120);









            // Stop when the match is over. Without this the loop runs its full budget after the




            // server has already decided, and a probe of a finished game reports the table it




            // left behind rather than the result - which is the one thing the caller wanted.




            if (_matchOver is not null)




                return;









            var sicht = _model.Game;




            if (sicht is null)




                continue;









            // A question this seat has to answer is the FIRST thing to do, not something




            // to wait out. It used to be skipped - "PendingDecisions.Count > 0" -




            // which was correct while casting asked nothing and is a deadlock from




            // CR 601.2h onwards, because the player who casts OWNS a payment question.




            // The autopilot cast a spell, put it on the stack and stood still for the




            // rest of its budget with nobody to pay for it.




            var eigeneFrage = sicht.PendingDecisions.FirstOrDefault();









            if (eigeneFrage is not null)




            {




                // "decline" is not an answer: it reverses the cast.









                // Without a game's own policy: the first options the question allows (all of them, in order, where it
                // asks for an order).
                var demoTake = eigeneFrage.RequiresOrdering ? eigeneFrage.Options.Count
                    : Math.Min(eigeneFrage.Options.Count, Math.Max(eigeneFrage.MinSelections, Math.Min(1, eigeneFrage.MaxSelections)));
                DecisionAnswer? demoAnswer = new(eigeneFrage.Id, eigeneFrage.Options.Take(demoTake).Select(option => option.Id).ToArray());









                // No complete valid answer: wait for an updated authorized question rather than




                // send an invalid selection count or reverse a cast just to make progress.




                if (demoAnswer is null)




                {




                    await Task.Delay(120).ConfigureAwait(false);




                    continue;




                }









                await SendAsync(new SubmitDecisionMessage




                {




                    DecisionId = demoAnswer.Id,




                    SelectedOptionIds = demoAnswer.SelectedOptionIds,




                }).ConfigureAwait(false);









                continue;




            }









            if (sicht.PriorityPlayer != sicht.Viewer)




                continue;









            var legale = sicht.LegalActions.Select(a => a.Action).ToList();




            if (legale.Count == 0)




                continue;









            // Prefer playing a card so the board fills; otherwise the step's own action; a pass is




            // the last resort because passing twice ends the phase.
























            // Without a game's own policy: play a card, else attack with the most, else pass, else the first offer; after
            // 40 actions in one turn only a pass (a game whose offers never run out must still reach its end).
            if (sicht.TurnNumber != demoTurn) { demoTurn = sicht.TurnNumber; demoInTurn = 0; }
            var demoOffers = sicht.LegalActions.Where(offer => offer.Action.Player == sicht.Viewer && offer.Action is not ConcedeAction).ToArray();
            var demoPass = demoOffers.FirstOrDefault(offer => offer.Action is PassPriorityAction);
            GameAction? aktion = (++demoInTurn > 40 ? demoPass
                : demoOffers.FirstOrDefault(offer => offer.Action is PlayCardAction)
                  ?? demoOffers.Where(offer => offer.Action is DeclareAttackersAction)
                      .OrderByDescending(offer => ((DeclareAttackersAction)offer.Action).Attackers.Count).FirstOrDefault()
                  ?? demoPass ?? demoOffers.FirstOrDefault())?.Action;




            if (aktion is null)




                continue;









            await SendAsync(new SubmitActionMessage




            {




                RequestId = NewId(),




                Action = aktion,




            });




        }




    }




}
