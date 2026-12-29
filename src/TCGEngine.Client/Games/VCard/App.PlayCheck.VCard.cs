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
        if (PlayCheckArg("play-check-server") is { Length: > 0 } address)
        {
            await ConnectAsync(address, ClientEdition.DefaultPlayerName + " " + NewId()[..4]);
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
        return PlayCheckPress("StartQuickVCard") && await PlayCheckMatch();
    }
}
