// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Server;

namespace TCGEngine.Client.Presentation;

public partial class LobbyScreen
{
    private Control _mulliganField = null!;
    private Control _arrangementField = null!, _gameField = null!, _seatsField = null!, _clockRow = null!, _passwordField = null!;
    private Label _footerNote = null!;
    private Button _browseDecks = null!;
    private void RefreshMulliganChoice()
    {
        var mulligans = false;
        _mulliganField.Visible = mulligans;
        _mulligan.Disabled = !mulligans || _pending is not null;
        RefreshBotSeatsChoice();
        ShowSeatingNotice();
        RefreshTableShape();
    }
    private void BuildForm()
    {
        _form=FrontendStyle.Surface(24, featured: true); AddChild(_form);
        var column=FrontendStyle.Column(10); _form.AddChild(column);
        column.AddChild(FrontendStyle.Heading("lobby.form.heading",30));
        column.AddChild(FrontendStyle.Text("lobby.form.subtitle",15,FrontendStyle.Sage,true));
        var scroll=FrontendStyle.Scroll("CreateRoomFields"); column.AddChild(scroll);
        var fields=FrontendStyle.Column(12); fields.SizeFlagsHorizontal=SizeFlags.ExpandFill; scroll.AddChild(fields);
        _roomName=FrontendStyle.Input("CreateRoomName","lobby.form.room_name_placeholder"); fields.AddChild(FrontendStyle.Field("lobby.form.room_name_label",_roomName));
        _format=FrontendStyle.Choice("CreateArrangement");
        foreach(var value in new[] { LobbyFormat.Duel,LobbyFormat.TwoVersusTwo,LobbyFormat.FreeForAll }.Concat(LobbyFormat.All.Skip(3))) { _format.AddItem(value); _format.SetItemMetadata(_format.ItemCount-1,value); }
        _arrangementField=FrontendStyle.Field("lobby.form.arrangement_label",_format); fields.AddChild(_arrangementField);
        _game=FrontendStyle.Choice("CreateGameFormat"); _gameField=FrontendStyle.Field("lobby.form.game_format_label",_game); fields.AddChild(_gameField);
        _mulligan=FrontendStyle.Choice("CreateMulliganRule");
        foreach(var id in new[] { "auto", "london", "vancouver", "paris", "none" })
        { _mulligan.AddItem(id); _mulligan.SetItemMetadata(_mulligan.ItemCount-1,id); }
        RefreshMulliganLanguage();
        _mulliganField=FrontendStyle.Field(
            "",
            _mulligan); fields.AddChild(_mulliganField);
        _game.ItemSelected+=_=>RefreshMulliganChoice();
        BuildOpeningHandAssistField(fields);
        var row=FrontendStyle.Row(); fields.AddChild(row);
        _seats=FrontendStyle.Choice("CreateSeats"); for(var i=2;i<=6;i++) { _seats.AddItem(UiLocalization.Text("lobby.form.seats_option",i)); _seats.SetItemMetadata(_seats.ItemCount-1,i); }
        var seats=FrontendStyle.Field("lobby.form.seats_label",_seats); seats.SizeFlagsHorizontal=SizeFlags.ExpandFill; row.AddChild(seats); _seatsField=seats; _clockRow=row;
        // A game's seat options follow the seat count and the arrangement chosen here.
        _clock=FrontendStyle.Choice("CreateTurnLimit");
        foreach(var (text,seconds) in new[] { (UiLocalization.Text("lobby.form.clock_none"),0),(UiLocalization.Text("lobby.form.clock_minutes",2),120),(UiLocalization.Text("lobby.form.clock_minutes",5),300),(UiLocalization.Text("lobby.form.clock_minutes",10),600) })
        { _clock.AddItem(text); _clock.SetItemMetadata(_clock.ItemCount-1,seconds); }
        var clock=FrontendStyle.Field("lobby.form.clock_label",_clock); clock.SizeFlagsHorizontal=SizeFlags.ExpandFill; row.AddChild(clock);
        BuildBotSeatsField(fields);
        _private=FrontendStyle.Toggle("CreatePrivate","lobby.form.private_toggle"); _private.TooltipText="lobby.form.private_help"; fields.AddChild(_private);
        _password=FrontendStyle.Input("CreateRoomPassword","lobby.form.password_placeholder",true); _passwordField=FrontendStyle.Field("lobby.form.password_label",_password); fields.AddChild(_passwordField);
        _footerNote=FrontendStyle.Text("lobby.form.footer_note",14,MatchStyle.Muted,true); fields.AddChild(_footerNote);
        InitializeRoomPreferences(fields);
        foreach (var choice in new[] { _game, _filter, _format })
            choice.ItemSelected += _ => RefreshFormatTooltips();
        // Right below the seating and the game format it explains, at the top of the form where both are chosen.
        BuildSeatingNotice(fields); fields.MoveChild(_seatingNotice, _game.GetParent().GetIndex() + 1);
        _notice=FrontendStyle.Text("",15,MatchStyle.Muted,true); _notice.Name="LobbyNotice"; _notice.MaxLinesVisible=3; column.AddChild(_notice);
        _create=FrontendStyle.Action("lobby.form.create",true); _create.Name="CreateRoom"; column.AddChild(_create);
        _create.Pressed+=CreateRoom;
        column.AddChild(new HSeparator());
        _decks=FrontendStyle.Text("lobby.decks.loading",14,MatchStyle.Muted,true); _decks.Name="DeckMetadataStatus"; column.AddChild(_decks);
        var decks=FrontendStyle.Action("lobby.decks.browse"); decks.Name="BrowseDecks"; column.AddChild(decks); _browseDecks=decks;
        RememberFoldableOptions(fields);
        // Die Replays sind das andere Ende von "eine Partie gespeichert": der Server
        // haelt sie, und ohne diesen Knopf kann niemand sie finden. Neben den Decks, weil
        // beides dasselbe ist - Dinge, die der Server hat und der Spieler ansehen will.
        var replays=FrontendStyle.Action("lobby.replays.browse"); replays.Name="BrowseReplays"; column.AddChild(replays);
        replays.Pressed+=()=>{ if (CanUseLobbyButton(replays)) ReplaysRequested?.Invoke(); };
        decks.Pressed+=()=>{ if (CanUseLobbyButton(decks)) ShowDecks(); };
        // The way out is the last button of the column and the only red one.
        var menu=FrontendStyle.Action("connect.return.leave"); menu.Name="MainMenu"; FrontendStyle.StyleDanger(menu);
        UiActionGlyphs.Apply(menu,UiActionGlyph.Back); column.AddChild(menu);
        menu.Pressed+=()=>{ if (CanUseLobbyButton(menu)) MainMenuRequested?.Invoke(); }; BackKey.Leaves(menu);
    }
    private void CreateRoom()
    {
        if (!CanUseLobbyButton(_create) || _pending is not null || _game.Selected<0) return;
        RefreshMulliganChoice();
        SaveRoomCreationPreferences(force: true);
        var password=_password.Text; _password.Text="";
        Request(new CreateLobbyMessage {
            RequestId=NewId(),Name=string.IsNullOrWhiteSpace(_roomName.Text)?UiLocalization.Text("lobby.form.default_room_name"):_roomName.Text,
            Format=SelectedId(_format),GameFormat=SelectedId(_game),
            MulliganRule="none",
            OpeningHandAssist=OpeningHandAssistPresentation.IsSupported(null,SelectedId(_game)) && _openingHandAssist.ButtonPressed,
            Teams=IsTeamSeating(SelectedId(_format)),
            MaxPlayers=_seats.GetItemMetadata(_seats.Selected).AsInt32(),StartingLife=20,
            Private=_private.ButtonPressed,Password=string.IsNullOrWhiteSpace(password)?null:password,
            TurnLimitSeconds=_clock.GetItemMetadata(_clock.Selected).AsInt32(),
            BotSeats=RequestedBotSeats
        });
    }
    internal void ShowDecks()
    {
        if (!IsInsideTree() || IsQueuedForDeletion() || !IsVisibleInTree()) return;
        var dialog=new AcceptDialog { Title=UiLocalization.Text("lobby.decks.dialog_title"),Exclusive=true,OkButtonText=UiLocalization.Text("common.close") }; AddChild(dialog);
        var scroll=FrontendStyle.Scroll("DeckMetadataScroll"); scroll.CustomMinimumSize=new Vector2(560,350); dialog.AddChild(scroll);
        var list=FrontendStyle.Column(16); list.SizeFlagsHorizontal=SizeFlags.ExpandFill; scroll.AddChild(list);
        foreach(var id in _model.AvailableDecks)
        {
            // Der Knopf fuer die Abbildungen steht bei jedem Deck und nicht daneben,
            // weil die Liste hier die einzige Stelle ist, an der ein Deck und die Zahl seiner
            // Karten gleichzeitig bekannt sind - und genau die Zahl, die der Downloadplan
            // braucht. Ein Knopf in der Lobby-Leiste wuerde ein Deck waehlen muessen, das
            // man hier freiwaehlen kann.
            var bilder=MatchStyle.Button(UiLocalization.Text("lobby.decks.load_pictures")); bilder.Name="DeckPictures";
            if (_model.DeckLegalities.TryGetValue(id,out var bilderInfo) && bilderInfo.Cards.Count>0)
            {
                bilder.Text=UiLocalization.Text("lobby.decks.load_pictures_count",bilderInfo.Cards.Count);
                bilder.Disabled=false;
                bilder.Pressed+=()=>
                {
                    if (!IsInstanceValid(dialog) || dialog.IsQueuedForDeletion() || !dialog.Visible || !CanUseLobbyButton(bilder)
                        || !_model.AvailableDecks.Contains(id, StringComparer.Ordinal)
                        || !_model.DeckLegalities.TryGetValue(id, out var current) || current.Cards.Count == 0) return;
                    DeckPicturesRequested?.Invoke(id);
                };
            }
            else
            {
                // Kein Knopf statt eines, das nichts tun kann. Die Kartenliste fehlt, weil
                // der Server sie nicht geschickt hat - und dann waere ein Klick ohne Wirkung
                // schlechter als kein Klick.
                bilder.Text=UiLocalization.Text("lobby.decks.pictures_no_data");
                bilder.Disabled=true;
            }

            list.AddChild(bilder);
            var deckLabel=FrontendStyle.Text(id,19,MatchStyle.Gold,true); deckLabel.AutoTranslateMode=AutoTranslateModeEnum.Disabled; list.AddChild(deckLabel);
            if (_model.DeckLegalities.TryGetValue(id,out var legal))
                list.AddChild(FrontendStyle.Text(UiLocalization.Text("lobby.decks.card_count_prefix",legal.CardCount)+(legal.PlayableFormats.Count>0
                    ? string.Join(" / ",legal.PlayableFormats.Select(FrontendStyle.FormatName))
                    : legal.LegalIn.Values.FirstOrDefault(v=>v is not null) ?? UiLocalization.Text("lobby.decks.no_format_given")),16,MatchStyle.Muted,true));
            else list.AddChild(FrontendStyle.Text(UiLocalization.Text("lobby.decks.format_check_unavailable"),16,MatchStyle.Muted,true));
        }
        if (_model.AvailableDecks.Count==0) list.AddChild(FrontendStyle.Text(UiLocalization.Text("lobby.decks.none_offered"),17,MatchStyle.Muted,true));
        dialog.Confirmed+=()=>dialog.QueueFree(); dialog.Canceled+=()=>dialog.QueueFree(); dialog.PopupCentered(new Vector2I(620,440));
    }
}
