// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json;
using TCGEngine.Core;

namespace TCGEngine.Core;

/// <summary>
/// Plays a recorded match back, action by action, in a match built only from the recording.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why this exists.</b> A replay that can be written but not read is an archive, not a replay.
/// The point of recording a match is to be able to look at it again — to step through a turn that
/// went wrong, to prove a claim about what happened, to reproduce a bug. This is the second half of
/// that, and the only part of it that was missing.
/// </para>
/// <para>
/// <b>Nothing is read from the game that produced the recording.</b> A fresh
/// <see cref="MatchEngine"/> is built from the recording's own seed, decks and config, and the
/// recorded actions are fed to it in order. Allowed to look at the original, it would prove nothing
/// about determinism.
/// </para>
/// <para>
/// <b>It does not claim agreement, because it cannot know any.</b> A recording carries actions, not
/// answers. On its own it can be played back and watched — that is what a spectator wants — but
/// "the replay ran" and "the replay matched" would be the same sentence. So the class produces the
/// replayed game and keeps every intermediate state; the caller, who holds the original, asks
/// <see cref="Vergleiche"/>.
/// </para>
/// </remarks>
public sealed class ReplayPlayer
{
    private readonly MatchEngine? _engine;
    private readonly MatchReplay _replay;
    private readonly string? _currentRepair;
    private readonly Lazy<ReplayOutcome>? _legacyPlayback;
    private ReplayDivergence? _repairBoundaryDivergence;

    /// <summary>Why the recording was refused before a match could be built, or null.</summary>
    private readonly string? _refusal;

    /// <summary>The operator-side detail of the refusal, never shown to a client.</summary>
    private readonly string? _refusalDetail;

    /// <summary>The per-seat diagnostics of a refused recording, for the operator channel.</summary>
    private IReadOnlyList<MatchAdmissionDiagnostic> _admissionDiagnostics =
        Array.Empty<MatchAdmissionDiagnostic>();

    /// <summary>
    /// Why each seat's deck was refused, when the recording was refused by admission.
    /// </summary>
    /// <remarks>
    /// Empty unless admission refused the recording. These name decks and cards, so they belong to
    /// an operator - a spectator asking to watch a recording may be told it cannot be played, not
    /// what the decks contained.
    /// </remarks>
    public IReadOnlyList<MatchAdmissionDiagnostic> AdmissionDiagnostics => _admissionDiagnostics;

    /// <summary>The operator-side reason the recording could not be built, or null.</summary>
    public string? RefusalDetail => _refusalDetail;

    /// <summary>How many recorded actions were applied without being refused.</summary>
    public int ReplayedSteps { get; private set; }

    /// <summary>Null while the recording played through; the first refusal otherwise.</summary>
    public ReplayDivergence? Divergence { get; private set; }

    /// <summary>
    /// The event log after every applied step, so a caller holding the original can compare.
    /// </summary>
    /// <remarks>
    /// <b>Kept, not just counted.</b> "The replay ran" is the weak claim; "the two games agreed at
    /// every one of these states" is the strong one, and it needs the states rather than a verdict
    /// computed inside. A copy per step, because <c>EventLines</c> is rebuilt on every submit - a
    /// list of references to it would be the same list over and over at the end.
    /// </remarks>
    public List<IReadOnlyList<string>> States { get; } = new();

    /// <summary>
    /// Called with the replayed match after its dealt start and after every applied step while
    /// <see cref="Run"/> plays the recording.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>For a viewer that shows the recording step by step.</b> The first argument is the number of
    /// steps applied so far, 0 for the dealt start. The start is reported only when the recording
    /// passed the game, rules, card data and repair checks; a step that is refused, or that stops at
    /// a replay repair boundary, is never reported. Every reported engine therefore sits between two
    /// whole steps of a recording these rules accept.
    /// </para>
    /// <para>
    /// <b>Read only.</b> The callback must not submit anything: playback continues on the same engine
    /// after it returns. It runs on the thread that calls <see cref="Run"/>.
    /// </para>
    /// </remarks>
    public Action<int, MatchEngine>? StepApplied { get; init; }

    /// <summary>
    /// Whether <see cref="States"/> keeps the event log of every step (the default) or only the latest.
    /// </summary>
    /// <remarks>
    /// A viewer of a long recording compares nothing, and one copy of the whole log per step grows with
    /// the square of the match length. With false, <see cref="States"/> holds one entry and
    /// <see cref="Vergleiche"/> refuses, because its step numbers count the kept states.
    /// </remarks>
    public bool KeepAllStates { get; init; } = true;

    public ReplayPlayer(MatchReplay replay, IGameRules rules) : this(replay, rules, "0")
    {
    }

