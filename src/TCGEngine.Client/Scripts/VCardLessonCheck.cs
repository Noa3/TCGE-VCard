// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Client.Presentation;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client;

/// <summary>
/// Native check of the VCard lesson: the real lesson screen, the real table, played through to its last step by
/// rendered pointer input - every click goes through the veil the way a learner's would.
/// </summary>
/// <remarks>
/// <para>
/// <b>What it proves.</b> Every step's lit areas exist on the screen (no missing anchor), the panel never covers
/// them and stays on screen, a click outside the lit areas reaches nothing, and the learner can do every Act step
/// with the pointer alone: the card the step names is clicked in the hand through the veil, its round button
/// plays it, and the step moves on. One press of the end-turn button brings the combat and the point, and the lesson
/// reaches its last page. With <c>--motion</c> the entrances and the combat are shown and looked at, with
/// <c>--vcard-skip</c> as well each of them is ended by a click that does nothing else.
/// </para>
/// <para>
/// Usage: <c>--vcard-lesson-check [--vcard-lesson=1|2|3] [--motion [--vcard-skip]] [--vcard-keyboard] [--vcard-interrupt] [--vcard-voice --lesson-voice] [--vcard-language=en] [--vcard-shots=&lt;dir&gt;]</c>. Questions the cards
/// ask (a coin's target, a discard, a spot to Burn) are answered on the table by clicks and the main button. No server, no network.
/// </para>
/// </remarks>
public partial class VCardLessonCheck : Node
{
    private int _assertions, _failures;
    private string? _shots;
    private VCardLessonScreen _lesson = null!;
    private int _shot, _presses;
    private bool _keyboard, _skipShows;
    private VCardLessonProgress _progress = null!;
    private readonly HashSet<string> _askedShots = new(StringComparer.Ordinal);

