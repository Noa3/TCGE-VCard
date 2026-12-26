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
        try
        {
            using var client=new AccountClient();
            if(register)
            {
                await client.RegisterAsync(address,name,password,cancellation.Token);
                if(!CurrentEntry(screen,generation))return;
                screen.SetBusy(false);screen.SetAccountMode(true);screen.ShowNotice("account.created_sign_in_now",false);
            }
            else
            {
                var receipt=await client.LoginAsync(address,name,password,cancellation.Token);
                if(!CurrentEntry(screen,generation))return;
                // Persist only after the correlated Welcome confirms the account, never on HTTP success alone.
                if (!IsVisualCheck)
                    _rememberAfterWelcome = screen.RememberAccount ? new PendingRemember(address, receipt.Name, password) : null;
                screen.SetBusy(true,"account.busy_confirming_session");
                await ConnectAsync(address,receipt.Name,receipt);
            }
        }
        catch(AccountRequestException ex){if(CurrentEntry(screen,generation)){screen.SetBusy(false);screen.ShowNotice(ex.Message,true);}}
        catch(OperationCanceledException){if(CurrentEntry(screen,generation)){screen.SetBusy(false);screen.ShowNotice("account.request_canceled",true);}}
        finally{if(ReferenceEquals(_entryRequest,cancellation))_entryRequest=null;}
    }
}