    /// <param name="cardDataVersion">The trusted target pool revision, not a value copied from the recording.</param>
    public ReplayPlayer(MatchReplay replay, IGameRules rules, string cardDataVersion)
    {
        _replay = replay ?? throw new ArgumentNullException(nameof(replay));
        ArgumentNullException.ThrowIfNull(rules);
        if (string.IsNullOrWhiteSpace(cardDataVersion))
            throw new ArgumentException("A target card data version is required.", nameof(cardDataVersion));
        _currentRepair = rules.ReplayRepairRevision;

        // The decks come out of the recording, keyed by whatever the room used. The map is keyed by
        // the deck id in the config, because that is what the engine looks up - and a recording that
        // names a deck the engine does not have is exactly the case the divergence report is for.
        var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

        foreach (var entry in replay.Decks)
        {
            var id = deckIdOf(replay.Config, entry.Player);

            if (id is null)
                continue;

            // Checked before the collapse. Two recorded seats may name one deck id; keeping the last
            // entry silently hands both seats one of the two decks and asserts a game that was never
            // played. Identical lists are one deck named twice and stay supported. Only a module that
            // certifies its domain asks for this - every other game replays what it always replayed.
            if (rules.CertifiesClosedDomain
                && decks.TryGetValue(id, out var seen)
                && !SameCards(seen, entry.CardIds))
            {
                _refusal = "The recording assigns different card lists to one deck id.";
                _refusalDetail = $"deck id '{id}' carries {seen.Count} and {entry.CardIds.Count} recorded cards";
                return;
            }

            decks[id] = entry.CardIds;
        }

        try
        {
            _engine = new MatchEngine(replay.Config, rules, decks, seed: replay.Seed, cardDataVersion: cardDataVersion);
            if (_currentRepair is not null && replay.ReplayRepairRevision is null)
            {
                // Submit is not transactional. Publish the engine only after a clean run,
                // and never execute another guarded step on an engine we have handed out.
                _legacyPlayback = new Lazy<ReplayOutcome>(RunCore);
            }
        }
        catch (MatchAdmissionException refusal)
        {
            // A recording whose decks no longer fit the admitted domain is refused as a result, not
            // as a constructor crash: the caller asked "can this recording be played" and gets the
            // structured answer every other refusal gets. Nothing was dealt and no action ran.
            _refusal = refusal.PublicReason;
            _refusalDetail = string.Join("; ", refusal.Diagnostics.Select(d => d.Detail));
            _admissionDiagnostics = refusal.Diagnostics;
        }
    }

    /// <summary>The replayed match, for reading its state and outcome.</summary>
    /// <remarks>
    /// An unmarked recording played under rules with a repair revision exposes its engine only
    /// after successful playback. If playback diverges, use <see cref="States"/> for the prefix.
    /// </remarks>
    /// <exception cref="InvalidOperationException">No engine state is available to the caller.</exception>
    public MatchEngine Engine
    {
        get
        {
            if (_legacyPlayback is { } playback && (!playback.IsValueCreated || !playback.Value.Complete))
                throw new InvalidOperationException("The engine is unavailable until legacy playback completes successfully.");

            return _engine ?? throw new InvalidOperationException(
                $"No match was built from this recording: {_refusal ?? "the recording was refused"}");
        }
    }

    /// <summary>
    /// Runs the whole recording and reports what came of it.
    /// </summary>
    /// <remarks>
    /// <b>Stops at the first refusal.</b> Continuing past one produces a cascade of differences that
    /// all trace back to the same moment, and the first one is the useful one.
    /// Guarded legacy playback runs once; subsequent calls return the same result.
    /// </remarks>
    public ReplayOutcome Run() => _legacyPlayback?.Value ?? RunCore();

