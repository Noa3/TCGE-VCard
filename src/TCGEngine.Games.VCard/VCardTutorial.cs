// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>How a tutorial step is satisfied.</summary>
public enum VCardTutorialKind
{
    /// <summary>The player reads. Any click or Enter continues; the veil swallows the input.</summary>
    Read = 0,

    /// <summary>The player acts, and the step waits for that action <em>and</em> its effect.</summary>
    Act = 1,

    /// <summary>The match goes on by itself until <see cref="VCardTutorialStep.Until"/>. No input needed.</summary>
    Event = 2,

    /// <summary>The player plays on their own: every offer stands, and the step ends when they win the round's combat.</summary>
    Solve = 3,
}

/// <summary>What an <see cref="VCardTutorialKind.Event"/> step waits for.</summary>
public enum VCardTutorialUntil
{
    /// <summary>The round's combat gave a point (7.3.0.2).</summary>
    Combat = 0,

    /// <summary>The sparring partner has nothing left to play in its Main Phase; the turn is not ended yet.</summary>
    SparringReady = 1,

    /// <summary>The learner's Main Phase begins, after their Reveal Phase in their first turn.</summary>
    LearnerTurn = 2,
}

/// <summary>
/// One step of the in-game tutorial: what to show, what it points at, and what ends it.
/// </summary>
/// <param name="Id">Stable id. Part of replay and localization compatibility.</param>
/// <param name="Kind">Whether this step is read, done, or waited for.</param>
/// <param name="Anchors">
/// The board anchors this step highlights. <b>Relative to the seat, not absolute</b> - <c>Score.Me</c>,
/// <c>ActiveSpot.Opponent</c> - because the tutorial does not decide which seat the learner sits in.
/// </param>
/// <param name="Rule">The paragraph this step teaches. Checked against the archived rulebook.</param>
/// <param name="TitleId">Localization id for the heading - never an inline string.</param>
/// <param name="BodyId">Localization id for the explanation.</param>
/// <param name="ExpectsAction">
/// For <see cref="VCardTutorialKind.Act"/>: the action this step waits for, as
/// <c>Type:CardKind</c> - e.g. <c>PlayCardAction:Vt</c>. Null for every other kind.
/// </param>
/// <param name="RequiresAnchor">
/// For <see cref="VCardTutorialKind.Act"/>: the anchor that must be <b>occupied</b> before the step counts
/// as done. Not decoration - two steps expect the same action (a VTuber into the Active Spot and onto the
/// Backstage), and only the effect tells them apart.
/// </param>
/// <param name="MinimumPowerLevel">
/// For an Act step that plays a VTuber: the lowest printed Power Level that counts. The evolution step and the
/// first VTuber both play a VTuber into an occupied Active Spot by the time they are checked; only the level
/// tells "evolved" from "placed".
/// </param>
/// <param name="CardId">
/// For an Act step of the lesson: the card the step's text names (<c>vcard:rs-001</c>, Monarch). The lesson
/// screen offers the learner only that card while the step is shown, because the steps build on each other:
/// a different PL8 in the Active Spot would leave the evolution step with nothing to evolve.
/// </param>
/// <param name="AnswerCards">
/// Card ids a question that is open <em>while this step is shown</em> may be answered with. A Lock or a Crit asks the
/// learner a question right after the action that completed the previous step; the lesson narrows that question's options
/// to these cards (when any option names one) so a later step keeps what it needs - the engine still decides.
/// </param>
/// <param name="Until">For an <see cref="VCardTutorialKind.Event"/> step: what ends it.</param>
/// <param name="NextId">For a Read step whose button does more than turn the page: the button's own caption.</param>
/// <param name="HintIds">For a <see cref="VCardTutorialKind.Solve"/> step: the hints, from a nudge to the way.</param>
public sealed record VCardTutorialStep(
    string Id,
    VCardTutorialKind Kind,
    IReadOnlyList<string> Anchors,
    string Rule,
    string TitleId,
    string BodyId,
    string? ExpectsAction = null,
    string? RequiresAnchor = null,
    int? MinimumPowerLevel = null,
    string? CardId = null,
    IReadOnlyList<string>? AnswerCards = null,
    VCardTutorialUntil Until = VCardTutorialUntil.Combat,
    string? NextId = null,
    IReadOnlyList<string>? HintIds = null)
{
    /// <summary>What the lesson says while a card effect asks the learner something and this step is shown; empty when nothing is asked.</summary>
    public IReadOnlyList<VCardTutorialAsk> Asks { get; init; } = [];

    /// <summary>The words for a question of this kind, or null.</summary>
    public VCardTutorialAsk? AskFor(DecisionKind kind) => Asks.FirstOrDefault(ask => ask.Kind == kind);
}

