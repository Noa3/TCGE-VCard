// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using TCGEngine.Server;

namespace TCGEngine.Client.Net;

// Message is a UI catalogue key (TCGEngine.Client.Localization.UiLocalization.Text), never player-facing
// text directly: this type is linked into TCGEngine.Client.Tests and must stay Godot-free.
public sealed class AccountRequestException(string key) : Exception(key);

// A class, not a positional record: default diagnostics must not print a bearer credential.
public sealed class AccountLoginReceipt(string name,string ticket)
{
    public string Name { get; }=name;
    public string Ticket { get; }=ticket;
}

public sealed class AccountClient : IDisposable
{
    private readonly HttpClient _http;
    public AccountClient(HttpMessageHandler? handler=null)
    {
        _http=new HttpClient(handler??OfficialServer.Handler())
            {Timeout=Timeout.InfiniteTimeSpan};
    }
    public static bool Confirms(WelcomeMessage welcome,string request,string? account)=>
        welcome.RequestId==request && !string.IsNullOrWhiteSpace(welcome.SessionId) &&
        string.Equals(welcome.AuthenticatedAccount,account,StringComparison.Ordinal) &&
        (account is null || string.Equals(welcome.DisplayName,account,StringComparison.Ordinal));

    public static Uri Endpoint(string address,string path)
    {
        if(path is not ("login" or "accounts") || !Uri.TryCreate(address,UriKind.Absolute,out var socket) ||
            socket.Scheme is not ("ws" or "wss") || socket.UserInfo.Length!=0 || socket.Query.Length!=0 || socket.Fragment.Length!=0)
            throw new AccountRequestException("account.error.invalid_address");
        if(socket.Scheme!="wss")
            throw new AccountRequestException("account.error.requires_tls");
        return new UriBuilder(socket){Scheme=socket.Scheme=="wss"?"https":"http",Port=socket.IsDefaultPort?-1:socket.Port,
            Path="/"+path,Query="",Fragment=""}.Uri;
    }
    public async Task<AccountLoginReceipt> LoginAsync(string address,string name,string password,CancellationToken token=default)
    {
        using var document=await Request(address,"login",name,password,token);
        var root=document.RootElement;
        if(!root.TryGetProperty("ok",out var ok) || ok.ValueKind!=JsonValueKind.True ||
            !root.TryGetProperty("name",out var user) || user.ValueKind!=JsonValueKind.String ||
            !string.Equals(user.GetString(),name.Trim(),StringComparison.OrdinalIgnoreCase) ||
            !root.TryGetProperty("ticket",out var proof) || proof.ValueKind!=JsonValueKind.String ||
            proof.GetString() is not {Length:64} ticket || !ticket.All(Uri.IsHexDigit) ||
            !root.TryGetProperty("expiresAt",out var expiry) || expiry.ValueKind!=JsonValueKind.String ||
            !expiry.TryGetDateTimeOffset(out var expires) || expires<=DateTimeOffset.UtcNow)
            throw new AccountRequestException("account.error.login_not_confirmed");
        return new(user.GetString()!,ticket);
    }
    public async Task RegisterAsync(string address,string name,string password,CancellationToken token=default)
    {
        if(!Passwort.IstGueltig(password))throw new AccountRequestException("account.error.password_too_short");
        using var document=await Request(address,"accounts",name,password,token);
        if(!document.RootElement.TryGetProperty("name",out var user) || user.ValueKind!=JsonValueKind.String ||
            !string.Equals(user.GetString(),name.Trim(),StringComparison.OrdinalIgnoreCase))
            throw new AccountRequestException("account.error.registration_not_confirmed");
    }
    private async Task<JsonDocument> Request(string address,string path,string name,string password,CancellationToken token)
    {
        var uri=Endpoint(address,path);
        if(!Name.IstGueltig(name.Trim()))throw new AccountRequestException("account.error.invalid_name");
        if(string.IsNullOrEmpty(password) || password.Length>1024)throw new AccountRequestException("account.error.password_too_long");
        var json=JsonSerializer.Serialize(new{name=name.Trim(),password});
        if(Encoding.UTF8.GetByteCount(json)>4096)throw new AccountRequestException("account.error.request_too_large");
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(TimeSpan.FromSeconds(8));
        using var request=new HttpRequestMessage(HttpMethod.Post,uri){Content=new StringContent(json,Encoding.UTF8,"application/json")};
        request.Headers.CacheControl=new(){NoStore=true};
        try
        {
            using var response=await _http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,deadline.Token).ConfigureAwait(false);
            if(!response.IsSuccessStatusCode && path=="accounts" && (int)response.StatusCode==400 && await NameRefused(response,deadline.Token))
                throw new AccountRequestException("account.error.name_not_allowed");
            if(!response.IsSuccessStatusCode)throw new AccountRequestException((int)response.StatusCode switch {
                401=>"account.error.bad_credentials",429=>"account.error.too_many_attempts",
                403=>"account.error.tls_required",
                400 when path=="accounts"=>"account.error.name_taken_or_invalid",
                >=300 and <400=>"account.error.redirected",
                _=>"account.error.not_confirmed_generic"});
            await using var stream=await response.Content.ReadAsStreamAsync(deadline.Token).ConfigureAwait(false);
            var bytes=new byte[4097];var length=0;
            while(length<bytes.Length){var read=await stream.ReadAsync(bytes.AsMemory(length),deadline.Token).ConfigureAwait(false);if(read==0)break;length+=read;}
            if(length>4096)throw new AccountRequestException("account.error.response_too_large");
            var document=JsonDocument.Parse(bytes.AsMemory(0,length));
            if(document.RootElement.ValueKind==JsonValueKind.Object)return document;
            document.Dispose();throw new AccountRequestException("account.error.response_invalid");
        }
        catch(OperationCanceledException) when(!token.IsCancellationRequested){throw new AccountRequestException("account.error.timeout");}
        catch(Exception ex) when(ex is HttpRequestException or IOException or JsonException)
        {throw new AccountRequestException("account.error.unreachable");}
    }
    // Only the server's own code is read; no word of the body is ever shown.
    private static async Task<bool> NameRefused(HttpResponseMessage response,CancellationToken token)
    {
        try
        {
            await using var stream=await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            var bytes=new byte[1025];var length=0;
            while(length<bytes.Length){var read=await stream.ReadAsync(bytes.AsMemory(length),token).ConfigureAwait(false);if(read==0)break;length+=read;}
            if(length>1024)return false;
            using var document=JsonDocument.Parse(bytes.AsMemory(0,length));
            return document.RootElement.ValueKind==JsonValueKind.Object && document.RootElement.TryGetProperty("code",out var code)
                && code.ValueKind==JsonValueKind.String && code.GetString()=="name_not_allowed";
        }
        catch(Exception ex) when(ex is JsonException or IOException or HttpRequestException){return false;}
    }
    public void Dispose()=>_http.Dispose();
}