    private ReplayOutcome RunCore()
    {
        // Refused before playback: no seed, no deck and no action was applied, and the report says
        // so rather than continuing with half a recording.
        if (_engine is null)
        {
            IReadOnlyList<string> empty = Array.Empty<string>();
            States.Add(empty);
            Divergence = new ReplayDivergence(0, _refusal ?? "the recording was refused", null, empty);
            return new ReplayOutcome(0, _replay.Entries.Count, Divergence, null,
                new Dictionary<PlayerId, int>());
        }

        States.Add(_engine.State.EventLines.ToList());

        // A snapshot's version gate does not protect playback. Refuse before applying any entry,
        // including for an empty recording, and keep untrusted header values out of diagnostics.
        if (Divergence is null && !string.Equals(_replay.GameId, _engine.Rules.GameId, StringComparison.Ordinal))
            Divergence = new ReplayDivergence(0, "The replay game does not match the current rules.", null, States[^1]);
        else if (Divergence is null && !string.Equals(_replay.RulesVersion, _engine.Rules.RulesVersion, StringComparison.Ordinal))
            Divergence = new ReplayDivergence(0, "The replay rules version does not match the current rules.", null, States[^1]);
        else if (Divergence is null && !string.Equals(_replay.CardDataVersion, _engine.CardDataVersion, StringComparison.Ordinal))
            Divergence = new ReplayDivergence(0, "The replay card data version does not match the current card data.", null, States[^1]);

        var recordedRepair = _replay.ReplayRepairRevision;
        if (Divergence is null && recordedRepair is not null
            && !string.Equals(recordedRepair, _currentRepair, StringComparison.Ordinal))
            Divergence = new ReplayDivergence(0, "The replay repair revision does not match the current rules.", null, States[^1]);
        var legacy = _legacyPlayback is not null;

        if (Divergence is null)
            StepApplied?.Invoke(0, _engine);

        foreach (var entry in _replay.Entries)
        {
            if (Divergence is not null)
                break;

            if ((entry.Action is null) == (entry.Answer is null))
            {
                Divergence = new ReplayDivergence(
                    ReplayedSteps, "a replay entry must contain exactly one action or decision answer",
                    null, States[^1]);
                break;
            }

            var action = entry.Action;
            if (entry.Answer is not null)
            {
                // If the decision is not there, the recording and the rules disagree, and that is
                // worth saying rather than silently skipping.
                var offen = _engine.State.PendingDecisions
                    .FirstOrDefault(d => d.Id == entry.Answer.Id);

                if (offen is null)
                {
                    Divergence = new ReplayDivergence(
                        ReplayedSteps, "recorded answer to a question the game never asked", null, null);
                    break;
                }

                // Player must be set: GameAction.Player is init-only and defaults to seat zero,
                // and a rules module's ValidateDecisionAnswer refuses an answer that did not come from
                // the player the question was asked of. A replay of a payment therefore diverged at
                // the first spell - "Waiting for P1 to answer decision 1 (PayMana)" - because the
                // replay answered P1's question in P0's name.
                action = new ApplyDecisionAction(offen, entry.Answer) { Player = offen.Player };
            }

            ActionResult result;
            try
            {
                result = legacy ? _engine.SubmitLegacyReplayStep(action!) : _engine.Submit(action!);
            }
            catch (ReplayRepairBoundaryException)
            {
                // Submit is not transactional. Do not append (or expose through Engine) a step
                // that may have performed part of its work before it reached the repaired rule.
                Divergence = _repairBoundaryDivergence = new ReplayDivergence(ReplayedSteps,
                    $"The recording predates the replay repair '{_currentRepair}' required by this action",
                    action, States[^1]);
                return new ReplayOutcome(ReplayedSteps, _replay.Entries.Count,
                    Divergence, null, new Dictionary<PlayerId, int>());
            }

            if (!result.Accepted)
            {
                Divergence = new ReplayDivergence(ReplayedSteps,
                    result.Error ?? (entry.Answer is null ? "the recorded action was refused" : "the recorded decision answer was refused"),
                    entry.Action, States[^1]);
                break;
            }

            ReplayedSteps++;
            var state = _engine.State.EventLines.ToList();
            if (KeepAllStates)
                States.Add(state);
            else
                States[^1] = state;
            StepApplied?.Invoke(ReplayedSteps, _engine);
        }

        return new ReplayOutcome(
            ReplayedSteps,
            _replay.Entries.Count,
            Divergence,
            _engine.Outcome,
            _engine.State.Players.ToDictionary(p => p.Id, p => p.Life));
    }