/// <summary>
/// One question of a card effect inside a lesson: what it is for and what to choose. A question comes when the learner has already
/// acted, so its words belong beside the question and not into the page before it.
/// </summary>
/// <param name="Kind">The kind of question; the questions of one step are told apart by it.</param>
/// <param name="TitleId">Localization id for the heading.</param>
/// <param name="BodyId">Localization id for what to choose, and why.</param>
/// <param name="OptionId">For an answer that is no card: the one option the lesson leaves, as <c>spot:active</c>.</param>
public sealed record VCardTutorialAsk(DecisionKind Kind, string TitleId, string BodyId, string? OptionId = null);

/// <summary>
/// The in-game tutorial's content, as data rather than as a scene.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why the content lives here and not in the client.</b> A script that exists only inside a Godot
/// scene cannot be tested: nobody can assert that its anchors exist, that its rule citations are real,
/// or that its steps are reachable under the rules this module actually implements. As data it can be all
/// three - and the client keeps only the drawing. It also keeps the dependency direction intact: the
/// module references the core and nothing else, so the client may read this and this may not read the
/// client.
/// </para>
/// <para>
/// <b>Anchors are seat-relative, and that is a defect fix rather than a style choice.</b> An earlier
/// version hard-coded <c>Score.P0</c>, <c>ActiveSpot.P0</c> and so on while nothing bound the learner to
/// seat 0 - so a seed that seated them second would have pointed the spotlight at their opponent, and no
/// test would have noticed because the tests only ever used <c>ActivePlayer</c>. <c>Me</c> and
/// <c>Opponent</c> are resolved once, by <see cref="Resolve"/>.
/// </para>
/// <para>
/// <b>Every step names a paragraph.</b> A card-game tutorial that says "this is your Power Level" without
/// saying where that comes from teaches vocabulary that later contradicts the rulebook. The citation is
/// checked against the archived rules, so an invented paragraph fails the build.
/// </para>
/// <para>
/// <b>What this file deliberately does not do.</b> It does not explain card effects: 972 cards print text
/// that this build does not execute, and a tutorial that demonstrated one would be lying. It stays on what
/// is real - the board, the zones, the Power Level total, combat, points.
/// </para>
/// </remarks>
public static class VCardTutorial
{
    /// <summary>The tutorial plays the shortest format, so it ends after one won combat (2.1.0.1).</summary>
    public static VCardFormat Format => VCardFormat.Quick;

    /// <summary>The anchor names a board must offer for the tutorial to run.</summary>
    /// <remarks>
    /// <c>Me</c> and <c>Opponent</c> are resolved per seat; <c>WorldSpot</c> is shared and therefore not
    /// relative to anybody (3.3.0.1). <c>EndTurn.Me</c> is the button that ends the learner's Main Phase: the
    /// one control a beginner must find to let the round move on.
    /// </remarks>
    public static IReadOnlyList<string> RequiredAnchors { get; } =
    [
        "Score.Me",
        "Score.Opponent",
        "Hand.Me",
        "ActiveSpot.Me",
        "ActiveSpot.Opponent",
        "PowerLevel.Me",
        "MascotSpot.Me",
        "Backstage.Me.0",
        "WorldSpot",
        "EndTurn.Me",
    ];

    /// <summary>The card kinds an <see cref="VCardTutorialStep.ExpectsAction"/> may name.</summary>
    public static IReadOnlyList<string> ActionCardKinds { get; } =
    [
        nameof(VCardCardKind.Vt),
        nameof(VCardCardKind.Mascot),
        nameof(VCardCardKind.Support),
        nameof(VCardCardKind.World),
    ];

