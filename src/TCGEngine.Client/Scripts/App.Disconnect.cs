// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Net;
using TCGEngine.Client.Presentation;
using TCGEngine.Server;

namespace TCGEngine.Client;

public partial class App
{
    private async void OnClientCloseRequested()
    {
        if (_closing) return;
        _closing = true;
        if (!IsResultCheck && !IsEphemeralConnection && _connection is { IsConnected:true } connection && _model.Game is { Outcome:null } && _model.MatchOver is null)
        {
            bool HasTicket()
            {
                var saved=GespeicherterRueckkehr.Laden();
                return saved.Vorhanden && saved.LobbyId==_model.Room.LobbyId && saved.ServerAddress==_adresse;
            }
            if (!HasTicket())
            {
                using var deadline=new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(2));
                try
                {
                    await connection.SendAsync(new RejoinTokenMessage { RequestId=NewId(),LobbyId=_model.Room.LobbyId },deadline.Token);
                    while (!deadline.IsCancellationRequested && !HasTicket() && IsInsideTree())
                        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                catch (Exception ex) when (ex is OperationCanceledException or System.Net.WebSockets.WebSocketException or InvalidOperationException)
                { GD.PushWarning("Rückkehr-Nachweis konnte vor dem Schließen nicht bestätigt werden."); }
            }
        }
        if (_connection is not null) await _connection.DisconnectAsync();
        await CleanupHostingAsync();
        if (IsInsideTree()) GetTree().Quit();
    }

    /// <summary>
    /// The system's Back. Left to itself the engine ends the app at once, wherever the player is: a match against the bot and an
    /// unsaved deck went without a question. Here it takes one step back, and only the start screen ends the app.
    /// </summary>
    internal void GoBack()
    {
        // Behind the loading screen the old screen is being replaced; there is nothing to go back to yet.
        if (_closing || _curtain.Active || BackKey.Step(GetTree())) return;
        if (_loginScreen is { } start && IsInstanceValid(start) && start.IsVisibleInTree()) OnClientCloseRequested();
    }

    private void ForgetFinishedTicket()
    {
        if (IsEphemeralConnection || (IsResultCheck && !ChecksReturnUi)) { _tokenGeholt=false; return; }
        var saved = GespeicherterRueckkehr.Laden();
        if (saved.LobbyId == _model.Room.LobbyId && saved.ServerAddress == _adresse) saved.Vergessen();
        _tokenGeholt = false;
    }
}
