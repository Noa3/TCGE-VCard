// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>
/// Lesson 2, "Effects and tricks": the last turn before a combat again, now with what the cards print - a Lock with a Crit coin, a Boost
/// and an Ally, a Burn, a Reinforcement answering the sparring partner, the element ring and the After Combat Phase.
/// </summary>
/// <remarks>
/// <para>
/// <b>Only cards whose effects run.</b> Every card named here is read by <see cref="VCardEffectReader"/> (a test pins it), and the
/// lesson's moves were played through the real rules with the stacked decks below: the learner (Fire) holds Ikumi in the Active
/// Spot, Double Down, Critical Condition, Reaper and a spare Fire Shield; the first draw is Hunter's Moon Juniper for the
/// Backstage, and Ikumi's own Lock draws Lord Aethelstan. The sparring partner (Grass: Fire has the Elemental Advantage over it,
/// 4.3.1.1) holds a Grass Guardian it plays in its first turn, which is what the Reinforcement answers.
/// </para>
/// <para>
/// <b>Nothing is faked.</b> The Crit coin is the engine's own flip: the match seed is pinned, so the lesson flips the same way
/// every time the same moves are made, and the step text is true for either side of the coin. The standard format is used, so
/// the first combat does not end the match and the After Combat Phase and the second round can be seen.
/// </para>
/// </remarks>
public static class VCardEffectsLesson
{
    /// <summary>Deck-list id of the learner's stacked deck.</summary>
    public const string LearnerDeckId = "vcard-tutorial-effects-learner";

    /// <summary>Deck-list id of the sparring partner's stacked deck.</summary>
    public const string SparringDeckId = "vcard-tutorial-effects-sparring";

    /// <summary>The match seed: it decides the one Crit coin the lesson flips (heads, so the table asks where the +1 goes).</summary>
    public const ulong Seed = 5UL;

    private const string Ikumi = "vcard:aw-149";
    private const string DoubleDown = "vcard:rs-188";
    private const string CriticalCondition = "vcard:aw-245";
    private const string Reaper = "vcard:rs-190";
    private const string FireShield = "vcard:rs-169";
    private const string Juniper = "vcard:fp-074";
    private const string Buffpup = "vcard:rs-025";

    private static VCardTutorialStep Step(string id, VCardTutorialKind kind, string[] anchors, string rule, string? expects = null,
        string? requires = null, string? card = null, string[]? answers = null) =>
        new(id, kind, anchors, rule, $"vcard.tutorial.fx.{id}.title", $"vcard.tutorial.fx.{id}.body", expects, requires, null, card, answers);

    private static VCardTutorialAsk Ask(DecisionKind kind, string id, string? option = null) =>
        new(kind, $"vcard.tutorial.fx.{id}.title", $"vcard.tutorial.fx.{id}.body", option);

    /// <summary>The script.</summary>
    public static IReadOnlyList<VCardTutorialStep> Steps { get; } =
    [
        Step("intro", VCardTutorialKind.Read, ["Hand.Me"], "4.4.0"),
        Step("lock", VCardTutorialKind.Act, ["ActiveSpot.Me"], "6.2.2.2g", "ActivateAbilityAction:Lock", card: Ikumi),
        Step("crit", VCardTutorialKind.Read, ["ActiveSpot.Me"], "8.1.0.1", answers: [Ikumi]) with
        {
            Asks = [Ask(DecisionKind.ChooseTarget, "critAsk")],
        },
        Step("backstage", VCardTutorialKind.Act, ["Hand.Me", "Backstage.Me.0"], "3.1.3.1", "PlayCardAction:Vt", "Backstage.Me.0", Juniper),
        Step("boost", VCardTutorialKind.Act, ["Hand.Me", "ActiveSpot.Me", "Backstage.Me.0"], "4.1.3.4a", "PlayCardAction:Support", card: DoubleDown),
        Step("ally", VCardTutorialKind.Act, ["Hand.Me", "ActiveSpot.Me"], "4.1.3.5a", "PlayCardAction:Support", card: CriticalCondition),
        Step("burn", VCardTutorialKind.Act, ["Backstage.Me.0", "ActiveSpot.Opponent"], "6.2.2.2g", "ActivateAbilityAction:Lock", card: Juniper),
        Step("burnResult", VCardTutorialKind.Read, ["ActiveSpot.Opponent"], "8.1.0.1", answers: [FireShield, Buffpup]) with
        {
            // Juniper's Lock has a price and then a target: two questions in a row, each with its own words.
            Asks = [Ask(DecisionKind.ChooseCard, "discardAsk"), Ask(DecisionKind.ChooseTarget, "burnAsk", "spot:active")],
        },
        Step("endTurn", VCardTutorialKind.Act, ["EndTurn.Me"], "6.2.2.2i", "PassPriorityAction:Main"),
        Step("reinforce", VCardTutorialKind.Act, ["Hand.Me"], "4.1.3.6", "PlayCardAction:Support", card: Reaper),
        Step("advantage", VCardTutorialKind.Read, ["ActiveSpot.Me", "ActiveSpot.Opponent"], "4.3.1.2"),
        Step("combat", VCardTutorialKind.Event, ["Score.Me", "ActiveSpot.Me", "ActiveSpot.Opponent"], "7.1.0.1"),
        Step("result", VCardTutorialKind.Read, ["Score.Me"], "7.3.0.2"),
        Step("afterCombat", VCardTutorialKind.Read, ["ActiveSpot.Me", "Hand.Me"], "7.4.1.2"),
        Step("roundTwo", VCardTutorialKind.Read, ["Score.Me"], "7.4.3.1"),
    ];

