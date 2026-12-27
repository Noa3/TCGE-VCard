// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Client.Presentation;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client;

/// <summary>
/// The ways out of a running lesson (<c>--vcard-interrupt</c>): the language changes in the middle of a step, the learner
/// skips the rest and plays on freely, starts again from the first page, and leaves.
/// </summary>
public partial class VCardLessonCheck
{
    private async Task Interrupt()
    {
        var learner = Engine.State.Players[0].Id;
        while (Session.Current is { Kind: VCardTutorialKind.Read })
        {
            var page = Session.Index;
            await Click(Button("VCardLessonNext").GetGlobalRect().GetCenter());
            if (Session.Index != page + 1) throw new InvalidOperationException($"Next did not turn page {page}");
        }
        // A page that only watches goes on by itself; the language changes on one that waits for the learner.
        for (var limit = Time.GetTicksMsec() + 60000; Session.Current is { Kind: VCardTutorialKind.Event } && Time.GetTicksMsec() < limit;) await Frames(2);
        var step = Session.Current!;
        var index = Session.Index;
        var chosen = TranslationServer.GetLocale();

        foreach (var locale in new[] { "en", "es", "ja", "zh_CN", "de" })
        {
            TranslationServer.SetLocale(locale);
            await Frames(20);
            Check(Session.Index == index, $"{locale}: the language change keeps the lesson at its step");
            Check(LessonText("VCardLessonTitle") == VCardTutorialText.Text(step.TitleId, locale), $"{locale}: the title follows the language ({LessonText("VCardLessonTitle")})");
            Check(LessonText("VCardLessonBody") == VCardTutorialText.Text(step.BodyId, locale), $"{locale}: the text follows the language");
            LookAt(step);
            await Shot("language-" + locale);
        }
        TranslationServer.SetLocale(chosen);
        await Frames(10);

        await Click(Button("VCardLessonSkip").GetGlobalRect().GetCenter());
        await Frames(20);
        Check(!Veil.Visible, "skip: the veil lifts");
        Check(LessonText("VCardLessonTitle") == UiLocalization.Text("lesson.vcard.free_title"), "skip: the panel says that the match is played freely");
        Check(!Button("VCardLessonSkip").IsVisibleInTree() && Button("VCardLessonRestart").IsVisibleInTree() && Button("VCardLessonLeave").IsVisibleInTree(),
            "skip: the panel offers to start again or to leave");
        Check(!_progress.IsDone(_lesson.Lesson.Id), "skip: a skipped lesson is not ticked as done");
        await Shot("skipped");
        PanelLeavesTheTable("skip", learner);

        // The match goes on under the player's own hand: a turn ends with the main button and the bot answers with its own.
        await WaitForLearnersMain(learner);
        var before = (Engine.State.ActivePlayer, Engine.State.PriorityPlayer, Engine.State.Phase);
        await Click((Table.TutorialAnchorRect("EndTurn.P" + learner.Value) ?? throw new InvalidOperationException("skip: no main button")).GetCenter());
        Check((Engine.State.ActivePlayer, Engine.State.PriorityPlayer, Engine.State.Phase) != before, "skip: the main button ends the turn");
        // On its way the bot may play something the learner can answer; that window is the learner's to pass.
        // The bot thinks in seconds, so this waits by the clock: a fast machine draws thousands of frames in one of its pauses.
        // The learner's own Turn End still runs right after the click, so the hand-over comes first and the way back second.
        var deadline = Time.GetTicksMsec() + 60000;
        while (Time.GetTicksMsec() < deadline && Engine.Outcome is null && Engine.State.ActivePlayer == learner) await Frames(2);
        // The lesson's turn is the round's last one: in the shortest format its combat ends the match.
        Check(Engine.Outcome is not null || Engine.State.ActivePlayer != learner, "skip: the turn goes to the bot, or its combat ends the match");
        while (Time.GetTicksMsec() < deadline && Engine.Outcome is null && !_lesson.LearnerAsked && Engine.State.PriorityPlayer != learner) await Frames(2);
        await Frames(20);
        await Shot("free-play");
        var state = $"active P{Engine.State.ActivePlayer.Value}, priority P{Engine.State.PriorityPlayer.Value}, phase {Engine.State.Phase}, questions {Engine.State.PendingDecisions.Count}";
        Check(Engine.Outcome is not null || _lesson.LearnerAsked || Engine.State.PriorityPlayer == learner, $"skip: the bot plays its turn and hands back ({state})");
        if (Engine.State.PriorityPlayer == learner && Engine.State.ActivePlayer != learner && !_lesson.LearnerAsked)
        {
            var main = Table.TutorialAnchorRect("EndTurn.P" + learner.Value);
            Check(main is { } rect && !Panel.GetGlobalRect().HasPoint(rect.GetCenter()), $"skip: the button that passes the window is in reach ({state})");
            if (main is { } pass) await Click(pass.GetCenter());
            Check((Engine.State.ActivePlayer, Engine.State.PriorityPlayer) != (Engine.State.Players[1].Id, learner) || Engine.State.PendingDecisions.Count > 0, "skip: the main button passes the window");
        }

        if (Engine.Outcome is not null)
        {
            // The match a skipped lesson leaves behind ends like any other: the panel says who won, shows the points and leads on.
            await Frames(30);
            var won = Engine.Outcome == MatchOutcome.PlayerAWin;
            Check(_lesson.FreePlayOver && LessonText("VCardLessonTitle") == UiLocalization.Text(won ? "lesson.vcard.over_won_title" : Engine.Outcome == MatchOutcome.PlayerBWin
                ? "lesson.vcard.over_lost_title" : "lesson.vcard.over_draw_title"), $"skip: the end of the match is said ({Engine.Outcome}: {LessonText("VCardLessonTitle")})");
            Check(Panel.IsVisibleInTree() && LessonText("VCardLessonBody").Length > 0 && Label("VCardLessonBody").IsVisibleInTree() && Veil.Visible && Veil.Holes.Count == 2, "skip: the result stands in the middle, both seats' points stay lit");
            Check(Button("VCardLessonPlayBot").IsVisibleInTree() && Button("VCardLessonNextLesson").IsVisibleInTree() && Button("VCardLessonRestart").IsVisibleInTree() && Button("VCardLessonLeave").IsVisibleInTree(),
                "skip: the next lesson, a match against the bot, another try and the way out are offered");
            Check(!_progress.IsDone(_lesson.Lesson.Id), "skip: a match played after skipping does not tick the lesson");
            await Shot("free-play-over");
        }

        var skipped = Engine;
        await Click(Button("VCardLessonRestart").GetGlobalRect().GetCenter());
        await Frames(30);
        Check(!ReferenceEquals(skipped, Engine) && Session.Index == 0, "restart: a new match on the first page");
        Check(_lesson.GetChildren().OfType<MatchScreen>().Count(table => !table.IsQueuedForDeletion()) == 1, "restart: exactly one table is left");
        Check(!Label("VCardLessonHint").Visible, "restart: no hint of the old match is left");
        LookAt(Session.Current!);
        await Click(Button("VCardLessonNext").GetGlobalRect().GetCenter());
        Check(Session.Index == 1, "restart: the first page turns");
        await Shot("restarted");

        var left = 0;
        _lesson.Finished += () => left++;
        await Click(Button("VCardLessonLeave").GetGlobalRect().GetCenter());
        Check(left == 1, $"leave: one click leaves the lesson once ({left})");
        Check(!_progress.IsDone(_lesson.Lesson.Id), "leave: a lesson left half way is not ticked as done");
    }

    /// <summary>While the match is the player's, the lesson's panel covers nothing that is played with.</summary>
    private void PanelLeavesTheTable(string when, PlayerId learner)
    {
        var panel = Panel.GetGlobalRect();
        var needed = Table.TableCardsOnScreen().Select(entry => entry["rect"].AsRect2())
            .Concat(Enumerable.Range(0, 5).SelectMany(slot => new[] { 0, 1 }.Select(seat => Table.TutorialAnchorRect($"Backstage.P{Engine.State.Players[seat].Id.Value}.{slot}"))).OfType<Rect2>())
            .Concat(new[] { Table.TutorialAnchorRect("EndTurn.P" + learner.Value) }.OfType<Rect2>()).ToArray();
        Check(needed.Length > 10 && !needed.Any(area => area.Intersects(panel)), $"{when}: the panel covers no card, no Backstage Spot and not the main button ({panel}, {needed.Length} areas)");
        Check(GetViewport().GetVisibleRect().Encloses(panel), $"{when}: the panel is on screen");
    }

    private Label Label(string name) => (Label)Panel.FindChild(name, true, false);

    private string LessonText(string name) => Label(name).Text;
}
