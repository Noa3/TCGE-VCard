// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Plays a lesson the way the lesson screen does: the learner follows each step by its hinted action, the sparring side is
/// the real <see cref="VCardBot"/>, questions are answered with the step's narrowed options, windows nobody can answer pass.
/// </summary>
internal sealed class VCardLessonRun
{
    private static readonly VCardCatalog Catalogue = VCardCatalog.Load();

    public VCardLesson Lesson { get; }
    public MatchEngine Engine { get; }
    public VCardRules Rules { get; }
    public VCardTutorialSession Session { get; }
    public PlayerId Learner { get; }
    public PlayerId Opponent { get; }
    public MatchState State => Engine.State;
    public List<string> Trace { get; } = [];
    public int Questions { get; private set; }
    /// <summary>The words the lesson had for each question, with the number of answers it left; and the questions it had none for.</summary>
    public List<(string TitleId, int Answers)> Explained { get; } = [];
    public List<string> Unexplained { get; } = [];
    private readonly VCardBot _bot = new(seed: 11);

    public VCardLessonRun(VCardLesson lesson)
    {
        Lesson = lesson;
        Rules = lesson.CreateRules(Catalogue);
        Engine = new MatchEngine(lesson.CreateMatchConfig("Learner", "Sparring"), Rules, lesson.Decks, seed: lesson.Seed);
        Learner = State.Players[0].Id;
        Opponent = State.Players[1].Id;
        Session = new VCardTutorialSession(Learner, Opponent, lesson.Steps);
        Settle();
    }

    public string DefinitionOf(CardInstanceId id) => State.Cards.GetDefinition(id).Id;

    public string NameOf(CardInstanceId id) => State.Cards.GetDefinition(id).Name;

    private bool Occupied(string anchor)
    {
        if (anchor == "WorldSpot") return State.Zone(VCardRules.WorldSpot).Count > 0;
        var parts = anchor.Split('.');
        var seat = new PlayerId(int.Parse(parts[1][1..]));
        var zone = parts[0] switch
        {
            "ActiveSpot" => VCardRules.ActiveSpot(seat),
            "MascotSpot" => VCardRules.MascotSpot(seat),
            "Backstage" => VCardRules.BackstageSlot(seat, int.Parse(parts[2])),
            _ => throw new InvalidOperationException(anchor),
        };
        return State.Zone(zone).Count > 0;
    }

    /// <summary>How often the learner ended a turn; a lesson asks for it once.</summary>
    public int TurnsEnded { get; private set; }

    private int _points;

    private void Submit(GameAction action)
    {
        var result = Engine.Submit(action);
        Assert.True(result.Accepted, result.Error);
    }

    /// <summary>What the lesson screen tells the session after anything happened on the table.</summary>
    private void Observe()
    {
        var points = State.Players.Sum(player => Rules.ScoreSystem.ScoreOf(State, player.Id));
        if (points > _points)
            Session.ObserveCombat(Rules.ScoreSystem.ScoreOf(State, Learner) > _learnerPoints);
        _points = points;
        _learnerPoints = Rules.ScoreSystem.ScoreOf(State, Learner);
        Session.ObserveTable(State);
    }

    private int _learnerPoints;

    /// <summary>
    /// Lets the sparring side and the automatic continues run until the learner has something to do, to answer or to read.
    /// </summary>
    public void Settle()
    {
        for (var guard = 0; guard < 600 && Engine.Outcome is null; guard++)
        {
            Observe();
            if (State.PendingDecisions.Count > 0)
            {
                var request = State.PendingDecisions[0];
                if (request.Player == Learner || Session.HoldsSparring)
                    return;
                var answer = _bot.DecideDecision(Engine.ViewFor(Opponent), request.Id)
                             ?? new DecisionAnswer(request.Id, request.Options.Where(option => option.Enabled)
                                 .Take(Math.Max(request.MinSelections, Math.Min(1, request.MaxSelections))).Select(option => option.Id).ToArray());
                Assert.True(Engine.SubmitAnswer(answer).Accepted);
                continue;
            }

            var seat = State.PriorityPlayer;
            var view = Engine.ViewFor(seat);
            if (seat == Opponent)
            {
                if (Session.HoldsSparring)
                    return;
                var action = _bot.DecideAction(view) ?? view.LegalActions.First(offer => offer.Action is PassPriorityAction).Action;
                if (Session.ObserveSparring(State, action))
                    return;
                Submit(action);
                continue;
            }

            var own = view.LegalActions.Where(offer => offer.Action.Player == Learner).ToArray();
            var onlyPass = own.All(offer => offer.Action is PassPriorityAction);
            var window = State.ActivePlayer != Learner && State.Phase == VCardRules.PhaseMain;
            var waitsForReinforcement = Session.Current is { Kind: VCardTutorialKind.Act, ExpectsAction: "PlayCardAction:Support" };
            // A phase that offers only "continue", and a window the learner has nothing to say to (or no step asks about).
            if (onlyPass && (State.Phase != VCardRules.PhaseMain || window) || window && !waitsForReinforcement)
            {
                Submit(own.First(offer => offer.Action is PassPriorityAction).Action);
                continue;
            }

            return;
        }

        Observe();
    }

