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

    /// <summary>The engine does something - combat resolves, a point is awarded. No input needed.</summary>
    Event = 2,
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
    IReadOnlyList<string>? AnswerCards = null);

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

    /// <summary>The script, in the order a player who has never seen the game needs it.</summary>
    /// <remarks>
    /// <para>
    /// <b>Everything a first turn can show, in that first turn.</b> The lesson deck is stacked
    /// (<see cref="LearnerDeck"/>), so the opening hand holds exactly what the steps ask for: one PL8 Monarch, the
    /// PL9 Monarch, a Water Mascot and a Water World, and the first draw is the second PL8 Monarch. The steps then
    /// follow the hand rather than the luck of the draw, and a beginner is never told to play a card they do not have.
    /// </para>
    /// <para>
    /// <b>Rules version 10 begins with the Board Setup</b> (6.1.1.5): the learner, who goes first, holds exactly one PL8
    /// VTuber, so the setup places it face down in the Active Spot without a question, and the Reveal Phase turns it face
    /// up at the start of the first turn (6.1.1.6). The step <c>board-setup</c> explains what happened in place of the
    /// earlier <c>play-vtuber</c>, which asked the learner to do what the setup now does.
    /// </para>
    /// <para>
    /// <b>The second version added what a first reading missed.</b> The first script taught the board and left
    /// out the three things a beginner trips over first: how a turn ends (the only way the round moves on), when
    /// combat comes (six turns each, 7.1.0.1 - nothing on the screen said so), and what the Support cards in the
    /// hand are for. It also never showed evolution, the game's core way to raise a Power Level. Those are the
    /// steps <c>evolve</c>, <c>supports</c>, <c>world</c>, <c>end-turn</c> and the waiting <c>combat</c> step.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<VCardTutorialStep> Steps { get; } =
    [
        new(
            "goal",
            VCardTutorialKind.Read,
            ["Score.Me", "Score.Opponent"],
            "7.4.3.2",
            "vcard.tutorial.goal.title",
            "vcard.tutorial.goal.body"),

        new(
            "hand",
            VCardTutorialKind.Read,
            ["Hand.Me"],
            "6.1.1.4a",
            "vcard.tutorial.hand.title",
            "vcard.tutorial.hand.body"),

        new(
            "board-setup",
            VCardTutorialKind.Read,
            ["ActiveSpot.Me", "ActiveSpot.Opponent"],
            "6.1.1.5a",
            "vcard.tutorial.boardSetup.title",
            "vcard.tutorial.boardSetup.body"),

        new(
            "read-power-level",
            VCardTutorialKind.Read,
            ["PowerLevel.Me", "ActiveSpot.Me"],
            "7.2.0.2",
            "vcard.tutorial.powerLevel.title",
            "vcard.tutorial.powerLevel.body"),

        new(
            "play-mascot",
            VCardTutorialKind.Act,
            ["Hand.Me", "MascotSpot.Me"],
            "3.1.1.1",
            "vcard.tutorial.playMascot.title",
            "vcard.tutorial.playMascot.body",
            ExpectsAction: "PlayCardAction:Mascot",
            RequiresAnchor: "MascotSpot.Me",
            CardId: "vcard:rs-128"),

        new(
            "element-bonus",
            VCardTutorialKind.Read,
            ["MascotSpot.Me", "PowerLevel.Me"],
            "4.1.2.5",
            "vcard.tutorial.elementBonus.title",
            "vcard.tutorial.elementBonus.body"),

        new(
            "play-backstage",
            VCardTutorialKind.Act,
            ["Hand.Me", "Backstage.Me.0"],
            "3.1.3.1",
            "vcard.tutorial.playBackstage.title",
            "vcard.tutorial.playBackstage.body",
            ExpectsAction: "PlayCardAction:Vt",
            RequiresAnchor: "Backstage.Me.0",
            CardId: "vcard:rs-001"),

        new(
            "evolve",
            VCardTutorialKind.Act,
            ["Hand.Me", "ActiveSpot.Me"],
            "4.1.1.3b",
            "vcard.tutorial.evolve.title",
            "vcard.tutorial.evolve.body",
            ExpectsAction: "PlayCardAction:Vt",
            RequiresAnchor: "ActiveSpot.Me",
            MinimumPowerLevel: 9,
            CardId: "vcard:rs-002"),

        new(
            "supports",
            VCardTutorialKind.Read,
            ["Hand.Me"],
            "6.2.2.2b",
            "vcard.tutorial.supports.title",
            "vcard.tutorial.supports.body"),

        new(
            "world",
            VCardTutorialKind.Act,
            ["Hand.Me", "WorldSpot"],
            "3.3.0.1",
            "vcard.tutorial.worldSpot.title",
            "vcard.tutorial.worldSpot.body",
            ExpectsAction: "PlayCardAction:World",
            RequiresAnchor: "WorldSpot",
            CardId: "vcard:aw-213"),

        new(
            "end-turn",
            VCardTutorialKind.Act,
            ["EndTurn.Me"],
            "6.2.0.1",
            "vcard.tutorial.endTurn.title",
            "vcard.tutorial.endTurn.body",
            ExpectsAction: "PassPriorityAction:Main"),

        new(
            "combat",
            VCardTutorialKind.Event,
            ["Score.Me", "ActiveSpot.Me", "ActiveSpot.Opponent", "EndTurn.Me"],
            "7.1.0.1",
            "vcard.tutorial.combat.title",
            "vcard.tutorial.combat.body"),

        new(
            "point",
            VCardTutorialKind.Read,
            ["Score.Me"],
            "7.3.0.2",
            "vcard.tutorial.point.title",
            "vcard.tutorial.point.body"),

        new(
            "done",
            VCardTutorialKind.Read,
            ["Score.Me"],
            "7.4.3.2",
            "vcard.tutorial.done.title",
            "vcard.tutorial.done.body"),
    ];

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
    /// <para>
    /// <b>The opening hand is the lesson.</b> Seven cards: Monarch (PL8), Pestonini (a Water Mascot), Bao The Whale
    /// (PL9, which waits in hand), Monarch (PL9), Shimmering Depths (a Water World) and two Water Supports. Its one PL8
    /// VTuber is what the Board Setup places (6.1.1.5a, no question to answer); the first draw adds the second PL8
    /// Monarch for the Backstage, and evolving PL8 into PL9 draws Multiverse Monarch (PL10, 4.1.1.5b) - so the learner
    /// can evolve once more on a later turn if they want to.
    /// </para>
    /// <para>
    /// <b>Pestonini is Water but not Monarch's Mascot</b> (it pairs with Bao The Whale), so the Mascot adds
    /// exactly the +1 of 4.1.2.5 the step explains and no pairing bonus (4.1.2.6) the step does not mention.
    /// The rest is a legal mono-Water list (5.1.0.1, 5.1.1.1, 5.1.1.3, 5.1.1.4); a test checks it.
    /// </para>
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

    /// <summary>
    /// The sparring partner's deck, in draw order: Fire PL8 bodies and Supports, no Mascots, no evolutions.
    /// </summary>
    /// <remarks>
    /// <b>Deliberately weaker, because a tutorial teaches and does not test.</b> With plain PL8 bodies the
    /// sparring side cannot exceed eight, so a learner who did the steps wins the round's combat - the point
    /// step then has something true to say. It still puts a VTuber on stage at once, so combat is a real
    /// comparison and not eight against nothing.
    /// <para>
    /// <b>Rules version 10: one PL8 VTuber in the opening hand.</b> The Board Setup (6.1.1.5a) places it face down without
    /// a question, so the lesson begins without anybody being asked anything; the other six cards are Allies whose text
    /// the module refuses (Fire Shield, Grass Shield: blank bodies, no Power Level), and the bodies the earlier hand held
    /// are the first draws.
    /// </para>
    /// <para>
    /// <b>With card effects running, the bodies are chosen by what their effects do in a first round.</b> None of
    /// them raises the sparring Active VTuber, touches the learner's stacked deck or asks the learner anything while
    /// the sparring side has the turn (the lesson screen lets the learner answer only on the learner's own turn):
    /// the Ash bodies (Lord Aethelstan, University Numi, Vei) need discard piles a first round never fills, Punkalopi
    /// and Yuzu only draw, Campfire Buffpup searches its own deck, Camila lifts Backstage VTubers only, and
    /// ChaChaYourVmom acts after combat. Rules version 9 replaced Gambler Dya Rikku, Elly, Ikumi, Lucy Pyre and Sun
    /// Goddess Silvervale, whose effects now run and did one of those things.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<string> SparringDeck { get; } =
    [
        "vcard:aw-129", "vcard:rs-169", "vcard:rs-171", "vcard:rs-169", "vcard:rs-171", "vcard:rs-169", "vcard:rs-171",
        "vcard:aw-133", "vcard:aw-228", "vcard:aw-137", "vcard:aw-229", "vcard:rs-052", "vcard:rs-055", "vcard:aw-165",
        "vcard:aw-230", "vcard:rs-058", "vcard:aw-157", "vcard:aw-231", "vcard:rs-070", "vcard:aw-129", "vcard:aw-133",
        "vcard:aw-228", "vcard:aw-137", "vcard:rs-052", "vcard:aw-229", "vcard:rs-055", "vcard:aw-165", "vcard:aw-230",
        "vcard:rs-058", "vcard:aw-157", "vcard:aw-231", "vcard:rs-070", "vcard:aw-129", "vcard:aw-133", "vcard:aw-228",
        "vcard:aw-137", "vcard:rs-052", "vcard:aw-229", "vcard:rs-055", "vcard:aw-165", "vcard:aw-230", "vcard:rs-058",
        "vcard:aw-157", "vcard:aw-231", "vcard:rs-070", "vcard:rs-174", "vcard:rs-174", "vcard:rs-174", "vcard:rs-172",
        "vcard:rs-172",
    ];

    /// <summary>
    /// The lesson's match: the learner in the first seat with the stacked <see cref="LearnerDeck"/>, the
    /// sparring partner in the second, the shortest format, stacked libraries, pinned seed - and the learner as the
    /// agreed Starting Player (6.1.1.2), so the lesson's first turn is the learner's.
    /// </summary>
    public static MatchConfig CreateMatchConfig(string learnerName, string sparringName) => new()
    {
        Players =
        [
            new PlayerConfig { DisplayName = learnerName, DeckListId = LearnerDeckId },
            new PlayerConfig { DisplayName = sparringName, DeckListId = SparringDeckId },
        ],
        Options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["format"] = Format.Name,
            [VCardRules.StackedLibraryKey] = "true",
            [VCardRules.StartingPlayerKey] = "0",
        },
        RulesVersion = VCardRules.Version,
    };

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
    /// Five things can go wrong in a data-driven script and all five are silent at runtime: an anchor
    /// nobody offers, an action expectation on a step that never waits for one, an action string nothing
    /// can parse, two steps that are indistinguishable by their action alone, and a rule citation that does
    /// not exist. Each is a sentence here so a test can assert the script is coherent before a player ever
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
    /// step's <see cref="VCardTutorialStep.AnswerCards"/>, or all of them when the step names none or no option matches.
    /// </summary>
    /// <param name="step">The step being shown, or null (free play).</param>
    /// <param name="options">The question's own options.</param>
    /// <param name="definitionOf">The catalogue id of a card instance (<c>vcard:aw-149</c>), or null.</param>
    public static IReadOnlyList<DecisionOption> AllowedOptions(
        VCardTutorialStep? step, IReadOnlyList<DecisionOption> options, Func<CardInstanceId, string?> definitionOf)
    {
        if (step?.AnswerCards is not { Count: > 0 } wanted)
            return options;

        var kept = options
            .Where(option => option.Card is { } card && definitionOf(card) is { } id && wanted.Contains(id, StringComparer.Ordinal))
            .ToList();
        return kept.Count == 0 ? options : kept;
    }

    /// <summary>The ability a Lock step expects (<c>ActivateAbilityAction:Lock</c>).</summary>
    public const string LockAction = "Lock";

    /// <summary>The pass a "end your turn" step expects (<c>PassPriorityAction:Main</c>): the Main Phase's end.</summary>
    public const string MainPhaseAction = "Main";

    /// <summary>Lesson 1 as a <see cref="VCardLesson"/>.</summary>
    public static VCardLesson AsLesson() =>
        new("first-show", 1, Format, Steps, LearnerDeckId, SparringDeckId, LearnerDeck, SparringDeck, Seed, Minutes: 8);

    /// <summary>Every localization id the script needs, in order, without duplicates.</summary>
    public static IReadOnlyList<string> TextIds() =>
        Steps.SelectMany(step => new[] { step.TitleId, step.BodyId })
            .Distinct(StringComparer.Ordinal)
            .ToList();
}
