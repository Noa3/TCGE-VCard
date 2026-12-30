// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class LobbyScreen
{
    private const int JoinPromptMinimumWidth = 420;
    private Label _joinPrompt = null!;

    private void CreateJoinDialogBody()
    {
        // AcceptDialog places direct custom controls over its built-in label; own one stacked body.
        _joinDialog.DialogText = "";
        var body = FrontendStyle.Column(10); body.Name = "RoomPasswordBody";
        body.CustomMinimumSize = new Vector2(JoinPromptMinimumWidth, 0);
        _joinPrompt = FrontendStyle.Text("", 17, MatchStyle.Text, true);
        _joinPrompt.Name = "RoomPasswordPrompt";
        _joinPrompt.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        body.AddChild(_joinPrompt); body.AddChild(_joinPassword); _joinDialog.AddChild(body);
    }

    private void SetJoinPrompt(string roomName)
    {
        // Hidden Window children start one pixel wide; wrapping there can latch a huge popup height.
        if (_joinPrompt.Size.X < JoinPromptMinimumWidth)
            _joinPrompt.Size = new Vector2(JoinPromptMinimumWidth, _joinPrompt.Size.Y);
        _joinPrompt.Text = UiLocalization.Text("lobby.room.password.prompt", roomName);
        _joinPrompt.TooltipText = _joinPrompt.Text;
    }

    private void RefreshJoinDialogLanguage()
    {
        if (_joinDialog is null || !IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion()) return;
        _joinDialog.Title = UiLocalization.Text("lobby.room.password.title");
        _joinDialog.GetOkButton().Text = UiLocalization.Text("lobby.room.open");
        _joinDialog.GetCancelButton().Text = UiLocalization.Text("lobby.room.password.cancel");
        _joinPassword.PlaceholderText = UiLocalization.Text("lobby.room.password.placeholder");
        if (_dialogRoom is { } id && _rows.TryGetValue(id, out var row))
            SetJoinPrompt(row.Room.Name);
    }

    private sealed partial class RoomRow
    {
        private UiActionGlyph? _entryGlyph;

        private void RefreshAccessLanguage()
        {
            var key = $"lobby.room.status.{(Room.Started ? "running" : "waiting")}.{(Room.RequiresPassword ? "password" : "open")}.{(Room.Private ? "private" : "public")}";
            var occupied = Room.Seats.Count(seat => seat.Occupied);
            // A seat kept for a bot (a bridged server's computer seat) is not room for one more person.
            var openForPeople = Room.Seats.Count(seat => !seat.Occupied && !seat.BotSeat);
            _seats.Text = UiLocalization.Text(HideArrangement ? "lobby.room.players" : "lobby.room.seats", occupied, Room.Seats.Count);
            _seats.AddThemeColorOverride("font_color", !Room.Started && openForPeople > 0
                ? MatchStyle.Mint : MatchStyle.Muted);
            _state.AddThemeColorOverride("font_color", Room.RequiresPassword ? MatchStyle.Gold : MatchStyle.Muted);
            _seats.TooltipText = _seats.Text;
            _state.Text = UiLocalization.Text(key); _state.TooltipText = _state.Text;
            _state.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
            Join.Text = UiLocalization.Text("lobby.room.open");
            Join.TooltipText = UiLocalization.Text(Room.RequiresPassword ? "lobby.room.access.password_help" : "lobby.room.access.open_help");
            var glyph = Room.RequiresPassword ? UiActionGlyph.Locked : UiActionGlyph.Enter;
            if (_entryGlyph != glyph) { UiActionGlyphs.Apply(Join, glyph); _entryGlyph = glyph; }
        }
    }
}
