// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>
/// Lesson 3, "Final turn": a puzzle. The sparring partner plays the round's last turn first and stands ahead; the learner has one
/// turn to find the win, with every card and every action offered and nothing pointed at.
/// </summary>
/// <remarks>
/// <para>
/// <b>The position.</b> The sparring partner (Water) evolves Monarch and plays Gwub: Power Level 9, +1 for the Mascot and +1 for the
/// Elemental Advantage of Water over the learner's Fire Pirate Trickywi, 11. The obvious line - evolve Trickywi, Rancid as her
/// Mascot, Critical Condition - reaches 11 as well, a complete tie that scores nobody; without the Ally it is one short. The win is
/// the element ring read the other way round: Electric beats Water. Arielle, drawn in the Draw Phase, goes onto the Backstage, Hot
/// Swap puts her into the Active Spot with its +1, and Monarch loses her advantage while Arielle gains one: 10 to 10, and every card
/// left (the Electric Mascot, Arielle's PL9, the Ally) is a point ahead.
/// </para>
/// <para>
/// <b>Found by search, not by hand.</b> <c>VCardPuzzleLessonTests</c> explores every line of the learner's turn - every legal action
/// and every answer to every question, deduplicated by state - and pins that wins exist, that every win plays Hot Swap and fights
/// with Arielle, that the best line without it is a tie, and that no line flips a coin. Every card of the turn is read by
/// <see cref="VCardEffectReader"/>, and none of their own texts finds anything to act on in this position.
/// </para>
/// <para>
/// <b>Only one new thing.</b> Lessons 1 and 2 taught the Mascot, evolving, the Backstage, an Ally and the element ring; Hot Swap is
/// the one new card, and its text says what it does. The Draw Phase card is the second PL8 VTuber on purpose: a second one in the
/// opening hand would make the Board Setup ask a question before the lesson has said a word.
/// </para>
/// </remarks>
public static class VCardPuzzleLesson
{
    /// <summary>Deck-list id of the learner's stacked deck.</summary>
    public const string LearnerDeckId = "vcard-tutorial-puzzle-learner";

    /// <summary>Deck-list id of the sparring partner's stacked deck.</summary>
    public const string SparringDeckId = "vcard-tutorial-puzzle-sparring";

    /// <summary>The match seed. No line of the puzzle flips a coin (a test explores them all), so it only orders ties.</summary>
    public const ulong Seed = 3UL;

    /// <summary>Pirate Trickywi, the learner's PL8 Fire VTuber in the Active Spot.</summary>
    public const string Trickywi = "vcard:rs-064";

    /// <summary>Trickywi's PL9.</summary>
    public const string TrickywiEvolved = "vcard:rs-065";

    /// <summary>Arielle, the learner's PL8 Electric VTuber, drawn in the Draw Phase.</summary>
    public const string Arielle = "vcard:dc-065";

    /// <summary>Arielle's PL9.</summary>
    public const string ArielleEvolved = "vcard:dc-066";

    /// <summary>Rancid, the learner's Fire Mascot (not Trickywi's own).</summary>
    public const string Rancid = "vcard:rs-143";

    /// <summary>Critical Condition, an Ally with +1 PL.</summary>
    public const string CriticalCondition = "vcard:aw-245";

    /// <summary>Hot Swap, the key card.</summary>
    public const string HotSwap = "vcard:fp-254";

    /// <summary>Electrobytes, the learner's Electric Mascot.</summary>
    public const string Electrobytes = "vcard:rs-156";

    /// <summary>Monarch, the sparring partner's Water VTuber.</summary>
    public const string Monarch = "vcard:rs-001";

    private static VCardTutorialStep Step(string id, VCardTutorialKind kind, string[] anchors, string rule) =>
        new(id, kind, anchors, rule, $"vcard.tutorial.puzzle.{id}.title", $"vcard.tutorial.puzzle.{id}.body");

    /// <summary>The script: the situation, the sparring turn, the puzzle, the idea.</summary>
    /// <remarks>
    /// The first page holds the sparring partner back (<see cref="VCardTutorialSession.HoldsSparring"/>), so its turn is played while
    /// the learner watches; the Solve step's own text then names the numbers on the table, and nothing is asked of the learner before
    /// they have read it.
    /// </remarks>
    public static IReadOnlyList<VCardTutorialStep> Steps { get; } =
    [
        Step("brief", VCardTutorialKind.Read, ["Score.Me", "Score.Opponent"], "7.3.0.1") with { NextId = "vcard.tutorial.puzzle.brief.next" },
        Step("sparring", VCardTutorialKind.Event, ["ActiveSpot.Opponent"], "6.2.2.2h") with { Until = VCardTutorialUntil.LearnerTurn },
        Step("solve", VCardTutorialKind.Solve, ["PowerLevel.Me", "ActiveSpot.Opponent", "Hand.Me"], "7.2.0.2") with
        {
            HintIds = ["vcard.tutorial.puzzle.solve.hint1", "vcard.tutorial.puzzle.solve.hint2", "vcard.tutorial.puzzle.solve.hint3"],
        },
        Step("solved", VCardTutorialKind.Read, ["ActiveSpot.Me", "ActiveSpot.Opponent"], "4.3.1.2"),
    ];

