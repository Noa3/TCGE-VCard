// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round r1223, final round (final7): WIP (fp-244). While it is the Active World, the first time the active player fails a
/// Crit on their turn they may attempt that Crit again; if they do, they choose a VT they control that gets -1 PL, whether
/// the second attempt succeeds or fails. Artist Alley (fp-241) stays refused.
/// </summary>
public sealed class VCardEffectFinal7Tests
{
    private const string Water = VCardEffectFixture.WaterFiller;
    private const string Fire = VCardEffectFixture.FireFiller;
    private const string Wip = "vcard:fp-244";          // World: The first time a player fails a Crit on their turn, ...
    private const string Spoof = "vcard:dc-168";        // Mascot Passive: When a World is played, Crit: +1 PL to your Active VT.
    private const string QuietWorld = "vcard:aw-214";   // World, its text refused: a blank World
    private const string Beepu = "vcard:dc-036";        // Mascot Lock: Your Opp. Crits(2): If both succeed, draw 2 cards. Otherwise, you and your Opp. draw 1 card.
    private const string Vienna = "vcard:aw-209";       // Vt Lock: Remove a Bolster on a VT you control, +1 PL to that VT. Crit: +1 PL to this VT.
    private const string Droid = "vcard:fp-149";        // Mascot Passive: When you play an Ally, Coin Pile or Crit: Draw 1 card.
    private const string Ally = "vcard:rs-181";         // Support Ally

    private static ActionResult Lock(VCardEffectFixture fixture, CardInstance card, PlayerId player) =>
        fixture.Engine.Submit(new ActivateAbilityAction { Card = card.Id, AbilityId = VCardRules.LockAbilityId, Player = player });