    /// <summary>The script: one turn, the round's last, in which every card played changes who would win.</summary>
    /// <remarks>
    /// <para>
    /// <b>Behind, level, ahead, combat.</b> The sparring partner goes first and evolves to Power Level 9; the learner's
    /// Monarch then enters with 8 and would lose. A Mascot of her element makes it 9 to 9, evolving makes it 10 to 9, and
    /// ending the turn begins the combat at once (<see cref="VCardLesson.OpeningTurn"/>). The first version taught the same
    /// board in the round's first turn and then had the learner end five more turns with nothing left to decide.
    /// </para>
    /// <para>
    /// <b>The hand is stacked</b> (<see cref="LearnerDeck"/>), so a beginner is never told to play a card they do not have,
    /// and the step before the learner's turn holds the sparring partner back (<see cref="VCardTutorialSession.HoldsSparring"/>):
    /// Monarch turns face up when the learner asks for it. Backstage and Supports belong to lesson 2.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<VCardTutorialStep> Steps { get; } =
    [
        Step("goal", "goal", VCardTutorialKind.Read, ["Score.Me", "Score.Opponent"], "7.1.0.1"),
        Step("rival", "rival", VCardTutorialKind.Event, ["ActiveSpot.Opponent"], "4.1.1.3b") with { Until = VCardTutorialUntil.SparringReady },
        Step("curtain", "curtain", VCardTutorialKind.Read, ["ActiveSpot.Me"], "6.1.1.6a") with { NextId = "vcard.tutorial.curtain.next" },
        Step("entrance", "entrance", VCardTutorialKind.Event, ["ActiveSpot.Me"], "6.1.1.6b") with { Until = VCardTutorialUntil.LearnerTurn },
        Step("read-power-level", "powerLevel", VCardTutorialKind.Read, ["PowerLevel.Me", "ActiveSpot.Me", "ActiveSpot.Opponent"], "7.2.0.2"),
        Step("play-mascot", "playMascot", VCardTutorialKind.Act, ["Hand.Me", "MascotSpot.Me"], "4.1.2.5") with
            { ExpectsAction = "PlayCardAction:Mascot", RequiresAnchor = "MascotSpot.Me", CardId = "vcard:rs-128" },
        Step("evolve", "evolve", VCardTutorialKind.Act, ["Hand.Me", "ActiveSpot.Me"], "4.1.1.3b") with
            { ExpectsAction = "PlayCardAction:Vt", RequiresAnchor = "ActiveSpot.Me", MinimumPowerLevel = 9, CardId = "vcard:rs-002" },
        Step("world", "worldSpot", VCardTutorialKind.Act, ["Hand.Me", "WorldSpot"], "3.3.0.1") with
            { ExpectsAction = "PlayCardAction:World", RequiresAnchor = "WorldSpot", CardId = "vcard:aw-213" },
        Step("end-turn", "endTurn", VCardTutorialKind.Act, ["EndTurn.Me"], "6.2.0.1") with { ExpectsAction = "PassPriorityAction:Main" },
        Step("combat", "combat", VCardTutorialKind.Event, ["Score.Me", "ActiveSpot.Me", "ActiveSpot.Opponent"], "7.1.0.1"),
        Step("point", "point", VCardTutorialKind.Read, ["Score.Me"], "7.3.0.2"),
    ];

    private static VCardTutorialStep Step(string id, string text, VCardTutorialKind kind, string[] anchors, string rule) =>
        new(id, kind, anchors, rule, $"vcard.tutorial.{text}.title", $"vcard.tutorial.{text}.body");

    // ------------------------------------------------------------------ the lesson's match

    /// <summary>Deck-list id of the learner's stacked deck.</summary>
    public const string LearnerDeckId = "vcard-tutorial-learner";

    /// <summary>Deck-list id of the sparring partner's stacked deck.</summary>
    public const string SparringDeckId = "vcard-tutorial-sparring";

    /// <summary>The lesson's match seed. With stacked libraries it only orders ties, but it is pinned anyway.</summary>
    public const ulong Seed = 12_345UL;

