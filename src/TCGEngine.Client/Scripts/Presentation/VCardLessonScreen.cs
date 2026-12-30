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


    private const double BotPause = .75, ContinuePause = .35;

    /// <summary>The sparring partner's pace while a page speaks of what it does: long enough to read the page's one sentence.</summary>
    private const double WatchedPause = 1.6;
    private const float FreePlayTop = 76;

    private MatchScreen? _match;
    private MatchEngine? _engine;
    private VCardTutorialSession? _session;
    private VCardBot _bot = new(seed: 11);
    private PlayerId _learner, _opponent;
    private double _wait;
    private int _lastCombatRound, _learnerPoints, _hintsShown;
    private bool _freePlay;

    private LessonVeil _veil = null!;
    private PanelContainer _panel = null!;
    private Label _title = null!, _body = null!, _progress = null!, _hint = null!, _rule = null!;
    private Button _next = null!, _back = null!, _skip = null!, _leave = null!, _restart = null!, _pictures = null!, _nextLesson = null!, _playBot = null!, _tip = null!;
    private bool _doneMarked;
    private readonly VCardLessonVoice _voice = new() { Name = "VCardLessonVoice" };
    private Button _voiceSwitch = null!, _voiceAgain = null!;
    /// <summary>The recording of the text the panel shows; null for a text nobody recorded.</summary>
    private string? _spoken;
    private bool _voiced, _held;
    private string? _voicedLocale;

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

    /// <summary>The voice that reads the panel aloud, for checks.</summary>
    public VCardLessonVoice Voice => _voice;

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
        AddChild(_voice);
        _voice.Spoke += speaks => _match?.SetVoiceOver(speaks);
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
        _voiceAgain = coach.AddSymbol(UiActionGlyph.Repeat, "lesson.voice.repeat", "VoiceAgain");
        _voiceSwitch = coach.AddSymbol(UiActionGlyph.Voice, "lesson.voice.off", "VoiceSwitch");
        _voiceAgain.Pressed += _voice.Repeat;
        _voiceSwitch.Pressed += () => { _voice.Switch(!_voice.On); RefreshVoice(); };
        _back = coach.Add("lesson.vcard.back", "Back");
        _next = coach.Add("lesson.vcard.next", "Next", true);
        _nextLesson = coach.Add("lesson.vcard.next_lesson", "NextLesson", true);
        _playBot = coach.Add("lesson.vcard.play_bot", "PlayBot", true);
        _tip = coach.Add("lesson.vcard.hint", "Tip");
        _tip.AutoTranslateMode = AutoTranslateModeEnum.Disabled; _tip.Visible = false; // it is a pattern until a puzzle fills it
        _restart = coach.Add("lesson.vcard.restart", "Restart");
        _pictures = coach.Add("lesson.vcard.pictures", "Pictures");
        _pictures.TooltipText = "lesson.vcard.pictures_help";
        _skip = coach.Add("lesson.vcard.skip", "Skip", secondRow: true);
        _leave = coach.Add("lesson.vcard.leave", "Leave", secondRow: true);
        _next.Pressed += Next;
        _back.Pressed += () => { if (_session?.Back() == true) Refresh(); };
        _skip.Pressed += () => { _freePlay = true; _session?.Skip(); Refresh(); };
        _leave.Pressed += () => Finished?.Invoke();
        _tip.Pressed += () => { _hintsShown++; Refresh(); };
        _restart.Pressed += () =>
        {
            // A puzzle is tried again from its own turn; a guided lesson and a finished one begin with their first page.
            var retry = _session?.Current is { Kind: VCardTutorialKind.Solve };
            if (LoadingCurtain.Current is { } curtain) _ = curtain.RunSync("curtain.lesson", () => StartLesson(retry)); else StartLesson(retry);
        };
        _nextLesson.Pressed += () => { if (VCardLessons.After(Lesson.Id) is { } following) NextLessonRequested?.Invoke(following.Id); };
        _playBot.Pressed += () => BotRequested?.Invoke();
        _pictures.Pressed += () => PicturesRequested?.Invoke(Lesson.LearnerDeck.Concat(Lesson.SparringDeck).Distinct(StringComparer.Ordinal).ToArray());
    }

    /// <summary>A fresh match and a fresh script; the old table goes.</summary>
    /// <param name="retry">Goes on at the script's puzzle: what comes before it is the same every time and is not shown again.</param>
    private void StartLesson(bool retry = false)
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
        _lastCombatRound = _learnerPoints = 0;
        _wait = 0;
        if (retry) GoToPuzzle(); else _hintsShown = 0;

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

    /// <summary>Turns the pages and lets the sparring partner play until the script's puzzle begins.</summary>
    private void GoToPuzzle()
    {
        for (var guard = 0; guard < 400 && _session is { Current: { Kind: not VCardTutorialKind.Solve } step } session; guard++)
        {
            if (step.Kind == VCardTutorialKind.Read) { session.Advance(); continue; }
            var move = VCardLessonTurns.Next(_engine!, _learner, _opponent, AutoWindows(session));
            if (move is not (VCardLessonMove.BotAnswers or VCardLessonMove.BotActs or VCardLessonMove.Continue)) return;
            Move(move);
        }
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

    /// <summary>
    /// What the lesson says about the question the learner is asked now, and whether the answer is already chosen. Null while nothing
    /// is asked and for a question the script has no words for (free play, the puzzle): the table then asks alone.
    /// </summary>
    public (VCardTutorialAsk Words, bool Chosen)? Asking =>
        !_freePlay && _session?.Current is { } step && LearnerAsked && _match is not null
        && step.AskFor(_engine!.State.PendingDecisions[0].Kind) is { } words ? (words, _match.AnswerChosen) : null;

    private (VCardTutorialAsk Words, bool Chosen)? _asking;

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
        _voice.Follow(_spoken, _panel.Visible && !_match.VCardShowPlaying && LoadingCurtain.Current is not { Active: true });
        _held = false;
        // An entrance or a combat is watched, not talked over: the lesson's pages and the sparring partner wait for it.
        if (_match.VCardShowPlaying) { _wait = 0; PlaceVeil(); return; }
        // A question comes before every action, and whose question it is decides who answers (VCardLessonTurns).
        var move = VCardLessonTurns.Next(engine, _learner, _opponent, AutoWindows(session));
        var sparring = move is VCardLessonMove.BotAnswers or VCardLessonMove.BotActs;
        if (move == VCardLessonMove.Continue || sparring && (_freePlay || !session.HoldsSparring))
        {
            // A page that goes on by itself is read to its end first; a press anywhere goes on at once (_Input).
            if (!_freePlay && session.Current is { Kind: VCardTutorialKind.Event } && _voice.Holds) { _held = true; PlaceVeil(); return; }
            _wait += delta;
            var watched = !_freePlay && session.Current is { Kind: VCardTutorialKind.Event, Until: VCardTutorialUntil.SparringReady };
            if (_wait < (move == VCardLessonMove.Continue ? ContinuePause : watched ? WatchedPause : BotPause)) { PlaceVeil(); return; }
            _wait = 0;
            Move(move);
            Refresh();
            return;
        }
        _wait = 0;
        PlaceVeil();
    }

    public override void _Input(InputEvent @event)
    {
        if (!_held || !@event.IsPressed() || @event.IsEcho()) return;
        var pressed = @event switch
        {
            InputEventMouseButton { ButtonIndex: MouseButton.Left } mouse => !_panel.GetGlobalRect().HasPoint(mouse.Position),
            _ => @event.IsActionPressed("ui_accept"),
        };
        if (pressed) _voice.Hush();
    }

    /// <summary>One move that is not the learner's: the sparring partner's answer or action, or a phase that only continues.</summary>
    private void Move(VCardLessonMove move)
    {
        var engine = _engine!; var session = _session!;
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
            // Its turn is played out: the step that waited for that is done, and the turn ends once the next page is read.
            if (session.ObserveSparring(engine.State, chosen)) return;
            engine.Submit(chosen);
        }
        ObserveCombat();
    }

    /// <summary>
    /// Tells the script what the table shows now: a combat that gave a point (7.1.0.1, 7.3.0.1), and whose turn it is.
    /// </summary>
    private void ObserveCombat()
    {
        if (_engine is not { } engine || _session is not { } session) return;
        var state = engine.State;
        // Every seat's turn counter goes back to zero at combat; the points say who won it.
        var points = state.Players.Sum(player => engine.Rules.ScoreSystem.ScoreOf(state, player.Id));
        var mine = engine.Rules.ScoreSystem.ScoreOf(state, _learner);
        if (points > _lastCombatRound) session.ObserveCombat(mine > _learnerPoints);
        (_lastCombatRound, _learnerPoints) = (points, mine);
        session.ObserveTable(state);
    }

    // ------------------------------------------------------------------ what is shown

    private void Refresh()
    {
        if (_engine is not { } engine || _match is null || _session is not { } session) return;
        _match.Apply(Guided(engine.ViewFor(_learner), session));
        _pointed = null; // The seat panels may be new ones.
        RefreshText();
        PlaceVeil();
    }

    /// <summary>The learner's view with only the offers the current step allows.</summary>
    private PlayerView Guided(PlayerView view, VCardTutorialSession session)
    {
        if (_freePlay || session.IsComplete || session.Current is not { Kind: not VCardTutorialKind.Solve } step) return view;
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

    /// <summary>Which recording belongs to the panel's text, and whether the two symbols are of any use.</summary>
    private void RefreshVoice()
    {
        if (_voicedLocale != Locale)
        {
            _voicedLocale = Locale;
            var first = Lesson.Steps[0].BodyId;
            _voiced = VCardTutorialText.Text(first, Locale) is { } words && VCardLessonVoice.Exists(VCardLessonVoiceLine.File(Locale, first, words));
        }
        _voiceSwitch.Visible = _voiced && _body.Visible;
        _voiceAgain.Visible = _voiceSwitch.Visible && _voice.On && VCardLessonVoice.Exists(_spoken);
        LessonCoach.SetSymbol(_voiceSwitch, _voice.On ? UiActionGlyph.Voice : UiActionGlyph.VoiceOff, _voice.On ? "lesson.voice.off" : "lesson.voice.on");
    }

    private string Locale => UiCatalogue.NormalizeLocale(TranslationServer.GetLocale());

    private void RefreshText()
    {
        if (_session is not { } session || _engine is not { } engine) return;
        var learnerWon = engine.Outcome == MatchOutcome.PlayerAWin;
        var stuck = !_freePlay && session.IsStuck(engine.Outcome, learnerWon);
        // A skipped lesson's match ends like any other, and the player is told so.
        var over = FreePlayOver;
        var step = session.Current;
        _skip.Visible = !_freePlay && !session.IsComplete && !stuck;
        _back.Visible = !_freePlay && step is { Kind: VCardTutorialKind.Read } && session.Index > 0
            && Lesson.Steps[session.Index - 1].Kind == VCardTutorialKind.Read;
        // A question comes before the page it belongs to: it is answered on the table, not with the page's button.
        _asking = stuck ? null : Asking;
        _next.Visible = !stuck && !_freePlay && _asking is null && step is { Kind: VCardTutorialKind.Read };
        _back.Visible &= _asking is null;
        // A page that begins something says so on its button.
        var own = step?.NextId is { } caption ? VCardTutorialText.Text(caption, Locale) ?? VCardTutorialText.Text(caption) : null;
        _next.AutoTranslateMode = own is null ? AutoTranslateModeEnum.Inherit : AutoTranslateModeEnum.Disabled;
        _next.Text = own ?? "lesson.vcard.next";
        var puzzle = !_freePlay && step is { Kind: VCardTutorialKind.Solve };
        var hints = puzzle ? step!.HintIds! : Array.Empty<string>();
        _tip.Visible = puzzle && _hintsShown < hints.Count;
        _tip.Text = UiLocalization.Text("lesson.vcard.hint", _hintsShown + 1, hints.Count);
        // The lesson's last page leads out (or round again); a skipped lesson leaves the match to play freely.
        var last = VCardLessons.After(Lesson.Id) is null;
        var complete = !stuck && !_freePlay && session.IsComplete;
        _restart.Visible = stuck || session.IsComplete || puzzle || over;
        _restart.Text = puzzle ? "lesson.vcard.retry" : "lesson.vcard.restart";
        // The next step is offered, not forced: the next lesson, and after the last one a match against the bot.
        _nextLesson.Visible = (complete || over) && !last;
        _playBot.Visible = complete && last || over;
        _pictures.Visible = OfferPictures && !stuck && !_freePlay && session.Index == 0;
        _rule.Visible = false;
        // In free play the whole table is the player's: only the title and the two buttons stay, out of the way (PlaceVeil).
        var small = _freePlay && !stuck && !over;
        _body.Visible = !small;
        // The puzzle's panel stands beside the table it leaves to the player, so it is narrower than a page.
        var width = puzzle && !stuck ? 330 : 440;
        _panel.CustomMinimumSize = new Vector2(small ? 0 : width, 0);
        _body.CustomMinimumSize = new Vector2(width - 40, 0); _hint.CustomMinimumSize = new Vector2(width - 40, 0);
        // What the voice says is the text of the panel, by its key; null where the text holds a number or a button's caption.
        string? key = null;
        if (complete && !_doneMarked) { _doneMarked = true; Progress?.MarkDone(Lesson.Id); }
        if (stuck)
        {
            _progress.Text = "";
            _title.Text = UiLocalization.Text(puzzle ? "lesson.vcard.failed_title" : "lesson.vcard.stuck_title");
            key = puzzle ? "lesson.vcard.failed" : "lesson.vcard.stuck";
            _body.Text = UiLocalization.Text(key);
        }
        else if (over)
        {
            _progress.Text = "";
            _title.Text = UiLocalization.Text(learnerWon ? "lesson.vcard.over_won_title"
                : engine.Outcome == MatchOutcome.PlayerBWin ? "lesson.vcard.over_lost_title" : "lesson.vcard.over_draw_title");
            _body.Text = UiLocalization.Text("lesson.vcard.over", Points(_learner), Points(_opponent), Lesson.Format.PointsToWin);
        }
        else if (_freePlay || step is null)
        {
            _progress.Text = "";
            _title.Text = UiLocalization.Text(_freePlay ? "lesson.vcard.free_title" : "lesson.vcard.complete_title");
            if (!_freePlay) key = last ? "lesson.vcard.complete_last" : Lesson.Number == 1 ? "lesson.vcard.complete" : "lesson.vcard.complete2";
            _body.Text = UiLocalization.Text(key ?? "lesson.vcard.free");
        }
        else
        {
            _progress.Text = UiLocalization.Text("lesson.vcard.progress", session.Index + 1, Lesson.Steps.Count);
            var heading = _asking?.Words.TitleId ?? step.TitleId;
            _title.Text = VCardTutorialText.Text(heading, Locale) ?? VCardTutorialText.Text(heading) ?? step.Id;
            var said = _asking?.Words.BodyId ?? (puzzle && _hintsShown > 0 ? hints[_hintsShown - 1] : step.BodyId);
            // The second half of an answer is a button somewhere else: the panel names it once the choice is made.
            _body.Text = _asking is { Chosen: true } ? UiLocalization.Text("lesson.vcard.ask_confirm", _match!.MainButtonCaption)
                : VCardTutorialText.Text(said, Locale) ?? VCardTutorialText.Text(said) ?? "";
            if (_asking is not { Chosen: true }) key = said;
            _rule.Text = UiLocalization.Text("lesson.vcard.rule", step.Rule);
            _rule.Visible = _asking is null;
            if (step.Kind == VCardTutorialKind.Event && engine.State.PriorityPlayer == _opponent)
                _hint.Text = UiLocalization.Text("lesson.vcard.waiting");
            else if (_hint.Text == UiLocalization.Text("lesson.vcard.waiting"))
                _hint.Text = "";
        }
        _hint.Visible = _hint.Text.Length > 0;
        _spoken = key is null ? null : VCardLessonVoiceLine.File(Locale, key, _body.Text);
        RefreshVoice();
        _panel.ResetSize();
        // Enter and Space work on the page's one main button, so the lesson can be read with the keyboard alone.
        if (_next.Visible && !_next.HasFocus() && IsInsideTree()) _next.GrabFocus(true);
        else if ((complete || over) && IsInsideTree() && !(_nextLesson.HasFocus() || _playBot.HasFocus())) (last ? _playBot : _nextLesson).GrabFocus(true);
    }

    /// <summary>The match a skipped lesson left to the player has ended.</summary>
    public bool FreePlayOver => _freePlay && _engine is { Outcome: not null };

    private int Points(PlayerId seat) => _engine is { } engine ? engine.Rules.ScoreSystem.ScoreOf(engine.State, seat) : 0;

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
        // While something is shown on the stage nothing lies over it.
        if (_match.VCardShowPlaying)
        {
            _panel.Visible = false; _match.ReadingKeepOut = null; PointAt(false, false);
            _veil.Show(Array.Empty<Rect2>(), Array.Empty<Rect2>(), dim: false);
            _panelPlacement = null; MissingAnchors = Array.Empty<string>();
            return;
        }
        // A question a card effect asks the learner is answered on the table: its cards (hand and stage), its spots
        // and the side list with the main button, which shows the question. The lesson explains it there and then and
        // lights what answers it; a question it has no words for gets the whole table until it is answered.
        var asked = LearnerAsked;
        if (Asking != _asking) { RefreshText(); size = (_panel.GetCombinedMinimumSize() * _panel.Scale).Ceil() + Vector2.One; }
        _panel.Visible = !asked || _asking is not null;
        _match.ReadingKeepOut = null;
        if (asked && _asking is { } asking)
        {
            PointAt(false, false);
            // First the card or the spot, then the button that sends it; what was chosen stays lit and can be taken back.
            const string answer = "Answer.", question = "Question.Me";
            var answers = _match.AnswerRects(); var rail = _match.TutorialAnchorRect(question);
            var guide = step! with
            {
                Kind = VCardTutorialKind.Act,
                Anchors = [.. Enumerable.Range(0, answers.Count).Select(index => answer + index), .. asking.Chosen || answers.Count == 0 ? new[] { question } : []],
            };
            ShowPlan(VCardTutorialOverlay.Plan(guide, anchor => anchor == question ? rail is { } side ? FromRect(side) : null : FromRect(answers[int.Parse(anchor[answer.Length..], System.Globalization.CultureInfo.InvariantCulture)].Seen),
                bounds, (size.X, size.Y), (rail ?? clear) is { } beside ? FromRect(beside) : null,
                    above: answers.Any(place => place.Reach != place.Seen)),
                [.. answers.Select(place => place.Reach), .. new[] { rail }.OfType<Rect2>()]);
            return;
        }
        if (asked)
        {
            PointAt(false, false);
            _veil.Show(Array.Empty<Rect2>(), Array.Empty<Rect2>(), dim: false);
            _panelPlacement = null;
            MissingAnchors = Array.Empty<string>();
            return;
        }
        var over = FreePlayOver;
        var free = !over && (_freePlay || step is { Kind: VCardTutorialKind.Solve });
        if (step is null || stuck || free)
        {
            // The result is the one thing to look at: the points that made it stay lit, the table behind it is dark.
            var points = over ? new[] { _learner, _opponent }.Select(seat => _match.TutorialAnchorRect("Score.P" + seat.Value)).OfType<Rect2>().ToArray() : [];
            _veil.Show(points, Array.Empty<Rect2>(), dim: stuck || over);
            PointAt(over, over);
            MissingAnchors = Array.Empty<string>();
            // The table is the player's: the card being read keeps clear of the panel, not the other way round.
            if (free && !stuck) _match.ReadingKeepOut = _panel.GetGlobalRect();
            // Free play leaves the hand, the Backstage and the seat panels clear: the corner under the menu buttons shows only the house.
            if (!moved)
                _panel.Position = over ? ((viewport.Size - size) / 2).Round() : free && !stuck
                    ? new Vector2(viewport.Size.X - size.X - 24, Math.Max(FreePlayTop, clear is { } taken ? taken.End.Y + 12 : 0))
                    : new Vector2(24, viewport.Size.Y - size.Y - 24);
            _panelPlacement = null;
            return;
        }

        PointAt(step.Anchors.Contains("Score.Me"), step.Anchors.Contains("Score.Opponent"));
        var plan = VCardTutorialOverlay.Plan(step, anchor =>
            _match.TutorialAnchorRect(VCardTutorial.Resolve(anchor, _learner, _opponent)) is { } rect
                ? new VCardRect(rect.Position.X, rect.Position.Y, rect.Size.X, rect.Size.Y)
                : null, bounds, (size.X, size.Y), clear is { } occupied ? FromRect(occupied) : null);
        ShowPlan(plan);

        static VCardRect FromRect(Rect2 rect) => new(rect.Position.X, rect.Position.Y, rect.Size.X, rect.Size.Y);
        static Rect2 ToRect(VCardRect rect) => new(rect.X, rect.Y, rect.Width, rect.Height);

        // usable: areas that take clicks although they are not lit, as the side list with the open question.
        void ShowPlan(VCardOverlayPlan plan, params Rect2[] usable)
        {
            _veil.Show(plan.Holes.Select(ToRect).ToArray(), plan.ClickThrough.Select(ToRect).Concat(usable).ToArray(),
                dim: true, _match!.DraggedCardRect, _match.ReadingRect);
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
    }

    /// <summary>Points at the points themselves while a page speaks about them. Asked every frame, told only on a change.</summary>
    private void PointAt(bool mine, bool theirs)
    {
        if (_pointed == (mine, theirs) || _match is null) return;
        _pointed = (mine, theirs);
        _match.PointAtScores((mine ? new[] { _learner } : []).Concat(theirs ? new[] { _opponent } : []).ToArray());
    }
    private (bool Mine, bool Theirs)? _pointed;

    private (int Index, Vector2 Size, bool FreePlay, bool Over, string? Ask) Placement => (_session?.Index ?? 0, GetViewportRect().Size, _freePlay, FreePlayOver, _asking?.Words.TitleId);
    private (int Index, Vector2 Size, bool FreePlay, bool Over, string? Ask)? _panelPlacement, _movedFor;
    private float _placedHeight;

    /// <summary>Anchors the table could not place for the current step; read by checks.</summary>
    public IReadOnlyList<string> MissingAnchors { get; private set; } = Array.Empty<string>();
}
