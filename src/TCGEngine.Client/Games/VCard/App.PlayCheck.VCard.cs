// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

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
        if (!PlayCheckPress("OpenLesson")) return false;
        if (!await PlayCheckWaitFor(() => PlayCheckFind<Godot.BaseButton>("OpenVCardLesson") is { } lesson && lesson.IsVisibleInTree(), 20)) return false;
        await PlayCheckShot("lessons");
        if (!PlayCheckPress("TutorialBack")) return false;
        if (!await PlayCheckWaitFor(() => PlayCheckFind<Godot.BaseButton>("QuickVCardMatch") is { } quick && quick.IsVisibleInTree(), 20)) return false;
        if (!PlayCheckPress("QuickVCardMatch")) return false;
        if (!await PlayCheckWaitFor(() => PlayCheckFind<Godot.BaseButton>("StartQuickVCard") is { } start && start.IsVisibleInTree(), 20)) return false;
        await PlayCheckShot("quick-setup");
        return PlayCheckPress("StartQuickVCard") && await PlayCheckMatch();
    }
}
