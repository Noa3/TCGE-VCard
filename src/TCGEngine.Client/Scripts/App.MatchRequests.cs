// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Presentation;
using TCGEngine.Core;
using TCGEngine.Server;

namespace TCGEngine.Client;

public partial class App
{
    // Separate bounded slots: policy failures must never release an unrelated gameplay send.
    private sealed record PendingMatchRequest(string Id, MatchScreen Screen, PlayerView View,
        object? Connection, string LobbyId, long? PresenceRevision, DecisionId? Decision, TakeSpecialAction? SpecialAction);
    private PendingMatchRequest? _pendingMatchGameplay, _pendingMatchPolicy;

    private void TrackMatchRequest(ClientMessage message)
    {
        if (message is not (SubmitActionMessage or SubmitDecisionMessage or SetReconnectPolicyMessage)
            || string.IsNullOrWhiteSpace(message.RequestId)
            || _matchScreen is not { } screen || !IsInstanceValid(screen) || !screen.IsInsideTree()
            || screen.IsQueuedForDeletion() || screen.CurrentView is not { } view) return;
        if (message is SetReconnectPolicyMessage choice && screen.Presence?.Revision != choice.Revision) return;
        if (message is SubmitDecisionMessage answer && view.PendingDecisions.FirstOrDefault()?.Id != answer.DecisionId) return;
        var pending = new PendingMatchRequest(message.RequestId, screen, view, _connection,
            _model.Room.LobbyId, message is SetReconnectPolicyMessage policy ? policy.Revision : null,
            message is SubmitDecisionMessage submitted ? submitted.DecisionId : null,
            (message as SubmitActionMessage)?.Action as TakeSpecialAction);
        if (message is SetReconnectPolicyMessage) _pendingMatchPolicy = pending;
        else _pendingMatchGameplay = pending;
    }

    private bool IsCurrentMatchRequest(PendingMatchRequest request) =>
        !_closing && ReferenceEquals(_matchScreen, request.Screen) && ReferenceEquals(_connection, request.Connection)
        && string.Equals(_model.Room.LobbyId, request.LobbyId, StringComparison.Ordinal)
        && IsInstanceValid(request.Screen) && request.Screen.IsInsideTree() && !request.Screen.IsQueuedForDeletion();

    private void RetireMatchGameplayAfterView()
    {
        // MatchScreen owns continuity: keep the request ID only while the same submission
        // is in flight, never for a successor or after an accepted Channel conversion.
        if (_pendingMatchGameplay is not { } gameplay || !IsCurrentMatchRequest(gameplay)
            || !AwaitingRefusalFor(gameplay)) _pendingMatchGameplay = null;
    }

    private static bool AwaitingRefusalFor(PendingMatchRequest request) => request switch
    {
        { Decision: { } id } => request.Screen.AwaitingDecisionAnswer(id),
        _ => request.Screen.AwaitingServerResponse && ReferenceEquals(request.View, request.Screen.CurrentView),
    };

    private bool RejectMatchRequest(string requestId, string reason)
    {
        if (_pendingMatchGameplay is { } gameplay && string.Equals(gameplay.Id, requestId, StringComparison.Ordinal))
        {
            _pendingMatchGameplay = null;
            if (!IsCurrentMatchRequest(gameplay) || !AwaitingRefusalFor(gameplay)) return false;
            gameplay.Screen.Reject(reason);
            return true;
        }
        if (_pendingMatchPolicy is { } policy && string.Equals(policy.Id, requestId, StringComparison.Ordinal))
        {
            _pendingMatchPolicy = null;
            if (!IsCurrentMatchRequest(policy) || policy.PresenceRevision != policy.Screen.Presence?.Revision) return false;
            policy.Screen.RejectReconnectPolicy();
            return true;
        }
        return false;
    }

    private void ForgetMatchRequests()
    {
        _pendingMatchGameplay = null;
        _pendingMatchPolicy = null;
    }
}
