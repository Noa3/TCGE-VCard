// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Net;
using Godot;
using TCGEngine.Client.Net;
using TCGEngine.Client.Presentation;
using TCGEngine.Server;

namespace TCGEngine.Client;

public partial class App
{
    private Window? _hostSetupWindow;
    private Window? _hostAddressWindow;
    private bool _hostStarting;
    private IDisposable? _hostRuntimeResolution;
    private Task _hostStartTask = Task.CompletedTask;
    private Task? _hostingCleanupTask;
    private bool CanInviteHostedServer => !_closing && !_serverGestoppt && _server is { } server
        && _connection is { IsConnected: true } connection && FriendHosting.IsHostedEndpoint(connection.Address, server.Port);

    private Task CleanupHostingAsync()
    {
        _quickMatchLifetime?.Cancel();
        return _hostingCleanupTask ??= CleanupHostingCoreAsync();
    }

    private async Task CleanupHostingCoreAsync()
    {
        try
        {
            await _hostStartTask;
            await ServerStoppenAsync();
        }
        catch (Exception ex)
        {
            GD.PushWarning("Owned hosting cleanup failed: " + ex.GetType().Name);
        }
        finally
        {
            _hostRuntimeResolution?.Dispose();
            _hostRuntimeResolution = null;
        }
    }

    private void PrepareHostRuntime()
    {
#if TOOLS
        _hostRuntimeResolution ??= AspNetCoreDebugRuntime.Attach(
            System.Runtime.Loader.AssemblyLoadContext.GetLoadContext(typeof(App).Assembly)!);
#endif
    }

    private ServerOptions HostOptions(bool allowNetwork)
    {
        var options = new ServerOptions
        {
            Host = FriendHosting.BindAddress(allowNetwork), Port = FreierPort(8787), ReplayDirectory = ReplayVerzeichnis(),
            // Slow enough to see what a bot plays. Not tied to "reduce motion": who switches that on needs the time too.
            BotPace = UiMotion.Scripted ? TimeSpan.Zero : TimeSpan.FromMilliseconds(550),
            // Only the scripted visual checks deal fixed cards; a match a player hosts never takes a seed from the wire.
            AllowClientSeed = IsVisualCheck,
        };
        const string prefix = "--hosting-check-directory=";
        var checkDirectory = IsVisualCheck ? OS.GetCmdlineUserArgs().FirstOrDefault(arg => arg.StartsWith(prefix, StringComparison.Ordinal)) : null;
        if (checkDirectory is null) return options;
        var path = checkDirectory[prefix.Length..];
        if (!Path.IsPathFullyQualified(path)) throw new ArgumentException("Hosting check storage must be an absolute directory.");
        return options with
        {
            ReplayDirectory = Path.Combine(path, "replays"), AccountFile = Path.Combine(path, "accounts.json"),
            DeckDirectory = Path.Combine(path, "decks"),
        };
    }

    /// <summary>An edition with a separate rules program may host its rooms on it; it sets <paramref name="handled"/> when it did.</summary>
    partial void HostOnRulesProgram(bool allowNetwork, ref bool handled);

    private void ShowHostChoices()
    {
        if (_hostStarting) return;
        if (_hostSetupWindow is { } existing && IsInstanceValid(existing)) { existing.GrabFocus(); return; }
        var (window, body, actions) = FrontendStyle.SetupDialog("HostSetup", "hosting.setup.title", "hosting.setup.heading", 28);
        _hostSetupWindow = window;
        AddChild(window);
        DimBehind(window);
        body.AddChild(FrontendStyle.Text("hosting.setup.description", 16, FrontendStyle.Sage, true));
        var network = new CheckBox { Name = "AllowFriendConnections", Text = "hosting.setup.allow_network", ButtonPressed = false,
            CustomMinimumSize = new Vector2(0, 40) };
        network.AddThemeFontSizeOverride("font_size", 16);
        FrontendStyle.StyleToggle(network);
        body.AddChild(network);
        body.AddChild(FrontendStyle.Text("hosting.setup.network_warning", 14, MatchStyle.Gold, true));
        var strength = BotStrengthChoice("HostBotStrength", HostedBotStrengths, QuickStartMemory.Load().BotStrength);
        body.AddChild(FrontendStyle.Field("bot_strength.label", strength));
        body.AddChild(FrontendStyle.Text("hosting.setup.bot_strength_scope", 14, MatchStyle.Muted, true));
        var start = FrontendStyle.Action("hosting.start", true); start.Name = "ConfirmHostServer";
        start.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; start.CustomMinimumSize = new Vector2(0, 50);
        start.AddThemeFontSizeOverride("font_size", 19);
        UiActionGlyphs.Apply(start, UiActionGlyph.Host);
        actions.AddChild(start);
        var cancel = FrontendStyle.Action("common.cancel"); cancel.CustomMinimumSize = new Vector2(150, 50); actions.AddChild(cancel);
        void Close()
        {
            if (ReferenceEquals(_hostSetupWindow, window)) _hostSetupWindow = null;
            window.Hide(); window.QueueFree();
        }
        window.CloseRequested += Close;
        cancel.Pressed += Close;
        start.Pressed += () =>
        {
            if (_hostStarting || _serverGestoppt || _closing || _server is not null
                || !ReferenceEquals(_hostSetupWindow, window) || !window.IsInsideTree()
                || window.IsQueuedForDeletion() || !window.Visible || start.Disabled) return;
            var botStrength = strength.Selected;
            if (botStrength < 0 || botStrength >= HostedBotStrengths.Length) return;
            var allowNetwork = network.ButtonPressed;
            var onProgram = false;
            HostOnRulesProgram(allowNetwork, ref onProgram);
            if (onProgram) { Close(); return; }
            var options = HostOptions(allowNetwork) with { BotDifficulty = HostedBotStrengths[botStrength] };
            (QuickStartMemory.Load() with { BotStrength = HostedBotStrengths[botStrength] }).Save();
            _hostStarting = true;
            Close();
            ShowHostProgress();
            _status.Text = Localization.UiLocalization.Text("hosting.status.starting");
            _status.AddThemeColorOverride("font_color", MatchStyle.Text);
            _hostingCleanupTask = null;
            _hostStartTask = HostAsync(options);
        };
        window.PopupCentered(new Vector2I(640, 410));
        start.GrabFocus();
    }