    /// <summary>Answers the learner's open questions with the current step's narrowed options.</summary>
    public void AnswerQuestions()
    {
        while (State.PendingDecisions.Count > 0 && State.PendingDecisions[0].Player == Learner && Engine.Outcome is null)
        {
            var request = State.PendingDecisions[0];
            var allowed = VCardTutorial.AllowedOptions(Session.Current, request.Options.ToList(), DefinitionOf0);
            var picks = allowed.Where(option => option.Enabled)
                .Take(Math.Max(request.MinSelections, Math.Min(1, request.MaxSelections))).Select(option => option.Id).ToArray();
            if (Session.Current?.AskFor(request.Kind) is not { } words) Unexplained.Add(request.Prompt);
            else Explained.Add((words.TitleId, allowed.Count));
            Trace.Add($"answer: {request.Prompt} -> {string.Join(",", allowed.Where(option => picks.Contains(option.Id)).Select(option => option.Label))}");
            Assert.True(Engine.SubmitAnswer(new DecisionAnswer(request.Id, picks)).Accepted);
            Questions++;
            Settle();
        }
    }

    private string? DefinitionOf0(CardInstanceId id) => State.Cards.TryGet(id) is null ? null : DefinitionOf(id);

    /// <summary>The learner's offers while the step is shown: what the lesson screen lights.</summary>
    public IReadOnlyList<LegalAction> Offers(VCardTutorialStep step) => Engine.ViewFor(Learner).LegalActions.Where(offer => step.Kind switch
    {
        VCardTutorialKind.Act when step.ExpectsAction!.StartsWith("PlayCardAction", StringComparison.Ordinal) =>
            offer.Action is PlayCardAction play && DefinitionOf(play.Card) == step.CardId
            && (play.Targets.Count == 0 || State.Cards.Get(play.Targets[0]).Zone.Kind != ZoneKind.Backstage) && play.ChosenModes.Count == 0,
        VCardTutorialKind.Act when step.ExpectsAction!.StartsWith("ActivateAbilityAction", StringComparison.Ordinal) =>
            offer.Action is ActivateAbilityAction ability && ability.AbilityId == VCardRules.LockAbilityId && DefinitionOf(ability.Card) == step.CardId,
        VCardTutorialKind.Act => offer.Action is PassPriorityAction && State.ActivePlayer == Learner && State.Phase == VCardRules.PhaseMain,
        VCardTutorialKind.Event => offer.Action is PassPriorityAction && State.Phase == VCardRules.PhaseMain,
        _ => false,
    }).ToList();

    /// <summary>Does what an Act step asks and reports it to the session.</summary>
    public void DoAct(VCardTutorialStep step)
    {
        var offers = Offers(step);
        Assert.True(offers.Count >= 1, $"Step '{step.Id}': the learner is offered nothing ({string.Join("; ", Engine.ViewFor(Learner).LegalActions.Select(offer => offer.Label))})");
        var action = offers[0].Action;
        var (kind, level, card) = (VCardCardKind.Vt, (int?)null, (string?)null);
        if (action is PlayCardAction play) { card = DefinitionOf(play.Card); var printed = Catalogue.Require(card); kind = printed.Kind; level = printed.PowerLevel; }
        if (action is ActivateAbilityAction lockAction) { card = DefinitionOf(lockAction.Card); kind = Catalogue.Require(card).Kind; }
        Submit(action);
        if (action is PassPriorityAction) TurnsEnded++;
        Trace.Add($"act: {offers[0].Label}");
        Assert.True(Session.Observe(action, kind, level, card, Occupied), $"Step '{step.Id}' did not complete after '{offers[0].Label}'.");
        // What an Event step waits for happens while that step is shown.
        if (Session.Current is not { Kind: VCardTutorialKind.Event }) Settle();
    }

    /// <summary>Takes any offered action of the learner, as a <see cref="VCardTutorialKind.Solve"/> step allows.</summary>
    public void Play(LegalAction offer)
    {
        Submit(offer.Action);
        if (offer.Action is PassPriorityAction && State.PendingDecisions.Count == 0) TurnsEnded++;
        Trace.Add($"play: {offer.Label}");
        Settle();
    }

    public VCardPowerLevel PowerLevel(PlayerId seat) => Rules.PowerLevelOf(State, seat);

    public IReadOnlyList<string> Log => Engine.ViewFor(Learner).Log;

    /// <summary>Plays every step, calling <paramref name="after"/> with the step that just ended.</summary>
    /// <param name="before">Called with a step before it is played.</param>
    /// <param name="after">Called with a step once it ended.</param>
    /// <param name="solve">Plays the turn of a <see cref="VCardTutorialKind.Solve"/> step.</param>
    public void PlayThrough(Action<VCardTutorialStep>? before = null, Action<VCardTutorialStep>? after = null, Action<VCardLessonRun>? solve = null)
    {
        for (var guard = 0; guard < 80 && !Session.IsComplete; guard++)
        {
            AnswerQuestions();
            var step = Session.Current!;
            var index = Session.Index;
            before?.Invoke(step);
            switch (step.Kind)
            {
                case VCardTutorialKind.Read:
                    Assert.True(Session.Advance(), step.Id);
                    break;
                case VCardTutorialKind.Act:
                    DoAct(step);
                    break;
                case VCardTutorialKind.Event:
                    Settle();
                    break;
                case VCardTutorialKind.Solve:
                    (solve ?? throw new InvalidOperationException($"'{step.Id}' needs a solution."))(this);
                    break;
            }

            // Before the next step's own events: what the step promised is what the table shows now.
            Assert.Equal(index + 1, Session.Index);
            AnswerQuestions();
            after?.Invoke(step);
            Assert.False(Session.IsStuck(Engine.Outcome, Engine.Outcome == MatchOutcome.PlayerAWin), step.Id);
        }

        Assert.True(Session.IsComplete);
    }
}
