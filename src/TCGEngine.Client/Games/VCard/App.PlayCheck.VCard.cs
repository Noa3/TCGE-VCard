// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client;

/// <summary>The VCard part of <c>--play-check</c>: a look at the lessons, then the quick match as a new player starts it, played to its result.</summary>
public partial class App
{
    private async Task<bool> PlayCheckVCard()
    {
        // A first start asks about the card pictures; the check says no, so it loads nothing from the publisher's servers.
        if (!TCGEngine.Client.Presentation.ClientPreferences.Load().PicturesAnswered
            && await PlayCheckWaitFor(() => PlayCheckFind<Godot.BaseButton>("PicturesQuestionNo") is { } no && no.IsVisibleInTree(), 15))
        {
            await PlayCheckShot("pictures-question");
            if (!PlayCheckPress("PicturesQuestionNo")) return false;
            await PlayCheckWait(500);
        }
        // The menu's line about the pictures opens their own window, with the switch in it.
        if (await PlayCheckWaitFor(() => PlayCheckFind<Godot.BaseButton>("PicturesProgress") is { } line && line.IsVisibleInTree(), 10))
        {
            await PlayCheckShot("menu-pictures-line");
            if (!PlayCheckPress("PicturesProgress")) return false;
            if (!await PlayCheckWaitFor(() => PlayCheckFind<Godot.BaseButton>("PicturesWindowClose") is { } close && close.IsVisibleInTree(), 5)) return false;
            await PlayCheckShot("pictures-window");
            if (!PlayCheckPress("PicturesWindowClose")) return false;
            await PlayCheckWait(500);
        }
        // --play-check-server=ws://...: the match is played on a running server, so a check can take the line away and give it back.
        // --play-check-server=official: the server this build names, reached as a player does, over the form.
        if (PlayCheckArg("play-check-server") is { Length: > 0 } address)
        {
            if (address != "official") await ConnectAsync(address, ClientEdition.DefaultPlayerName + " " + NewId()[..4]);
            else
            {
                if (Net.OfficialServer.Current is null) { GD.Print("PLAY_CHECK: this build names no official server"); return false; }
                // The form is open already when a saved sign-in is being tried; its tile would close it then.
                if (PlayCheckFind<Godot.BaseButton>("ConnectServer") is not { } connect || !connect.IsVisibleInTree())
                    if (!PlayCheckPress("OpenOnline")) return false;
                await PlayCheckWait(1200);
                await PlayCheckShot("online");
                if (PlayCheckFind<Godot.LineEdit>("ServerAddress") is { } field && field.IsVisibleInTree()) { GD.Print("PLAY_CHECK: the form shows an address"); return false; }
                if (!PlayCheckPress("ConnectServer")) return false;
                if (await PlayCheckWaitFor(() => _model.SessionId.Length > 0 && _lobbyScreen is not null, 30)) { await PlayCheckWait(2500); await PlayCheckShot("official-lobby"); }
            }
            if (!await PlayCheckWaitFor(() => _model.SessionId.Length > 0, 20)) { GD.Print("PLAY_CHECK: no session on ", address); return false; }
            var setup = StartQuickVCardMatchAsync("vcard-standard", new(TCGEngine.Games.VCard.VCardStarterDecks.WaterId), new(TCGEngine.Games.VCard.VCardStarterDecks.FireId), false);
            await Task.WhenAny(setup, Task.Delay(TimeSpan.FromSeconds(60)));
            if (!setup.IsCompletedSuccessfully) { GD.Print("PLAY_CHECK: the match was not set up: ", setup.Exception?.GetBaseException().Message ?? "no answer"); return false; }
            return await PlayCheckMatch();
        }
        if (!PlayCheckPress("OpenLesson")) return false;
        if (!await PlayCheckWaitFor(() => PlayCheckFind<Godot.BaseButton>("OpenVCardLesson") is { } lesson && lesson.IsVisibleInTree(), 20)) return false;
        await PlayCheckShot("lessons");
        if (!PlayCheckPress("OpenVCardLesson")) return false;
        if (!await PlayCheckWaitFor(() => PlayCheckFind<Godot.BaseButton>("VCardLessonNext") is { } next && next.IsVisibleInTree(), 180)) return false;
        await PlayCheckWait(3000);
        await PlayCheckShot("lesson");
        if (!PlayCheckPress("VCardLessonLeave")) return false;
        if (!await PlayCheckWaitFor(() => PlayCheckFind<Godot.BaseButton>("OpenVCardLesson") is { } lesson && lesson.IsVisibleInTree(), 30)) return false;
        // The menus' song comes back before the match lets it go again.
        await PlayCheckWait(2500);
        if (!PlayCheckPress("TutorialBack")) return false;
        if (!await PlayCheckWaitFor(() => PlayCheckFind<Godot.BaseButton>("QuickVCardMatch") is { } quick && quick.IsVisibleInTree(), 20)) return false;
        if (!PlayCheckPress("QuickVCardMatch")) return false;
        if (!await PlayCheckWaitFor(() => PlayCheckFind<Godot.BaseButton>("StartQuickVCard") is { } start && start.IsVisibleInTree(), 20)) return false;
        await PlayCheckShot("quick-setup");
        return PlayCheckPress("StartQuickVCard") && await PlayCheckMatch() && await PlayCheckWayBack();
    }