    /// <summary>The learner's deck (Fire), in draw order: the opening hand, the first draw, the card Ikumi's Lock draws, then the rest.</summary>
    public static IReadOnlyList<string> LearnerDeck { get; } =
    [
        "vcard:aw-149", "vcard:rs-188", "vcard:aw-245", "vcard:rs-190", "vcard:rs-169", "vcard:rs-174",
        "vcard:rs-174", "vcard:fp-074", "vcard:rs-052", "vcard:aw-129", "vcard:rs-055", "vcard:rs-070",
        "vcard:rs-049", "vcard:aw-165", "vcard:aw-169", "vcard:dc-041", "vcard:dc-045", "vcard:dc-053",
        "vcard:rs-052", "vcard:rs-055", "vcard:rs-070", "vcard:rs-049", "vcard:aw-129", "vcard:aw-165",
        "vcard:aw-169", "vcard:dc-041", "vcard:dc-045", "vcard:dc-053", "vcard:aw-149", "vcard:aw-149",
        "vcard:fp-074", "vcard:fp-074", "vcard:rs-052", "vcard:rs-055", "vcard:rs-070", "vcard:rs-049",
        "vcard:aw-129", "vcard:aw-165", "vcard:aw-169", "vcard:dc-041", "vcard:dc-045", "vcard:dc-053",
        "vcard:rs-188", "vcard:rs-188", "vcard:aw-245", "vcard:aw-245", "vcard:rs-169", "vcard:rs-169",
        "vcard:rs-174", "vcard:rs-190",
    ];

    /// <summary>The sparring partner's deck (Grass), in draw order: Buffpup for the Active Spot, three Boosts and Guardians, then Passives.</summary>
    public static IReadOnlyList<string> SparringDeck { get; } =
    [
        "vcard:rs-025", "vcard:rs-188", "vcard:rs-176", "vcard:rs-188", "vcard:rs-176", "vcard:rs-188",
        "vcard:rs-176", "vcard:rs-034", "vcard:rs-037", "vcard:rs-025", "vcard:rs-025", "vcard:rs-034",
        "vcard:rs-034", "vcard:rs-037", "vcard:rs-037", "vcard:aw-101", "vcard:aw-101", "vcard:aw-101",
        "vcard:aw-121", "vcard:aw-121", "vcard:aw-121", "vcard:dc-025", "vcard:dc-025", "vcard:dc-025",
        "vcard:fp-042", "vcard:fp-042", "vcard:fp-042", "vcard:aw-089", "vcard:aw-089", "vcard:aw-089",
        "vcard:aw-109", "vcard:aw-109", "vcard:aw-109", "vcard:aw-117", "vcard:aw-117", "vcard:aw-117",
        "vcard:rs-040", "vcard:rs-040", "vcard:rs-040", "vcard:rs-043", "vcard:rs-043", "vcard:rs-043",
        "vcard:aw-093", "vcard:aw-093", "vcard:aw-093", "vcard:dc-029", "vcard:dc-029", "vcard:fp-034",
        "vcard:fp-034", "vcard:fp-034",
    ];

    /// <summary>The lesson.</summary>
    public static VCardLesson Lesson { get; } =
        new("effects-and-tricks", 2, VCardFormat.Standard, Steps, LearnerDeckId, SparringDeckId, LearnerDeck, SparringDeck, Seed, Minutes: 6);
}
