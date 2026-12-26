// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

using TCGEngine.Client.Presentation;

namespace TCGEngine.Client;

/// <summary>
/// Lists the replays a server has written, and lets a player look at one.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why this exists at all.</b> The server has had <c>/replays</c> and <c>/replays/{name}</c>
/// since replays were archived. Both routes now require the active connection's private credential
/// and restrict results to actual participants, because recordings contain private history. A
/// finished match wrote its replay to a directory the player had no way to reach, and the one side
/// of criterion 3 that says "save <i>and load</i>" had no path in.
/// </para>
///
/// <para>
/// <b>The server owns the truth.</b> The list is fetched, never kept locally: a client-side list
/// would go stale the moment another player finished a game on the same server.
/// </para>
///
/// <para>
/// <b>What is shown.</b> Name, size and time - the same three fields the endpoint returns. Watching a
/// replay plays it on the match screen through one seat's view (<see cref="ReplayViewer"/>); the
/// details show its header facts.
/// </para>
///
/// <para>
/// <b>This device too.</b> The servers this client starts write to its own replay folder, so the list
/// also reads that folder - with no server running, which is how a quick game against a bot is found
/// after it ended - and a replay file saved anywhere else can be opened.
/// </para>
///
/// <para>
/// <b>Failure is a line, not a crash.</b> A server that is not there, or a replay that was deleted
/// between listing and opening, is an ordinary thing to hit. Both are reported in place and the
/// list stays open.
/// </para>
/// </remarks>
public partial class App
{
    private ReplayBrowser? _replays;
    private ReplayViewer? _replayViewer;

    /// <summary>Opens the replay list, or brings the open one to the front.</summary>
    public void ShowReplayBrowser()
    {
        if (_replays is not null && GodotObject.IsInstanceValid(_replays)
            && _replays.IsInsideTree() && !_replays.IsQueuedForDeletion())
        {
            _replays.Visible = true;
            _replays.Aktualisieren();

            return;
        }

        var replayOrigin = AdresseZuHttp();
        var browser = new ReplayBrowser
        {
            ZIndex = 100,
            Basis = replayOrigin,
            ReplayAuthorization = () => _connection?.ReplayAuthorizationFor(replayOrigin),
            // Scripted checks never read the player's own replay folder.
            LocalDirectory = IsVisualCheck ? null : ReplayVerzeichnis(),
            OffersFiles = !IsVisualCheck && OS.GetName() != "Android",
        };

        _replays = browser;
        browser.Geschlossen += () =>
        {
            // A retained callback belongs to this browser, never to its replacement.
            if (!ReferenceEquals(_replays, browser)) return;
            if (GodotObject.IsInstanceValid(browser)) browser.QueueFree();

            _replays = null;
        };
        browser.WatchRequested += (json, name) =>
        {
            if (ReferenceEquals(_replays, browser)) ShowReplayViewer(json, name);
        };

        _screen.AddChild(browser);
        browser.Aktualisieren();
        // Reading the card catalogue takes a while; started now, it is usually done when a replay is picked.
    }

    /// <summary>Plays a recording on the match screen above whatever is open; closing it returns there.</summary>
    public void ShowReplayViewer(string json, string name)
    {
        if (_replayViewer is { } open && GodotObject.IsInstanceValid(open) && !open.IsQueuedForDeletion()) open.QueueFree();
        var viewer = new ReplayViewer
        {
            Name = "ReplayViewer",
            ZIndex = 110,
            RecordingJson = json,
            RecordingName = name,
            PlayerName = string.IsNullOrWhiteSpace(_model.DisplayName) ? null : _model.DisplayName,
        };
        _replayViewer = viewer;
        var browser = _replays;
        if (browser is not null && GodotObject.IsInstanceValid(browser)) browser.Visible = false;
        viewer.Closed += () =>
        {
            if (!ReferenceEquals(_replayViewer, viewer)) return;
            _replayViewer = null;
            if (GodotObject.IsInstanceValid(viewer)) viewer.QueueFree();
            if (browser is not null && GodotObject.IsInstanceValid(browser) && !browser.IsQueuedForDeletion()
                && ReferenceEquals(_replays, browser))
                browser.Visible = true;
        };
        _screen.AddChild(viewer);
    }
}
