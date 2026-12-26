// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Server;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The create form's bot seats: how many seats, counted from the last one, are kept for bots.
/// </summary>
/// <remarks>
/// <para>
/// <b>Shown only where the server needs it now.</b> This repository's own server seats a bot in any
/// free seat after the room exists, so its form has no such field. A bridged table types every seat
/// when it is created (through the bridge, <see cref="BotSeatModes.Reserved"/>): a seat made for a
/// person cannot take a computer player later, and a computer seat cannot take a person. The host
/// therefore decides here, before the room exists, how many seats the bots will take; the bots
/// themselves and their decks are set in the room.
/// </para>
/// <para>
/// One seat always stays for the host, so the largest choice is the seat count minus one.
/// </para>
/// </remarks>
public partial class LobbyScreen
{
    private OptionButton _botSeats = null!;
    private Control _botSeatsField = null!;

    private void BuildBotSeatsField(Container fields)
    {
        _botSeats = FrontendStyle.Choice("CreateBotSeats");
        _botSeatsField = FrontendStyle.Field("lobby.form.bot_seats_label", _botSeats);
        _botSeatsField.Name = "CreateBotSeatsField";
        fields.AddChild(_botSeatsField);
        _seats.ItemSelected += _ => RefreshBotSeatsChoice();
        RefreshBotSeatsChoice();
    }

    /// <summary>Shows the field for a server that reserves bot seats and offers zero up to one seat fewer than the room has.</summary>
    private void RefreshBotSeatsChoice()
    {
        if (_botSeats is null || _seats is null) return;
        var reserved = _model?.BotSeatMode == BotSeatModes.Reserved;
        _botSeatsField.Visible = reserved;
        var seats = _seats.ItemCount > 0 && _seats.Selected >= 0 ? _seats.GetItemMetadata(_seats.Selected).AsInt32() : 2;
        var wanted = _botSeats.Selected >= 0 ? _botSeats.GetItemMetadata(_botSeats.Selected).AsInt32() : 0;
        if (_botSeats.ItemCount != seats)
        {
            _botSeats.Clear();
            for (var count = 0; count < seats; count++)
            {
                _botSeats.AddItem(count == 0 ? UiLocalization.Text("lobby.form.bot_seats_none")
                    : UiLocalization.Text("lobby.form.bot_seats_option", count));
                _botSeats.SetItemMetadata(_botSeats.ItemCount - 1, count);
            }
            _botSeats.Select(Math.Clamp(wanted, 0, seats - 1));
        }
        _botSeats.Disabled = !reserved || _pending is not null;
    }

    /// <summary>The bot seats the create request carries: none unless the server reserves them.</summary>
    private int RequestedBotSeats => _botSeatsField?.Visible == true && _botSeats.Selected >= 0
        ? _botSeats.GetItemMetadata(_botSeats.Selected).AsInt32() : 0;

    /// <summary>The field's words follow the interface language like every other choice in the form.</summary>
    private void RefreshBotSeatsLanguage()
    {
        if (_botSeats is null) return;
        for (var index = 0; index < _botSeats.ItemCount; index++)
        {
            var count = _botSeats.GetItemMetadata(index).AsInt32();
            _botSeats.SetItemText(index, count == 0 ? UiLocalization.Text("lobby.form.bot_seats_none")
                : UiLocalization.Text("lobby.form.bot_seats_option", count));
        }
    }
}
