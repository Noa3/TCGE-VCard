// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Net;
using TCGEngine.Client.Presentation;
using TCGEngine.Server;

namespace TCGEngine.Client;

/// <summary>Coming back to the table by itself after the connection was lost (<see cref="MatchReturn"/> does the network part).</summary>
public partial class App
{
    private MatchReturnPanel? _returnPanel;
    private CancellationTokenSource? _returning, _returnPause;
    private bool _afterReturn;

    /// <summary>The connection of a running match is gone. True when the client goes and gets the seat back; the table then stays on the screen.</summary>
    private bool TryReturnToMatch()
    {
        if (IsEphemeralConnection || (IsResultCheck && !ChecksReturnUi) || _matchScreen is not { } table || !IsInstanceValid(table)) return false;
        var ticket = GespeicherterRueckkehr.Laden();
        if (!ticket.Vorhanden || ticket.LobbyId != _model.Room.LobbyId || ticket.ServerAddress != _adresse) return false;
        EndReturn();
        _returning = new CancellationTokenSource();
        // Nothing the dead connection still says counts, and no answer to an open request will come.
        var generation = ++_connectionGeneration;
        ForgetMatchRequests(); _pendingRejoin = null;
        _returnPanel = new MatchReturnPanel(); AddChild(_returnPanel);
        _returnPanel.RetryRequested += () => _returnPause?.Cancel();
        _returnPanel.LeaveRequested += () => { EndReturn(); LeaveLostMatch(null); };
        _ = ReturnAsync(new MatchReturn(_adresse, _name, ticket.LobbyId, ticket.Token), generation, _returning.Token);
        return true;
    }

    private async Task ReturnAsync(MatchReturn way, long generation, CancellationToken cancel)
    {
        try
        {
            for (var attempt = 0; ; attempt++)
            {
                await PauseAsync(MatchReturn.PauseBefore(attempt), cancel);
                var result = await way.TryAsync(cancel);
                if (cancel.IsCancellationRequested || _closing || !IsInsideTree() || generation != _connectionGeneration)
                { result.Seat?.Connection.Dispose(); return; }
                if (result.Refusal is { } refusal)
                {
                    EndReturn(); GespeicherterRueckkehr.Laden().Vergessen();
                    LeaveLostMatch(Localization.ServerTextLocalization.Localize(refusal));
                    return;
                }
                if (result.Seat is not { } seat) continue;
                EndReturn(); SitDownAgain(seat, generation);
                return;
            }
        }
        catch (OperationCanceledException) { /* The player left, or the program ends. */ }
    }

    /// <summary>The pause between two tries; the button and the app waking up end it early.</summary>
    private async Task PauseAsync(TimeSpan pause, CancellationToken cancel)
    {
        if (pause <= TimeSpan.Zero) return;
        using var early = CancellationTokenSource.CreateLinkedTokenSource(cancel); _returnPause = early;
        try { await Task.Delay(pause, early.Token); }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { }
        finally { if (ReferenceEquals(_returnPause, early)) _returnPause = null; }
    }

    private void SitDownAgain(MatchReturn.Back seat, long generation)
    {
        _connection?.Dispose(); _connection = seat.Connection; _tokenGeholt = false; _afterReturn = true;
        seat.Connection.StateChanged += state => _inbox.Enqueue(new ConnectionEnvelope(generation, new StateNote(state)));
        ForgetChat();
        _model.Apply(seat.Welcome);
        // From here it is the ordinary way back to a held seat: the room, then a fresh view, then a new token.
        _pendingRejoin = seat.Room.RequestId;
        Handle(seat.Room);
        seat.Attach(message => _inbox.Enqueue(new ConnectionEnvelope(generation, message)));
        if (!seat.Connection.IsConnected) ReportState(Net.ConnectionState.Disconnected);
    }

    /// <summary>After the first view of the new connection: a move whose answer was lost is either in that view, or the player may make it again.</summary>
    private void SettleAfterReturn()
    {
        if (!_afterReturn) return;
        _afterReturn = false;
        if (_matchScreen is { AwaitingServerResponse: true } table && IsInstanceValid(table)) table.Reject(Localization.UiLocalization.Text("connect.return.again"));
    }

    private void LeaveLostMatch(string? reason)
    {
        var quickMatch = IsEphemeralConnection;
        ++_connectionGeneration; _connection?.Dispose();
        _model.Disconnected(); _model.SetDeckLegalities(Array.Empty<Model.DeckLegality>()); _tokenGeholt = false; _pendingRejoin = null;
        ShowConnect(allowAutoConnect: false);
        if (quickMatch) _ = CleanupHostingAsync();
        Zeile(reason ?? Localization.UiLocalization.Text("connect.lost_retry_match"), Ui.ArenaTheme.Warning);
    }

    private void EndReturn()
    {
        _returning?.Cancel(); _returning = null;
        if (_returnPanel is not null && IsInstanceValid(_returnPanel)) _returnPanel.QueueFree();
        _returnPanel = null;
    }

    // A phone that comes back from another app: the line may be dead without anybody having noticed.
    public override void _Notification(int what)
    {
        if (what == NotificationWMGoBackRequest) GoBack();
        if (what != NotificationApplicationResumed) return;
        _returnPause?.Cancel(); _connection?.Beat();
    }
}
