// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round r1223 (choices5), third batch: discarding any number or up to N and counting what went, the revealed cards of a
/// kind, and the opponent's own "may swap" - each on a real card in a real <see cref="MatchEngine"/>,
/// with the case where nothing may happen, and a snapshot taken in the middle of each new question.
/// </summary>
public sealed class VCardEffectChoices5PileTests
{
    private const string Koga = "vcard:aw-044";       // Mascot Snap: Discard any number of Mascots from your hand. +1 PL to a Backstage VT for every Mascot ...
    private const string Nyanners = "vcard:dc-145";   // Chaos PL8 Snap: Discard up to 2 other PL8 VT's you control, +1 PL to this VT for each VT you discarded this way.
    private const string BagOfBricks = "vcard:fp-251"; // Boost: Search your deck for a VT or Mascot. Your Opp. may swap the position of 2 VT's they control.
    private const string Glowsticks = "vcard:dc-068"; // Mascot Echo: Surge: Reveal the top X cards ... For each PL8 VT revealed this way, -1 PL ...
    private const string Demonite = "vcard:aw-156";   // Mascot Lock: Each player chooses one of their VT's. -2 PL to those VT's.
    private const string Sykkuno8 = "vcard:dc-037";   // PL8 Passive: Bloom: Reveal the top card of your Opp's deck. Crit: On success, discard ...
    private const string Sykkuno9 = "vcard:dc-038";   // its PL9
    private const string Spike = "vcard:fp-049";      // Mascot Snap: You and your Opp. may target a VT, +1 PL to those VT's. Decay up to 2 evolved ...
    private const string Monarch10 = "vcard:rs-003";  // Water PL10 (evolved)
    private const string Pestonini = "vcard:rs-128";  // a Mascot
    private const string Monarch = "vcard:rs-002";    // Water PL9
    private const string Ally = "vcard:aw-245";       // Critical Condition: an Ally
    private const string Water = VCardEffectFixture.WaterFiller; // PL8
    private const string Fire = VCardEffectFixture.FireFiller;   // PL8

    private static ZoneId Library(PlayerId player) => ZoneId.Of(ZoneKind.Library, player);

    private static CardInstance OnTop(VCardEffectFixture fixture, PlayerId player, string cardId)
    {
        var library = fixture.State.Zone(Library(player));
        var id = library.Order.Last(candidate => fixture.State.Cards.GetDefinition(candidate).Id == cardId);
        library.Remove(id);
        library.InsertAtTop(id);
        return fixture.Card(id);
    }

