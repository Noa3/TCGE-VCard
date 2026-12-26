// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>
/// One VCard lesson: a script, the match it is played on, and the facts the client needs to list it.
/// </summary>
/// <remarks>
/// <b>A lesson is data.</b> The first lesson used to be the module's only script (<see cref="VCardTutorial"/>);
/// with a second one the script, the two stacked decks, the seed and the format belong together and travel as one value,
/// so the client's screen, the lessons list and the tests all take "a lesson" and none of them names lesson one.
/// </remarks>
/// <param name="Id">Stable id; the client stores completion under it.</param>
/// <param name="Number">1-based position in <see cref="VCardLessons.All"/>.</param>
/// <param name="Format">The format of the lesson's match (2.1.0.1): the points that end it.</param>
/// <param name="Steps">The script.</param>
/// <param name="LearnerDeckId">Deck-list id of the learner's stacked deck.</param>
/// <param name="SparringDeckId">Deck-list id of the sparring partner's stacked deck.</param>
/// <param name="LearnerDeck">The learner's deck in draw order.</param>
/// <param name="SparringDeck">The sparring partner's deck in draw order.</param>
/// <param name="Seed">The match seed: the same seed and the same moves give the same coin flips.</param>
/// <param name="Minutes">The length the lessons list shows.</param>
/// <param name="StartingSeat">The agreed Starting Player (6.1.1.2): 0 the learner, 1 the sparring partner.</param>
/// <param name="OpeningTurn">
/// The turn of the round the match begins with (<see cref="VCardRules.OpeningTurnKey"/>). Every lesson begins with the last
/// one: a round has six turns each, and a learner who has played their cards would only press "end turn" five times before
/// the combat that says what those cards were good for.
/// </param>
public sealed record VCardLesson(
    string Id,
    int Number,
    VCardFormat Format,
    IReadOnlyList<VCardTutorialStep> Steps,
    string LearnerDeckId,
    string SparringDeckId,
    IReadOnlyList<string> LearnerDeck,
    IReadOnlyList<string> SparringDeck,
    ulong Seed,
    int Minutes,
    int StartingSeat = 0,
    int OpeningTurn = 6)
{
    /// <summary>Both decks by id, for <see cref="VCardRules"/> and <see cref="MatchEngine"/>.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Decks => new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
    {
        [LearnerDeckId] = LearnerDeck,
        [SparringDeckId] = SparringDeck,
    };

    /// <summary>
    /// The lesson's match: the learner in the first seat, the sparring partner in the second, stacked libraries, the pinned
    /// seed, the agreed Starting Player (6.1.1.2) and the turn of the round it begins with.
    /// </summary>
    public MatchConfig CreateMatchConfig(string learnerName, string sparringName) => new()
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
            [VCardRules.StartingPlayerKey] = StartingSeat.ToString(System.Globalization.CultureInfo.InvariantCulture),
            [VCardRules.OpeningTurnKey] = OpeningTurn.ToString(System.Globalization.CultureInfo.InvariantCulture),
        },
        RulesVersion = VCardRules.Version,
    };

    /// <summary>The lesson's rules object, on the module's decks.</summary>
    public VCardRules CreateRules(VCardCatalog catalogue) => new(catalogue, Decks);

    /// <summary>Every localization id the script needs, in order, without duplicates.</summary>
    public IReadOnlyList<string> TextIds() => VCardTutorial.TextIds(Steps);

    /// <summary>Checks the script against itself and returns the first problem or null (see <see cref="VCardTutorial.Validate"/>).</summary>
    public string? Validate() => VCardTutorial.Validate(Steps);
}

/// <summary>The lessons this build ships, in the order a player should take them.</summary>
public static class VCardLessons
{
    /// <summary>Lesson 1, "First show": the board, the zones, the Power Level total, evolving, combat and the point.</summary>
    public static VCardLesson First { get; } = VCardTutorial.AsLesson();

    /// <summary>Lesson 2, "Effects and tricks": Lock, Crit, Supports, Burn, a Reinforcement, the element ring, After Combat.</summary>
    public static VCardLesson Effects { get; } = VCardEffectsLesson.Lesson;

    /// <summary>Lesson 3, "Final turn": a puzzle - behind in the round's last turn, every card offered, find the win.</summary>
    public static VCardLesson FinalTurn { get; } = VCardPuzzleLesson.Lesson;

    /// <summary>All lessons, in order.</summary>
    public static IReadOnlyList<VCardLesson> All { get; } = [First, Effects, FinalTurn];

    /// <summary>A lesson by id, or null.</summary>
    public static VCardLesson? ById(string? id) => All.FirstOrDefault(lesson => string.Equals(lesson.Id, id, StringComparison.Ordinal));

    /// <summary>The lesson after <paramref name="id"/>, or null after the last one.</summary>
    public static VCardLesson? After(string id)
    {
        var index = All.ToList().FindIndex(lesson => string.Equals(lesson.Id, id, StringComparison.Ordinal));
        return index >= 0 && index + 1 < All.Count ? All[index + 1] : null;
    }
}