    /// <summary>The learner's deck (Fire and Electric), in draw order.</summary>
    /// <remarks>
    /// The opening hand: Pirate Trickywi (the one PL8, so the Board Setup places her without a question), her PL9, Rancid (a Fire
    /// Mascot, not Trickywi's own), Electrobytes (an Electric Mascot, not Arielle's own), Critical Condition, Hot Swap and Arielle's
    /// PL9. The Draw Phase gives Arielle; the cards an evolution draws are Reapers, which answer an opponent's Support and so are dead
    /// in the learner's own turn.
    /// </remarks>
    public static IReadOnlyList<string> LearnerDeck { get; } =
    [
        // Opening hand (6.1.1.4a).
        Trickywi, TrickywiEvolved, Rancid, Electrobytes, CriticalCondition, HotSwap, ArielleEvolved,
        // The Draw Phase (6.2.1.2), then what evolving Trickywi and Arielle draws (4.1.1.5b).
        Arielle, "vcard:rs-190", "vcard:rs-190", "vcard:rs-190",
        // The rest of a legal Fire and Electric list; no line of the turn draws this far.
        "vcard:rs-169", "vcard:rs-169", "vcard:rs-169", "vcard:rs-172", "vcard:rs-172", "vcard:rs-172",
        "vcard:rs-049", "vcard:rs-050", "vcard:rs-049", "vcard:rs-050", "vcard:rs-049", "vcard:rs-050",
        "vcard:rs-073", "vcard:rs-074", "vcard:rs-073", "vcard:rs-074", "vcard:rs-073", "vcard:rs-074",
        "vcard:rs-055", "vcard:rs-056", "vcard:rs-055", "vcard:rs-056", "vcard:rs-055", "vcard:rs-056",
        "vcard:rs-088", "vcard:rs-089", "vcard:rs-088", "vcard:rs-089", "vcard:rs-088", "vcard:rs-089",
        "vcard:rs-070", "vcard:rs-071", "vcard:rs-072", "vcard:rs-094", "vcard:rs-095", "vcard:rs-096", "vcard:rs-072",
        "vcard:rs-143", "vcard:rs-156",
    ];

    /// <summary>The sparring partner's deck (Water), in draw order: Monarch, her PL9 and Gwub, then nothing it can play.</summary>
    /// <remarks>
    /// The Shields must be attached to a VTuber of their element and the sparring partner has none of those, so its turn is the same
    /// every time: Monarch evolves and Gwub enters (Monarch's and Gwub's own texts find nothing to act on).
    /// </remarks>
    public static IReadOnlyList<string> SparringDeck { get; } =
    [
        Monarch, "vcard:rs-002", "vcard:rs-129", "vcard:rs-169", "vcard:rs-172", "vcard:rs-171", "vcard:rs-173",
        "vcard:rs-169", "vcard:rs-172", "vcard:rs-171", "vcard:rs-173", "vcard:rs-169", "vcard:rs-172", "vcard:rs-171",
        "vcard:rs-173", "vcard:rs-005", "vcard:rs-005", "vcard:rs-005", "vcard:rs-006", "vcard:rs-006", "vcard:rs-006",
        "vcard:rs-008", "vcard:rs-008", "vcard:rs-008", "vcard:rs-009", "vcard:rs-009", "vcard:rs-009", "vcard:rs-003",
        "vcard:rs-003", "vcard:rs-003", "vcard:rs-001", "vcard:rs-001", "vcard:rs-002", "vcard:rs-002", "vcard:rs-004",
        "vcard:rs-004", "vcard:rs-004", "vcard:rs-007", "vcard:rs-007", "vcard:rs-007", "vcard:rs-129", "vcard:rs-128",
        "vcard:rs-128", "vcard:rs-013", "vcard:rs-013", "vcard:rs-013", "vcard:rs-014", "vcard:rs-014", "vcard:rs-014",
        "vcard:rs-016",
    ];

    /// <summary>The lesson.</summary>
    public static VCardLesson Lesson { get; } =
        new("final-turn", 3, VCardFormat.Quick, Steps, LearnerDeckId, SparringDeckId, LearnerDeck, SparringDeck, Seed, Minutes: 5,
            StartingSeat: 1, OpeningTurn: 6);
}