    /// <summary>
    /// The learner's deck, in draw order (stacked, see <see cref="VCardRules.StackedLibraryKey"/>).
    /// </summary>
    /// <remarks>
    /// <b>The opening hand is the lesson.</b> Its one PL8 VTuber, Monarch, is what the Board Setup places (6.1.1.5a, no
    /// question to answer). Pestonini is a Water Mascot but not Monarch's own (it pairs with Bao The Whale), so it adds
    /// exactly the +1 of 4.1.2.5 the step explains and no pairing bonus (4.1.2.6) the step does not mention. The PL9
    /// Monarch evolves her, and the World is Water as well. The rest is a legal mono-Water list; a test checks it.
    /// </remarks>
    public static IReadOnlyList<string> LearnerDeck { get; } =
    [
        // Opening hand (6.1.1.4a): the one PL8 VTuber the Board Setup places (6.1.1.5a), then what the Act steps ask for.
        "vcard:rs-001", "vcard:rs-128", "vcard:rs-005", "vcard:rs-002", "vcard:aw-213", "vcard:rs-170", "vcard:rs-175",
        // The first draw (6.2.1.2): the second Monarch for the Backstage; then the card evolving PL8 into PL9 draws (4.1.1.5b).
        "vcard:rs-001", "vcard:rs-003",
        // The rest of a legal mono-Water list.
        "vcard:rs-007", "vcard:rs-002", "vcard:rs-004", "vcard:rs-010", "vcard:rs-170", "vcard:rs-003",
        "vcard:rs-004", "vcard:rs-008", "vcard:rs-013", "vcard:rs-175", "vcard:rs-001", "vcard:rs-011",
        "vcard:rs-016", "vcard:rs-002", "vcard:rs-128", "vcard:rs-005", "vcard:rs-007", "vcard:aw-213",
        "vcard:rs-019", "vcard:rs-003", "vcard:rs-008", "vcard:rs-170", "vcard:rs-010", "vcard:rs-022",
        "vcard:rs-004", "vcard:rs-011", "vcard:rs-013", "vcard:rs-175", "vcard:rs-016", "vcard:rs-005",
        "vcard:rs-019", "vcard:aw-213", "vcard:rs-007", "vcard:rs-022", "vcard:rs-008", "vcard:rs-010",
        "vcard:rs-011", "vcard:rs-013", "vcard:rs-016", "vcard:rs-019", "vcard:rs-022",
    ];

    /// <summary>The sparring partner's deck (Grass), in draw order: Toma, the PL9 she evolves into, and nothing else it can play.</summary>
    /// <remarks>
    /// <b>Exactly nine.</b> Grass and Water have no advantage over each other (4.3.1.1), Toma's own text moves Decay tokens
    /// nobody has, and the other opening cards are Allies for a Fire or Water VTuber. So the sparring side ends its turn at
    /// Power Level 9 every time, one more than Monarch enters with and one less than she can reach.
    /// </remarks>
    public static IReadOnlyList<string> SparringDeck { get; } =
    [
        "vcard:aw-125", "vcard:aw-126", "vcard:rs-169", "vcard:rs-169", "vcard:rs-169", "vcard:rs-170", "vcard:rs-170",
        "vcard:aw-126", "vcard:aw-126", "vcard:aw-125", "vcard:aw-125", "vcard:rs-025", "vcard:rs-034", "vcard:rs-037",
        "vcard:rs-025", "vcard:rs-025", "vcard:rs-034", "vcard:rs-034", "vcard:rs-037", "vcard:rs-037", "vcard:aw-101",
        "vcard:aw-101", "vcard:aw-101", "vcard:aw-121", "vcard:aw-121", "vcard:aw-121", "vcard:dc-025", "vcard:dc-025",
        "vcard:dc-025", "vcard:fp-042", "vcard:fp-042", "vcard:fp-042", "vcard:aw-089", "vcard:aw-089", "vcard:aw-089",
        "vcard:aw-109", "vcard:aw-109", "vcard:aw-109", "vcard:aw-117", "vcard:aw-117", "vcard:aw-117", "vcard:rs-040",
        "vcard:rs-040", "vcard:rs-040", "vcard:rs-043", "vcard:rs-043", "vcard:rs-043", "vcard:aw-093", "vcard:aw-093",
        "vcard:aw-093",
    ];

    /// <summary>The lesson's match (see <see cref="VCardLesson.CreateMatchConfig"/>).</summary>
    public static MatchConfig CreateMatchConfig(string learnerName, string sparringName) =>
        AsLesson().CreateMatchConfig(learnerName, sparringName);

