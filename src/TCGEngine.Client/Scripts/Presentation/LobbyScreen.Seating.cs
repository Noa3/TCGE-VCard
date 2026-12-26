// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Server;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The seating against the chosen format's player count, read from the server's own rules: the seats a seating gives a
/// room (<see cref="LobbyRegistry.SeatsOf"/>: a duel two, a 2 vs 2 table four, otherwise the seat choice) and the players
/// the format is played by (the format's own player window, which the server checks the room against).
/// </summary>
/// <remarks>
/// <para>
/// <b>Choosing a format</b> whose player count the current seating cannot give switches the seating to the first one
/// in the list (with the same leader rules) that can, and says so right below the game format: a team format chosen at a duel
/// becomes a 2 vs 2 table instead of a request for two seats that the server refuses.
/// </para>
/// <para>
/// <b>Choosing a seating or seat count</b> afterwards is never overridden: a combination the format cannot be played
/// with is explained in the same place, and the server still answers the request as before. Formats of other games
/// carry no player count the client can read without loading their card pools; their seating is not judged here.
/// </para>
/// </remarks>
public partial class LobbyScreen
{
    private Label _seatingNotice = null!;
    private (string Key, object[] Args)? _seatingText;

    private void BuildSeatingNotice(VBoxContainer fields)
    {
        _seatingNotice = FrontendStyle.Text("", 14, MatchStyle.Muted, true);
        _seatingNotice.Name = "CreateSeatingNotice"; _seatingNotice.Visible = false;
        _seatingNotice.AutoTranslateMode = AutoTranslateModeEnum.Disabled; // composed from catalogue sentences below
        fields.AddChild(_seatingNotice);
        // After every other handler of the game format choice (the saved per-format options included), so the switch judges
        // the seating the form ends up with.
        _game.ItemSelected += _ => FitSeatingToFormat();
        _format.ItemSelected += _ => RefreshSeatingNotice();
        _seats.ItemSelected += _ => RefreshSeatingNotice();
    }

    /// <summary>The players the chosen format is played by, or null where the client cannot read it.</summary>
    /// <summary>The seat count the form would request (<c>MaxPlayers</c>); two before the seat choice exists.</summary>
    private int SelectedSeats => _seats is { } seats && IsInstanceValid(seats) && seats.Selected >= 0
        ? seats.GetItemMetadata(seats.Selected).AsInt32() : 2;

    private bool LeaderArrangement => _format is { } format && IsInstanceValid(format) && IsLeaderSeating(SelectedId(format));

    private bool TeamArrangement => _format is { } format && IsInstanceValid(format) && IsTeamSeating(SelectedId(format));

    /// <summary>The seats the server will give the room (a duel two, a 2v2 table four), not the raw seat choice.</summary>
    internal int RoomSeats => _format is { } format && IsInstanceValid(format) && format.Selected >= 0
        ? LobbyRegistry.SeatsOf(SelectedId(format), LeaderArrangement, TeamArrangement, SelectedSeats) : SelectedSeats;

    private (int Min, int Max)? FormatPlayers() =>
        null;

    private static bool IsLeaderSeating(string seating) => false;

    private static bool IsTeamSeating(string seating) => seating is LobbyFormat.TwoVersusTwo;

    private int SeatsFor(string seating) => LobbyRegistry.SeatsOf(seating, IsLeaderSeating(seating), IsTeamSeating(seating), SelectedSeats);

    private static bool Holds((int Min, int Max) players, int seats) => seats >= players.Min && seats <= players.Max;

    /// <summary>A newly chosen format the seating cannot hold switches the seating to the first one that can.</summary>
    private void FitSeatingToFormat()
    {
        if (_format is null || !IsInstanceValid(_format) || _format.Selected < 0) return;
        _seatingText = null;
        if (FormatPlayers() is { } players && !Holds(players, RoomSeats))
        {
            var current = SelectedId(_format);
            var refused = RoomSeats;
            var fit = Enumerable.Range(0, _format.ItemCount).FirstOrDefault(i =>
            {
                var seating = _format.GetItemMetadata(i).AsString();
                return IsLeaderSeating(seating) == IsLeaderSeating(current) && Holds(players, SeatsFor(seating));
            }, -1);
            if (fit >= 0)
            {
                _format.Select(fit);
                // The same refresh a host's own choice gets (game options, seats, tooltips, saved options).
                _format.EmitSignal(OptionButton.SignalName.ItemSelected, (long)fit);
                _seatingText = ("lobby.form.seating_switched",
                    [FrontendStyle.FormatName(SelectedId(_game)), refused, FrontendStyle.ArrangementName(SelectedId(_format))]);
            }
        }
        ShowSeatingNotice();
    }

    /// <summary>A seating or seat count chosen by hand is explained when the format cannot be played with it.</summary>
    private void RefreshSeatingNotice()
    {
        _seatingText = null;
        ShowSeatingNotice();
    }

    private void ShowSeatingNotice()
    {
        if (_seatingNotice is null || !IsInstanceValid(_seatingNotice)) return;
        if (_seatingText is null && FormatPlayers() is { } players && !Holds(players, RoomSeats))
            _seatingText = ("lobby.form.seating_refused", [FrontendStyle.FormatName(SelectedId(_game)), RoomSeats]);
        _seatingNotice.Visible = _seatingText is not null;
        _seatingNotice.Text = _seatingText is { } text ? UiLocalization.Text(text.Key, text.Args) : "";
        _seatingNotice.AddThemeColorOverride("font_color", _seatingText?.Key == "lobby.form.seating_refused" ? MatchStyle.Danger : MatchStyle.Muted);
    }

    /// <summary>Re-words the notice in the new language (it holds translated format and seating names).</summary>
    private void RefreshSeatingLanguage()
    {
        if (_seatingText is not { } text || _seatingNotice is null || !IsInstanceValid(_seatingNotice)) return;
        _seatingText = text.Key == "lobby.form.seating_switched"
            ? (text.Key, [FrontendStyle.FormatName(SelectedId(_game)), text.Args[1], FrontendStyle.ArrangementName(SelectedId(_format))])
            : (text.Key, [FrontendStyle.FormatName(SelectedId(_game)), RoomSeats]);
        ShowSeatingNotice();
    }
}