    private static void Answer(VCardEffectFixture fixture, DecisionRequest question, string option)
    {
        Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(question.Id, [option])).Accepted);
    }

    private static bool IsRetryQuestion(DecisionRequest question) =>
        question.Prompt.StartsWith("WIP:", StringComparison.Ordinal)
        && question.Prompt.Contains("attempt the failed Crit again", StringComparison.Ordinal);

    private static bool IsVtQuestion(DecisionRequest question) =>
        question.Prompt.StartsWith("WIP:", StringComparison.Ordinal)
        && question.Prompt.Contains("choose a VT you control", StringComparison.Ordinal);

    /// <summary>
    /// My Active VTuber (and optionally one on Backstage), my Spoof Mascot, the opponent's Active VTuber: I am in my Main
    /// Phase with WIP (and a second copy) in hand. Playing WIP fires Spoof's Crit.
    /// </summary>
    private static VCardEffectFixture SpoofFixture(ulong seed, bool backstage = false, string secondWorld = Wip)
    {
        var fixture = new VCardEffectFixture([Spoof, Wip, secondWorld], [], seed: seed);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        if (backstage)
            fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.Place(fixture.Me, Spoof, VCardRules.MascotSpot(fixture.Me));
        fixture.ToMain(fixture.Me);
        return fixture;
    }

    private static CardInstance OnSpot(VCardEffectFixture fixture, ZoneId zone) =>
        fixture.Card(fixture.Zone(zone).Single());

    [Fact]
    public void TheRetryFlipsTheCritAgainAndTakesOnePlFromTheChosenVtWhetherItSucceedsOrFails()
    {
        var outcomes = new HashSet<bool>();
        for (ulong seed = 1; seed <= 80 && outcomes.Count < 2; seed++)
        {
            var fixture = SpoofFixture(seed, backstage: true);
            var active = OnSpot(fixture, VCardRules.ActiveSpot(fixture.Me));
            var back = OnSpot(fixture, VCardRules.BackstageSlot(fixture.Me, 0));
            var lines = fixture.State.EventLines.Count;
            Assert.True(fixture.Play(fixture.Me, Wip).Accepted);
            if (fixture.State.PendingDecisions.FirstOrDefault() is not { } question)
            {
                // The first Crit succeeded: no failure, no question.
                Assert.Equal(1, fixture.PowerLevel(active));
                continue;
            }

            Assert.True(IsRetryQuestion(question), question.Prompt);
            Assert.Equal(["yes", "no"], question.Options.Select(option => option.Id));
            Answer(fixture, question, "yes");
            var pick = fixture.Question();
            Assert.True(IsVtQuestion(pick), pick.Prompt);
            Assert.Equal(new[] { VCardEffectFixture.Option(active), VCardEffectFixture.Option(back) }.OrderBy(id => id, StringComparer.Ordinal),
                pick.Options.Select(option => option.Id).OrderBy(id => id, StringComparer.Ordinal));
            Answer(fixture, pick, VCardEffectFixture.Option(back));

            Assert.Empty(fixture.State.PendingDecisions);
            var log = fixture.State.EventLines.Skip(lines).ToList();
            Assert.Contains(log, line => line.Contains("Crit: fail.", StringComparison.Ordinal));
            Assert.Contains(log, line => line.Contains("attempts the Crit again.", StringComparison.Ordinal));
            var succeeded = fixture.PowerLevel(active) == 1;
            Assert.True(succeeded || fixture.PowerLevel(active) == 0, $"Active Power Level counters {fixture.PowerLevel(active)}");
            Assert.Equal(-1, fixture.PowerLevel(back)); // the price, paid on success and on fail
            outcomes.Add(succeeded);
        }

        Assert.Equal(2, outcomes.Count); // both outcomes of the retry were seen
    }

    [Fact]
    public void DecliningTheRetryLeavesTheFailedCritStandingAndPaysNothing()
    {
        for (ulong seed = 1; seed <= 80; seed++)
        {
            var fixture = SpoofFixture(seed, backstage: true);
            var active = OnSpot(fixture, VCardRules.ActiveSpot(fixture.Me));
            var back = OnSpot(fixture, VCardRules.BackstageSlot(fixture.Me, 0));
            var lines = fixture.State.EventLines.Count;
            Assert.True(fixture.Play(fixture.Me, Wip).Accepted);
            if (fixture.State.PendingDecisions.FirstOrDefault() is not { } question)
                continue;
            Assert.True(IsRetryQuestion(question), question.Prompt);

            Answer(fixture, question, "no");
            Assert.Empty(fixture.State.PendingDecisions);
            var log = fixture.State.EventLines.Skip(lines).ToList();
            Assert.Contains(log, line => line.Contains("Crit: fail.", StringComparison.Ordinal));
            Assert.DoesNotContain(log, line => line.Contains("attempts the Crit again", StringComparison.Ordinal));
            Assert.Equal(0, fixture.PowerLevel(active));
            Assert.Equal(0, fixture.PowerLevel(back));
            return;
        }

        Assert.Fail("No seed failed the Spoof Crit.");
    }

    [Fact]
    public void TheSecondFailedCritOfTheSameTurnIsNotAsked()
    {
        for (ulong seed = 1; seed <= 200; seed++)
        {
            var fixture = new VCardEffectFixture([Vienna, Vienna, Wip], [], seed: seed);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Me, Wip, VCardRules.WorldSpot);
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var first = fixture.Place(fixture.Me, Vienna, VCardRules.BackstageSlot(fixture.Me, 0));
            var second = fixture.Place(fixture.Me, Vienna, VCardRules.BackstageSlot(fixture.Me, 1));
            fixture.ToMain(fixture.Me);
            var lines = fixture.State.EventLines.Count;

            Assert.True(Lock(fixture, first, fixture.Me).Accepted);
            if (fixture.State.PendingDecisions.FirstOrDefault() is not { } question)
                continue; // the first Crit succeeded
            Assert.True(IsRetryQuestion(question), question.Prompt);
            Answer(fixture, question, "no");
            Assert.Empty(fixture.State.PendingDecisions);

            Assert.True(Lock(fixture, second, fixture.Me).Accepted);
            Assert.Empty(fixture.State.PendingDecisions);
            var log = fixture.State.EventLines.Skip(lines).ToList();
            if (log.Count(line => line.Contains("Crit: fail.", StringComparison.Ordinal)) < 2)
                continue; // the second Crit succeeded, nothing to ask either way

            Assert.DoesNotContain(log, line => line.Contains("attempts the Crit again", StringComparison.Ordinal));
            Assert.DoesNotContain(log, line => line.Contains("choose a VT you control", StringComparison.Ordinal));
            return;
        }

        Assert.Fail("No seed failed both Crits in one turn.");
    }

    [Fact]
    public void TheOpponentsCritOnMyTurnIsNotAsked()
    {
        for (ulong seed = 1; seed <= 64; seed++)
        {
            var fixture = new VCardEffectFixture([Beepu, Wip], [], seed: seed);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            fixture.Place(fixture.Me, Wip, VCardRules.WorldSpot);
            var beepu = fixture.Place(fixture.Me, Beepu, VCardRules.MascotSpot(fixture.Me));
            var (mine, theirs, lines) = (fixture.Hand(fixture.Me).Count, fixture.Hand(fixture.Opponent).Count, fixture.State.EventLines.Count);

            Assert.True(Lock(fixture, beepu, fixture.Me).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            var log = fixture.State.EventLines.Skip(lines).ToList();
            if (!log.Any(line => line.Contains("Crit(2): 0 success(es), 2 fail(s).", StringComparison.Ordinal)))
                continue; // only the both-fails Crit(2) proves the opponent's failure was not offered a retry

            Assert.Empty(fixture.State.PendingDecisions);
            Assert.DoesNotContain(log, line => line.Contains("attempts the Crit again", StringComparison.Ordinal));
            Assert.DoesNotContain(log, line => line.Contains("choose a VT you control", StringComparison.Ordinal));
            Assert.Equal(mine + 1, fixture.Hand(fixture.Me).Count);     // "Otherwise, you and your Opp. draw 1 card."
            Assert.Equal(theirs + 1, fixture.Hand(fixture.Opponent).Count);
            return;
        }

        Assert.Fail("No seed made the opponent's Crit(2) fail both coins.");
    }

    [Fact]
    public void WithoutWipAFailedCritIsNotAsked()
    {
        for (ulong seed = 1; seed <= 64; seed++)
        {
            var fixture = SpoofFixture(seed, secondWorld: QuietWorld);
            var active = OnSpot(fixture, VCardRules.ActiveSpot(fixture.Me));
            var lines = fixture.State.EventLines.Count;
            Assert.True(fixture.Play(fixture.Me, QuietWorld).Accepted);
            var log = fixture.State.EventLines.Skip(lines).ToList();
            if (!log.Any(line => line.Contains("Crit: fail.", StringComparison.Ordinal)))
                continue; // the Crit succeeded; no failure to decide about

            Assert.Empty(fixture.State.PendingDecisions);
            Assert.Equal(0, fixture.PowerLevel(active));
            Assert.DoesNotContain(log, line => line.Contains("attempts the Crit again", StringComparison.Ordinal));
            Assert.DoesNotContain(log, line => line.Contains("choose a VT you control", StringComparison.Ordinal));
            return;
        }

        Assert.Fail("No seed failed the Spoof Crit without WIP.");
    }

    [Fact]
    public void TheRetryAndItsVtQuestionSurviveASnapshotAndRestore()
    {
        for (ulong seed = 1; seed <= 80; seed++)
        {
            var fixture = SpoofFixture(seed, backstage: true);
            var back = OnSpot(fixture, VCardRules.BackstageSlot(fixture.Me, 0));
            var lines = fixture.State.EventLines.Count;
            Assert.True(fixture.Play(fixture.Me, Wip).Accepted);
            if (fixture.State.PendingDecisions.FirstOrDefault() is not { } question)
                continue;
            Assert.True(IsRetryQuestion(question), question.Prompt);

            var snapshot = MatchSnapshotter.Capture(fixture.Engine);
            Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out var error), error);
            var restored = fixture.Question();
            Assert.Equal(question.Id, restored.Id);
            Assert.Equal(["yes", "no"], restored.Options.Select(option => option.Id));

            Answer(fixture, restored, "yes");
            var pick = fixture.Question();
            Assert.True(IsVtQuestion(pick), pick.Prompt);
            snapshot = MatchSnapshotter.Capture(fixture.Engine);
            Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out error), error);
            var restoredPick = fixture.Question();
            Assert.Equal(pick.Id, restoredPick.Id);
            Assert.Equal(pick.Options.Select(option => option.Id), restoredPick.Options.Select(option => option.Id));

            Answer(fixture, restoredPick, VCardEffectFixture.Option(back));
            Assert.Empty(fixture.State.PendingDecisions);
            Assert.Contains(fixture.State.EventLines.Skip(lines), line => line.Contains("attempts the Crit again.", StringComparison.Ordinal));
            Assert.Equal(-1, fixture.PowerLevel(fixture.Card(back.Id)));
            return;
        }

        Assert.Fail("No seed failed the Spoof Crit.");
    }

    [Fact]
    public void TheRetryAlsoAppliesToTheCritOptionOfAnInstruction()
    {
        for (ulong seed = 1; seed <= 80; seed++)
        {
            var fixture = new VCardEffectFixture([Droid, Wip, Ally], [], seed: seed);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var back = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
            fixture.Place(fixture.Me, Wip, VCardRules.WorldSpot);
            fixture.Place(fixture.Me, Droid, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var ally = fixture.InHand(fixture.Me, Ally);
            var lines = fixture.State.EventLines.Count;
            Assert.True(fixture.Engine.Submit(new PlayCardAction { Card = ally, Player = fixture.Me }).Accepted);
            var choose = fixture.State.PendingDecisions.FirstOrDefault(q => q.Prompt.Contains("Coin Pile or Crit", StringComparison.Ordinal));
            if (choose is null)
                continue; // some other question came first; not this case
            Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(choose.Id, ["crit"])).Accepted);
            if (fixture.State.PendingDecisions.FirstOrDefault() is not { } retry)
                continue; // the Crit succeeded
            Assert.True(IsRetryQuestion(retry), retry.Prompt);
            Answer(fixture, retry, "yes");
            var pick = fixture.Question();
            Assert.True(IsVtQuestion(pick), pick.Prompt);
            Answer(fixture, pick, VCardEffectFixture.Option(back));
            Assert.Empty(fixture.State.PendingDecisions);
            var log = fixture.State.EventLines.Skip(lines).ToList();
            Assert.Contains(log, line => line.Contains("attempts the Crit again.", StringComparison.Ordinal));
            Assert.Equal(-1, fixture.PowerLevel(fixture.Card(back.Id)));
            return;
        }

        Assert.Fail("No seed made DROID's Crit option fail.");
    }

    [Fact]
    public void ABotAnswersTheRetryAndTheVtQuestionWithoutHanging()
    {
        var yesSeen = false;
        for (ulong seed = 1; seed <= 80 && !yesSeen; seed++)
        {
            foreach (var difficulty in new[] { BotDifficulty.Normal, BotDifficulty.Hard })
            {
                var fixture = SpoofFixture(seed, backstage: true);
                var active = OnSpot(fixture, VCardRules.ActiveSpot(fixture.Me));
                var back = OnSpot(fixture, VCardRules.BackstageSlot(fixture.Me, 0));
                var lines = fixture.State.EventLines.Count;
                Assert.True(fixture.Play(fixture.Me, Wip).Accepted);
                if (fixture.State.PendingDecisions.FirstOrDefault() is not { } question)
                    continue;
                Assert.True(IsRetryQuestion(question), question.Prompt);

                var bot = new VCardBot(difficulty, seed: 3);
                var retry = Assert.IsAssignableFrom<DecisionAnswer>(bot.DecideDecision(fixture.Engine.ViewFor(fixture.Me), question.Id));
                Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(question.Id, retry.SelectedOptionIds.ToList())).Accepted);
                var tookRetry = retry.SelectedOptionIds.Contains("yes");
                if (tookRetry)
                {
                    var pick = fixture.Question();
                    Assert.True(IsVtQuestion(pick), pick.Prompt);
                    var choice = Assert.IsAssignableFrom<DecisionAnswer>(bot.DecideDecision(fixture.Engine.ViewFor(fixture.Me), pick.Id));
                    Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(pick.Id, choice.SelectedOptionIds.ToList())).Accepted);
                }

                Assert.Empty(fixture.State.PendingDecisions);
                var log = fixture.State.EventLines.Skip(lines).ToList();
                var failedFlips = log.Count(line => line.Contains("Crit: fail.", StringComparison.Ordinal));
                // One failed first flip; if the retry succeeded it logs a success instead of a second fail.
                var retrySucceeded = tookRetry && failedFlips == 1;
                var total = fixture.PowerLevel(fixture.Card(active.Id)) + fixture.PowerLevel(fixture.Card(back.Id));
                Assert.Equal((tookRetry ? -1 : 0) + (retrySucceeded ? 1 : 0), total);
                yesSeen |= tookRetry;
            }
        }

        Assert.True(yesSeen, "The bot never took the retry.");
    }

    private const string Bikini = "vcard:dc-005";       // Snap: Low Tide: For each VT you control with at least 1 attached Ally, Crit: +1 PL to that VT.
    private const string Alluux = "vcard:dc-021";       // Snap: Target all VT's you control. For each VT you targeted this way, you may Crit: On success, Feed that VT. On fail, ...
    private const string LessonLearned = "vcard:dc-270"; // Boost: For each Locked Backstage VT your Opp. controls, Crit: Draw 1 card.
    private const string ChaCha = "vcard:aw-137";       // Passive: After combat, for each Opp's VT Crit: -1 PL to each VT that failed.
    private const string Shylily = "vcard:dc-165";      // Passive: At the end of your turn, you may Invoke(1): Havoc: When your Opp. attempts to search ..., they must Crit
    private const string SinfulSearch = "vcard:dc-257"; // Boost: Search your deck for a VT of the same element as your Active VT. ...

    private static int Coins(IEnumerable<string> log) => log.Count(line =>
        line.EndsWith(": heads.", StringComparison.Ordinal) || line.EndsWith(": tails.", StringComparison.Ordinal));

    private static int Heads(IEnumerable<string> log) => log.Count(line => line.EndsWith(": heads.", StringComparison.Ordinal));

    private static void AttachAlly(VCardEffectFixture fixture, CardInstance host)
    {
        var zone = ZoneId.OfSlot(ZoneKind.AttachedSupport, fixture.Me, host.Zone.Kind == ZoneKind.ActiveSpot ? 0 : host.Zone.Slot + 1);
        if (!fixture.State.TryGetZone(zone, out _))
            fixture.State.RegisterZone(zone);
        fixture.Place(fixture.Me, Ally, zone).AttachedTo = host.Id;
    }

    /// <summary>One coin per VTuber: after the question the VTubers before the failed one keep their coin and are not flipped for again.</summary>
    [Theory]
    [InlineData("yes")]
    [InlineData("no")]
    public void ACritPerVtGoesOnBehindTheRetriedOneWithoutFlippingTheEarlierOnesAgain(string choice)
    {
        var positions = new HashSet<int>();
        for (ulong seed = 1; seed <= 80 && positions.Count < 3; seed++)
        {
            var fixture = new VCardEffectFixture([Bikini, Wip, Ally, Ally, Ally], [], seed: seed);
            fixture.Place(fixture.Me, Wip, VCardRules.WorldSpot);
            var allied = new[]
            {
                fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me)),
                fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0)),
                fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 1)),
            };
            var bare = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 2));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            foreach (var host in allied)
                AttachAlly(fixture, host);
            fixture.ToMain(fixture.Me); // the first turn of the round: Low Tide
            var lines = fixture.State.EventLines.Count;

            Assert.True(fixture.Play(fixture.Me, Bikini).Accepted);
            if (fixture.State.PendingDecisions.FirstOrDefault() is not { } question)
                continue; // no Crit failed
            Assert.True(IsRetryQuestion(question), question.Prompt);
            var before = Coins(fixture.State.EventLines.Skip(lines));
            Assert.Equal(before - 1, allied.Sum(vt => fixture.PowerLevel(fixture.Card(vt.Id)))); // every VT before the failed one succeeded
            positions.Add(before);

            Answer(fixture, question, choice);
            if (choice == "yes")
            {
                var pick = fixture.Question();
                Assert.True(IsVtQuestion(pick), pick.Prompt);
                Answer(fixture, pick, VCardEffectFixture.Option(bare));
            }

            Assert.Empty(fixture.State.PendingDecisions);
            var log = fixture.State.EventLines.Skip(lines).ToList();
            Assert.Equal(choice == "yes" ? 4 : 3, Coins(log)); // three VTs, and the one second attempt
            Assert.Equal(Heads(log), allied.Sum(vt => fixture.PowerLevel(fixture.Card(vt.Id))));
            Assert.All(allied, vt => Assert.InRange(fixture.PowerLevel(fixture.Card(vt.Id)), 0, 1));
            Assert.Equal(choice == "yes" ? -1 : 0, fixture.PowerLevel(fixture.Card(bare.Id)));
        }

        Assert.Equal(3, positions.Count); // the first, the second and the third VT's Crit were each the failed one once
    }

    [Fact]
    public void AnOptionalCritPerTargetedVtIsRetriedForItsOwnVtAndTheNextVtIsStillAsked()
    {
        var outcomes = new HashSet<bool>();
        for (ulong seed = 1; seed <= 80 && outcomes.Count < 2; seed++)
        {
            var fixture = new VCardEffectFixture([Alluux, Wip], [], seed: seed);
            fixture.Place(fixture.Me, Wip, VCardRules.WorldSpot);
            var active = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var back = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var pile = fixture.Zone(ZoneId.Of(ZoneKind.Graveyard, fixture.Me)).Count;
            var lines = fixture.State.EventLines.Count;

            Assert.True(fixture.Play(fixture.Me, Alluux).Accepted);
            fixture.Answer("yes"); // the Active VT's Crit
            if (!IsRetryQuestion(fixture.Question()))
                continue; // it succeeded
            fixture.Answer("yes");
            fixture.Answer(VCardEffectFixture.Option(back));
            var next = fixture.Question();
            Assert.Contains(fixture.State.Cards.GetDefinition(back.Id).Name, next.Prompt, StringComparison.Ordinal);
            Assert.Contains("Crit for", next.Prompt, StringComparison.Ordinal);
            fixture.Answer("no");
            fixture.Answer("no"); // Alluux itself
            Assert.Empty(fixture.State.PendingDecisions);

            var log = fixture.State.EventLines.Skip(lines).ToList();
            Assert.Equal(2, Coins(log));
            Assert.Equal(Heads(log), fixture.Card(active.Id).CounterTotal(VCardTokens.Food));
            Assert.Equal(pile + 1 - Heads(log), fixture.Zone(ZoneId.Of(ZoneKind.Graveyard, fixture.Me)).Count); // "On fail" once at most
            Assert.Equal(-1, fixture.PowerLevel(fixture.Card(back.Id)));
            outcomes.Add(Heads(log) == 1);
        }

        Assert.Equal(2, outcomes.Count);
    }

    /// <summary>"For each ..., Crit" is one Crit per counted VT: one failure among them is a failed Crit, and only that one is flipped again.</summary>
    [Fact]
    public void OneFailureAmongCountedCritsIsRetriedAlone()
    {
        var outcomes = new HashSet<bool>();
        for (ulong seed = 1; seed <= 120 && outcomes.Count < 2; seed++)
        {
            var fixture = new VCardEffectFixture([LessonLearned, Wip], [], seed: seed);
            fixture.Place(fixture.Me, Wip, VCardRules.WorldSpot);
            var mine = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var first = fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, 0));
            var second = fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, 1));
            fixture.ToMain(fixture.Me);
            first.IsTapped = second.IsTapped = true;
            var hand = fixture.Hand(fixture.Me).Count;
            var lines = fixture.State.EventLines.Count;

            Assert.True(fixture.Play(fixture.Me, LessonLearned).Accepted);
            if (!fixture.State.EventLines.Skip(lines).Any(line => line.Contains("Crit(2): 1 success(es), 1 fail(s).", StringComparison.Ordinal)))
                continue;
            Assert.True(IsRetryQuestion(fixture.Question()), fixture.Question().Prompt);
            fixture.Answer("yes");
            fixture.Answer(VCardEffectFixture.Option(mine));
            Assert.Empty(fixture.State.PendingDecisions);

            var log = fixture.State.EventLines.Skip(lines).ToList();
            Assert.Equal(3, Coins(log)); // the success of the first pass is not flipped again
            Assert.Equal(hand - 1 + Heads(log), fixture.Hand(fixture.Me).Count);
            Assert.InRange(Heads(log), 1, 2);
            outcomes.Add(Heads(log) == 2);
        }

        Assert.Equal(2, outcomes.Count);
    }

    /// <summary>"The first time ... on their turn" looks at the whole turn, as every other "first time" here: a Crit failed before WIP came counts.</summary>
    [Fact]
    public void ACritFailedBeforeTheWorldWasPlayedWasTheFirstOfTheTurn()
    {
        for (ulong seed = 1; seed <= 200; seed++)
        {
            var fixture = new VCardEffectFixture([Vienna, Spoof, Wip], [], seed: seed);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Me, Spoof, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var vienna = fixture.Place(fixture.Me, Vienna, VCardRules.BackstageSlot(fixture.Me, 0));
            fixture.ToMain(fixture.Me);
            var lines = fixture.State.EventLines.Count;

            Assert.True(Lock(fixture, vienna, fixture.Me).Accepted);
            Assert.Empty(fixture.State.PendingDecisions);
            Assert.True(fixture.Play(fixture.Me, Wip).Accepted); // Spoof: "When a World is played, Crit"
            if (fixture.State.EventLines.Skip(lines).Count(line => line.Contains("Crit: fail.", StringComparison.Ordinal)) < 2)
                continue;
            Assert.Empty(fixture.State.PendingDecisions);
            return;
        }

        Assert.Fail("No seed failed both Crits.");
    }

    /// <summary>7.1.0.2: what happens after combat is in nobody's turn.</summary>
    [Fact]
    public void ACritFailedAfterCombatIsNotOnATurnAndNotAsked()
    {
        var failed = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var fixture = new VCardEffectFixture([Wip, ChaCha], [ChaCha], seed: seed);
            foreach (var player in new[] { fixture.Me, fixture.Opponent })
            {
                fixture.Place(player, player == fixture.Me ? Water : Fire, VCardRules.ActiveSpot(player));
                fixture.Place(player, ChaCha, VCardRules.BackstageSlot(player, 0));
                fixture.Place(player, player == fixture.Me ? Water : Fire, VCardRules.BackstageSlot(player, 1));
            }

            fixture.Place(fixture.Me, Wip, VCardRules.WorldSpot);
            var lines = fixture.State.EventLines.Count;
            fixture.PassUntil(() => fixture.State.TurnNumber == 1 + 2 * VCardFormat.Standard.TurnsPerRound, "the second round");
            var log = fixture.State.EventLines.Skip(lines).ToList();
            Assert.Single(fixture.Zone(VCardRules.WorldSpot)); // WIP was there all the time
            failed += Coins(log) - Heads(log);
            Assert.DoesNotContain(log, line => line.Contains("attempts the Crit again", StringComparison.Ordinal));
        }

        Assert.True(failed > 0, "No Crit failed after combat.");
    }

    /// <summary>The Crit a Havoc makes the active player do before a search is theirs, on their turn: a successful second attempt lets the search go ahead.</summary>
    [Fact]
    public void TheCritBeforeASearchMayBeAttemptedAgain()
    {
        var outcomes = new HashSet<bool>();
        for (ulong seed = 1; seed <= 80 && outcomes.Count < 2; seed++)
        {
            var fixture = new VCardEffectFixture([Water, Water, Water, Water, Water, Water, Water, Water, Water, Water, Shylily, Wip],
                [SinfulSearch, Fire, Fire, Fire, Fire, Fire, Fire, Fire, Fire, Fire], seed: seed);
            fixture.Place(fixture.Me, Shylily, VCardRules.ActiveSpot(fixture.Me));
            var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            fixture.State.Player(fixture.Me).Resources.Set(VCardTokens.Mana, 3);
            fixture.PassUntil(() => fixture.State.ActivePlayer == fixture.Opponent && fixture.State.Phase == VCardRules.PhaseMain, "the Opp's Main Phase");
            fixture.Place(fixture.Me, Wip, VCardRules.WorldSpot);
            var deck = fixture.Zone(ZoneId.Of(ZoneKind.Library, fixture.Opponent));
            var lines = fixture.State.EventLines.Count;

            Assert.True(fixture.Play(fixture.Opponent, SinfulSearch).Accepted);
            if (fixture.State.PendingDecisions.FirstOrDefault() is not { } question || !IsRetryQuestion(question)
                || fixture.State.EventLines.Skip(lines).Any(line => line.Contains("Crits before searching", StringComparison.Ordinal)))
                continue; // the first attempt succeeded
            Assert.Equal(fixture.Opponent, question.Player);
            fixture.Answer("yes");
            Assert.True(IsVtQuestion(fixture.Question()), fixture.Question().Prompt);
            fixture.Answer(VCardEffectFixture.Option(theirs));
            var log = fixture.State.EventLines.Skip(lines).ToList();
            var ahead = log.Any(line => line.Contains("success, the search goes ahead.", StringComparison.Ordinal));
            Assert.NotEqual(ahead, log.Any(line => line.Contains("fail, they do not search.", StringComparison.Ordinal)));
            VCardQuestions.AnswerAll(fixture.Engine);
            if (!ahead)
                Assert.Equal(deck, fixture.Zone(ZoneId.Of(ZoneKind.Library, fixture.Opponent)));
            Assert.Equal(-1, fixture.PowerLevel(fixture.Card(theirs.Id)));
            outcomes.Add(ahead);
        }

        Assert.Equal(2, outcomes.Count);
    }
}