    /// <summary>Both lesson decks by id, for <see cref="VCardRules"/> and <see cref="MatchEngine"/>.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Decks { get; } =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            [LearnerDeckId] = LearnerDeck,
            [SparringDeckId] = SparringDeck,
        };

    /// <summary>
    /// Turns a seat-relative anchor into the concrete name a board publishes.
    /// </summary>
    /// <param name="anchor">One of <see cref="RequiredAnchors"/>.</param>
    /// <param name="learner">The seat the tutorial is being shown to.</param>
    /// <param name="opponent">The other seat.</param>
    /// <example><c>Resolve("Score.Me", 1, 0)</c> returns <c>"Score.P1"</c>.</example>
    public static string Resolve(string anchor, PlayerId learner, PlayerId opponent)
    {
        ArgumentNullException.ThrowIfNull(anchor);

        return anchor
            .Replace(".Me.", $".P{learner.Value}.", StringComparison.Ordinal)
            .Replace(".Me", $".P{learner.Value}", StringComparison.Ordinal)
            .Replace(".Opponent.", $".P{opponent.Value}.", StringComparison.Ordinal)
            .Replace(".Opponent", $".P{opponent.Value}", StringComparison.Ordinal);
    }

    /// <summary>
    /// Checks the script against itself, and returns the first problem or null.
    /// </summary>
    /// <remarks>
    /// Six things can go wrong in a data-driven script and all six are silent at runtime: an anchor
    /// nobody offers, an action expectation on a step that never waits for one, an action string nothing
    /// can parse, two steps that are indistinguishable by their action alone, a rule citation that does
    /// not exist, and a caption or a hint on a step that never shows it. Each is a sentence here so a test can assert the script is coherent before a player ever
    /// sees it.
    /// </remarks>
    public static string? Validate() => Validate(Steps);

    /// <summary>Checks any script (see <see cref="Validate()"/>).</summary>
    public static string? Validate(IReadOnlyList<VCardTutorialStep> steps)
    {
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        var seenActions = new HashSet<string>(StringComparer.Ordinal);

        foreach (var step in steps)
        {
            if (!seenIds.Add(step.Id))
                return $"Two steps share the id '{step.Id}'.";

            if (step.Anchors.Count == 0)
                return $"Step '{step.Id}' highlights nothing.";

            foreach (var anchor in step.Anchors)
            {
                if (!RequiredAnchors.Contains(anchor, StringComparer.Ordinal))
                    return $"Step '{step.Id}' uses the anchor '{anchor}', which the board is not asked to offer.";
            }

            if (string.IsNullOrWhiteSpace(step.Rule))
                return $"Step '{step.Id}' cites no rule.";

            if (!step.TitleId.StartsWith("vcard.tutorial.", StringComparison.Ordinal)
                || !step.BodyId.StartsWith("vcard.tutorial.", StringComparison.Ordinal))
            {
                return $"Step '{step.Id}' has a localization id outside the vcard.tutorial namespace.";
            }

            if (step.NextId is not null && step.Kind != VCardTutorialKind.Read)
                return $"Step '{step.Id}' captions a Next button but is a {step.Kind} step.";

            if (step.HintIds is { Count: > 0 } != (step.Kind == VCardTutorialKind.Solve))
                return $"Step '{step.Id}' is a {step.Kind} step; hints belong to a Solve step, and a Solve step needs them.";

            if (step.Until != VCardTutorialUntil.Combat && step.Kind != VCardTutorialKind.Event)
                return $"Step '{step.Id}' waits for {step.Until} but is a {step.Kind} step.";

            if (step.Kind != VCardTutorialKind.Act)
            {
                if (step.ExpectsAction is not null)
                    return $"Step '{step.Id}' expects an action but is a {step.Kind} step.";

                if (step.RequiresAnchor is not null || step.MinimumPowerLevel is not null)
                    return $"Step '{step.Id}' requires a state but is a {step.Kind} step.";

                continue;
            }

            if (step.ExpectsAction is null)
                return $"Step '{step.Id}' waits for an action but does not say which.";

            // "Type:Argument" - a string nothing can parse is a step that waits forever.
            var parts = step.ExpectsAction.Split(':');

            if (parts.Length != 2)
                return $"Step '{step.Id}' has an action '{step.ExpectsAction}' that is not 'Type:Argument'.";

            switch (parts[0])
            {
                case "PlayCardAction":
                    if (!ActionCardKinds.Contains(parts[1], StringComparer.Ordinal))
                        return $"Step '{step.Id}' expects the card kind '{parts[1]}', which does not exist.";
                    break;
                case "ActivateAbilityAction":
                    if (!string.Equals(parts[1], LockAction, StringComparison.Ordinal))
                        return $"Step '{step.Id}' expects the ability '{parts[1]}'; only '{LockAction}' is taught.";
                    if (step.CardId is null)
                        return $"Step '{step.Id}' locks a card but names none.";
                    break;
                case "PassPriorityAction":
                    if (!string.Equals(parts[1], MainPhaseAction, StringComparison.Ordinal))
                        return $"Step '{step.Id}' expects a pass in '{parts[1]}'; only '{MainPhaseAction}' is taught.";
                    break;
                default:
                    return $"Step '{step.Id}' expects an unsupported action type '{parts[0]}'.";
            }

            // The effect is what distinguishes two steps that expect the same action: a state, or the one card named.
            var passes = parts[0] == "PassPriorityAction";
            if (!passes && step.RequiresAnchor is null && step.CardId is null)
                return $"Step '{step.Id}' expects an action but names no state or card that proves it happened.";

            if (step.RequiresAnchor is not null && !RequiredAnchors.Contains(step.RequiresAnchor, StringComparer.Ordinal))
                return $"Step '{step.Id}' requires '{step.RequiresAnchor}', which the board is not asked to offer.";

            if (step.MinimumPowerLevel is { } level && (parts[1] != nameof(VCardCardKind.Vt) || level is < 8 or > 10))
                return $"Step '{step.Id}' asks for Power Level {level} of a {parts[1]}, which no card prints.";

            if (!seenActions.Add($"{step.ExpectsAction}|{step.RequiresAnchor}|{step.MinimumPowerLevel}|{step.CardId}"))
            {
                return $"Step '{step.Id}' is indistinguishable from an earlier step: it expects "
                       + $"'{step.ExpectsAction}' and requires '{step.RequiresAnchor}' as well.";
            }
        }

        return null;
    }

    /// <summary>
    /// The options of a question the learner may be offered while <paramref name="step"/> is shown: those that name one of the
    /// step's <see cref="VCardTutorialStep.AnswerCards"/> or are the <see cref="VCardTutorialAsk.OptionId"/> of one of its questions,
    /// or all of them when no option matches.
    /// </summary>
    /// <param name="step">The step being shown, or null (free play).</param>
    /// <param name="options">The question's own options.</param>
    /// <param name="definitionOf">The catalogue id of a card instance (<c>vcard:aw-149</c>), or null.</param>
    public static IReadOnlyList<DecisionOption> AllowedOptions(
        VCardTutorialStep? step, IReadOnlyList<DecisionOption> options, Func<CardInstanceId, string?> definitionOf)
    {
        if (step is null)
            return options;

        var kept = options
            .Where(option => option.Card is { } card && step.AnswerCards is { } wanted && definitionOf(card) is { } id && wanted.Contains(id, StringComparer.Ordinal))
            .ToList();
        if (kept.Count == 0)
            kept = options.Where(option => step.Asks.Any(ask => ask.OptionId is { } id && string.Equals(id, option.Id, StringComparison.Ordinal))).ToList();
        return kept.Count == 0 ? options : kept;
    }

    /// <summary>The ability a Lock step expects (<c>ActivateAbilityAction:Lock</c>).</summary>
    public const string LockAction = "Lock";

    /// <summary>The pass a "end your turn" step expects (<c>PassPriorityAction:Main</c>): the Main Phase's end.</summary>
    public const string MainPhaseAction = "Main";

    /// <summary>Lesson 1 as a <see cref="VCardLesson"/>.</summary>
    public static VCardLesson AsLesson() =>
        new("first-show", 1, Format, Steps, LearnerDeckId, SparringDeckId, LearnerDeck, SparringDeck, Seed, Minutes: 3, StartingSeat: 1);

    /// <summary>Every localization id the script needs, in order, without duplicates.</summary>
    public static IReadOnlyList<string> TextIds() => TextIds(Steps);

    /// <summary>The ids of any script: headings, texts, captions of its own and hints.</summary>
    public static IReadOnlyList<string> TextIds(IReadOnlyList<VCardTutorialStep> steps) =>
        steps.SelectMany(step => new[] { step.TitleId, step.BodyId, step.NextId }.Concat(step.HintIds ?? [])
                .Concat(step.Asks.SelectMany(ask => new[] { ask.TitleId, ask.BodyId })))
            .OfType<string>().Distinct(StringComparer.Ordinal).ToList();
}
