// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Presentation;

namespace TCGEngine.Client;

public partial class App
{
    private Window? _hostProgressWindow;
    private Label? _hostProgressDescription;

    private void SetHostProgress(string key)
    {
        if (_hostProgressDescription is { } label && IsInstanceValid(label) && label.IsInsideTree())
            label.Text = key;
    }

    private async Task<bool> WaitForHostedSessionAsync()
    {
        var connection = _connection;
        var generation = _connectionGeneration;
        var waiting = System.Diagnostics.Stopwatch.StartNew();
        // A WebSocket upgrade is not a successful Hello. Keep feedback visible until
        // the authoritative welcome is processed by the existing main-thread inbox.
        while (!_closing && IsInsideTree() && generation == _connectionGeneration
            && ReferenceEquals(connection, _connection) && CanInviteHostedServer
            && (connection!.SessionId.Length == 0 || _model.SessionId != connection.SessionId))
        {
            if (waiting.Elapsed >= TimeSpan.FromSeconds(60)) // a phone's first start is slow
                throw new TimeoutException(Localization.UiLocalization.Text("hosting.progress.timeout"));
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        if (_closing || !IsInsideTree() || generation != _connectionGeneration
            || !ReferenceEquals(connection, _connection)) return false;
        if (!CanInviteHostedServer || connection is null || connection.SessionId.Length == 0
            || _model.SessionId != connection.SessionId)
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(connection?.LastError)
                ? Localization.UiLocalization.Text("hosting.status.failed") : connection.LastError);
        return true;
    }

    private void ShowHostProgress()
    {
        if (_hostProgressWindow is { } existing && IsInstanceValid(existing)) return;
        var (window, body) = FrontendStyle.Dialog("HostStarting", "hosting.progress.title", new Vector2I(460, 190), 16);
        _hostProgressWindow = window;
        AddChild(window);
        DimBehind(window);
        body.AddChild(FrontendStyle.Heading("hosting.progress.title", 26, true));
        _hostProgressDescription = FrontendStyle.Text("hosting.progress.description", 16, FrontendStyle.Sage, true);
        body.AddChild(_hostProgressDescription);
        body.AddChild(new ProgressBar { Name = "HostStartingProgress", Indeterminate = true,
            ShowPercentage = false, CustomMinimumSize = new Vector2(0, 18) });
        // Dismissing this modal is not cancellation. Main-window close still follows
        // the existing wait-for-start/owned-server shutdown path.
        window.CloseRequested += () => window.GrabFocus();
        window.PopupCentered(new Vector2I(540, 210));
    }

    private void HideHostProgress()
    {
        var window = _hostProgressWindow;
        _hostProgressWindow = null;
        _hostProgressDescription = null;
        if (window is null || !IsInstanceValid(window)) return;
        window.Hide(); window.QueueFree();
    }
}
