// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using System.Threading;
using TCGEngine.Client.Net;
using TCGEngine.Client.Presentation;
using TCGEngine.Server;

namespace TCGEngine.Client;

public partial class App
{
    private CancellationTokenSource? _entryRequest;
    private long _entryGeneration;
    private string? _helloRequestId,_expectedAccount;
    private bool _preferAccountEntry;
    // A non-record type prevents default diagnostics from exposing its password.
    private sealed class PendingRemember(string address, string name, string password)
    {
        public string Address { get; } = address;
        public string Name { get; } = name;
        public string Password { get; } = password;
    }
    private PendingRemember? _rememberAfterWelcome;
    private void PersistConfirmedAccount()
    {
        var pending = _rememberAfterWelcome; _rememberAfterWelcome = null;
        if (IsVisualCheck || _expectedAccount is null) return;
        if (pending is { } entry && RememberedAccountSecret.Save(entry.Address, entry.Name, entry.Password))
        {
            if (!GespeicherteAnmeldung.Save(entry.Name, entry.Address, true, true))
                RememberedAccountSecret.Forget(entry.Address, entry.Name);
        }
        else
        {
            GespeicherteAnmeldung.Save("", "", false, true);
            if (pending is not null) GD.PushWarning("Automatic account sign-in could not be saved.");
        }
    }
    /// <summary>What the online form starts with: the saved server, else the last one, but never the server of a match on this device that is over.</summary>
    private string EntryAddress(GespeicherteAnmeldung saved) =>
        saved.Adresse.Length > 0 ? saved.Adresse
        : OfficialServer.Current is not null && Uri.TryCreate(_adresse, UriKind.Absolute, out var last) && last.IsLoopback ? ConnectTargets.Default.Address! : _adresse;

    /// <summary>The name the form offers. Where everybody meets, the plain default is taken as soon as one person kept it.</summary>
    private string EntryName(GespeicherteAnmeldung saved) =>
        saved.Name.Length > 0 ? saved.Name : _name.Length > 0 && _name != ConnectTargets.OwnServerGuest ? _name
        : ClientEdition.DefaultPlayerName + (OfficialServer.Current is null ? "" : " " + System.Security.Cryptography.RandomNumberGenerator.GetInt32(1000, 10000));

    private async Task AutoAccountAsync(LoginScreen screen, GespeicherteAnmeldung saved)
    {
        // Exact saved destination only; AccountClient enforces TLS before sending a secret.
        var secret = RememberedAccountSecret.Load(saved.Adresse, saved.Name);
        if (secret is null) { screen.ShowNotice("account.saved_login_unavailable", true); return; }
        screen.SetBusy(true, "account.busy_signing_in_saved");
        await AccountFromScreenAsync(screen, saved.Adresse, saved.Name, secret);
    }

