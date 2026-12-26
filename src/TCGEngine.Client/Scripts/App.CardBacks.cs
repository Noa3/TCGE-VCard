// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Presentation;
using TCGEngine.Server;

namespace TCGEngine.Client;

public partial class App
{
    private CardBackDialog? _cardBackDialog;
    private string _cardBackSyncKey = "";
    private string _pendingCardBackRequest = "";
    private readonly CancellationTokenSource _cardBackLifetime = new();

    private void ShowCardBackDialog()
    {
        if (IsInstanceValid(_cardBackDialog)) return;
        _cardBackDialog = new CardBackDialog { ZIndex = FrontendStyle.DialogLayer, Publish = rgb => _ = PublishCardBackAsync(rgb) };
        _screen.ProcessMode = ProcessModeEnum.Disabled;
        _cardBackDialog.TreeExiting += () => { if (IsInstanceValid(_screen)) _screen.ProcessMode = ProcessModeEnum.Inherit; };
        AddChild(_cardBackDialog);
        if (!_model.SupportsCardBacks)
            _cardBackDialog.SetStatus(Localization.UiLocalization.Text("card_back.server_unsupported_local_only"));
    }

    private void SyncCardBacks()
    {
        // A rematch retains the room but releases human seats. Unseated clients cannot
        // read or publish room backs; refresh again only after an accepted seat join.
        var key = _model.IsInRoom && _model.MySeat >= 0
            ? $"{_model.SessionId}/{_model.Room.LobbyId}/{_model.MySeat}" : "";
        if (key == _cardBackSyncKey) return;
        _cardBackSyncKey = key;
        _pendingCardBackRequest = "";
        if (!_model.SupportsCardBacks || key.Length == 0) return;
        _ = SyncCardBacksAsync();
    }

    private async Task SyncCardBacksAsync()
    {
        try
        {
            await PublishCardBackAsync(CardBackStore.Load());
        }
        catch (Exception ex) { Zeile(Localization.UiLocalization.Text("card_back.sync_failed", ex.Message), MatchStyle.Danger); }
    }

    private async Task PublishCardBackAsync(byte[]? rgb)
    {
        if (!_model.SupportsCardBacks || !_model.IsInRoom || _model.MySeat < 0)
        {
            if (IsInstanceValid(_cardBackDialog)) _cardBackDialog!.SetStatus(Localization.UiLocalization.Text(_model.SupportsCardBacks
                ? "card_back.saved_awaiting_seat"
                : "card_back.saved_server_unsupported"));
            return;
        }
        var request = NewId();
        _pendingCardBackRequest = request;
        if (IsInstanceValid(_cardBackDialog)) _cardBackDialog!.SetStatus(Localization.UiLocalization.Text("card_back.saved_awaiting_confirmation"), busy: true);
        try
        {
            if (_connection is null || !_connection.IsConnected) throw new InvalidOperationException(Localization.UiLocalization.Text("common.not_connected"));
            await _connection.SendAsync(new SetCardBackMessage { LobbyId = _model.Room.LobbyId, RequestId = request, Rgb = rgb }, _cardBackLifetime.Token);
            await Task.Delay(TimeSpan.FromSeconds(12), _cardBackLifetime.Token);
            CardBackRejected(request, Localization.UiLocalization.Text("card_back.no_confirmation_retry"));
        }
        catch (OperationCanceledException) when (_cardBackLifetime.IsCancellationRequested) { }
        catch (Exception ex) { CardBackRejected(request, Localization.UiLocalization.Text("card_back.transfer_failed", ex.Message)); }
    }

    private void ReceiveCardBacks(CardBacksMessage message)
    {
        if (!_model.Apply(message)) return;
        _matchScreen?.SetCardBacks(_model.CardBacks);
        VisibleResult?.GetNode<MatchScreen>("Board").SetCardBacks(_model.CardBacks);
        if (message.RequestId == _pendingCardBackRequest && _pendingCardBackRequest.Length > 0)
        {
            _pendingCardBackRequest = "";
            if (IsInstanceValid(_cardBackDialog)) _cardBackDialog!.SetStatus(Localization.UiLocalization.Text("card_back.confirmed_visible"));
        }
    }

    private void CardBackRejected(string requestId, string reason)
    {
        if (requestId.Length == 0 || requestId != _pendingCardBackRequest) return;
        _pendingCardBackRequest = "";
        if (IsInstanceValid(_cardBackDialog)) _cardBackDialog!.SetStatus(reason, true);
        else Zeile(Localization.UiLocalization.Text("card_back.sync_failed", reason), MatchStyle.Danger);
    }

    private void CloseCardBackDialog()
    {
        if (IsInstanceValid(_cardBackDialog)) _cardBackDialog!.QueueFree();
        _cardBackDialog = null;
    }
}
