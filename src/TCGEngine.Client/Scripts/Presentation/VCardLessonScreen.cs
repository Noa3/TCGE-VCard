// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Bots;
using TCGEngine.Client.Localization;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The VCard lesson: a real match on the real table, played by the learner against the VCard bot, with the
/// tutorial's veil over it - offline, no server, no room.
/// </summary>
/// <remarks>
/// <para>
/// <b>Who decides what.</b> The script, its progress and the veil's geometry live in the module
/// (<see cref="VCardTutorial"/>, <see cref="VCardTutorialSession"/>, <see cref="VCardTutorialOverlay"/>) and are
/// tested there. This screen only wires them to a <see cref="MatchEngine"/> it runs itself and to the ordinary
/// <see cref="MatchScreen"/>: the learner plays on the same table, with the same round buttons, as in a room.
/// </para>
/// <para>
/// <b>The lesson narrows the offers, the engine still decides.</b> While a step is shown, the table only lights
/// what that step asks for - the card its text names, or the button that ends the turn - by handing the match
/// screen a copy of the view with fewer offers. Every command still goes to the engine, which validates it.
/// Without the narrowing a beginner who played the World first, or a different VTuber into the Active Spot,
/// would leave a later step with nothing to do.
/// </para>
/// <para>
/// <b>Phases with nothing to decide continue by themselves.</b> VCard's Start, Draw and End phases offer the
/// learner only "continue" in this build; the lesson presses it after a short pause so the phase is seen, and
/// the learner's one button per turn is the one that ends the Main Phase - which the end-turn step explains.
/// </para>
/// </remarks>
public partial class VCardLessonScreen : Control
{
    private static readonly Lazy<VCardCatalog> Catalogue = new(VCardCatalog.Load);
    private const string TableScene = "res://Scenes/Match/MatchScreen.tscn";

    /// <summary>Reads the catalogue on a worker thread and loads the table's scene on the loader's, before the lesson is built on this one.</summary>
    internal static async Task PrepareAsync(Node host, Action<float>? progress = null)
    {
        var catalogue = Task.Run(() => Catalogue.Value);
        await ScenePreload.LoadAsync(host, TableScene, fraction => progress?.Invoke(fraction * .9f));
        await catalogue;
        progress?.Invoke(1);
    }

    /// <summary>The same two loads without waiting, some seconds after the menu was shown, so the first lesson opens sooner.</summary>
    internal static void Warm(Node host) { _ = Task.Run(() => Catalogue.Value); ScenePreload.Warm(host, TableScene); }


    private const double BotPause = .55, ContinuePause = .35;
    private const float FreePlayTop = 76;

    private MatchScreen? _match;
    private MatchEngine? _engine;
    private VCardTutorialSession? _session;
    private VCardBot _bot = new(seed: 11);
    private PlayerId _learner, _opponent;
    private double _wait;
    private int _lastCombatRound;
    private bool _freePlay;

    private LessonVeil _veil = null!;
    private PanelContainer _panel = null!;
    private Label _title = null!, _body = null!, _progress = null!, _hint = null!, _rule = null!;
    private Button _next = null!, _back = null!, _skip = null!, _leave = null!, _restart = null!, _pictures = null!, _nextLesson = null!, _playBot = null!;
    private bool _doneMarked;

    /// <summary>The lesson played; set before the screen enters the tree.</summary>
    public VCardLesson Lesson { get; set; } = VCardLessons.First;

    /// <summary>Where finished lessons are remembered; null keeps nothing (a check without a folder of its own).</summary>
    public VCardLessonProgress? Progress { get; set; }

    /// <summary>True in a player's start: the first page then offers the card pictures (the same download dialog as a room's).</summary>
    public bool OfferPictures { get; set; }

    /// <summary>A place on the screen the panel must leave free, as the progress of a picture download; null while there is none.</summary>
    public Func<Rect2?>? KeepClear { get; set; }

    /// <summary>Raised when the learner asks for the lesson's card pictures; carries the catalogue ids of both decks.</summary>
    public event Action<IReadOnlyList<string>>? PicturesRequested;

    /// <summary>Raised from the last page: the next lesson, by id.</summary>
    public event Action<string>? NextLessonRequested;

