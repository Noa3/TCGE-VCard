// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using TCGEngine.Bots;
using TCGEngine.Client.Presentation;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Web;

/// <summary>One running match or lesson: the engine, the bot, the lesson's page, and the list of moves that replays it.</summary>
public sealed class Game
{
    private readonly VCardCatalog _catalogue;
    private readonly MatchEngine _engine;
    private readonly PlayerId _you = new(0), _foe = new(1);
    private VCardBot _bot;
    private Presenter? _last;
    private int _n;

    // lesson
    private VCardLesson? _lesson;
    private VCardTutorialSession? _session;
    private bool _free, _retry;
    private int _hints, _lastCombatRound, _learnerPoints;
    private readonly List<(int Raw, LegalAction Offer)> _shown = [];

    public StartRequest Request { get; }
    internal MatchEngine EngineForTests => _engine;
    public ulong Seed { get; }
    public string? FoeDeckId { get; private set; }
    public List<string> Ops { get; } = [];
    public Texts T { get; set; }
    public bool IsLesson => _lesson is not null;
    public bool Replaying { get; set; }

    public Game(VCardCatalog catalogue, Texts texts, StartRequest request, bool retry = false)
    {
        (_catalogue, T, Request) = (catalogue, texts, request);
        _retry = retry;
        if (request.Mode == "lesson")
        {
            _lesson = VCardLessons.ById(request.Lesson) ?? throw new ArgumentException("unknown lesson", nameof(request));
            Seed = _lesson.Seed;
            _engine = new MatchEngine(_lesson.CreateMatchConfig(T.Player, T.Text("lesson.vcard.sparring")), _lesson.CreateRules(catalogue), _lesson.Decks, seed: _lesson.Seed);
            _session = new VCardTutorialSession(_you, _foe, _lesson.Steps);
            _bot = new VCardBot(seed: 11);
            if (retry) GoToPuzzle();
        }
        else
        {
            var lists = VCardOffer.DeckLists();
            var deck = request.Deck ?? VCardStarterDecks.Starters[0];
            if (!VCardStarterDecks.Starters.Contains(deck)) throw new ArgumentException("unknown deck", nameof(request));
            Seed = request.Seed is { } s && s >= 0 ? (ulong)s : (ulong)Environment.TickCount64;
            var foeDeck = request.FoeDeck is { } f && VCardStarterDecks.Starters.Contains(f) ? f
                : VCardStarterDecks.Starters[(Array.IndexOf(VCardStarterDecks.Starters.ToArray(), deck) + 1 + (int)(Seed % 3)) % VCardStarterDecks.Starters.Count];
            FoeDeckId = foeDeck;
            var format = VCardFormat.ByName(request.Format) ?? VCardFormat.Standard;
            var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["seat0"] = lists[deck], ["seat1"] = lists[foeDeck] };
            var options = new Dictionary<string, string>(StringComparer.Ordinal) { ["format"] = format.Name, [VCardRules.OpaqueCardIdsKey] = "true" };
            if (request.Assist) options[VCardRules.OpeningHandAssistKey] = "true";
            var config = new MatchConfig
            {
                Players = [new PlayerConfig { DisplayName = T.Player, DeckListId = "seat0" }, new PlayerConfig { DisplayName = T.Bot, DeckListId = "seat1" }],
                Options = options, RulesVersion = VCardRules.Version,
            };
            _engine = new MatchEngine(config, new VCardRules(catalogue, decks), decks, seed: Seed);
            _bot = new VCardBot(Level(request.Level), unchecked((int)(Seed * 7919 + 1)));
        }
    }

    public static BotDifficulty Level(string? id) => id switch { "casual" => BotDifficulty.Casual, "hard" => BotDifficulty.Hard, _ => BotDifficulty.Normal };

    // ------------------------------------------------------------------ the match's turn order

    private enum Who { Over, You, Foe, Auto }

    private (Who Who, VCardLessonMove Move) Turn()
    {
        if (_engine.Outcome is not null) return (Who.Over, VCardLessonMove.Nothing);
        if (_lesson is not null)
        {
            var move = VCardLessonTurns.Next(_engine, _you, _foe, AutoWindows());
            var sparring = move is VCardLessonMove.BotAnswers or VCardLessonMove.BotActs;
            if (sparring && !_free && _session!.HoldsSparring) return (Who.You, move); // a page is read first
            return move switch
            {
                VCardLessonMove.BotAnswers or VCardLessonMove.BotActs => (Who.Foe, move),
                VCardLessonMove.Continue => (Who.Auto, move),
                _ => (Who.You, move),
            };
        }
        if (_engine.State.PendingDecisions.Count > 0)
            return (_engine.State.PendingDecisions[0].Player == _you ? Who.You : Who.Foe, VCardLessonMove.Nothing);
        if (_engine.State.PriorityPlayer == _foe) return (Who.Foe, VCardLessonMove.Nothing);
        return VCardPhaseAutomation.ForcedContinue(_engine.ViewFor(_you), "vcard") is not null ? (Who.Auto, VCardLessonMove.Continue) : (Who.You, VCardLessonMove.Nothing);
    }

    private bool AutoWindows() => !_free && !_session!.IsComplete && _session.Current is not { Kind: VCardTutorialKind.Act, ExpectsAction: "PlayCardAction:Support" };

    // ------------------------------------------------------------------ calls

    public State Act(int index)
    {
        if (_engine.Outcome is not null) return Refuse("over");
        Rebuild();
        if (index < 0 || index >= _shown.Count) return Refuse("no-such-action");
        var (raw, offer) = _shown[index];
        if (Apply(raw, learner: true) is { } error) return Refuse(error);
        Ops.Add("a:" + raw);
        return Commit();
    }

    public State Answer(string askId, IReadOnlyList<string> options)
    {
        if (_engine.State.PendingDecisions.FirstOrDefault() is not { } asked || asked.Player != _you
            || asked.Id.Value.ToString(CultureInfo.InvariantCulture) != askId) return Refuse("no-such-question");
        var result = _engine.SubmitAnswer(new DecisionAnswer(asked.Id, options.ToArray()));
        if (!result.Accepted) return Refuse(T.Server(result.Error ?? "refused"));
        Ops.Add("d:" + string.Join("\u001f", options));
        AfterMove();
        return Commit();
    }

    public State Step()
    {
        var (who, move) = Turn();
        if (who == Who.Over) return Refuse("over");
        if (who == Who.You) return Refuse("your-move");
        if (_lesson is not null)
        {
            if (!LessonMove(move)) return Commit();
        }
        else if (_engine.State.PendingDecisions.Count > 0) BotAnswer();
        else if (who == Who.Auto) { var view = _engine.ViewFor(_you); var raw = view.LegalActions.ToList().FindIndex(o => ReferenceEquals(o, VCardPhaseAutomation.ForcedContinue(view, "vcard"))); ApplyMove(raw); }
        else BotAct();
        return Commit();
    }

    public State Concede()
    {
        if (_engine.Outcome is not null) return Refuse("over");
        var view = _engine.ViewFor(_you);
        var raw = view.LegalActions.ToList().FindIndex(o => o.Action is ConcedeAction && o.Action.Player == _you);
        if (raw < 0) return Refuse("no-concede");
        _engine.Submit(view.LegalActions[raw].Action);
        Ops.Add("c:" + raw);
        return Commit();
    }

    public State Current() => Commit(quiet: true);

    // ------------------------------------------------------------------ moves

    private string? Apply(int raw, bool learner)
    {
        var view = _engine.ViewFor(_engine.State.PriorityPlayer);
        if (raw < 0 || raw >= view.LegalActions.Count) return "no-such-action";
        var action = view.LegalActions[raw].Action;
        if (_lesson is not null && action.Player == _you && learner)
        {
            if (_engine.Submit(action) is { Accepted: false } bad) return T.Server(bad.Error ?? "refused");
            CardInstanceId? card = action switch { PlayCardAction play => play.Card, ActivateAbilityAction ability => ability.Card, _ => null };
            if (card is { } id)
            {
                var printed = _catalogue.Require(_engine.State.Cards.GetDefinition(id).Id);
                _session!.Observe(action, printed.Kind, printed.PowerLevel, printed.Id, Occupied);
            }
            else _session!.Observe(action, VCardCardKind.Vt, null, null, Occupied);
            AfterMove();
            return null;
        }
        if (_engine.Submit(action) is { Accepted: false } refused) return T.Server(refused.Error ?? "refused");
        AfterMove();
        return null;
    }

    private void AfterMove() { if (_lesson is not null) ObserveCombat(); }

    private void BotAnswer()
    {
        var asked = _engine.State.PendingDecisions[0];
        var answer = _bot.DecideDecision(_engine.ViewFor(asked.Player), asked.Id)
            ?? new DecisionAnswer(asked.Id, asked.Options.Where(o => o.Enabled).Take(Math.Max(asked.MinSelections, Math.Min(1, asked.MaxSelections))).Select(o => o.Id).ToArray());
        var result = _engine.SubmitAnswer(answer);
        if (!result.Accepted) throw new InvalidOperationException("the bot's answer was refused: " + result.Error);
        Ops.Add("q:" + string.Join("\u001f", answer.SelectedOptionIds));
        AfterMove();
    }

    private void BotAct()
    {
        var seat = _engine.State.PriorityPlayer;
        var view = _engine.ViewFor(seat);
        var chosen = _bot.DecideAction(view);
        var raw = chosen is null ? -1 : view.LegalActions.ToList().FindIndex(o => ReferenceEquals(o.Action, chosen));
        if (raw < 0) raw = view.LegalActions.ToList().FindIndex(o => o.Action is PassPriorityAction && o.Action.Player == seat);
        ApplyMove(raw);
    }

    private void ApplyMove(int raw)
    {
        var result = Apply2(raw);
        if (result is not null) throw new InvalidOperationException("a move was refused: " + result);
        Ops.Add("m:" + raw);
    }

    private string? Apply2(int raw)
    {
        var seat = _engine.State.PriorityPlayer;
        var view = _engine.ViewFor(seat);
        if (raw < 0 || raw >= view.LegalActions.Count) return "no such move";
        var chosen = view.LegalActions[raw].Action;
        if (_lesson is not null && _session!.ObserveSparring(_engine.State, chosen)) return null;
        var result = _engine.Submit(chosen);
        if (!result.Accepted) return result.Error ?? "refused";
        AfterMove();
        return null;
    }

    // ------------------------------------------------------------------ lessons

    private bool LessonMove(VCardLessonMove move)
    {
        if (move == VCardLessonMove.BotAnswers) { BotAnswer(); return true; }
        var seat = _engine.State.PriorityPlayer;
        var view = _engine.ViewFor(seat);
        var chosen = move == VCardLessonMove.BotActs ? _bot.DecideAction(view) : null;
        var raw = chosen is null ? -1 : view.LegalActions.ToList().FindIndex(o => ReferenceEquals(o.Action, chosen));
        if (raw < 0) raw = view.LegalActions.ToList().FindIndex(o => o.Action is PassPriorityAction && o.Action.Player == seat);
        var before = _session!.Index;
        if (_session.ObserveSparring(_engine.State, view.LegalActions[raw].Action)) { Ops.Add("o:" + raw); return true; }
        var result = _engine.Submit(view.LegalActions[raw].Action);
        if (!result.Accepted) throw new InvalidOperationException("a lesson move was refused: " + result.Error);
        Ops.Add("m:" + raw);
        ObserveCombat();
        return true;
    }

    private void GoToPuzzle()
    {
        for (var guard = 0; guard < 400 && _session is { Current: { Kind: not VCardTutorialKind.Solve } step } session; guard++)
        {
            if (step.Kind == VCardTutorialKind.Read) { session.Advance(); continue; }
            var move = VCardLessonTurns.Next(_engine, _you, _foe, AutoWindows());
            if (move is not (VCardLessonMove.BotAnswers or VCardLessonMove.BotActs or VCardLessonMove.Continue)) return;
            if (move == VCardLessonMove.BotAnswers) { var save = Ops.Count; BotAnswer(); Ops.RemoveRange(save, Ops.Count - save); }
            else
            {
                var seat = _engine.State.PriorityPlayer; var view = _engine.ViewFor(seat);
                var chosen = move == VCardLessonMove.BotActs ? _bot.DecideAction(view) : null;
                chosen ??= view.LegalActions.First(o => o.Action is PassPriorityAction && o.Action.Player == seat).Action;
                if (session.ObserveSparring(_engine.State, chosen)) continue;
                _engine.Submit(chosen); ObserveCombat();
            }
        }
    }

    public State Lesson(string what)
    {
        if (_lesson is null || _session is null) return Refuse("no-lesson");
        switch (what)
        {
            case "next": if (!_session.Advance()) return Refuse("cannot-next"); Ops.Add("n"); break;
            case "back": if (!_session.Back()) return Refuse("cannot-back"); Ops.Add("b"); break;
            case "skip": _free = true; _session.Skip(); Ops.Add("s"); break;
            case "hint":
                if (_session.Current is not { Kind: VCardTutorialKind.Solve, HintIds: { } hints } || _hints >= hints.Count) return Refuse("no-hint");
                _hints++; Ops.Add("h"); break;
            default: return Refuse("unknown");
        }
        return Commit();
    }

    /// <summary>Starts the lesson again; a puzzle is tried again from its own turn. The caller makes the new game.</summary>
    public bool WantsRetry => _session?.Current is { Kind: VCardTutorialKind.Solve };
    public bool RetryFlag => _retry;

    private void ObserveCombat()
    {
        if (_session is null) return;
        var state = _engine.State;
        var points = state.Players.Sum(p => _engine.Rules.ScoreSystem.ScoreOf(state, p.Id));
        var mine = _engine.Rules.ScoreSystem.ScoreOf(state, _you);
        if (points > _lastCombatRound) _session.ObserveCombat(mine > _learnerPoints);
        (_lastCombatRound, _learnerPoints) = (points, mine);
        _session.ObserveTable(state);
    }

    private bool Occupied(string anchor)
    {
        var parts = anchor.Split('.');
        PlayerId? seat = parts.Length > 1 && parts[1].StartsWith('P') && int.TryParse(parts[1][1..], out var number) ? new PlayerId(number) : null;
        ZoneId? zone = parts[0] switch
        {
            "ActiveSpot" when seat is { } o => VCardRules.ActiveSpot(o),
            "MascotSpot" when seat is { } o => VCardRules.MascotSpot(o),
            "Backstage" when seat is { } o && parts.Length > 2 && int.TryParse(parts[2], out var slot) => VCardRules.BackstageSlot(o, slot),
            "WorldSpot" => VCardRules.WorldSpot,
            _ => null,
        };
        return zone is { } id && _engine.State.Zone(id).Count > 0;
    }

    /// <summary>Replays one recorded move; false when the engine disagrees with the record.</summary>
    public bool Replay(string op)
    {
        try
        {
            var kind = op.Length > 0 ? op[0] : ' ';
            var arg = op.Length > 2 ? op[2..] : "";
            switch (kind)
            {
                case 'a': if (Apply(int.Parse(arg, CultureInfo.InvariantCulture), learner: true) is not null) return false; break;
                case 'm': if (Apply2(int.Parse(arg, CultureInfo.InvariantCulture)) is not null) return false; break;
                case 'o': { var view = _engine.ViewFor(_engine.State.PriorityPlayer); if (!_session!.ObserveSparring(_engine.State, view.LegalActions[int.Parse(arg, CultureInfo.InvariantCulture)].Action)) return false; break; }
                case 'd': case 'q':
                    if (_engine.State.PendingDecisions.FirstOrDefault() is not { } asked) return false;
                    if (!_engine.SubmitAnswer(new DecisionAnswer(asked.Id, arg.Length == 0 ? [] : arg.Split('\u001f'))).Accepted) return false;
                    AfterMove(); break;
                case 'c': { var view = _engine.ViewFor(_you); if (!_engine.Submit(view.LegalActions[int.Parse(arg, CultureInfo.InvariantCulture)].Action).Accepted) return false; break; }
                case 'n': if (!_session!.Advance()) return false; break;
                case 'b': if (!_session!.Back()) return false; break;
                case 's': _free = true; _session!.Skip(); break;
                case 'h': _hints++; break;
                default: return false;
            }
            Ops.Add(op);
            return true;
        }
        catch (Exception) { return false; }
    }

    // ------------------------------------------------------------------ the state

    private State Refuse(string reason)
    {
        var state = Build([]);
        return state with { Refused = reason, N = _n };
    }

    private State Commit(bool quiet = false)
    {
        var state = Build(quiet ? [] : null);
        _n++;
        return state with { N = _n };
    }

    private void Rebuild() => Build([]);

    private State Build(List<Event>? events)
    {
        var view = _engine.ViewFor(_you);
        var offered = view.LegalActions;
        var decisions = view.PendingDecisions;
        var step = _lesson is not null && _session is { IsComplete: false } s0 && !_free ? s0.Current : null;
        if (step is { Kind: not VCardTutorialKind.Solve })
        {
            var state = _engine.State;
            string Definition(CardInstanceId id) => state.Cards.GetDefinition(id).Id;
            offered = offered.Where(offer => step.Kind switch
            {
                VCardTutorialKind.Act when step.ExpectsAction!.StartsWith("PlayCardAction", StringComparison.Ordinal) =>
                    offer.Action is PlayCardAction play && step.CardId is { } card && string.Equals(Definition(play.Card), card, StringComparison.Ordinal)
                    && (play.Targets.Count == 0 || state.Cards.Get(play.Targets[0]).Zone.Kind != ZoneKind.Backstage) && play.ChosenModes.Count == 0,
                VCardTutorialKind.Act when step.ExpectsAction.StartsWith("ActivateAbilityAction", StringComparison.Ordinal) =>
                    offer.Action is ActivateAbilityAction ability && ability.AbilityId == VCardRules.LockAbilityId && step.CardId is { } locked
                    && string.Equals(Definition(ability.Card), locked, StringComparison.Ordinal),
                VCardTutorialKind.Act => offer.Action is PassPriorityAction && state.ActivePlayer == _you && state.Phase == VCardRules.PhaseMain,
                VCardTutorialKind.Event => offer.Action is PassPriorityAction && state.Phase == VCardRules.PhaseMain,
                _ => false,
            }).ToArray();
            decisions = decisions.Select(q => q with { Options = VCardTutorial.AllowedOptions(step, q.Options, id => state.Cards.TryGet(id) is null ? null : Definition(id)) }).ToArray();
        }

        var p = new Presenter(_catalogue, T, view);
        _shown.Clear();
        var list = new List<ActionOffer>();
        var mainTaken = false;
        for (var raw = 0; raw < view.LegalActions.Count; raw++)
        {
            var offer = view.LegalActions[raw];
            if (offer.Action.Player != _you || offer.Action is ConcedeAction or ApplyDecisionAction) continue;
            if (!offered.Any(o => ReferenceEquals(o, offer))) continue;
            var isPass = offer.Action is PassPriorityAction;
            var shown = p.Offer(_shown.Count, offer, isPass && !mainTaken);
            if (shown is null) continue;
            mainTaken |= shown.Main;
            _shown.Add((raw, offer)); list.Add(shown);
        }

        var (who, move) = Turn();
        var evs = events ?? EventReader.Read(_last, p, T);
        if (events is null) _last = p; else if (events.Count == 0 && _last is null) _last = p;
        var youName = T.You; var foeName = view.Players.First(x => x.Id == _foe).DisplayName;
        var turnsToWin = _engine.Rules is VCardRules ? PointsToWin() : 0;
        var window = VCardResponseWindow.Read(view, "vcard") is not null;
        return new State
        {
            Mode = _lesson is null ? "match" : "lesson", Next = who switch { Who.Over => "over", Who.You => "you", Who.Foe => "foe", _ => "auto" },
            Turn = view.TurnNumber, Phase = new IdName { Id = view.Phase, Name = T.PhaseName(view.Phase) },
            YourTurn = view.ActivePlayer == _you, Window = window, PointsToWin = turnsToWin,
            You = p.SeatOf(_you, youName, true), Foe = p.SeatOf(_foe, foeName, false), World = p.World(), Queue = p.Queue(),
            Actions = list, Ask = p.AskOf(decisions.FirstOrDefault()), Events = evs,
            Log = view.Log.TakeLast(60).Select(line => T.Server(LogLines.Readable(view, line))).ToList(),
            Over = OverOf(view), Lesson = _lesson is null ? null : LessonOf(view, who, decisions.FirstOrDefault()),
        };
    }

    private int PointsToWin() => (VCardFormat.ByName(_lesson?.Format.Name ?? Request.Format) ?? VCardFormat.Standard).PointsToWin;

    private Over? OverOf(PlayerView view)
    {
        if (_engine.Outcome is null) return null;
        if (_lesson is not null && !_free) return null;
        var won = _engine.Outcome == MatchOutcome.PlayerAWin;
        var drawn = _engine.Outcome == MatchOutcome.Draw;
        var me = view.Players.First(x => x.Id == _you); var them = view.Players.First(x => x.Id != _you);
        var reason = $"{me.Score} – {them.Score}";
        if (them.HasLost && them.LossReason is { Length: > 0 } why) reason += " · " + T.Server(why);
        else if (me.HasLost && me.LossReason is { Length: > 0 } mine) reason += " · " + T.Server(mine);
        return new Over { Won = won, Title = T.Text(won ? "lesson.vcard.over_won_title" : drawn ? "lesson.vcard.over_draw_title" : "lesson.vcard.over_lost_title"), Reason = reason };
    }

    private static string Anchor(string a) => a switch
    {
        "Score.Me" => "you:points", "Score.Opponent" => "foe:points", "Hand.Me" => "you:hand", "ActiveSpot.Me" => "you:active", "ActiveSpot.Opponent" => "foe:active",
        "PowerLevel.Me" => "you:active", "MascotSpot.Me" => "you:mascot", "WorldSpot" => "world", "EndTurn.Me" => "main-button", "Question.Me" => "main-button",
        _ when a.StartsWith("Backstage.Me.", StringComparison.Ordinal) => "you:backstage:" + a["Backstage.Me.".Length..],
        _ when a.StartsWith("Backstage.Opponent.", StringComparison.Ordinal) => "foe:backstage:" + a["Backstage.Opponent.".Length..],
        _ => "log",
    };

    private LessonState LessonOf(PlayerView view, Who who, DecisionView? asked)
    {
        var lesson = _lesson!; var session = _session!;
        var title0 = lesson.Number switch { 1 => "lesson.vcard.title", 2 => "lesson.vcard2.title", _ => "lesson.vcard3.title" };
        var learnerWon = _engine.Outcome == MatchOutcome.PlayerAWin;
        var stuck = !_free && session.IsStuck(_engine.Outcome, learnerWon);
        var last = VCardLessons.After(lesson.Id) is null;
        var next = VCardLessons.After(lesson.Id);
        if (stuck)
        {
            var puzzle = session.Current is { Kind: VCardTutorialKind.Solve };
            return new LessonState { Id = lesson.Id, Step = session.Index + 1, Steps = lesson.Steps.Count, Kind = "failed", Title = T.Text(puzzle ? "lesson.vcard.failed_title" : "lesson.vcard.stuck_title"), Text = T.Text(puzzle ? "lesson.vcard.failed" : "lesson.vcard.stuck"), CanRetry = true };
        }
        if (_free || session.Current is null)
        {
            var over = _free && _engine.Outcome is not null;
            var key = _free ? "lesson.vcard.free" : last ? "lesson.vcard.complete_last" : lesson.Number == 1 ? "lesson.vcard.complete" : "lesson.vcard.complete2";
            return new LessonState
            {
                Id = lesson.Id, Step = lesson.Steps.Count, Steps = lesson.Steps.Count, Kind = "done", Free = _free,
                Title = T.Text(_free ? "lesson.vcard.free_title" : "lesson.vcard.complete_title"), Text = T.Text(key),
                NextLesson = (!_free || over) && next is not null ? next.Id : null,
                NextLabel = (!_free || over) ? T.Text(next is null ? "lesson.vcard.play_bot" : "lesson.vcard.next_lesson") : null, CanRetry = true,
            };
        }
        var step = session.Current;
        var ask = asked is not null && who == Who.You && _engine.State.PendingDecisions.Count > 0 && _engine.State.PendingDecisions[0].Player == _you ? step.AskFor(asked.Kind) : null;
        var hints = step.Kind == VCardTutorialKind.Solve ? step.HintIds ?? [] : [];
        var body = ask?.BodyId ?? step.BodyId;
        return new LessonState
        {
            Id = lesson.Id, Step = session.Index + 1, Steps = lesson.Steps.Count,
            Kind = step.Kind switch { VCardTutorialKind.Read => "read", VCardTutorialKind.Act => "do", VCardTutorialKind.Event => "event", _ => "solve" },
            Title = T.Lesson(ask?.TitleId ?? step.TitleId), Text = T.Lesson(body),
            Hint = _hints > 0 && _hints <= hints.Count ? T.Lesson(hints[_hints - 1]) : null, HintsLeft = Math.Max(0, hints.Count - _hints),
            Anchors = (ask is null ? step.Anchors : ["Question.Me"]).Select(Anchor).Distinct().ToList(),
            CanBack = step.Kind == VCardTutorialKind.Read && session.Index > 0 && lesson.Steps[session.Index - 1].Kind == VCardTutorialKind.Read && ask is null,
            CanNext = step.Kind == VCardTutorialKind.Read && ask is null,
            NextLabel = step.NextId is { } caption ? T.Lesson(caption) : T.Text("lesson.vcard.next"),
            CanRetry = step.Kind == VCardTutorialKind.Solve,
        };
    }
}