    /// <summary>
    /// Compares this replay against the match that produced the recording, step for step.
    /// </summary>
    /// <remarks>
    /// <b>The check that means something, and it has to be asked from outside.</b> A recording
    /// carries actions, not answers: on its own it can be played back and watched, but "the replay
    /// ran" and "the replay matched" would be the same sentence. The caller holds the original, so
    /// the caller asks the question.
    /// </remarks>
    /// <param name="original">The live match, still holding its own event log.</param>
    /// <returns>The first difference, or null when the two games agree throughout.</returns>
    /// <remarks>
    /// <b>Compares the final state against the final replay state.</b> A live match holds one log,
    /// the whole game; a replay holds one per step. Comparing the last of one against the first of
    /// the other would report a difference for every match ever recorded, which is not a
    /// diagnosis. The last replayed step is the one that has to match the original as it stands.
    /// </remarks>
    public ReplayDivergence? Vergleiche(MatchEngine original)
    {
        ArgumentNullException.ThrowIfNull(original);

        if (!KeepAllStates)
            throw new InvalidOperationException("This playback kept only its latest state; a comparison needs every step.");

        if (_repairBoundaryDivergence is not null)
            return _repairBoundaryDivergence;

        if (States.Count == 0)
            return new ReplayDivergence(0, "the replay was never run", null, null);

        var erwartet = original.State.EventLines;
        var letzte = States[^1];

        if (letzte.Count == erwartet.Count)
        {
            for (var i = 0; i < letzte.Count; i++)
            {
                if (letzte[i] == erwartet[i])
                    continue;

                return new ReplayDivergence(
                    States.Count - 1,
                    $"event {i}: recorded [{kurz(erwartet[i])}], replayed [{kurz(letzte[i])}]",
                    null,
                    letzte);
            }

            return null;
        }

        var seite = letzte.Count < erwartet.Count ? "replay" : "original";
        var fehlt = letzte.Count < erwartet.Count ? erwartet : letzte;
        var zeile = Math.Min(letzte.Count, erwartet.Count);

        return new ReplayDivergence(
            States.Count - 1,
            $"the two games have {erwartet.Count} and {letzte.Count} events; "
            + $"the {seite} is missing [{kurz(fehlt[zeile])}]",
            null,
            letzte);
    }

    /// <summary>The first line in which two event logs differ, or null.</summary>
    private static ReplayDivergence? vergleiche(
        IReadOnlyList<string> replay, IReadOnlyList<string> original, int schritt)
    {
        var n = Math.Min(replay.Count, original.Count);

        for (var i = 0; i < n; i++)
        {
            if (replay[i] == original[i])
                continue;

            return new ReplayDivergence(
                schritt,
                $"event {i} of step {schritt}: recorded [{kurz(original[i])}], "
                + $"replayed [{kurz(replay[i])}]",
                null,
                replay);
        }

        if (replay.Count == original.Count)
            return null;

        return new ReplayDivergence(
            schritt,
            $"event count at step {schritt}: recorded {original.Count}, replayed {replay.Count}",
            null,
            replay);
    }

    private static string kurz(string zeile) =>
        zeile.Length <= 90 ? zeile : zeile[..90] + "...";

    /// <summary>Two recorded card lists holding the same cards, in any order.</summary>
    private static bool SameCards(IReadOnlyList<string> left, IReadOnlyList<string> right)
    {
        if (ReferenceEquals(left, right))
            return true;

        if (left.Count != right.Count)
            return false;

        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var card in left)
            counts[card] = counts.GetValueOrDefault(card) + 1;

        foreach (var card in right)
        {
            if (!counts.TryGetValue(card, out var remaining) || remaining == 0)
                return false;

            counts[card] = remaining - 1;
        }

        return true;
    }

    /// <summary>The deck id the config gave this player, or null.</summary>
    private static string? deckIdOf(MatchConfig config, PlayerId player)
    {
        if ((int)player.Value >= config.Players.Count)
            return null;

        return config.Players[(int)player.Value].DeckListId;
    }
}

/// <summary>What a replay run produced.</summary>
public sealed record ReplayOutcome(
    int ReplayedSteps,
    int TotalSteps,
    ReplayDivergence? Divergence,
    MatchOutcome? Outcome,
    IReadOnlyDictionary<PlayerId, int> Life)
{
    /// <summary>True when every recorded action was applied and the game agreed throughout.</summary>
    public bool Complete => Divergence is null;

    /// <summary>A one-line summary a caller can show or log without writing a formatter.</summary>
    public string Describe() =>
        Complete
            ? $"Replay complete: {ReplayedSteps}/{TotalSteps} steps, {Outcome?.ToString() ?? "undecided"}."
            : TotalSteps == 0
            ? $"Replay rejected before playback: {Divergence?.Reason}"
            : $"Replay diverged at step {ReplayedSteps + 1}/{TotalSteps}: {Divergence?.Reason}.";
}

/// <summary>Where a replay stopped being the game it recorded.</summary>
/// <param name="Step">The recorded step index, counted from zero.</param>
/// <param name="Reason">What differed, in words meant for a person to read.</param>
/// <param name="Action">The action that was being applied, when there was one.</param>
/// <param name="StateBefore">The event log before that action, for a fuller comparison.</param>
public sealed record ReplayDivergence(
    int Step,
    string Reason,
    GameAction? Action,
    IReadOnlyList<string>? StateBefore);

// Internal control flow for aborting a replay step from inside a rules instruction.
internal sealed class ReplayRepairBoundaryException : Exception;