    private void CancelEntryAttempt()
    {
        _rememberAfterWelcome = null;
        ++_entryGeneration;_entryRequest?.Cancel();_entryRequest=null;
        if(_helloRequestId is not null || _connecting)
        {
            ++_connectionGeneration;_connection?.Dispose();_model.Disconnected();_connecting=false;
        }
        _helloRequestId=null;_expectedAccount=null;
    }
    private void SignOutFromLobby()
    {
        if(_model.IsInRoom || _model.IsPlaying)return;
        ForgetChat();
        _preferAccountEntry=_model.AuthenticatedAccount is not null;
        ++_connectionGeneration;_connection?.Dispose();_model.Disconnected();
        var forgotten = IsVisualCheck || GespeicherteAnmeldung.Save("", "", false, false);
        ShowConnect(allowAutoConnect:false);
        if (!forgotten)
            _loginScreen?.ShowNotice("account.sign_out_partial", true);
    }
    /// <summary>Back to the main menu. Unlike signing out, this keeps the saved account and address.</summary>
    /// <remarks>
    /// The server of a quick match ends with it: while one runs, the menu refuses the next quick match. A server opened for
    /// friends may have players in its rooms, so closing that one is asked first.
    /// </remarks>
    private void LeaveLobbyForMenu()
    {
        if(_model.IsInRoom || _model.IsPlaying)return;
        if(CanInviteHostedServer && !IsEphemeralConnection)AskToCloseServer();
        else ReturnToMenu();
    }
    private void ReturnToMenu()
    {
        var ownServer=_server is not null && (IsEphemeralConnection || CanInviteHostedServer);
        ForgetChat();
        _preferAccountEntry=_model.AuthenticatedAccount is not null;
        ++_connectionGeneration;_connection?.Dispose();_model.Disconnected();
        ShowConnect(allowAutoConnect:false);
        if(ownServer)_ = CleanupHostingAsync();
    }
    private void AskToCloseServer()
    {
        if(_lobbyScreen is not { } lobby || !IsInstanceValid(lobby) || lobby.FindChild("CloseServer",true,false) is not null)return;
        var (window,body,actions)=FrontendStyle.SetupDialog("CloseServer","hosting.close.title","hosting.close.title",28);
        lobby.AddChild(window);FrontendStyle.Dim(lobby,window);
        body.AddChild(FrontendStyle.Text("hosting.close.description",16,FrontendStyle.Sage,true));
        var close=FrontendStyle.Action("hosting.close.confirm");close.Name="ConfirmCloseServer";FrontendStyle.StyleDanger(close);
        close.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;close.CustomMinimumSize=new Vector2(0,50);actions.AddChild(close);
        var stay=FrontendStyle.Action("common.cancel");stay.CustomMinimumSize=new Vector2(150,50);actions.AddChild(stay);
        void Close(){window.Hide();window.QueueFree();}
        window.CloseRequested+=Close;stay.Pressed+=Close;
        close.Pressed+=()=>{if(window.IsQueuedForDeletion() || _model.IsInRoom || _model.IsPlaying)return;Close();ReturnToMenu();};
        window.PopupCentered(new Vector2I(620,360));stay.GrabFocus();
    }
    private void RejectEntry(string message)
    {
        CancelEntryAttempt();
        if(_loginScreen is { } screen && IsInstanceValid(screen) && screen.IsInsideTree())
        {screen.SetBusy(false);screen.ShowNotice(message,true);}
    }
    private bool CurrentEntry(LoginScreen screen,long generation)=>generation==_entryGeneration && !_closing &&
        IsInstanceValid(this) && IsInsideTree() && ReferenceEquals(screen,_loginScreen) && IsInstanceValid(screen) && screen.IsInsideTree();

    private async Task AccountFromScreenAsync(LoginScreen screen,string address,string name,string password,bool register=false)
    {
        CancelEntryAttempt();_preferAccountEntry=true;
        var generation=_entryGeneration;
        using var cancellation=new CancellationTokenSource();_entryRequest=cancellation;
        var created=false;
        try
        {
            using var client=new AccountClient();
            // A new account is signed in with what was just typed: asking for the same password a second time only confuses.
            if(register)
            {
                await client.RegisterAsync(address,name,password,cancellation.Token);
                if(!CurrentEntry(screen,generation))return;
                created=true;
                screen.SetBusy(true,"account.busy_signing_in_new");
            }
            var receipt=await client.LoginAsync(address,name,password,cancellation.Token);
            if(!CurrentEntry(screen,generation))return;
            // Persist only after the correlated Welcome confirms the account, never on HTTP success alone.
            if (!IsVisualCheck)
                _rememberAfterWelcome = screen.RememberAccount ? new PendingRemember(address, receipt.Name, password) : null;
            screen.SetBusy(true,"account.busy_confirming_session");
            await ConnectAsync(address,receipt.Name,receipt);
        }
        catch(AccountRequestException ex){if(CurrentEntry(screen,generation)){screen.SetBusy(false);screen.ShowNotice(created?"account.created_sign_in_failed":ex.Message,true);if(created)screen.SetAccountMode(true);}}
        catch(OperationCanceledException){if(CurrentEntry(screen,generation)){screen.SetBusy(false);screen.ShowNotice("account.request_canceled",true);}}
        finally{if(ReferenceEquals(_entryRequest,cancellation))_entryRequest=null;}
    }
}
