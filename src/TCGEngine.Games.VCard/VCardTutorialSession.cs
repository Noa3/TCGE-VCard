// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>
/// Walks one player through <see cref="VCardTutorial.Steps"/>, deciding when a step is done.
/// </summary>
/// <remarks>
/// <para>
/// <b>The script is data; this is the state machine that reads it.</b> Without it, "step three is done"
/// is a sentence with no owner: the client would have to decide, in Godot, whether the action it just saw
/// satisfies the step - and the same question would be answered differently in a second client. The rules
/// of progress belong where they can be tested, which is here.
/// </para>
/// <para>
/// <b>An Act step needs the action <em>and</em> its effect.</b> Two steps expect <c>PlayCardAction:Vt</c>:
/// the first VTuber goes to the Active Spot, the second to the Backstage. A matcher that compared only
/// the action would jump to the later step on the first play, so every Act step names the anchor that must
/// be occupied before it counts - <see cref="VCardTutorialStep.RequiresAnchor"/>.
/// </para>
/// <para>
/// <b>A match can end under the tutorial's feet.</b> The sparring side can win; when it does, the lesson
/// cannot continue and the player must not be left on a step that will never complete. That state is
/// <see cref="IsStuck"/>, and it is reported rather than hidden.
/// </para>
/// </remarks>
public sealed class VCardTutorialSession
{
    private readonly VCardTutorialStep[] _steps;

    /// <summary>Starts the tutorial for a given pair of seats.</summary>
    /// <param name="learner">The seat being taught.</param>
    /// <param name="opponent">The other seat, which the script only ever points at.</param>
    /// <param name="steps">The script, defaulting to <see cref="VCardTutorial.Steps"/>.</param>
    public VCardTutorialSession(
        PlayerId learner,
        PlayerId opponent,
        IReadOnlyList<VCardTutorialStep>? steps = null)
    {
        _steps = (steps ?? VCardTutorial.Steps).ToArray();

        if (_steps.Length == 0)
            throw new ArgumentException("A tutorial needs at least one step.", nameof(steps));

        Learner = learner;
        Opponent = opponent;
    }

    /// <summary>The seat being taught.</summary>
    public PlayerId Learner { get; }

    /// <summary>The other seat.</summary>
    public PlayerId Opponent { get; }

    /// <summary>How many steps are done. Also the resume point.</summary>
    public int Index { get; private set; }

    /// <summary>True once every step is done.</summary>
    public bool IsComplete => Index >= _steps.Length;

    /// <summary>The step being shown, or null when the tutorial is complete.</summary>
    public VCardTutorialStep? Current => IsComplete ? null : _steps[Index];

    /// <summary>
    /// The concrete anchor names the current step highlights, already resolved to seats.
    /// </summary>
    public IReadOnlyList<string> HighlightedAnchors =>
        Current is null
            ? Array.Empty<string>()
            : Current.Anchors.Select(anchor => VCardTutorial.Resolve(anchor, Learner, Opponent)).ToArray();

    /// <summary>Steps still to come, for a progress display.</summary>
    public int Remaining => Math.Max(0, _steps.Length - Index);

    /// <summary>
    /// True while the page is read: the sparring partner waits, so nothing happens on the table that the page does not
    /// speak of, and what follows (a VTuber's entrance, a combat) begins when the learner turns the page.
    /// </summary>
    public bool HoldsSparring => Current is { Kind: VCardTutorialKind.Read };

    /// <summary>A <see cref="VCardTutorialKind.Solve"/> step's turn is over and it did not win: only a new start helps.</summary>
    public bool HasFailed { get; private set; }

    private int? _solveTurn;

    /// <summary>
    /// Reports the action the sparring partner is about to take. True when it would end its Main Phase and the current step
    /// waited for exactly that: the step is done and the action must not be sent yet.
    /// </summary>
    public bool ObserveSparring(MatchState state, GameAction next) =>
        next is PassPriorityAction && state.ActivePlayer == Opponent && state.Phase == VCardRules.PhaseMain
        && !VCardRules.AwaitsResponse(state) && Reached(VCardTutorialUntil.SparringReady);

    /// <summary>Looks at the table after anything happened on it: whether the learner's turn began, or a try is over.</summary>
    public bool ObserveTable(MatchState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (Current is { Kind: VCardTutorialKind.Solve })
        {
            _solveTurn ??= state.TurnNumber;
            HasFailed = state.TurnNumber > _solveTurn;
            return false;
        }

        return state.ActivePlayer == Learner && state.Phase == VCardRules.PhaseMain && state.PendingDecisions.Count == 0
            && Reached(VCardTutorialUntil.LearnerTurn);
    }

    /// <summary>Reports a combat that gave a point; a <see cref="VCardTutorialKind.Solve"/> step only counts the learner's.</summary>
    public bool ObserveCombat(bool learnerScored)
    {
        if (Current is not { Kind: VCardTutorialKind.Solve })
            return Reached(VCardTutorialUntil.Combat);
        if (!learnerScored)
            return false;
        Index++;
        return true;
    }

    private bool Reached(VCardTutorialUntil until)
    {
        if (Current is not { Kind: VCardTutorialKind.Event } step || step.Until != until)
            return false;
        Index++;
        return true;
    }

    /// <summary>
    /// Advances a <see cref="VCardTutorialKind.Read"/> or <see cref="VCardTutorialKind.Event"/> step.
    /// </summary>
    /// <returns>True when the step advanced; false when the current step needs something else.</returns>
    public bool Advance()
    {
        if (Current is not { Kind: VCardTutorialKind.Read or VCardTutorialKind.Event })
            return false;

        Index++;
        return true;
    }