    /// <summary>Raised from the last page of the last lesson: a match against the bot.</summary>
    public event Action? BotRequested;

    /// <summary>Raised when the learner leaves the lesson.</summary>
    public event Action? Finished;

    /// <summary>The running match, for checks.</summary>
    public MatchEngine? Engine => _engine;

    /// <summary>The tutorial's progress, for checks.</summary>
    public VCardTutorialSession? Session => _session;

    /// <summary>The table, for checks.</summary>
    public MatchScreen? Table => _match;

    public override void _Ready()
    {
        Name = "VCardLessonScreen";
        UiLook.Show(UiPalette.VCard); Theme = UiLook.ControlTheme;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        // Hand faces draw with z indices up to 90 (HandController), above their siblings in tree order; the veil and
        // the panel sit above that, or a hand card would look lit when it is not and could cover the Next button.
        _veil = new LessonVeil { Name = "VCardLessonVeil", ZIndex = 200, RimColor = VCardStageStyle.Backstage };
        AddChild(_veil);
        BuildPanel();
        StartLesson();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationTranslationChanged && _panel is not null)
            Callable.From(RefreshText).CallDeferred();
    }

    private void BuildPanel()
    {
        var coach = new LessonCoach("VCardLesson");
        _panel = coach.Panel;
        AddChild(_panel);
        coach.Moved += () => _movedFor = Placement;
        (_progress, _title, _body, _rule, _hint) = (coach.Progress, coach.Title, coach.Body, coach.Rule, coach.Hint);
        _back = coach.Add("lesson.vcard.back", "Back");
        _next = coach.Add("lesson.vcard.next", "Next", true);
        _nextLesson = coach.Add("lesson.vcard.next_lesson", "NextLesson", true);
        _playBot = coach.Add("lesson.vcard.play_bot", "PlayBot", true);
        _restart = coach.Add("lesson.vcard.restart", "Restart");
        _pictures = coach.Add("lesson.vcard.pictures", "Pictures");
        _pictures.TooltipText = "lesson.vcard.pictures_help";
        _skip = coach.Add("lesson.vcard.skip", "Skip", secondRow: true);
        _leave = coach.Add("lesson.vcard.leave", "Leave", secondRow: true);
        _next.Pressed += Next;
        _back.Pressed += () => { if (_session?.Back() == true) Refresh(); };
        _skip.Pressed += () => { _freePlay = true; _session?.Skip(); Refresh(); };
        _leave.Pressed += () => Finished?.Invoke();
        _restart.Pressed += () => { if (LoadingCurtain.Current is { } curtain) _ = curtain.RunSync("curtain.lesson", StartLesson); else StartLesson(); };
        _nextLesson.Pressed += () => { if (VCardLessons.After(Lesson.Id) is { } following) NextLessonRequested?.Invoke(following.Id); };
        _playBot.Pressed += () => BotRequested?.Invoke();
        _pictures.Pressed += () => PicturesRequested?.Invoke(Lesson.LearnerDeck.Concat(Lesson.SparringDeck).Distinct(StringComparer.Ordinal).ToArray());
    }

    /// <summary>A fresh match and a fresh script; the old table goes.</summary>
    private void StartLesson()
    {
        if (_match is { } old) { RemoveChild(old); old.QueueFree(); }
        var config = Lesson.CreateMatchConfig(UiLocalization.Text("lesson.vcard.you"), UiLocalization.Text("lesson.vcard.sparring"));
        _engine = new MatchEngine(config, Lesson.CreateRules(Catalogue.Value), Lesson.Decks, seed: Lesson.Seed);
        _learner = _engine.State.Players[0].Id;
        _opponent = _engine.State.Players[1].Id;
        _session = new VCardTutorialSession(_learner, _opponent, Lesson.Steps);
        _doneMarked = false;
        _hint.Text = "";
        _bot = new VCardBot(seed: 11);
        _freePlay = false;
        _lastCombatRound = 0;
        _wait = 0;

        _match = GD.Load<PackedScene>(TableScene).Instantiate<MatchScreen>();
        AddChild(_match);
        MoveChild(_match, 0);
        _match.SetGameFormat(Lesson.Format.Name);
        _match.SetArtworkGame(VCardOffer.GameId);
        // A question a card effect asks the learner is answered on the table and goes to the engine like an action.
        _match.Bind(Send, Answer);
        _match.TableMode = true;
        Refresh();
    }

    // ------------------------------------------------------------------ the match

    private void Send(GameAction action)
    {
        if (_engine is not { Outcome: null } engine || action.Player != _learner) return;
        var result = engine.Submit(action);
        if (!result.Accepted)
        {
            _hint.Text = result.Error ?? "";
            return;
        }

        if (_session is { } session)
        {
            // The card the action concerns (played or locked); a pass concerns none.
            CardInstanceId? card = action switch { PlayCardAction play => play.Card, ActivateAbilityAction ability => ability.Card, _ => null };
            if (card is { } id)
            {
                var printed = Catalogue.Value.Require(engine.State.Cards.GetDefinition(id).Id);
                session.Observe(action, printed.Kind, printed.PowerLevel, printed.Id, Occupied);
            }
            else session.Observe(action, VCardCardKind.Vt, null, null, Occupied);
        }
        _hint.Text = "";
        ObserveCombat();
        Refresh();
    }

    private void Answer(DecisionId id, IReadOnlyList<string> picks)
    {
        if (_engine is not { Outcome: null } engine
            || engine.State.PendingDecisions.FirstOrDefault() is not { } asked || asked.Id != id || asked.Player != _learner) return;
        var result = engine.SubmitAnswer(new DecisionAnswer(id, picks.ToArray()));
        // A refused answer keeps the question open; the rules' reason is shown as it is for a refused action.
        _hint.Text = result.Accepted ? "" : result.Error ?? "";
        ObserveCombat();
        Refresh();
    }

    /// <summary>True while a card effect waits for the learner's answer.</summary>
    public bool LearnerAsked => _engine is { } engine && VCardLessonTurns.Next(engine, _learner, _opponent) == VCardLessonMove.LearnerAnswers;

    /// <summary>A Reinforcement window nobody asks about passes by itself; only a step that waits for a Support keeps it open.</summary>
    private bool AutoWindows(VCardTutorialSession session) =>
        !_freePlay && !session.IsComplete && session.Current is not { Kind: VCardTutorialKind.Act, ExpectsAction: "PlayCardAction:Support" };

    private bool Occupied(string anchor)
    {
        var state = _engine!.State;
        var parts = anchor.Split('.');
        PlayerId? seat = parts.Length > 1 && parts[1].StartsWith('P') && int.TryParse(parts[1][1..], out var number) ? new PlayerId(number) : null;
        ZoneId? zone = parts[0] switch
        {
            "ActiveSpot" when seat is { } owner => VCardRules.ActiveSpot(owner),
            "MascotSpot" when seat is { } owner => VCardRules.MascotSpot(owner),
            "Backstage" when seat is { } owner && parts.Length > 2 && int.TryParse(parts[2], out var slot) => VCardRules.BackstageSlot(owner, slot),
            "WorldSpot" => VCardRules.WorldSpot,
            _ => null,
        };
        return zone is { } id && state.Zone(id).Count > 0;
    }

    public override void _Process(double delta)
    {
        if (_engine is not { } engine || _session is not { } session || _match is null) return;
        // A question comes before every action, and whose question it is decides who answers (VCardLessonTurns).
        var move = VCardLessonTurns.Next(engine, _learner, _opponent, AutoWindows(session));
        if (move is VCardLessonMove.BotAnswers or VCardLessonMove.BotActs or VCardLessonMove.Continue)
        {
            _wait += delta;
            if (_wait < (move == VCardLessonMove.Continue ? ContinuePause : BotPause)) { PlaceVeil(); return; }
            _wait = 0;
            if (move == VCardLessonMove.BotAnswers)
            {
                var asked = engine.State.PendingDecisions[0];
                // The bot answers from its own view; without an answer it takes the first options the question needs.
                var answer = _bot.DecideDecision(engine.ViewFor(_opponent), asked.Id)
                    ?? new DecisionAnswer(asked.Id, asked.Options.Where(option => option.Enabled)
                        .Take(Math.Max(asked.MinSelections, Math.Min(1, asked.MaxSelections))).Select(option => option.Id).ToArray());
                engine.SubmitAnswer(answer);
            }
            else
            {
                var seat = engine.State.PriorityPlayer;
                var view = engine.ViewFor(seat);
                var chosen = move == VCardLessonMove.BotActs ? _bot.DecideAction(view) : null;
                chosen ??= view.LegalActions.First(offer => offer.Action is PassPriorityAction && offer.Action.Player == seat).Action;
                engine.Submit(chosen);
            }
            ObserveCombat();
            Refresh();
            return;
        }
        _wait = 0;
        PlaceVeil();
    }

    /// <summary>The waiting combat step ends when a round's combat has been resolved (7.1.0.1, 7.3.0.1).</summary>
    private void ObserveCombat()
    {
        var state = _engine!.State;
        // Every seat's turn counter goes back to zero at combat; the points or the outcome say it was decided.
        var points = state.Players.Sum(player => _engine.Rules.ScoreSystem.ScoreOf(state, player.Id));
        if (points > _lastCombatRound || _engine.Outcome is not null)
        {
            _lastCombatRound = points;
            if (_session?.Current is { Kind: VCardTutorialKind.Event }) _session.Advance();
        }
    }

    // ------------------------------------------------------------------ what is shown

    private void Refresh()
    {
        if (_engine is not { } engine || _match is null || _session is not { } session) return;
        _match.Apply(Guided(engine.ViewFor(_learner), session));
        RefreshText();
        PlaceVeil();
    }

    /// <summary>The learner's view with only the offers the current step allows.</summary>
    private PlayerView Guided(PlayerView view, VCardTutorialSession session)
    {
        if (_freePlay || session.IsComplete || session.Current is not { } step) return view;
        var state = _engine!.State;
        string Definition(CardInstanceId id) => state.Cards.GetDefinition(id).Id;
        var offers = view.LegalActions.Where(offer => step.Kind switch
        {
            // One offer per VTuber an Evolution may be played onto (6.2.2.2h, rules version 11): the step teaches the
            // Active VTuber's, so an offer naming a Backstage VTuber is not shown; the left-most free Backstage Spot is the
            // one the step points at (G16 offers the others).
            VCardTutorialKind.Act when step.ExpectsAction!.StartsWith("PlayCardAction", StringComparison.Ordinal) =>
                offer.Action is PlayCardAction play && step.CardId is { } card
                && string.Equals(Definition(play.Card), card, StringComparison.Ordinal)
                && (play.Targets.Count == 0 || state.Cards.Get(play.Targets[0]).Zone.Kind != ZoneKind.Backstage)
                && play.ChosenModes.Count == 0,
            VCardTutorialKind.Act when step.ExpectsAction.StartsWith("ActivateAbilityAction", StringComparison.Ordinal) =>
                offer.Action is ActivateAbilityAction ability && ability.AbilityId == VCardRules.LockAbilityId && step.CardId is { } locked
                && string.Equals(Definition(ability.Card), locked, StringComparison.Ordinal),
            VCardTutorialKind.Act => offer.Action is PassPriorityAction && state.ActivePlayer == _learner && state.Phase == VCardRules.PhaseMain,
            VCardTutorialKind.Event => offer.Action is PassPriorityAction && state.Phase == VCardRules.PhaseMain,
            _ => false,
        }).ToArray();
        // A question a card effect asks while this step is shown offers only what the next steps need (Lock, Crit, Burn).
        var questions = view.PendingDecisions.Count == 0 ? null : view.PendingDecisions.Select(question => question with
        {
            Options = VCardTutorial.AllowedOptions(step, question.Options, id => state.Cards.TryGet(id) is null ? null : Definition(id)),
        }).ToArray();
        return LessonViews.WithView(view, offers, questions);
    }

    private string Locale => UiCatalogue.NormalizeLocale(TranslationServer.GetLocale());

    private void RefreshText()
    {
        if (_session is not { } session || _engine is not { } engine) return;
        var learnerWon = engine.Outcome == MatchOutcome.PlayerAWin;
        var stuck = !_freePlay && session.IsStuck(engine.Outcome, learnerWon);
        var step = session.Current;
        _skip.Visible = !_freePlay && !session.IsComplete && !stuck;
        _back.Visible = !_freePlay && step is { Kind: VCardTutorialKind.Read } && session.Index > 0
            && Lesson.Steps[session.Index - 1].Kind == VCardTutorialKind.Read;
        _next.Visible = !stuck && !_freePlay && step is { Kind: VCardTutorialKind.Read };
        // The lesson's last page leads out (or round again); a skipped lesson leaves the match to play freely.
        var last = VCardLessons.After(Lesson.Id) is null;
        var complete = !stuck && !_freePlay && session.IsComplete;
        _restart.Visible = stuck || session.IsComplete;
        // The next step is offered, not forced: the next lesson, and after the last one a match against the bot.
        _nextLesson.Visible = complete && !last;
        _playBot.Visible = complete && last;
        _pictures.Visible = OfferPictures && !stuck && !_freePlay && session.Index == 0;
        _rule.Visible = false;
        // In free play the whole table is the player's: only the title and the two buttons stay, out of the way (PlaceVeil).
        var small = _freePlay && !stuck;
        _body.Visible = !small;
        _panel.CustomMinimumSize = new Vector2(small ? 0 : 440, 0);
        if (complete && !_doneMarked) { _doneMarked = true; Progress?.MarkDone(Lesson.Id); }
        if (stuck)
        {
            _progress.Text = "";
            _title.Text = UiLocalization.Text("lesson.vcard.stuck_title");
            _body.Text = UiLocalization.Text("lesson.vcard.stuck");
        }
        else if (_freePlay || step is null)
        {
            _progress.Text = "";
            _title.Text = UiLocalization.Text(_freePlay ? "lesson.vcard.free_title" : "lesson.vcard.complete_title");
            _body.Text = UiLocalization.Text(_freePlay ? "lesson.vcard.free" : last ? "lesson.vcard.complete_last" : "lesson.vcard.complete");
        }
        else
        {
            _progress.Text = UiLocalization.Text("lesson.vcard.progress", session.Index + 1, Lesson.Steps.Count);
            _title.Text = VCardTutorialText.Text(step.TitleId, Locale) ?? VCardTutorialText.Text(step.TitleId) ?? step.Id;
            _body.Text = VCardTutorialText.Text(step.BodyId, Locale) ?? VCardTutorialText.Text(step.BodyId) ?? "";
            _rule.Text = UiLocalization.Text("lesson.vcard.rule", step.Rule);
            _rule.Visible = true;
            if (step.Kind == VCardTutorialKind.Event && engine.State.PriorityPlayer == _opponent)
                _hint.Text = UiLocalization.Text("lesson.vcard.waiting");
            else if (_hint.Text == UiLocalization.Text("lesson.vcard.waiting"))
                _hint.Text = "";
        }
        _hint.Visible = _hint.Text.Length > 0;
        _panel.ResetSize();
        // Enter and Space work on the page's one main button, so the lesson can be read with the keyboard alone.
        if (_next.Visible && !_next.HasFocus() && IsInsideTree()) _next.GrabFocus(true);
        else if (complete && IsInsideTree() && !(_nextLesson.HasFocus() || _playBot.HasFocus())) (last ? _playBot : _nextLesson).GrabFocus(true);
    }

    private void Next()
    {
        if (_session is not { } session) return;
        if (session.Advance()) Refresh();
    }

    /// <summary>Places the veil and the panel from the module's plan, against what is on the screen now.</summary>
    private void PlaceVeil()
    {
        if (_session is not { } session || _match is null) return;
        var viewport = GetViewportRect();
        var bounds = new VCardRect(0, 0, viewport.Size.X, viewport.Size.Y);
        // The table is composed for the authored size; on a phone the lesson's own words stand as large as the menus'.
        _panel.Scale = Vector2.One * DeviceUi.MenuScale(GetWindow());
        // Rounded up: a scaled panel at the screen's edge must not end a fraction of a pixel outside.
        var size = (_panel.GetCombinedMinimumSize() * _panel.Scale).Ceil() + Vector2.One;
        var step = _freePlay ? null : session.Current;
        var stuck = _engine is { } engine && session.IsStuck(engine.Outcome, engine.Outcome == MatchOutcome.PlayerAWin);
        var clear = KeepClear?.Invoke();
        // Where the learner put the panel it stays, whole on the screen, until the next page.
        var moved = _movedFor == Placement;
        if (moved)
        {
            var back = WindowDragRule.Inside((_panel.Position.X, _panel.Position.Y, size.X, size.Y), 0, 0, (0, 0, viewport.Size.X, viewport.Size.Y));
            _panel.Position += new Vector2(back.X, back.Y);
        }
        // A question a card effect asks the learner is answered on the table: its cards (hand and stage), its spots
        // and the side list with the main button, which shows the question. No step may cover any of them, so the
        // veil and the panel step aside until it is answered, and come back where the step had them.
        var asked = LearnerAsked;
        _panel.Visible = !asked;
        _match.ReadingKeepOut = null;
        if (asked)
        {
            _veil.Show(Array.Empty<Rect2>(), Array.Empty<Rect2>(), dim: false);
            _panelPlacement = null;
            MissingAnchors = Array.Empty<string>();
            return;
        }
        if (step is null || stuck)
        {
            _veil.Show(Array.Empty<Rect2>(), Array.Empty<Rect2>(), dim: stuck);
            // Free play leaves the hand, the Backstage and the seat panels clear: the corner under the menu buttons shows only the house.
            if (!moved)
                _panel.Position = _freePlay && !stuck
                    ? new Vector2(viewport.Size.X - size.X - 24, Math.Max(FreePlayTop, clear is { } taken ? taken.End.Y + 12 : 0))
                    : new Vector2(24, viewport.Size.Y - size.Y - 24);
            _panelPlacement = null;
            return;
        }

        var plan = VCardTutorialOverlay.Plan(step, anchor =>
            _match.TutorialAnchorRect(VCardTutorial.Resolve(anchor, _learner, _opponent)) is { } rect
                ? new VCardRect(rect.Position.X, rect.Position.Y, rect.Size.X, rect.Size.Y)
                : null, bounds, (size.X, size.Y), clear is { } occupied ? FromRect(occupied) : null);
        static VCardRect FromRect(Rect2 rect) => new(rect.Position.X, rect.Position.Y, rect.Size.X, rect.Size.Y);
        static Rect2 ToRect(VCardRect rect) => new(rect.X, rect.Y, rect.Width, rect.Height);
        _veil.Show(plan.Holes.Select(ToRect).ToArray(), plan.ClickThrough.Select(ToRect).ToArray(), dim: true, _match.DraggedCardRect, _match.ReadingRect);
        // The panel is placed when a step appears (or the window changes), not every frame: a hovered hand card
        // lifts, the lit hand grows, and a panel that followed it jumped away from the pointer on its way to the
        // Next button (measured in the lesson check: the click landed beside the button it was aimed at).
        // It moves again only when it would now cover a lit area (a card played from the hand re-centres it).
        var placement = Placement;
        var drawn = _panel.Size * _panel.Scale;
        var current = new VCardRect(_panel.Position.X, _panel.Position.Y, drawn.X, drawn.Y);
        if (!moved && (_panelPlacement != placement || drawn.Y > _placedHeight + 1 || plan.Holes.Any(hole => hole.Overlaps(current))
            || clear is { } dock && FromRect(dock) is var progress && progress.Overlaps(current) && !progress.Overlaps(plan.Panel)))
        {
            _panelPlacement = placement;
            _placedHeight = drawn.Y;
            _panel.Position = new Vector2(plan.Panel.X, plan.Panel.Y);
        }
        // The card being read stands beside this panel, not under it.
        _match.ReadingKeepOut = _panel.GetGlobalRect();
        MissingAnchors = plan.MissingAnchors;
    }

    private (int Index, Vector2 Size, bool FreePlay) Placement => (_session?.Index ?? 0, GetViewportRect().Size, _freePlay);
    private (int Index, Vector2 Size, bool FreePlay)? _panelPlacement, _movedFor;
    private float _placedHeight;

    /// <summary>Anchors the table could not place for the current step; read by checks.</summary>
    public IReadOnlyList<string> MissingAnchors { get; private set; } = Array.Empty<string>();
}
