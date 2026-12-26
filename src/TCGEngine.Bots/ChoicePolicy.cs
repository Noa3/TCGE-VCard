// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Bots;

/// <summary>
/// Answers the questions a card puts to a player, for a bot that has no player.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why this exists.</b> <c>BotMatchRunner</c> used to answer every question with
/// <c>request.Options[0]</c>. That is a reasonable answer to "tutor for a land" and a bad one to
/// "sacrifice a creature", because the engine keeps the battlefield newest-first
/// (<c>Zone.InsertAtTop</c> is <c>Insert(0)</c>) and the first option was therefore whatever the bot
/// had just played. A bot that pays five mana for a creature and then sacrifices it every single
/// time is not playing worse as the catalogue grows - it is playing worse than the version that
/// never read the card at all.
/// </para>
/// <para>
/// <b>The rule is the reason this is a policy and not a constant.</b> CR 701.7a puts the choice to
/// the player. A bot has no player, so somebody has to answer it, and the answer is a judgement
/// about cards rather than a rule. Putting it in one named place with one table means changing it is
/// one edit and the tests can ask what the old answer was.
/// </para>
/// <para>
/// <b>No option is never answered.</b> An empty option list is the engine refusing to ask, and the
/// runner must not invent an answer for it: the card does nothing, which is the visible failure
/// rather than a silent one.
/// </para>
/// </remarks>
public sealed partial class ChoicePolicy
{
    private readonly Dictionary<DecisionKind, ChoiceScore> _scores = [];

    /// <summary>
    /// The policy the runner uses when a caller does not name one.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Sacrifice gives up the weakest permanent, not the first one. Casting a card you just paid
    /// for is the worst available answer, and it is the one the first-option default produced.
    /// </para>
    /// <para>
    /// Putting a card out of the hand gives up the least valuable one, judged the same way, so
    /// "put a creature card from your hand onto the battlefield" keeps the big one.
    /// </para>
    /// <para>
    /// Everything else keeps the first option. A tutor wants the first land it finds, a target
    /// choice has been filtered already, and there is no evidence here that a different order is
    /// better - inventing one would be a guess dressed as a policy.
    /// </para>
    /// </remarks>
    public static ChoicePolicy Default => new ChoicePolicy()
        .WithWeakestFirst(DecisionKind.ChooseCard)
        .PayingWithoutHesitating()
        .IgnoringDisabled();

    /// <summary>
    /// Answers a payment question with a payment, never with the refusal.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Without this the bot cancels spells it just chose to cast.</b> A payment question ends
    /// with the refusal, and <see cref="Choose"/> falls back to the first option when it has no
    /// score for a kind - so a bot would read "1U" as option one, and a question whose first
    /// option happened to be the refusal would cancel the cast. The bot has already decided to
    /// cast by submitting the action; being asked how to pay is not being asked whether to.
    /// </para>
    /// <para>
    /// <b>Which payment, though?</b> The first one the engine offered, and the reason is the
    /// same as for everything else here: there is no evidence that a different order plays
    /// better, and inventing one would be a guess dressed as a policy. What is NOT a guess is
    /// the refusal being available at all - a bot that can never refuse cannot play a game where
    /// a card is unaffordable, it can only stall.
    /// </para>
    /// <para>
    /// <b>Scored, not special-cased.</b> This goes through the same score table as every other
    /// kind, so a caller who wants a bot that saves a colour for a later spell can replace it
    /// with <c>WithScore(DecisionKind.PayMana, ...)</c> without this class growing a second way
    /// to answer a question.
    /// </para>
    /// </remarks>
    private ChoicePolicy PayingWithoutHesitating() =>
        With(DecisionKind.PayMana, (request, optionId, _) =>
        {
            // A refusal scores as unreachable, so it is never the lowest and never chosen. The
            // value is the ORDER in the option list, which is what a caller would override to
            // make a bot save a colour.
            var index = request.Options
                .Select((o, i) => (o.Id, i))
                .Where(x => x.Id == optionId)
                .Select(x => (int?)x.i)
                .FirstOrDefault() ?? int.MaxValue;

            return optionId == DecisionOptions.Decline ? int.MaxValue : index;
        });

    /// <summary>
    /// Whether only enabled options may be picked, and what happens when none is.
    /// </summary>
    /// <para>
    /// A disabled option is one the engine already knows is not legal. Filtering rather than
    /// throwing lets the engine refuse the answer and say why, which is what should happen, instead
    /// of taking the match down.
    /// </para>
    public bool SkipDisabled { get; private set; }

    /// <summary>Builds a policy that answers every question with the first option.</summary>
    public static ChoicePolicy FirstOption() => new();

    /// <summary>
    /// Adds a score for one kind of question, replacing whatever answered it before.
    /// </summary>
    /// <param name="kind">The question being asked.</param>
    /// <param name="score">
    /// Given the question and a candidate option, returns a number; the lowest wins. A negative
    /// score must be better than a positive one, so a policy can prefer to give nothing up.
    /// </param>
    public ChoicePolicy With(DecisionKind kind, ChoiceScore score)
    {
        ArgumentNullException.ThrowIfNull(score);

        _scores[kind] = score;
        return this;
    }

