// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Both lessons, played step by step by their hinted actions on the real rules, and lesson 2's claims checked against what
/// the rules did: a step's sentence is only as good as the state that proves it.
/// </summary>
public sealed class VCardLessonPlayTests
{
    private static readonly VCardCatalog Catalogue = VCardCatalog.Load();

    private static string? FindRulebook()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "docs/research/vcard/rules/VCard-Game-Rules-2026-01-15.txt");
            if (File.Exists(candidate)) return candidate;
            directory = directory.Parent;
        }
        return null;
    }

    public static IEnumerable<object[]> Lessons() => VCardLessons.All.Select(lesson => new object[] { lesson.Id });

    [Fact]
    public void TheLessonsAreListedInOrderWithStableIds()
    {
        Assert.Equal(["first-show", "effects-and-tricks"], VCardLessons.All.Select(lesson => lesson.Id));
        Assert.Equal([1, 2], VCardLessons.All.Select(lesson => lesson.Number));
        Assert.Same(VCardLessons.Effects, VCardLessons.After("first-show"));
        Assert.Null(VCardLessons.After("effects-and-tricks"));
        Assert.Null(VCardLessons.ById("nope"));
        Assert.Equal(VCardFormat.Quick, VCardLessons.First.Format);
        Assert.Equal(VCardFormat.Standard, VCardLessons.Effects.Format);
    }

    [RulebookTheory]
    [MemberData(nameof(Lessons))]
    public void EveryLessonIsCoherentItsDecksAreLegalAndItsCitationsExist(string id)
    {
        var lesson = VCardLessons.ById(id)!;
        Assert.Null(lesson.Validate());
        Assert.Null(VCardDeckValidator.Validate(lesson.Format, lesson.LearnerDeck.Select(Catalogue.Require).ToList()));
        Assert.Null(VCardDeckValidator.Validate(lesson.Format, lesson.SparringDeck.Select(Catalogue.Require).ToList()));

        var rulebook = File.ReadAllText(FindRulebook()!);
        foreach (var step in lesson.Steps)
            Assert.Contains($"{step.Rule}:", rulebook);
    }

    [Fact]
    public void NoLessonSaysACardDoesNotRunUnlessTheReaderRefusesIt()
    {
        // Every card a step names - to play, to lock, to answer with - must be a card whose printed effect runs, so no sentence
        // may promise less. (A card without a printed effect needs no reading.)
        var rules = VCardLessons.Effects.CreateRules(Catalogue);
        foreach (var lesson in VCardLessons.All)
        foreach (var step in lesson.Steps)
        foreach (var named in new[] { step.CardId }.Concat(step.AnswerCards ?? []).OfType<string>())
        {
            var card = Catalogue.Require(named);
            if (card.TextKind is VCardTextKind.Rule or VCardTextKind.MaybeRule)
                Assert.True(rules.ReadingOf(named).Supported, $"{lesson.Id}/{step.Id}: {card.Name} is refused by the reader: {rules.ReadingOf(named).Reason}");
        }

        foreach (var locale in VCardTutorialText.Locales)
        foreach (var step in VCardLessons.All.SelectMany(lesson => lesson.Steps))
        {
            var body = VCardTutorialText.Text(step.BodyId, locale)!;
            if (locale == "en")
                Assert.DoesNotMatch("(?i)not (yet )?(apply|supported|run)|cannot run|yet\\b", body);
        }
    }

    [Theory]
    [MemberData(nameof(Lessons))]
    public void EveryStepIsCompletableByItsHintedActionAndTheLessonIsDeterministicOverARestart(string id)
    {
        var lesson = VCardLessons.ById(id)!;
        string Play()
        {
            var run = new VCardLessonRun(lesson);
            var order = new List<string>();
            run.PlayThrough(after: step => order.Add(step.Id));
            Assert.Equal(lesson.Steps.Select(step => step.Id), order);
            Assert.Equal(lesson.Id == "first-show" ? MatchOutcome.PlayerAWin : null, run.Engine.Outcome);
            return string.Join("\n", run.Engine.ViewFor(run.Learner).Log) + "\n" + string.Join("\n", run.Trace);
        }

        Assert.Equal(Play(), Play());
    }

    [Fact]
    public void LessonOneNeverSeesShimmeringDepthsWork()
    {
        // The World step says its text works after combat and that the short lesson ends first (the match ends at the point, so no
        // After Combat Phase runs - VCardRules.OnAfterCombat is skipped after the deciding point).
        var run = new VCardLessonRun(VCardLessons.First);
        run.PlayThrough();
        Assert.Contains("After combat", Catalogue.Require("vcard:aw-213").Text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(run.Log, line => line.Contains("Submerge", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(MatchOutcome.PlayerAWin, run.Engine.Outcome);
    }

    [Fact]
    public void LessonTwoPlaysThroughAndEveryClaimOfItsStepsIsTrueOfTheRules()
    {
        var run = new VCardLessonRun(VCardLessons.Effects);
        var rules = run.Rules;
        PlayerId me = run.Learner, them = run.Opponent;
        var seen = new List<string>();

        run.PlayThrough(
            before: step =>
            {
                if (step.Id == "reinforce")
                    {
                    // The window is open in the sparring partner's turn, and Reaper is the one thing the learner is offered.
                    Assert.Equal(them, run.State.ActivePlayer);
                    Assert.Single(run.Offers(step));
                }
            },
            after: step =>
            {
                seen.Add(step.Id);
                switch (step.Id)
                {
                    case "lock":
                    case "crit":
                        // One coin, the engine's: heads with the pinned seed, so the table asked where the +1 goes and the learner chose Ikumi.
                        Assert.Single(run.Log, line => line.Contains("tosses for Crit", StringComparison.Ordinal));
                        Assert.Contains(run.Log, line => line.Contains("Crit: success", StringComparison.Ordinal));
                        if (step.Id == "crit")
                        {
                            Assert.Equal(1, rules.PowerLevelOf(run.State, me).ValueOf("PowerLevelCounters"));
                            Assert.Contains(run.Trace, line => line.StartsWith("answer: Ikumi: choose the target", StringComparison.Ordinal) && line.EndsWith("-> Ikumi (Active Spot)", StringComparison.Ordinal));
                        }
                        break;
                    case "boost":
                        // Two VTubers on the board, so Double Down's +1 goes to both: Ikumi's own and Juniper's.
                        Assert.Equal(2, rules.PowerLevelOf(run.State, me).ValueOf("PowerLevelCounters"));
                        break;
                    case "ally":
                        Assert.Equal(1, rules.PowerLevelOf(run.State, me).ValueOf("Allies"));
                        break;
                    case "burn":
                    case "burnResult":
                        if (step.Id == "burnResult")
                            Assert.Equal(-2, rules.PowerLevelOf(run.State, them).ValueOf("StatusEffects"));
                        break;
                    case "reinforce":
                        Assert.Contains(run.Log, line => line.Contains("Grass Guardian is cancelled.", StringComparison.Ordinal));
                        break;
                    case "advantage":
                        // Fire over Grass (4.3.1.1): +1 for the learner, nothing for the sparring side.
                        Assert.Equal(1, rules.PowerLevelOf(run.State, me).ValueOf("ElementalAdvantage"));
                        Assert.Equal(0, rules.PowerLevelOf(run.State, them).ValueOf("ElementalAdvantage"));
                        break;
                    case "combat":
                        Assert.Equal(1, rules.ScoreSystem.ScoreOf(run.State, me));
                        Assert.Equal(0, rules.ScoreSystem.ScoreOf(run.State, them));
                        Assert.Null(run.Engine.Outcome);
                        break;
                    case "afterCombat":
                        // The Backstage VTuber stepped up: Juniper is the Active VTuber now, the Backstage is empty, Allies went with the old one.
                        Assert.Equal("Hunter's Moon Juniper", run.NameOf(run.State.Zone(VCardRules.ActiveSpot(me)).Order.Single()));
                        Assert.Equal(0, run.State.Zone(VCardRules.BackstageSlot(me, 0)).Count);
                        Assert.Equal(0, rules.PowerLevelOf(run.State, me).ValueOf("Allies"));
                        // The hand was cut down to seven by the table's own question (7.4.1.4); the new round's draw comes after it.
                        Assert.Contains(run.Trace, line => line.StartsWith("answer: After combat: choose a card to discard down to 7", StringComparison.Ordinal));
                        break;
                    case "roundTwo":
                        Assert.Equal(me, run.State.ActivePlayer);
                        Assert.Null(run.Engine.Outcome);
                        break;
                }
            });

        Assert.Equal(VCardLessons.Effects.Steps.Select(step => step.Id), seen);
        // The two lock questions: the discard went to Fire Shield and the Burn to the sparring partner's Active Spot.
        Assert.Contains(run.Trace, line => line.StartsWith("answer: Hunter's Moon Juniper: choose a card to discard", StringComparison.Ordinal) && line.EndsWith("-> Fire Shield", StringComparison.Ordinal));
        Assert.Contains(run.Trace, line => line.StartsWith("answer: Hunter's Moon Juniper: choose a board spot", StringComparison.Ordinal) && line.Contains("Opponent's Active Spot", StringComparison.Ordinal));
    }

    [Fact]
    public void ALessonStepOnlyNarrowsAQuestionWhenAnOptionMatches()
    {
        var step = VCardLessons.Effects.Steps.Single(s => s.Id == "crit");
        var options = new List<DecisionOption>
        {
            new("a", "Ikumi (Active Spot)", new CardInstanceId(1)), new("b", "Buffpup (Active Spot)", new CardInstanceId(2)), new("c", "empty"),
        };
        string? Define(CardInstanceId id) => id.Value == 1 ? "vcard:aw-149" : "vcard:rs-025";
        Assert.Equal(["a"], VCardTutorial.AllowedOptions(step, options, Define).Select(option => option.Id));
        Assert.Equal(["a", "b", "c"], VCardTutorial.AllowedOptions(VCardLessons.Effects.Steps[0], options, Define).Select(option => option.Id));
        Assert.Equal(["a", "b", "c"], VCardTutorial.AllowedOptions(step, options, _ => "vcard:zz-000").Select(option => option.Id));
        Assert.Equal(["a", "b", "c"], VCardTutorial.AllowedOptions(null, options, Define).Select(option => option.Id));
    }

    [Fact]
    public void LessonTwoLeavesNoQuestionForTheSparringSideToBlockOn()
    {
        var run = new VCardLessonRun(VCardLessons.Effects);
        run.PlayThrough();
        // 1 coin target, the discard, the Burn target and the discard down to seven after combat.
        Assert.InRange(run.Questions, 3, 6);
    }
}