    /// <summary>Dims whichever menu screen is showing while one of the menu's windows is open above it.</summary>
    private void DimBehind(Window window)
    {
        foreach (var screen in new Control?[] { _loginScreen, _lobbyScreen })
            if (screen is not null && IsInstanceValid(screen) && screen.IsInsideTree() && !screen.IsQueuedForDeletion()
                && screen.IsVisibleInTree())
            { FrontendStyle.Dim(screen, window); return; }
    }

    private void ShowHostAddress(ServerOptions options)
    {
        if (_hostAddressWindow is { } existing && IsInstanceValid(existing)) { existing.GrabFocus(); return; }
        var network = !IPAddress.IsLoopback(options.Host);
        var (window, body, actions) = FrontendStyle.SetupDialog("HostAddress", "hosting.ready.title",
            network ? "hosting.ready.network" : "hosting.ready.local", 24);
        _hostAddressWindow = window;
        AddChild(window);
        DimBehind(window);
        // What a friend can enter: the address on the internet first, once it is known, then those of this house or VPN.
        var addresses = (network ? FriendHosting.LocalJoinAddresses(options.Port) : [$"ws://127.0.0.1:{options.Port}/ws"])
            .Select(address => (Address: address, Caption: network ? Localization.UiLocalization.Text("hosting.address.home", address) : address)).ToList();
        var choice = FrontendStyle.Choice("FriendServerAddress"); body.AddChild(choice);
        var copy = FrontendStyle.Action("hosting.copy_address"); copy.Name = "CopyFriendServerAddress"; body.AddChild(copy);
        var internet = FrontendStyle.Text(network ? "hosting.address.searching" : "", 14, MatchStyle.Gold, true); internet.Name = "InternetAddressNote";
        internet.Visible = network; body.AddChild(internet);
        string? picked = null; // by the player; an answer that arrives later does not take it away
        void Fill()
        {
            choice.Clear();
            foreach (var (_, caption) in addresses) choice.AddItem(caption);
            copy.Disabled = choice.Disabled = addresses.Count == 0;
            copy.Text = "hosting.copy_address";
            if (addresses.Count > 0) choice.Select(Math.Max(0, addresses.FindIndex(entry => entry.Address == picked)));
        }
        Fill();
        choice.ItemSelected += index => { picked = addresses[(int)index].Address; copy.Text = "hosting.copy_address"; };
        copy.Pressed += () =>
        {
            if (!ReferenceEquals(window, _hostAddressWindow) || !window.Visible || window.IsQueuedForDeletion()
                || copy.Disabled || choice.Selected < 0 || choice.Selected >= addresses.Count) return;
            try
            {
                DisplayServer.ClipboardSet(addresses[choice.Selected].Address);
                copy.Text = "hosting.copied";
            }
            catch (Exception) { copy.Text = "hosting.copy_failed"; }
        };
        body.AddChild(FrontendStyle.Text(network
            ? "hosting.ready.network_help"
            : "hosting.ready.local_help", 15, MatchStyle.Muted, true));
        var close = FrontendStyle.Action("common.close", true);
        close.CustomMinimumSize = new Vector2(0, 46);
        close.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        actions.AddChild(close);
        close.Pressed += Close; window.CloseRequested += Close;
        window.PopupCentered(new Vector2I(700, 440));
        if (copy.Disabled) close.GrabFocus(); else choice.GrabFocus();
        if (network) _ = AddInternetAddress();
        void Close() { if (ReferenceEquals(_hostAddressWindow, window)) CloseHostAddress(); }

        async Task AddInternetAddress()
        {
            var found = await Net.PublicAddress.FindAsync();
            if (!ReferenceEquals(_hostAddressWindow, window) || !IsInstanceValid(window) || window.IsQueuedForDeletion()) return;
            if (found is null)
            {
                internet.Text = addresses.Count == 0 ? "hosting.ready.no_address" : "hosting.address.not_found";
                return;
            }
            var address = $"ws://{found}:{options.Port}/ws";
            addresses.RemoveAll(entry => entry.Address == address); // a device that is on the internet without a router
            addresses.Insert(0, (address, Localization.UiLocalization.Text("hosting.address.internet", address)));
            internet.Text = Localization.UiLocalization.Text("hosting.address.forward", options.Port);
            Fill();
        }
    }

    /// <summary>Puts the address window away; it is exclusive, so a match that starts behind it could not be played.</summary>
    private void CloseHostAddress()
    {
        if (_hostAddressWindow is not { } window) return;
        _hostAddressWindow = null;
        if (IsInstanceValid(window)) { window.Hide(); window.QueueFree(); }
    }
}
