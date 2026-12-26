// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Client.Presentation;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client;

/// <summary>
/// The puzzle step of the VCard lesson check: the table is the player's, the three hints open one after the other, a turn
/// that does not win offers the same turn again, and the lesson's own solution wins - all by pointer input.
/// </summary>
public partial class VCardLessonCheck
{
    private bool _lostOnce;
    private string? _preferred;

    private async Task Solve(PlayerId learner)
    {
        await WaitForLearnersMain(learner);
        var step = Session.Current!;
        Check(!Veil.Visible, "puzzle: no veil lies over the table");
        PanelLeavesTheTable("puzzle", learner);
        if (!_lostOnce)
        {
            _lostOnce = true;
            Check(LessonText("VCardLessonBody") == Said(step.BodyId), $"puzzle: the panel states the task ({LessonText("VCardLessonBody")})");
            foreach (var hint in step.HintIds!)
            {
                Check(Button("VCardLessonTip").IsVisibleInTree(), $"puzzle: a hint is offered ('{Button("VCardLessonTip").Text}')");
                await Click(Button("VCardLessonTip").GetGlobalRect().GetCenter());
                Check(LessonText("VCardLessonBody") == Said(hint), $"puzzle: the hint is read ({LessonText("VCardLessonBody")})");
                PanelLeavesTheTable("puzzle, " + hint, learner);
                await Shot("puzzle-" + hint.Split('.')[^1]);
            }
            Check(!Button("VCardLessonTip").IsVisibleInTree(), "puzzle: after the last hint none is offered");

            // Ending the turn as it stands loses the combat, and the match with it.
            await EndTurn(learner);
            for (var wait = 0; wait < 900 && !Session.IsStuck(Engine.Outcome, false); wait++) await Frames(2);
            await WatchShows(); await Frames(20);
            Check(LessonText("VCardLessonTitle") == UiLocalization.Text("lesson.vcard.failed_title"), $"puzzle: a lost turn is named kindly ({LessonText("VCardLessonTitle")})");
            Check(Button("VCardLessonRestart").IsVisibleInTree() && Button("VCardLessonRestart").Text == "lesson.vcard.retry" && !_progress.IsDone(_lesson.Lesson.Id),
                "puzzle: the same turn is offered again, and the lesson is not ticked");
            await Shot("puzzle-lost");
            var lost = Engine;
            await Click(Button("VCardLessonRestart").GetGlobalRect().GetCenter());
            await Frames(30);
            Check(!ReferenceEquals(lost, Engine) && Session.Current?.Id == step.Id && Engine.State.ActivePlayer == learner, "puzzle: the new try begins with the turn itself");
            Check(!Table.VCardShowPlaying && Table.StageCardsAtRest, "puzzle: the new try shows the table as it is");
            _presses = 0;
            return;
        }

        // The solution of VCardPuzzleLesson: Arielle comes forward, and what did nothing before counts for her.
        await PlayByPointer(VCardPuzzleLesson.Arielle, null);
        await PlayByPointer(VCardPuzzleLesson.HotSwap, VCardPuzzleLesson.Arielle);
        await PlayByPointer(VCardPuzzleLesson.Electrobytes, null);
        await PlayByPointer(VCardPuzzleLesson.ArielleEvolved, null);
        await Shot("puzzle-solved");
        var index = Session.Index;
        await EndTurn(learner);
        for (var wait = 0; wait < 900 && Session.Index == index; wait++) await Frames(2);
        Check(Session.Index == index + 1, "puzzle: the won combat solves it");
    }

    private static string Said(string id) => VCardTutorialText.Text(id, TranslationServer.GetLocale()) ?? VCardTutorialText.Text(id) ?? "";

    private async Task EndTurn(PlayerId learner)
    {
        await Click((Table.TutorialAnchorRect("EndTurn.P" + learner.Value) ?? throw new InvalidOperationException("puzzle: no main button")).GetCenter());
        _presses++;
        await Frames(20);
    }

    /// <summary>Plays a hand card with its round symbol, takes the place the main button names and answers its questions.</summary>
    /// <param name="prefer">The card a question should name when it can, by catalogue id.</param>
    private async Task PlayByPointer(string definition, string? prefer)
    {
        var name = definition + " " + Engine.State.Cards.GetDefinition(FindCard(definition)).Name;
        var card = FindCard(definition); var hand = Engine.State.Cards.Get(card).Zone;
        var body = Table.TableCardsOnScreen().FirstOrDefault(entry => entry["id"].AsInt64() == card.Value) ?? throw new InvalidOperationException($"puzzle: {name} has no body on screen");
        var rect = body["rect"].AsRect2(); var point = rect.Position + rect.Size * new Vector2(.5f, .3f);
        await Move(point); await Frames(8); await Click(point); await Frames(8);
        var at = Array.IndexOf(Table.ActionRingCaptions(), UiLocalization.Text("match.table.ring.play"));
        Check(at >= 0, $"puzzle: {name} offers its play symbol ({string.Join(" | ", Table.ActionRingCaptions())})");
        if (at < 0) return;
        await Click(Table.GetNode<CardActionRing>("TableLayer/ActionRing").Buttons[at].GetGlobalRect().GetCenter());
        await Frames(12);
        var confirm = Table.GetNode<Button>("Rail/Content/Buttons/Confirm");
        if (Table.OpenStageChoice is not null)
        {
            Check(!confirm.Disabled, $"puzzle: the main button names a place for {name} ('{confirm.Text}')");
            await Click(confirm.GetGlobalRect().GetCenter()); await Frames(12);
        }
        _preferred = prefer;
        await AnswerQuestions();
        _preferred = null;
        await Frames(20);
        Check(Engine.State.Cards.Get(card).Zone != hand, $"puzzle: {name} is played by pointer");
    }
}