    public override async void _Ready()
    {
        var arguments = OS.GetCmdlineUserArgs();
        if (!arguments.Contains("--vcard-lesson-check") || DisplayServer.GetName() == "headless") { GetTree().Quit(2); return; }
        try
        {
            const string prefix = "--vcard-shots=";
            _shots = arguments.FirstOrDefault(argument => argument.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];
            if (_shots is not null) System.IO.Directory.CreateDirectory(_shots);
            const string language = "--vcard-language=";
            UiLocalization.Initialize(arguments.FirstOrDefault(argument => argument.StartsWith(language, StringComparison.Ordinal))?[language.Length..] ?? "de");
            const string which = "--vcard-lesson=";
            var number = int.TryParse(arguments.FirstOrDefault(argument => argument.StartsWith(which, StringComparison.Ordinal))?[which.Length..], out var n) ? n : 1;
            _keyboard = arguments.Contains("--vcard-keyboard");
            _skipShows = arguments.Contains("--vcard-skip");
            var progressFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"vcard-lesson-check-{System.Environment.ProcessId}.json");
            System.IO.File.Delete(progressFile);
            _progress = new VCardLessonProgress(progressFile);
            _lesson = new VCardLessonScreen { Lesson = VCardLessons.All[number - 1], Progress = _progress };
            AddChild(_lesson);
            await WatchShows();
            await Frames(30);
            if (arguments.Contains("--vcard-voice")) await ReadAloud();
            else if (arguments.Contains("--vcard-interrupt")) await Interrupt();
            else await PlayThrough();
            if (_failures > 0) throw new InvalidOperationException($"{_failures} assertion(s) failed, {_assertions} passed");
            GD.Print($"VCARD_LESSON: PASS {_assertions} assertions; {(arguments.Contains("--vcard-voice") ? "read aloud, switched off and on, repeated" : arguments.Contains("--vcard-interrupt") ? "language change, skip, free play, restart and leave" : "the lesson played to its last step")} by pointer input through the veil, on the real rules and the real table; no server");
            GetTree().Quit(0);
        }
        catch (Exception error)
        {
            GD.PrintErr("VCARD_LESSON: FAIL " + error.Message);
            GD.PrintErr(error.StackTrace);
            try { await Shot("failure"); } catch (Exception) { /* The verdict above is what matters. */ }
            GetTree().Quit(1);
        }
    }

    private void Check(bool condition, string what)
    {
        _assertions++;
        if (condition) { GD.Print("VCARD_LESSON: OK " + what); return; }
        _failures++;
        GD.PrintErr("VCARD_LESSON: FAIL " + what);
    }

    private VCardTutorialSession Session => _lesson.Session!;
    private MatchEngine Engine => _lesson.Engine!;
    private MatchScreen Table => _lesson.Table!;
    private LessonVeil Veil => _lesson.GetNode<LessonVeil>("VCardLessonVeil");
    private Control Panel => _lesson.GetNode<Control>("VCardLessonPanel");
    private Button Button(string name) => _lesson.GetNode<Control>("VCardLessonPanel").FindChild(name, true, false) as Button
        ?? throw new InvalidOperationException($"No lesson button {name}");

    private async Task PlayThrough()
    {
        var learner = Engine.State.Players[0].Id;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (!_keyboard) await PictureWindow();
        for (var guard = 0; guard < 400 && !Session.IsComplete; guard++)
        {
            await WatchShows();
            await AnswerQuestions();
            var step = Session.Current!;
            await Frames(12);
            if (Table.VCardShowPlaying) continue;
            if (seen.Add(step.Id) && step.Kind != VCardTutorialKind.Solve)
            {
                GD.Print($"VCARD_LESSON: step {step.Id} at frame {Godot.Engine.GetFramesDrawn()}");
                LookAt(step);
                await Shot(step.Id);
            }

            switch (step.Kind)
            {
                case VCardTutorialKind.Read:
                {
                    if (step.Id == "hand")
                    {
                        // A Read step is a page: a click on a hand card reaches nothing.
                        var card = Table.TableCardsOnScreen().FirstOrDefault(entry => entry["hand"].AsBool());
                        if (card is not null)
                        {
                            await Click(card["rect"].AsRect2().GetCenter());
                            Check(!Table.ActionRingOpen, "A click on a hand card during a Read step reaches nothing");
                        }
                    }
                    var before = Session.Index;
                    var next = Button("VCardLessonNext");
                    if (_keyboard)
                    {
                        Check(next.HasFocus(), $"'{step.Id}': the page's Next button has the keyboard focus");
                        await Press(Key.Enter);
                    }
                    else await Click(next.GetGlobalRect().GetCenter());
                    if (Session.Index != before + 1)
                    {
                        GD.Print($"VCARD_LESSON: debug next rect={next.GetGlobalRect()} visible={next.IsVisibleInTree()} disabled={next.Disabled} hovered={GetViewport().GuiGetHoveredControl()?.GetPath()}");
                        await Shot(step.Id + "-next-failed");
                        throw new InvalidOperationException($"'{step.Id}': Next did not turn the page");
                    }
                    Check(Session.Index == before + 1, $"'{step.Id}': the panel's Next button turns the page");
                    break;
                }

                case VCardTutorialKind.Act:
                {
                    var before = Session.Index;
                    if (step.ExpectsAction!.StartsWith("PassPriorityAction", StringComparison.Ordinal))
                    {
                        await WaitForLearnersMain(learner);
                        var end = Table.TutorialAnchorRect("EndTurn.P" + learner.Value) ?? throw new InvalidOperationException($"'{step.Id}': no main button");
                        Check(Veil.ClickThrough.Any(lit => lit.HasPoint(end.GetCenter())), $"'{step.Id}': the main button lies in a lit, clickable area");
                        await Click(end.GetCenter());
                        _presses++;
                        await Frames(20);
                        Check(Session.Index > before, $"'{step.Id}': pressing the main button completes the step");
                        break;
                    }
                    var window = step.CardId == "vcard:rs-190";
                    await WaitForLearnersTurn(learner, window);
                    await AnswerQuestions();
                    var target = FindCard(step.CardId!);
                    Check(target.IsValid, $"'{step.Id}': {step.CardId} is in the learner's hand or on the board");
                    var body = Table.TableCardsOnScreen().FirstOrDefault(entry => entry["id"].AsInt64() == target.Value)
                        ?? throw new InvalidOperationException($"'{step.Id}': the named card has no body on screen");
                    var rect = body["rect"].AsRect2();
                    var point = body["hand"].AsBool() ? rect.Position + rect.Size * new Vector2(.5f, .3f) : rect.GetCenter();
                    Check(Veil.ClickThrough.Any(lit => lit.HasPoint(point)), $"'{step.Id}': the named card lies in a lit, clickable area");
                    if (body["hand"].AsBool() && !_carried) { _carried = true; await CarryAbout(step.Id, point); }
                    if (body["hand"].AsBool()) { await Move(point); await Frames(8); }
                    await Click(point);
                    Check(Table.ActionRingOpen, $"'{step.Id}': a click on the card through the veil opens its round buttons");
                    var ring = Table.GetNode<CardActionRing>("TableLayer/ActionRing").Buttons;
                    Check(Table.GetNode<CardActionRing>("TableLayer/ActionRing").Caption.Length > 0, $"'{step.Id}': the card's one button is named without being hovered");
                    if (body["hand"].AsBool())
                    {
                        // A second and a third tap on the card: only the symbol plays it.
                        await Click(point); await Frames(3); await Click(point); await Frames(6);
                        Check(Session.Index == before && Table.ActionRingOpen, $"'{step.Id}': tapping the card again plays nothing, its symbol stays");
                        if (DeviceUi.IsMobile) { CheckReading(step.Id); await Frames(20); await Shot(step.Id + "-reading"); }
                        ring = Table.GetNode<CardActionRing>("TableLayer/ActionRing").Buttons;
                    }
                    if (_carried && !_ringShot) { _ringShot = true; await Move(new Vector2(4, 4)); await Frames(40); await Shot(step.Id + "-symbol"); }
                    Check(ring.Count == 1, $"'{step.Id}': the lesson offers exactly the step's move on that card ({ring.Count} buttons)");
                    await Frames(10);
                    await Click(ring[0].GetGlobalRect().GetCenter());
                    await Frames(20);
                    Check(Session.Index == before + 1, $"'{step.Id}': {(step.ExpectsAction.StartsWith("Activate", StringComparison.Ordinal) ? "locking" : "playing")} {step.CardId} by pointer completes the step");
                    break;
                }

                case VCardTutorialKind.Event:
                {
                    // The table does this by itself: the sparring partner's turn, the learner's own beginning, the combat.
                    // It may have done it while the step was looked at, so the step's own place counts.
                    var before = _lesson.Lesson.Steps.TakeWhile(other => other != step).Count();
                    for (var wait = 0; wait < 900 && Session.Index == before; wait++)
                    {
                        await Frames(2);
                        await WatchShows();
                        if (_lesson.LearnerAsked) await AnswerQuestions();
                    }
                    Check(Session.Index > before, $"'{step.Id}': the table brings what the step waits for ({step.Until})");
                    break;
                }

                case VCardTutorialKind.Solve:
                    await Solve(learner);
                    break;
            }
        }

        await WatchShows();
        await AnswerQuestions();
        Check(Session.IsComplete, "The lesson reached its last page");
        var learnerPoints = Engine.Rules.ScoreSystem.ScoreOf(Engine.State, learner);
        var first = _lesson.Lesson.Number == 1; var last = VCardLessons.After(_lesson.Lesson.Id) is null;
        var single = _lesson.Lesson.Format.Name == VCardLessons.First.Format.Name;
        Check(_presses == 1, $"The learner ended one turn, and the combat followed ({_presses})");
        Check(learnerPoints == 1, $"The learner has the one point the lesson explains ({learnerPoints})");
        Check(single ? Engine.Outcome == MatchOutcome.PlayerAWin : Engine.Outcome is null, $"The match is {(single ? "won" : "still open (round two)")} ({Engine.Outcome})");
        if (UiMotion.Enabled) Check(_entrances >= 2 && _duels == (_lostOnce ? 2 : 1), $"Both VTubers entered and the combat was shown ({_entrances} entrances, {_duels} combat)");
        await Frames(20);
        await Shot("complete");
        var rawEnd = Panel.FindChildren("*", "Button", true, false).OfType<Button>().Where(button => button.Visible && button.Tr(button.Text).StartsWith("lesson.", StringComparison.Ordinal)).ToArray();
        Check(rawEnd.Length == 0, $"The last page shows no raw catalogue key ({string.Join(", ", rawEnd.Select(button => button.Tr(button.Text)))})");
        Check(Button("VCardLessonLeave").IsVisibleInTree() && Button("VCardLessonRestart").IsVisibleInTree(),
            "The last page offers to leave or to play the lesson again");
        Check(last ? Button("VCardLessonPlayBot").IsVisibleInTree() && !Button("VCardLessonNextLesson").IsVisibleInTree()
                   : Button("VCardLessonNextLesson").IsVisibleInTree() && !Button("VCardLessonPlayBot").IsVisibleInTree(),
            last ? "The last page of the last lesson offers a match against the bot" : "The last page offers the next lesson");
        Check(_progress.IsDone(_lesson.Lesson.Id), "The finished lesson is remembered as done");
        Check(!_progress.IsDone("effects-and-tricks") || !first, "The other lesson is not ticked");
    }

    private int _entrances, _duels;

    /// <summary>
    /// Looks at every entrance and combat the table shows, or clicks it away: nothing of the lesson lies over it, its card
    /// ends flat on its spot, and the click that ends it neither turns a page nor touches a card.
    /// </summary>
    private async Task WatchShows()
    {
        while (Table.VCardShow is { Playing: true } show)
        {
            for (var wait = 0; wait < 60 && show.Showing.Length == 0 && show.Playing; wait++) await Frames(1);
            var name = show.Showing; var page = Session.Index;
            if (name.Length == 0) continue;
            if (name == "duel") _duels++; else _entrances++;
            GD.Print($"VCARD_LESSON: show {name} at frame {Godot.Engine.GetFramesDrawn()}");
            Check(!Panel.IsVisibleInTree(), $"{name}: the lesson's panel is away while it is shown");
            foreach (var at in _skipShows ? [.5f] : name == "duel" ? new[] { .30f, .80f, .98f, 1.25f, 1.9f } : [.30f, .55f, .80f, 1.30f, 1.82f, 1.95f, 2.15f, 2.45f])
            {
                while (show.Showing == name && show.Age < at) await Frames(1);
                if (show.Showing == name) await Shot($"{name.Replace(":", "-").Replace(" ", "")}-{at * 100:000}");
            }
            if (_skipShows)
            {
                // On a hand card, the worst place for a click that must do nothing else.
                var card = Table.TableCardsOnScreen().FirstOrDefault(entry => entry["hand"].AsBool());
                await Click(card is null ? GetViewport().GetVisibleRect().GetCenter() : card["rect"].AsRect2().GetCenter());
                Check(show.Showing != name && show.Skipped > 0, $"{name}: a click ends it");
                Check(!Table.ActionRingOpen && Session.Index == page, $"{name}: the click that ends it opens no card and turns no page");
            }
            else while (show.Showing == name) await Frames(1);
            await Frames(3);
            if (Table.VCardShowPlaying) continue;
            Check(Table.StageCardsAtRest, $"{name}: every card of the stage lies on its spot afterwards");
        }
    }

    private CardInstanceId FindCard(string definition)
    {
        var learner = Engine.State.Players[0].Id;
        foreach (var zone in Engine.State.Zones)
            foreach (var id in zone.Order)
                if (Engine.State.Cards.GetDefinition(id).Id == definition && Engine.State.Cards.Get(id).Controller == learner && zone.Kind != ZoneKind.Library)
                    return id;
        return default;
    }

    private async Task WaitForLearnersTurn(PlayerId learner, bool reinforcementWindow)
    {
        if (!reinforcementWindow) { await WaitForLearnersMain(learner); return; }
        // The sparring partner plays a Support in its own turn; the window then waits for the learner.
        for (var wait = 0; wait < 900 && !(Engine.State.PriorityPlayer == learner && Engine.State.ActivePlayer != learner && Engine.State.PendingDecisions.Count == 0); wait++)
            await Frames(2);
        await Frames(25);
    }

    /// <summary>Answers every question the cards ask the learner, on the table: the card or the spot, then the main button.</summary>
    private async Task AnswerQuestions()
    {
        var learner = Engine.State.Players[0].Id;
        for (var guard = 0; guard < 8; guard++)
        {
            for (var wait = 0; wait < 40 && !_lesson.LearnerAsked; wait++) await Frames(2);
            if (!_lesson.LearnerAsked) return;
            await Frames(25);
            var view = Engine.ViewFor(learner);
            if (view.PendingDecisions.FirstOrDefault() is not { } decision) return;
            var allowed = VCardTutorial.AllowedOptions(Session.Current, decision.Options,
                id => Engine.State.Cards.TryGet(id) is null ? null : Engine.State.Cards.GetDefinition(id).Id);
            var count = Math.Max(decision.MinSelections, Math.Min(1, decision.MaxSelections));
            var picks = allowed.Where(option => option.Enabled).OrderByDescending(option => _preferred is not null && option.Card is { } named
                && Engine.State.Cards.TryGet(named) is not null && Engine.State.Cards.GetDefinition(named).Id == _preferred).Take(count).ToArray();
            var bodies = Table.TableCardsOnScreen().ToDictionary(entry => entry["id"].AsInt64(), entry => entry);
            var spots = VCardEffectPresentation.SpotOptions(view, decision);
            var first = _askedShots.Add(decision.Prompt.Split(':')[0] + decision.Options.Count);
            var guided = Session.Current is { Kind: not VCardTutorialKind.Solve } shown && Session.Current!.AskFor(decision.Kind) is not null ? shown : null;
            if (guided is not null) await LookAtQuestion(decision, allowed.Count, first);
            else Check(Session.Current is not { Kind: not VCardTutorialKind.Solve }, $"question '{decision.Prompt}': the lesson says what it is for");
            foreach (var pick in picks)
            {
                CardInstanceId? card = pick.Card;
                if (card is null && spots.FirstOrDefault(pair => pair.Value == pick.Id) is { Value: not null } spot)
                    card = view.Zones.FirstOrDefault(zone => zone.Zone == spot.Key)?.Cards.FirstOrDefault()?.Id;
                if (card is { } id && bodies.TryGetValue(id.Value, out var body))
                {
                    var rect = body["rect"].AsRect2();
                    var point = body["hand"].AsBool() ? rect.Position + rect.Size * new Vector2(.3f, .4f) : rect.GetCenter();
                    if (body["hand"].AsBool()) { await Move(point); await Frames(8); }
                    await Click(point);
                }
                else Check(false, $"question '{decision.Prompt}': the chosen option has a body to click");
            }
            if (first) await Shot("question-chosen");
            var confirm = Table.GetNode<Button>("Rail/Content/Buttons/Confirm");
            if (guided is not null)
            {
                var body = LessonText("VCardLessonBody");
                Check(body.Contains(Table.MainButtonCaption, StringComparison.Ordinal), $"question '{decision.Prompt}': once chosen the panel names the button to press ({body})");
                Check(Veil.Holes.Any(hole => hole.Encloses(confirm.GetGlobalRect())), $"question '{decision.Prompt}': once chosen the main button is lit");
                Check(!Panel.GetGlobalRect().Intersects(Table.TutorialAnchorRect("Question.Me")!.Value), $"question '{decision.Prompt}': the panel leaves the question free");
            }
            Check(!confirm.Disabled, $"question '{decision.Prompt}': the main button can confirm the answer chosen on the table");
            await Click(confirm.GetGlobalRect().GetCenter());
            await Frames(20);
            Check(Engine.State.PendingDecisions.Count == 0 || Engine.State.PendingDecisions[0].Id != decision.Id, $"question '{decision.Prompt}': answered by pointer");
        }
    }

    /// <summary>The lesson explains the question while it is open and lights what answers it, nothing else.</summary>
    private async Task LookAtQuestion(DecisionView decision, int answers, bool shoot)
    {
        var words = Session.Current!.AskFor(decision.Kind)!; var locale = VCardTutorialText.Locales.First(known => VCardTutorialText.Text(words.TitleId, known) == LessonText("VCardLessonTitle"));
        Check(Panel.IsVisibleInTree() && LessonText("VCardLessonBody") == VCardTutorialText.Text(words.BodyId, locale), $"question '{decision.Prompt}': the lesson says what it is for ({words.TitleId})");
        Check(answers == 1 && Veil.Visible && Veil.Holes.Count == answers, $"question '{decision.Prompt}': the one answer the lesson needs is lit ({Veil.Holes.Count} of {answers})");
        Check(_lesson.MissingAnchors.Count == 0 && !Veil.Holes.Any(hole => hole.Intersects(Panel.GetGlobalRect())), $"question '{decision.Prompt}': the panel covers no answer");
        Check(GetViewport().GetVisibleRect().Encloses(Panel.GetGlobalRect()), $"question '{decision.Prompt}': the panel is on screen");
        // Lit where the answer is seen: a frame around something else beside it says "here" about the wrong thing.
        var seen = Table.AnswerRects().Select(place => place.Seen.Grow(VCardTutorialOverlay.HoleMargin).Intersection(GetViewport().GetVisibleRect())).ToArray();
        // The table keeps moving a little and the light follows one frame later, so a few pixels between the two are no fault.
        var off = Veil.Holes.Zip(seen).Select(pair => Math.Max((pair.First.Position - pair.Second.Position).Length(), (pair.First.End - pair.Second.End).Length())).DefaultIfEmpty().Max();
        Check(off <= 6, $"question '{decision.Prompt}': the light lies on the answer itself ({off:0.0} px off; {string.Join("; ", Veil.Holes)})");
        Check(!Button("VCardLessonNext").Visible, $"question '{decision.Prompt}': no Next button beside an open question");
        if (shoot) await Shot("question");
    }

    private bool _carried, _ringShot;

    /// <summary>On a phone the panel of a held card shows the whole description and nothing that has to be pressed.</summary>
    private void CheckReading(string step)
    {
        var panel = Table.GetNode<Control>("CardPreview"); var details = panel.GetNode<Control>("Content/Details");
        Check(Table.ReadingCard?.Id == FindCard(Session.Current!.CardId!), $"'{step}': the panel shows the card that was tapped ({Table.ReadingCard?.Name})");
        var text = details.GetNode<Label>("Scroll/Text"); var scroll = details.GetNode<ScrollContainer>("Scroll");
        Check(panel.Visible && text.Text.Length > 0 && text.GetCombinedMinimumSize().Y <= scroll.Size.Y + 1,
            $"'{step}': the panel shows the card's whole text without scrolling ({text.GetCombinedMinimumSize().Y:0} of {scroll.Size.Y:0}, size {text.GetThemeFontSize("font_size")})");
        Check(details.FindChildren("*", "BaseButton", true, false).OfType<BaseButton>().All(button => !button.IsVisibleInTree()),
            $"'{step}': the panel has no switch a finger cannot reach");
        Check(!panel.GetGlobalRect().Intersects(_lesson.GetNode<Control>("VCardLessonPanel").GetGlobalRect()), $"'{step}': the card being read stands beside the lesson's panel");
        Check(Table.GetNode<CardActionRing>("TableLayer/ActionRing").Area is { } symbols && !panel.GetGlobalRect().Intersects(symbols), $"'{step}': the card's symbol covers none of its text");
    }

    /// <summary>Picks a hand card up, carries it over the stage and puts it back: the lit areas stand still all the while.</summary>
    private async Task CarryAbout(string step, Vector2 card)
    {
        await Move(new Vector2(4, 4)); await Frames(30);
        var lit = Veil.Holes.ToArray(); var moved = 0f; var before = Session.Index;
        await Move(card); await Frames(25);
        void Measure() => moved = Math.Max(moved, lit.Length != Veil.Holes.Count ? float.PositiveInfinity
            : lit.Zip(Veil.Holes, (was, now) => Math.Max(was.Position.DistanceTo(now.Position), was.End.DistanceTo(now.End))).Max());
        void Finger(bool pressed, Vector2 at)
        {
            using var button = new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left,
                ButtonMask = pressed ? MouseButtonMask.Left : 0, Pressed = pressed };
            GetViewport().PushInput(button, true);
        }
        Measure(); Finger(true, card); await Frames(2);
        var view = GetViewport().GetVisibleRect().Size; var home = new Vector2(card.X, view.Y - 12);
        foreach (var goal in new[] { view * new Vector2(.72f, .52f), view * new Vector2(.4f, .6f), home })
            for (var i = 1; i <= 12; i++)
            {
                var at = card.Lerp(goal, i / 12f);
                using (var motion = new InputEventMouseMotion { Position = at, GlobalPosition = at, ButtonMask = MouseButtonMask.Left })
                    GetViewport().PushInput(motion, true);
                await Frames(2); Measure();
                if (i == 12 && goal != home && moved >= 0) { await Frames(14); Measure(); await Shot(step + "-carried"); }
            }
        Finger(false, home); await Frames(20);
        Check(moved < .5f, $"'{step}': the lit areas stand still while a card is lifted and carried (moved {moved:0.0})");
        Check(Session.Index == before, $"'{step}': a card put back is not played");
    }

    private async Task Move(Vector2 point)
    {
        using var motion = new InputEventMouseMotion { Position = point, GlobalPosition = point };
        GetViewport().PushInput(motion, true);
        await Frames(1);
    }

    private async Task Press(Key key)
    {
        using (var down = new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true })
            GetViewport().PushInput(down, true);
        await Frames(1);
        using (var up = new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false })
            GetViewport().PushInput(up, true);
        await Frames(6);
    }

    private async Task WaitForLearnersMain(PlayerId learner)
    {
        for (var wait = 0; wait < 600 && !(Engine.State.ActivePlayer == learner && Engine.State.Phase == VCardRules.PhaseMain); wait++)
            await Frames(2);
        await Frames(20);
    }

    private sealed class NoPictures : ICardImageProvider
    {
        public string Name => "check";
        public Task<CardImageFetch?> FetchAsync(CardImageKey key, CancellationToken cancellation = default) => Task.FromResult<CardImageFetch?>(null);
    }

    /// <summary>
    /// The card picture window over the lesson: every button of it takes the pointer although the lesson's panel stands
    /// behind it, both windows can be moved and stay on the screen, and closing it leaves the lesson as it was.
    /// </summary>
    private async Task PictureWindow()
    {
        await Frames(20);
        var folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"vcard-lesson-check-{System.Environment.ProcessId}-pictures");
        var dialog = new CardImageDialog(new CardImageStore(folder, "vcard"), new NoPictures(), [new CardImageKey("Check", "CHK", "1")]) { ZIndex = FrontendStyle.DialogLayer };
        // Beside the lesson, as the application adds it.
        AddChild(dialog);
        await Frames(12);
        // The lesson's panel right behind the window: the worst place it can stand.
        var home = Panel.Position;
        Panel.Position = GetViewport().GetVisibleRect().GetCenter() - Panel.GetGlobalRect().Size / 2;
        foreach (var name in new[] { "Start", "Background", "Close" })
        {
            var button = (Button)dialog.FindChild(name, true, false);
            Panel.Position = button.GetGlobalRect().GetCenter() - Panel.GetGlobalRect().Size / 2;
            await Hover(button.GetGlobalRect().GetCenter());
            Check(GetViewport().GuiGetHoveredControl() == button, $"The picture window's {name} button takes the pointer over the lesson ({GetViewport().GuiGetHoveredControl()?.Name})");
        }
        await Shot("picture-window");
        var window = (Control)dialog.FindChild("Close", true, false).GetParent().GetParent().GetParent();
        await DragCheck("picture window", window);
        await Click(((Button)dialog.FindChild("Close", true, false)).GetGlobalRect().GetCenter());
        await Frames(6);
        Check(!IsInstanceValid(dialog) || dialog.IsQueuedForDeletion(), "The moved picture window closes with its own button");
        Panel.Position = home;
        await Frames(4);
        var page = Session.Index;
        await DragCheck("lesson panel", Panel);
        // What the learner moves stays, over a lit area as well; the pages below look at the lesson's own place.
        var put = Panel.GetGlobalRect();
        await Drag(put.Position + new Vector2(put.Size.X * .6f, 12), home - put.Position);
        Check(Panel.Position.DistanceTo(home) < 2, $"The lesson panel can be put back ({Panel.Position} of {home})");
        Check(Session.Index == page && Button("VCardLessonNext").IsVisibleInTree(), "Moving the lesson's panel turns no page");
    }

    private async Task DragCheck(string what, Control window)
    {
        var screen = GetViewport().GetVisibleRect(); var from = window.GetGlobalRect();
        var by = new Vector2(from.GetCenter().X > screen.GetCenter().X ? -90 : 90, from.GetCenter().Y > screen.GetCenter().Y ? -70 : 70);
        await Drag(from.Position + new Vector2(from.Size.X * .6f, 12), by);
        var moved = window.GetGlobalRect().Position - from.Position;
        Check(moved.DistanceTo(by) < 2, $"The {what} follows the pointer ({moved} of {by})");
        await Frames(10);
        Check((window.GetGlobalRect().Position - from.Position).DistanceTo(by) < 2, $"The {what} stays where it was put");
        from = window.GetGlobalRect();
        await Drag(from.Position + new Vector2(from.Size.X * .6f, 12), new Vector2(-4000, -4000));
        Check(screen.Grow(1).Encloses(window.GetGlobalRect()), $"The {what} cannot leave the screen ({window.GetGlobalRect()})");
    }

    private async Task Hover(Vector2 point, bool held = false)
    {
        using var motion = new InputEventMouseMotion { Position = point, GlobalPosition = point, ButtonMask = held ? MouseButtonMask.Left : 0 };
        GetViewport().PushInput(motion, true);
        await Frames(2);
    }

    private async Task Drag(Vector2 from, Vector2 by)
    {
        await Hover(from);
        using (var press = new InputEventMouseButton { Position = from, GlobalPosition = from, ButtonIndex = MouseButton.Left, ButtonMask = MouseButtonMask.Left, Pressed = true })
            GetViewport().PushInput(press, true);
        for (var part = 1; part <= 6; part++) await Hover(from + by * part / 6, held: true);
        using (var release = new InputEventMouseButton { Position = from + by, GlobalPosition = from + by, ButtonIndex = MouseButton.Left, Pressed = false })
            GetViewport().PushInput(release, true);
        await Frames(4);
    }

    /// <summary>The checks every step gets: its areas exist, the panel stays clear of them and on screen.</summary>
    private void LookAt(VCardTutorialStep step)
    {
        Check(_lesson.MissingAnchors.Count == 0, $"'{step.Id}': every anchor is on the screen ({string.Join(", ", _lesson.MissingAnchors)})");
        Check(Veil.Holes.Count > 0 && Veil.Visible, $"'{step.Id}': the veil lights {Veil.Holes.Count} area(s)");
        var panel = Panel.GetGlobalRect();
        Check(!Veil.Holes.Any(hole => hole.Intersects(panel)), $"'{step.Id}': the panel covers no lit area");
        Check(GetViewport().GetVisibleRect().Encloses(panel), $"'{step.Id}': the panel is on screen");
        var title = _lesson.GetNode<Control>("VCardLessonPanel").FindChild("VCardLessonTitle", true, false) as Label;
        Check(title is { Text.Length: > 0 } && !title.Text.StartsWith("vcard.", StringComparison.Ordinal), $"'{step.Id}': the panel shows a title ({title?.Text})");
        var raw = Panel.FindChildren("*", "Button", true, false).OfType<Button>().Where(button => button.Visible && button.Tr(button.Text).StartsWith("lesson.", StringComparison.Ordinal)).ToArray();
        Check(raw.Length == 0, $"'{step.Id}': no button shows a raw catalogue key ({string.Join(", ", raw.Select(button => button.Tr(button.Text)))})");
        Check(step.Kind != VCardTutorialKind.Read || Veil.ClickThrough.Count == 0, $"'{step.Id}': a Read step lets no click through");
    }

    private async Task Click(Vector2 point)
    {
        using (var motion = new InputEventMouseMotion { Position = point, GlobalPosition = point })
            GetViewport().PushInput(motion, true);
        await Frames(8);
        using (var press = new InputEventMouseButton { Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
                   ButtonMask = MouseButtonMask.Left, Pressed = true })
            GetViewport().PushInput(press, true);
        await Frames(1);
        using (var release = new InputEventMouseButton { Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left, Pressed = false })
            GetViewport().PushInput(release, true);
        await Frames(6);
    }

    private async Task Frames(int count)
    {
        for (var i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task Shot(string name)
    {
        if (_shots is null) return;
        await Frames(4);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var image = GetViewport().GetTexture().GetImage();
        var path = System.IO.Path.Combine(_shots, $"{++_shot:00}-{name}.png");
        image.SavePng(path);
        GD.Print("VCARD_LESSON: shot " + path);
    }
}