    /// <summary>
    /// Reports a player action. Advances an Act step when the action matches <em>and</em> its anchor is
    /// occupied.
    /// </summary>
    /// <param name="action">What the player did.</param>
    /// <param name="playedKind">The card kind of a played card; ignored for other actions.</param>
    /// <param name="isOccupied">
    /// Asks the board whether a resolved anchor holds a card. The tutorial never inspects the board
    /// itself: it has no board, and a copy of the state would drift from the real one.
    /// </param>
    public bool Observe(GameAction action, VCardCardKind playedKind, Func<string, bool> isOccupied) =>
        Observe(action, playedKind, null, isOccupied);

    /// <summary>
    /// Reports a player action with the printed Power Level of the played card (null for a card without one).
    /// </summary>
    /// <remarks>
    /// The level is what tells the evolution step from the first VTuber: both end with a card in the Active Spot.
    /// </remarks>
    public bool Observe(GameAction action, VCardCardKind playedKind, int? playedPowerLevel, Func<string, bool> isOccupied) =>
        Observe(action, playedKind, playedPowerLevel, null, isOccupied);

    /// <summary>
    /// Reports a player action with the printed card it concerns: the card played, or the card locked.
    /// </summary>
    /// <param name="action">What the player did (the engine accepted it).</param>
    /// <param name="playedKind">The kind of the card the action concerns; ignored for a pass.</param>
    /// <param name="playedPowerLevel">Its printed Power Level, or null.</param>
    /// <param name="cardId">Its catalogue id (<c>vcard:rs-001</c>); a step that names a card only counts that card.</param>
    /// <param name="isOccupied">Asks the board whether a resolved anchor holds a card.</param>
    public bool Observe(GameAction action, VCardCardKind playedKind, int? playedPowerLevel, string? cardId, Func<string, bool> isOccupied)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(isOccupied);

        if (Current is not { Kind: VCardTutorialKind.Act } step)
            return false;

        if (!MatchesAction(step.ExpectsAction!, action, playedKind))
            return false;

        if (step.CardId is { } named && cardId is not null && !string.Equals(named, cardId, StringComparison.Ordinal))
            return false;

        if (step.MinimumPowerLevel is { } minimum && (playedPowerLevel is not { } level || level < minimum))
            return false;

        // The effect is the proof. A play that the engine refused, or that went somewhere else, leaves the
        // anchor empty and must not move the script on. A step without an anchor (a Lock, a pass) is proven by the
        // engine having accepted the very card it names.
        if (step.RequiresAnchor is { } required && !isOccupied(VCardTutorial.Resolve(required, Learner, Opponent)))
            return false;

        Index++;
        return true;
    }

    /// <summary>Steps back one, for a player who wants to re-read. Does nothing at the start.</summary>
    public bool Back()
    {
        if (Index == 0)
            return false;

        Index--;
        return true;
    }

    /// <summary>Jumps to the end. The caller records that the player skipped.</summary>
    public void Skip() => Index = _steps.Length;

    /// <summary>
    /// Restores a saved position, for a player who stops halfway and comes back.
    /// </summary>
    /// <param name="index">The step to resume at; equal to the step count means complete.</param>
    public void Restore(int index)
    {
        if (index < 0 || index > _steps.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(index), index, $"The tutorial has {_steps.Length} steps.");
        }

        Index = index;
    }

    /// <summary>
    /// True when the match has ended while the tutorial still had steps to show.
    /// </summary>
    /// <remarks>
    /// The sparring side can win, and then no further step can ever complete. A tutorial that stayed on
    /// its current step would look frozen; one that advanced anyway would teach a lesson the match did not
    /// demonstrate. The caller offers a restart, which is why this is a question rather than a side effect.
    /// </remarks>
    public bool IsStuck(MatchOutcome? outcome) => outcome is not null && !IsComplete;

    /// <summary>
    /// True when the match has ended in a way the remaining steps cannot explain.
    /// </summary>
    /// <remarks>
    /// <b>A won match is not a stuck lesson.</b> The lesson's own last steps - the point, the end - are read
    /// after the winning combat, which in the shortest format is also the end of the match. Only an ending the
    /// learner did not win (the sparring side scored, or the match was abandoned) leaves the script with
    /// nothing true to say; then the caller offers a restart.
    /// </remarks>
    public bool IsStuck(MatchOutcome? outcome, bool learnerWon) =>
        !IsComplete && HasFailed || outcome is not null && !IsComplete
        && (!learnerWon || _steps.Skip(Index).Any(step => step.Kind == VCardTutorialKind.Act));

    /// <summary>
    /// Whether an action matches an <c>Type:CardKind</c> expectation.
    /// </summary>
    private static bool MatchesAction(string expects, GameAction action, VCardCardKind playedKind)
    {
        var parts = expects.Split(':');

        if (parts.Length != 2)
            return false;

        return parts[0] switch
        {
            "PlayCardAction" => action is PlayCardAction && string.Equals(parts[1], playedKind.ToString(), StringComparison.Ordinal),
            "ActivateAbilityAction" => action is ActivateAbilityAction ability
                && string.Equals(ability.AbilityId, VCardRules.LockAbilityId, StringComparison.Ordinal)
                && parts[1] == VCardTutorial.LockAction,
            "PassPriorityAction" => action is PassPriorityAction,
            _ => false,
        };
    }
}