    /// <summary>
    /// The ways back to the menu: from a quick match's result, and from the lobby of an own server. After each the menu
    /// must be able to start the next match, which it refuses while a server of this window still runs.
    /// </summary>
    private async Task<bool> PlayCheckWayBack()
    {
        if (!PlayCheckPress("Leave") || !await PlayCheckMenuIsFree("the result")) return false;
        if (!PlayCheckPress("StartLocalServer")) return false;
        if (!await PlayCheckWaitFor(() => PlayCheckFind<Godot.BaseButton>("ConfirmHostServer") is { } host && host.IsVisibleInTree(), 10)) return false;
        if (!PlayCheckPress("ConfirmHostServer")) return false;
        if (!await PlayCheckWaitFor(() => _lobbyScreen is not null && _hostAddressWindow is not null, 60)) return false;
        CloseHostAddress();
        await PlayCheckWait(2500);
        await PlayCheckShot("lobby");
        // Both lines say "Loading ..." until the lobby has shown the server's answer.
        foreach (var key in new[] { "lobby.rooms.loading", "lobby.decks.loading" })
            if (PlayCheckShows(_lobbyScreen!, Localization.UiLocalization.Text(key))) { Godot.GD.Print("PLAY_CHECK: the lobby still says ", key); return false; }
        if (!PlayCheckPress("MainMenu")) return false;
        if (!await PlayCheckWaitFor(() => PlayCheckFind<Godot.BaseButton>("ConfirmCloseServer") is { } close && close.IsVisibleInTree(), 5)) return false;
        await PlayCheckShot("close-server");
        if (!PlayCheckPress("ConfirmCloseServer") || !await PlayCheckMenuIsFree("the lobby")) return false;
        if (!PlayCheckPress("QuickVCardMatch")) return false;
        if (!await PlayCheckWaitFor(() => PlayCheckFind<Godot.BaseButton>("StartQuickVCard") is { } start && start.IsVisibleInTree(), 10)) return false;
        if (!PlayCheckPress("StartQuickVCard")) return false;
        var again = await PlayCheckWaitFor(() => _matchScreen is not null && _model.Game is not null && _matchOver is null, 120);
        Godot.GD.Print("PLAY_CHECK: second match started ", again);
        await PlayCheckWait(2000);
        await PlayCheckShot("second-match");
        return again;
    }

    private async Task<bool> PlayCheckMenuIsFree(string from)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var free = await PlayCheckWaitFor(() => _loginScreen is { } menu && IsInstanceValid(menu) && menu.IsVisibleInTree()
            && _server is null && !_serverGestoppt && !IsConnected, 30);
        Godot.GD.Print("PLAY_CHECK: menu after ", from, " free=", free, " after ", clock.ElapsedMilliseconds, " ms");
        await PlayCheckShot("menu-after-" + (from == "the lobby" ? "lobby" : "result"));
        return free;
    }

    private static bool PlayCheckShows(Godot.Node node, string text) =>
        node is Godot.Label { Visible: true } label && (label.Text == text || label.Tr(label.Text) == text)
        || node.GetChildren().Any(child => PlayCheckShows(child, text));
}
