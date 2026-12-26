// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class LobbyScreen
{
    private void RefreshMulliganLanguage()
    {
        if (!IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion() || _mulligan is null) return;
        for (var i = 0; i < _mulligan.ItemCount; i++)
            _mulligan.SetItemText(i, UiLocalization.Text(MulliganPolicyPresentation.CaptionKey(_mulligan.GetItemMetadata(i).AsString())));
        _mulligan.TooltipText = UiLocalization.Text("lobby.mulligan.help");
        if (_seats is not null)
            for (var i = 0; i < _seats.ItemCount; i++)
                _seats.SetItemText(i, UiLocalization.Text("lobby.form.seats_option", _seats.GetItemMetadata(i).AsInt32()));
        if (_clock is not null)
            for (var i = 0; i < _clock.ItemCount; i++)
            {
                var seconds = _clock.GetItemMetadata(i).AsInt32();
                _clock.SetItemText(i, seconds == 0 ? UiLocalization.Text("lobby.form.clock_none")
                    : UiLocalization.Text("lobby.form.clock_minutes", seconds / 60));
            }
        RefreshFormatLanguage();
        RefreshRoomPreferencesNotice();
        RefreshOpeningHandAssistChoice();
        RefreshSeatingLanguage();
        RefreshBotSeatsLanguage();
    }

    private void RefreshFormatLanguage()
    {
        foreach (var choice in new[] { _game, _filter })
        {
            if (choice is null) continue;
            for (var i = 0; i < choice.ItemCount; i++)
            {
                var id = choice.GetItemMetadata(i).AsString();
                choice.SetItemText(i, choice == _filter && i == 0
                    ? UiLocalization.Text("lobby.format.all") : FrontendStyle.FormatName(id));
            }
        }
        if (_format is not null)
            for (var i = 0; i < _format.ItemCount; i++)
                _format.SetItemText(i, FrontendStyle.ArrangementName(_format.GetItemMetadata(i).AsString()));
        foreach (var row in _rows.Values) row.RefreshFormatLanguage();
        RefreshJoinDialogLanguage();
        RefreshFormatTooltips();
    }

    private void RefreshFormatTooltips()
    {
        foreach (var choice in new[] { _game, _filter, _format })
            if (choice is not null)
                choice.TooltipText = choice.Selected >= 0 ? choice.GetItemText(choice.Selected) : "";
    }

    public override void _Notification(int what)
    {
        if (what == NotificationVisibilityChanged && !IsVisibleInTree()) CancelRoomPreferencesRecovery();
        if (what == NotificationTranslationChanged && _mulligan is not null)
            Callable.From(RefreshMulliganLanguage).CallDeferred();
        if (what == NotificationTranslationChanged && _model is not null)
            Callable.From(RefreshLobbyDynamicLanguage).CallDeferred();
    }

    /// <summary>
    /// Re-renders the texts <see cref="Apply"/> composes with <c>UiLocalization.Text</c> and that
    /// therefore do not switch on their own the way a Control whose Text is a plain key does.
    /// </summary>
    private void RefreshLobbyDynamicLanguage()
    {
        if (!IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion() || _model is null) return;
        _signOut.Text = _model.AuthenticatedAccount is null
            ? UiLocalization.Text("lobby.sign_out.switch") : UiLocalization.Text("lobby.sign_out.sign_out");
        ApplyDecks();
        FilterRows();
    }
}