    private static DecisionRequest RoundTrip(VCardEffectFixture fixture)
    {
        var question = fixture.Question();
        var snapshot = MatchSnapshotter.Capture(fixture.Engine);
        Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out var error), error);
        Assert.Equal(question.Id, fixture.Question().Id);
        Assert.Equal(question.Options.Select(option => option.Id), fixture.Question().Options.Select(option => option.Id));
        return fixture.Question();
    }

    [Fact]
    public void KogaDiscardsTheChosenMascotsAndPaysOnePerMascotAndNothingForNone()
    {
        foreach (var discard in new[] { 2, 0 })
        {
            var fixture = new VCardEffectFixture([Koga, Pestonini, Pestonini], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var back = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var hand = fixture.Hand(fixture.Me).Count;

            Assert.True(fixture.Play(fixture.Me, Koga).Accepted);
            var question = RoundTrip(fixture);
            Assert.Equal(0, question.MinSelections);
            Assert.All(question.Options, option => Assert.Equal(Pestonini, fixture.State.Cards.GetDefinition(option.Card!.Value).Id));
            fixture.Answer(question.Options.Take(discard).Select(option => option.Id).ToArray());
            VCardQuestions.AnswerAll(fixture.Engine);

            Assert.Equal(hand - 1 - discard, fixture.Hand(fixture.Me).Count);
            Assert.Equal(discard, fixture.PowerLevel(fixture.Card(back.Id)));
        }
    }

    [Fact]
    public void NyannersAsksFirstDiscardsUpToTwoOtherPl8VtsAndCountsThem()
    {
        foreach (var accept in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Nyanners], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var first = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 1));
            var second = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 2));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Play(fixture.Me, Nyanners).Accepted);
            var nyanners = fixture.Card(fixture.Zone(VCardRules.BackstageSlot(fixture.Me, 0)).Single());
            var ask = RoundTrip(fixture);
            Assert.Equal(DecisionKind.YesNo, ask.Kind);
            Assert.Equal("no", ask.Options[0].Id); // the bot keeps its VTubers
            fixture.Answer(accept ? "yes" : "no");
            if (accept)
            {
                var choice = RoundTrip(fixture);
                Assert.DoesNotContain(choice.Options, option => option.Id == VCardEffectFixture.Option(nyanners)); // "other"
                fixture.Answer(VCardEffectFixture.Option(first), VCardEffectFixture.Option(second));
            }

            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(accept ? 2 : 0, fixture.PowerLevel(fixture.Card(nyanners.Id)));
            Assert.Equal(accept ? ZoneKind.Graveyard : ZoneKind.Backstage, fixture.Card(first.Id).Zone.Kind);
        }
    }

    [Fact]
    public void NyannersAsksNothingWithoutAnotherPl8Vt()
    {
        var fixture = new VCardEffectFixture([Nyanners, Monarch], []);
        fixture.Place(fixture.Me, Monarch, VCardRules.ActiveSpot(fixture.Me)); // a PL9: no other PL8 VTuber
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, Nyanners).Accepted);
        Assert.Empty(fixture.State.PendingDecisions);
    }

    [Fact]
    public void BagOfBricksLetsOnlyTheOpponentSwapTheirOwnVtsAndTheyMayDecline()
    {
        foreach (var accept in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([BagOfBricks], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var front = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var back = fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, 0));
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Play(fixture.Me, BagOfBricks).Accepted);
            while (fixture.State.PendingDecisions.Count > 0 && fixture.Question().Player == fixture.Me)
                fixture.Answer(fixture.Question().Options[0].Id); // the search
            var ask = RoundTrip(fixture);
            Assert.Equal(fixture.Opponent, ask.Player);
            Assert.Equal("no", ask.Options[0].Id);
            fixture.Answer(accept ? "yes" : "no");
            VCardQuestions.AnswerAll(fixture.Engine);

            Assert.Equal(accept ? VCardRules.BackstageSlot(fixture.Opponent, 0) : VCardRules.ActiveSpot(fixture.Opponent), fixture.Card(front.Id).Zone);
            Assert.Equal(accept ? VCardRules.ActiveSpot(fixture.Opponent) : VCardRules.BackstageSlot(fixture.Opponent, 0), fixture.Card(back.Id).Zone);
        }
    }

    [Fact]
    public void BagOfBricksAsksTheOpponentNothingWithOneVt()
    {
        var fixture = new VCardEffectFixture([BagOfBricks], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, BagOfBricks).Accepted);
        while (fixture.State.PendingDecisions.Count > 0)
        {
            Assert.Equal(fixture.Me, fixture.Question().Player);
            fixture.Answer(fixture.Question().Options[0].Id);
        }
    }

    [Fact]
    public void GlowsticksRevealsXCountsThePl8VtsAndAddsAllToTheHandAndNothingAtZeroPoints()
    {
        foreach (var points in new[] { 2, 0 })
        {
            var fixture = new VCardEffectFixture([Glowsticks, .. Enumerable.Repeat(Water, 10), Ally], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, 0));
            fixture.ToMain(fixture.Me);
            var ally = OnTop(fixture, fixture.Me, Ally);
            var vt = OnTop(fixture, fixture.Me, Water); // top: a PL8 VTuber, then the Ally
            fixture.State.Player(fixture.Opponent).Life = points;
            var hand = fixture.Hand(fixture.Me).Count;

            Assert.True(fixture.Play(fixture.Me, Glowsticks).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(hand - 1 + points, fixture.Hand(fixture.Me).Count);
            Assert.Equal(points > 0 ? -1 : 0, fixture.PowerLevel(fixture.Card(theirs.Id)));
            Assert.Equal(points > 0 ? ZoneKind.Hand : ZoneKind.Library, fixture.Card(ally.Id).Zone.Kind);
            Assert.Equal(points > 0 ? ZoneKind.Hand : ZoneKind.Library, fixture.Card(vt.Id).Zone.Kind);
        }
    }

    [Fact]
    public void DemoniteLetsEachPlayerChooseTheirOwnVtAndBothLoseTwo()
    {
        var fixture = new VCardEffectFixture([Demonite], []);
        var active = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var back = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
        var theirActive = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var theirBack = fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, 0));
        fixture.ToMain(fixture.Me);
        var demonite = fixture.Place(fixture.Me, Demonite, VCardRules.MascotSpot(fixture.Me));

        Assert.True(fixture.Engine.Submit(new ActivateAbilityAction { Card = demonite.Id, AbilityId = VCardRules.LockAbilityId, Player = fixture.Me }).Accepted);
        var mine = fixture.Question();
        Assert.Equal(fixture.Me, mine.Player);
        Assert.Equal([VCardEffectFixture.Option(back), VCardEffectFixture.Option(active)], mine.Options.Select(option => option.Id)); // Backstage first
        fixture.Answer(VCardEffectFixture.Option(active));
        var theirs = RoundTrip(fixture); // the resolving player's pick survives the snapshot
        Assert.Equal(fixture.Opponent, theirs.Player);
        Assert.DoesNotContain(theirs.Options, option => option.Id == VCardEffectFixture.Option(active) || option.Id == VCardEffectFixture.Option(back));
        fixture.Answer(VCardEffectFixture.Option(theirBack));
        VCardQuestions.AnswerAll(fixture.Engine);

        Assert.Equal([-2, 0, 0, -2], new[] { active, back, theirActive, theirBack }.Select(card => fixture.PowerLevel(fixture.Card(card.Id))).ToArray());
    }

    [Fact]
    public void DemoniteAsksNoOneWithASingleVtAndStillHitsIt()
    {
        var fixture = new VCardEffectFixture([Demonite], []);
        var active = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var theirActive = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var demonite = fixture.Place(fixture.Me, Demonite, VCardRules.MascotSpot(fixture.Me));

        Assert.True(fixture.Engine.Submit(new ActivateAbilityAction { Card = demonite.Id, AbilityId = VCardRules.LockAbilityId, Player = fixture.Me }).Accepted);
        Assert.Empty(fixture.State.PendingDecisions);
        Assert.Equal(-2, fixture.PowerLevel(fixture.Card(active.Id)));
        Assert.Equal(-2, fixture.PowerLevel(fixture.Card(theirActive.Id)));
    }

    [Fact]
    public void SykkunosBloomDiscardsTheRevealedCardOnASuccessAndPutsItAtTheBottomOnAFail()
    {
        var seen = new HashSet<bool>();
        for (var seed = 1UL; seed <= 16 && seen.Count < 2; seed++)
        {
            var fixture = new VCardEffectFixture([Sykkuno9, Sykkuno8], [], seed: seed);
            fixture.Place(fixture.Me, Sykkuno8, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var top = fixture.Card(fixture.State.Zone(Library(fixture.Opponent)).Top());
            var lines = fixture.State.EventLines.Count;

            Assert.True(fixture.Play(fixture.Me, Sykkuno9).Accepted); // the evolution: Bloom
            VCardQuestions.AnswerAll(fixture.Engine);
            var crit = fixture.State.EventLines.Skip(lines).Last(line => line.Contains("Crit: ", StringComparison.Ordinal));
            var success = crit.Contains("Crit: success.", StringComparison.Ordinal);
            seen.Add(success);
            if (success)
                Assert.Equal(ZoneId.Of(ZoneKind.Graveyard, fixture.Opponent), fixture.Card(top.Id).Zone);
            else
                Assert.Equal(top.Id, fixture.State.Zone(Library(fixture.Opponent)).Order.Last());
        }

        Assert.Equal(2, seen.Count);
    }

    [Fact]
    public void SpikeLetsEachPlayerTargetAVtForPlusOneAndDecaysTheOpponentsEvolvedVts()
    {
        foreach (var accept in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Spike], [Monarch10]);
            var mine = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var evolved = fixture.Place(fixture.Opponent, Monarch10, VCardRules.BackstageSlot(fixture.Opponent, 0));
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Play(fixture.Me, Spike).Accepted);
            Assert.Equal(fixture.Me, fixture.Question().Player);
            fixture.Answer(accept ? "yes" : "no");
            if (accept)
            {
                Assert.Equal(VCardEffectFixture.Option(mine), fixture.Question().Options[0].Id); // its own Active first
                fixture.Answer(VCardEffectFixture.Option(mine));
            }

            var asked = RoundTrip(fixture); // the opponent's "may", the first pick kept
            Assert.Equal(fixture.Opponent, asked.Player);
            fixture.Answer(accept ? "yes" : "no");
            if (accept)
                fixture.Answer(VCardEffectFixture.Option(theirs));
            VCardQuestions.AnswerAll(fixture.Engine);

            Assert.Equal(accept ? 1 : 0, fixture.PowerLevel(fixture.Card(mine.Id)));
            Assert.Equal(accept ? 1 : 0, fixture.PowerLevel(fixture.Card(theirs.Id)));
            Assert.Equal(1, fixture.Card(evolved.Id).CounterTotal(VCardTokens.Decay)); // up to 2 evolved: the only one
            Assert.Equal(0, fixture.Card(theirs.Id).CounterTotal(VCardTokens.Decay));
        }
    }
}
