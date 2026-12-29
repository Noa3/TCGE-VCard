// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Presentation;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client;

/// <summary>
/// <c>--vcard-voice --lesson-voice</c>: the lesson is read aloud. The page that is shown is the one that is read, once; the two symbols switch
/// the voice off and on and say the page again; a page that goes on by itself waits for its sentence or for a press.
/// </summary>
public partial class VCardLessonCheck
{
    private VCardLessonVoice Voice => _lesson.Voice;

    private async Task<bool> Until(Func<bool> condition, double seconds)
    {
        var end = Time.GetTicksMsec() + seconds * 1000;
        while (!condition() && Time.GetTicksMsec() < end) await Frames(1);
        return condition();
    }

    private async Task ReadAloud()
    {
        var again = Button("VCardLessonVoiceAgain"); var toggle = Button("VCardLessonVoiceSwitch");
        Check(await Until(() => Voice.Speaking, 8), "The first page is read aloud");
        Check(Voice.Line?.Contains(Session.Current!.BodyId, StringComparison.Ordinal) == true, "What is read is the page that is shown: " + Voice.Line);
        Check(toggle.IsVisibleInTree() && again.IsVisibleInTree(), "The two symbols are there");
        Check(Panel.GetGlobalRect().Encloses(toggle.GetGlobalRect()) && Panel.GetGlobalRect().Encloses(again.GetGlobalRect())
            && !toggle.GetGlobalRect().Intersects(again.GetGlobalRect()), "The symbols stand inside the panel, side by side");
        await Shot("voice-on");
        Check(Voice.Started == 1, "A page is not read twice by itself");

        await Click(again.GetGlobalRect().GetCenter());
        Check(await Until(() => Voice.Started == 2 && Voice.Speaking, 3), "The repeat symbol reads the page once more");
        await Click(toggle.GetGlobalRect().GetCenter());
        Check(await Until(() => !Voice.Speaking, 1) && !Voice.On, "The speaker symbol ends the voice at once");
        Check(!again.IsVisibleInTree(), "Without a voice there is nothing to repeat");
        Check(!ClientPreferences.Load().LessonVoice, "The choice is remembered");
        await Shot("voice-off");
        await Turn();
        await Frames(40);
        Check(Voice.Started == 2, "Switched off, the next page stays silent");
        await WatchShows(); await Until(() => Session.Current is { Kind: VCardTutorialKind.Read }, 30);
        await Click(toggle.GetGlobalRect().GetCenter());
        Check(await Until(() => Voice.Speaking, 3) && Voice.Line!.Contains(Session.Current!.BodyId, StringComparison.Ordinal),
            "Switched on again, the page that is shown is read: " + Voice.Line);
        Check(ClientPreferences.Load().LessonVoice, "That is remembered as well");

        // On to a page that goes on by itself.
        for (var guard = 0; guard < 12 && Session.Current is { Kind: VCardTutorialKind.Read }; guard++) { await Turn(); await WatchShows(); }
        if (Session.Current is not { Kind: VCardTutorialKind.Event } step) { Check(false, "The lesson has a page that goes on by itself"); return; }
        Check(await Until(() => Voice.Speaking, 5), $"'{step.Id}' is read as well: " + Voice.Line);
        var index = Session.Index; var began = Time.GetTicksMsec();
        await Until(() => Session.Index != index || !Voice.Speaking, 1.8);
        Check(Session.Index == index && Voice.Speaking, "It waits for its sentence");
        await Click(new Vector2(GetViewport().GetVisibleRect().Size.X * .5f, 8));
        Check(await Until(() => !Voice.Speaking, 1), "A press ends the sentence");
        Check(await Until(() => Session.Index != index || Table.VCardShowPlaying, 12), $"and the lesson goes on ({(Time.GetTicksMsec() - began) / 1000.0:0.0} s)");
    }

    /// <summary>One press of the page's own button.</summary>
    private async Task Turn()
    {
        await Frames(12);
        await Click(Button("VCardLessonNext").GetGlobalRect().GetCenter());
        await Frames(4);
    }
}
