// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Presentation;
using TCGEngine.Core;
using TCGEngine.Server;

namespace TCGEngine.Client;

public partial class App
{
    /// <summary>Ends a separate rules program this game started, when a game module has one.</summary>
    partial void StopRulesProgram();

    private static bool IsResultCheck => IsVisualCheck && OS.GetCmdlineUserArgs().Contains("--result-visual-check");
    private static bool ChecksReturnUi => false;
    private static bool IsVisualCheck => OS.GetCmdlineUserArgs().Any(a => a == "--visual-check");
    internal event Action<ClientMessage>? VisualCommandStarted;
    internal event Action<ServerMessage>? VisualServerMessage;
    public MatchScreen? VisibleMatch => _matchScreen;
    public MatchResultScreen? VisibleResult => _screen.GetChildren().OfType<MatchResultScreen>().FirstOrDefault();
    public bool HasSession => _model.SessionId.Length > 0;
    public LobbyView VisibleRoom => _model.Room;
    public string NetworkError => _connection?.LastError ?? "";
    public string LastServerError => _model.LastError;
    public void VisualRematch() => RequestRematch();
    public void VisualTakeSeat() => _ = BeitretenAsync(_model.Room);
    public bool IsSeated => _model.MySeat >= 0;
    public void VisualLeave() => _ = SendAsync(new LeaveLobbyMessage { RequestId = NewId() });
    public override void _ExitTree() { _closing = true; ForgetChat(); CancelEntryAttempt();GetTree().Root.CloseRequested -= OnClientCloseRequested; _cardBackLifetime.Cancel(); _cardBackLifetime.Dispose(); EndReturn(); _connection?.Dispose(); StopRulesProgram(); _ = CleanupHostingAsync(); }
}