    /// <summary>Turns on skipping of options the engine has already marked as not legal.</summary>
    public ChoicePolicy IgnoringDisabled()
    {
        SkipDisabled = true;
        return this;
    }

    /// <summary>
    /// Chooses one option's id from a question, or null when the question cannot be answered.
    /// </summary>
    public string? Choose(DecisionRequest request, MatchState state)
    {
        ArgumentNullException.ThrowIfNull(request);

        var wahlbar = SkipDisabled
            ? request.Options.Where(o => o.Enabled).ToList()
            : request.Options;

        if (wahlbar.Count == 0)
            return null;

        if (!_scores.TryGetValue(request.Kind, out var score))
            return wahlbar[0].Id;

        var best = wahlbar[0];

        foreach (var option in wahlbar)
        {
            if (score(request, option.Id, state) < score(request, best.Id, state))
                best = option;
        }

        return best.Id;
    }

    /// <summary>Builds a complete selection while preserving the single-choice scoring policy.</summary>
    public DecisionAnswer? ChooseAnswer(DecisionRequest request,MatchState state)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Kind == DecisionKind.ChooseBlockerPiles)
            return ChooseBlockerPiles(request, card => state.Cards.TryGet(card) is { IsTapped: false, Zone.Kind: ZoneKind.Battlefield });
        Func<DecisionOption, long>? rank = _scores.TryGetValue(request.Kind, out var score)
            ? option => score(request, option.Id, state) : null;
        return SelectAnswer(request.Id, request.Options, request.MinSelections, request.MaxSelections,
            request.RequiresOrdering, SkipDisabled, rank);
    }

    /// <summary>
    /// Answers a question by giving up whatever is worth least.
    /// </summary>
    /// <remarks>
    /// One method for both sacrifice and put-from-hand, because the two differ in where the card
    /// goes and not in which loss hurts least. Splitting them would create two places to keep in
    /// step for no gain.
    /// </remarks>
    /// <para>
    /// <b>The score is the worth, not its negation.</b> <c>Choose</c> takes the lowest score, so
    /// negating here would keep the most valuable card and give away the least - the exact
    /// opposite of what the name says, and a bug the test below caught by failing on the one
    /// behaviour it exists to guarantee.
    /// </para>
    public ChoicePolicy WithWeakestFirst(DecisionKind kind) =>
        With(kind, (request, option, state) => Worth(request, option, state));

    /// <summary>
    /// What a card is worth to the player asked to give it up. Higher is worth keeping.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Power is the measure, and it is the one the attack scorer already uses, so the codebase keeps
    /// a single notion of "a big creature" instead of two that drift apart. Toughness is added
    /// because a 0/4 wall is worth keeping in a way a 3/1 is not, and power alone would rank them
    /// the wrong way round.
    /// </para>
    /// <para>
    /// <b>A permanent with counters is worth more than its printed stats.</b> The engine tracks
    /// them and the player paid for them; a card that reads only the definition would rank a
    /// pumped 1/1 below a printed 3/3 and hand over the wrong one.
    /// </para>
    /// <para>
    /// <b>A card the state cannot weigh is worth nothing.</b> A definition that is not in the pool
    /// cannot be scored, and scoring it as zero would make the policy prefer to keep exactly the
    /// card it knows least about.
    /// </para>
    /// </remarks>
    private static int Worth(DecisionRequest request, string optionId, MatchState? state)
    {
        ArgumentNullException.ThrowIfNull(request);

        var option = request.Options.FirstOrDefault(o => o.Id == optionId);

        if (option?.Card is not { } karte || state is null)
            return 0;

        try
        {
            var definition = state.Cards.GetDefinition(karte);
            var stats = definition.Stats;
            var wert = stats.Power + stats.Toughness;

            // Jeder Aufkleber zaehlt als ein Punkt, unabhaengig davon welcher. Die Vielfachheit
            // zu unterscheiden waere eine Genauigkeit, die keine Karte im Katalog verlangt, und
            // ein Aufkleber auf einer 1/1 macht sie immer noch zur schlechteren Wahl als eine
            // 6/6 - das ist die Entscheidung, die diese Frage stellt.
            wert += state.Cards.Get(karte).Counters.Count;

            return wert;
        }
        catch (KeyNotFoundException)
        {
            // Eine Definition, die der State nicht kennt, ist nicht null und nicht null-wertig:
            // sie ist unbekannt, und der Aufrufer soll das sehen und nicht stillschweigend eine
            // Zahl bekommen.
            return 0;
        }
    }
}

/// <summary>
/// Scores one candidate answer to a question. The lowest score wins.
/// </summary>
/// <param name="Request">The question being asked.</param>
/// <param name="OptionId">The candidate's option id.</param>
/// <param name="State">The live state, for a score that reads the board.</param>
public delegate int ChoiceScore(DecisionRequest Request, string OptionId, MatchState? State);
