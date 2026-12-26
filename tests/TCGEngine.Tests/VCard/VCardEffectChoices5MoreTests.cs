// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round r1223 (choices5), second batch: the Crit's outcome as a condition ("If both succeed", "Otherwise"), adjacency to
/// empty spots, the VTubers a swap moved, "a VT adjacent to that VT", a target the condition names (4.5.1.3) - each on a
/// real card in a real <see cref="MatchEngine"/>, with the case where it must not happen.
/// </summary>
/// <remarks>On <see cref="VCardEffectFixture"/>: stacked libraries, rules version 9's open start, seat 0 (Me) active first.</remarks>
public sealed class VCardEffectChoices5MoreTests
{
    private const string Beepu = "vcard:dc-036";      // Mascot Lock: Your Opp. Crits(2): If both succeed, draw 2 cards. Otherwise, you and your Opp. draw 1 card.
    private const string Scuffling = "vcard:fp-033";  // Mascot Snap: If the combined PL of you and your Opp's Active VT's is at least 22 PL, draw 2 ...
    private const string Juniper = "vcard:aw-093";    // Grass PL8 Lock: Grow: Swap the position of 2 of your VT's, +1 PL to 1 of them.
    private const string Trickywi = "vcard:dc-109";   // Chaos PL8 Lock: -1 PL to a different Backstage VT you control, discard a VT adjacent ...
    private const string Chat = "vcard:dc-180";       // Mascot Echo: Revive a Backstage VT you control. +1 PL to VT's adjacent to empty board spots.
    private const string Sinder = "vcard:rs-067";     // Fire PL8 Snap: +1 PL to Target VT, you may draw a card if it's a PL9 or PL10 VT.
    private const string GgEz = "vcard:aw-246";       // Boost: If target VT has no Allies attached, +1 PL to that VT and draw 1 card.
    private const string Fourplay = "vcard:aw-236";   // Boost: If you control 4 Backstage VT's of the same Element, +1 PL to a VT, draw 1 card, ...
    private const string Sashimi = "vcard:fp-053";    // Mascot Echo: -1 PL to a Backstage VT your Opp. controls. If your Opp. has an empty ...

    private const string Monarch = "vcard:rs-002";    // Water PL9 (flavour text)
    private const string Ally = "vcard:aw-245";       // Critical Condition: an Ally

    private const string Water = VCardEffectFixture.WaterFiller;
    private const string Fire = VCardEffectFixture.FireFiller;

    private static ActivateAbilityAction LockOf(CardInstance card) =>
        new() { Card = card.Id, AbilityId = VCardRules.LockAbilityId, Player = card.Controller };

    private static CardInstance Attach(VCardEffectFixture fixture, PlayerId player, string ally, CardInstance host, int slot)
    {
        var card = fixture.Place(player, ally, ZoneId.OfSlot(ZoneKind.AttachedSupport, player, slot));
        card.AttachedTo = host.Id;
        return card;
    }

    private static int Successes(VCardEffectFixture fixture, int from)
    {
        var line = fixture.State.EventLines.Skip(from).Last(text => text.Contains("Crit(", StringComparison.Ordinal));
        return int.Parse(System.Text.RegularExpressions.Regex.Match(line, @"Crit\((?<n>\d+)\): (?<s>\d+) success").Groups["s"].Value);
    }

    [Fact]
    public void BeepusOpponentFlipsAndBothSucceedingOrNotDecidesWhoDraws()
    {
        var seen = new HashSet<bool>();
        for (var seed = 1UL; seed <= 16 && seen.Count < 2; seed++)
        {
            var fixture = new VCardEffectFixture([Beepu], [], seed: seed);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var beepu = fixture.Place(fixture.Me, Beepu, VCardRules.MascotSpot(fixture.Me));
            var (mine, theirs, lines) = (fixture.Hand(fixture.Me).Count, fixture.Hand(fixture.Opponent).Count, fixture.State.EventLines.Count);

            Assert.True(fixture.Engine.Submit(LockOf(beepu)).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            var both = Successes(fixture, lines) == 2;
            seen.Add(both);
            Assert.Equal(mine + (both ? 2 : 1), fixture.Hand(fixture.Me).Count);
            Assert.Equal(theirs + (both ? 0 : 1), fixture.Hand(fixture.Opponent).Count);
        }

        Assert.Equal(2, seen.Count); // both branches were played
    }

    [Fact]
    public void ScufflingDrawsTwoAtTwentyTwoCombinedPlAndOtherwisePumpsTheActiveVt()
    {
        foreach (var strong in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Scuffling], []);
            var active = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            if (strong)
                active.Counters.Add(new Counter(VCardTokens.PowerLevel, 6)); // 14 + 8
            var hand = fixture.Hand(fixture.Me).Count;

            Assert.True(fixture.Play(fixture.Me, Scuffling).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(hand - 1 + (strong ? 2 : 0), fixture.Hand(fixture.Me).Count);
            Assert.Equal(strong ? 6 : 1, fixture.PowerLevel(fixture.Card(active.Id)));
        }
    }

    [Fact]
    public void JunipersGrowSwapsTwoVtsAndPumpsOneOfThemAndWithoutASecondVtNothing()
    {
        foreach (var two in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Juniper], []);
            var juniper = fixture.Place(fixture.Me, Juniper, two ? VCardRules.BackstageSlot(fixture.Me, 0) : VCardRules.ActiveSpot(fixture.Me));
            var other = two ? fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me)) : null;
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Engine.Submit(LockOf(juniper)).Accepted);
            var turn = fixture.State.TurnNumber;
            fixture.PassUntil(() => fixture.State.TurnNumber > turn && fixture.State.ActivePlayer == fixture.Me
                                    && fixture.State.Phase == VCardRules.PhaseMain, "Me's next Main Phase");

            var pumped = fixture.PowerLevel(fixture.Card(juniper.Id)) + (other is null ? 0 : fixture.PowerLevel(fixture.Card(other.Id)));
            Assert.Equal(two ? 1 : 0, pumped);
            if (two)
                Assert.Equal(VCardRules.ActiveSpot(fixture.Me), fixture.Card(juniper.Id).Zone); // the swap happened
        }
    }

    [Fact]
    public void TrickywiDiscardsAVtAdjacentToTheOneItHit()
    {
        var fixture = new VCardEffectFixture([Trickywi], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var trickywi = fixture.Place(fixture.Me, Trickywi, VCardRules.BackstageSlot(fixture.Me, 0));
        var hit = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 1));
        var far = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 2));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Engine.Submit(LockOf(trickywi)).Accepted);
        var target = fixture.Question(); // "a different Backstage VT you control": not Trickywi itself
        Assert.DoesNotContain(target.Options, option => option.Id == VCardEffectFixture.Option(trickywi));
        fixture.Answer(VCardEffectFixture.Option(hit));
        var discard = fixture.Question(); // its neighbours: Trickywi and the one beyond it
        Assert.Equal(2, discard.Options.Count);
        fixture.Answer(VCardEffectFixture.Option(far));
        VCardQuestions.AnswerAll(fixture.Engine);

        Assert.Equal(-1, fixture.PowerLevel(fixture.Card(hit.Id)));
        Assert.Equal(ZoneId.Of(ZoneKind.Graveyard, fixture.Me), fixture.Card(far.Id).Zone);
        Assert.Equal(1, fixture.State.Player(fixture.Me).Resources[VCardTokens.Mana]);
    }

    [Fact]
    public void ChatPumpsOnlyTheBackstageVtsBesideAnEmptySpotOnBothSides()
    {
        var fixture = new VCardEffectFixture([Chat], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var a = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
        var b = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 1));
        var c = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 3));
        var theirActive = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var d = fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, 0));
        var e = fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, 1));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, Chat).Accepted);
        fixture.Answer(VCardEffectFixture.Option(c)); // Revive the one in Backstage Spot 4: it leaves the board
        VCardQuestions.AnswerAll(fixture.Engine);

        Assert.Equal(ZoneId.Of(ZoneKind.Library, fixture.Me), fixture.Card(c.Id).Zone);
        Assert.Equal([0, 1, 0, 0, 1], new[] { a, b, theirActive, d, e }.Select(card => fixture.PowerLevel(fixture.Card(card.Id))).ToArray());
    }

    [Fact]
    public void SinderOffersTheDrawOnlyWhenItsTargetIsAnEvolution()
    {
        foreach (var evolved in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Sinder, Monarch], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var high = fixture.Place(fixture.Me, Monarch, VCardRules.BackstageSlot(fixture.Me, 0));
            var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var hand = fixture.Hand(fixture.Me).Count;

            Assert.True(fixture.Play(fixture.Me, Sinder).Accepted);
            fixture.Answer(VCardEffectFixture.Option(evolved ? high : theirs));
            if (evolved)
            {
                Assert.Equal(DecisionKind.YesNo, fixture.Question().Kind);
                fixture.Answer("yes");
            }

            Assert.Empty(fixture.State.PendingDecisions);
            Assert.Equal(hand - 1 + (evolved ? 1 : 0), fixture.Hand(fixture.Me).Count);
            Assert.Equal(1, fixture.PowerLevel(fixture.Card((evolved ? high : theirs).Id)));
        }
    }

    [Fact]
    public void GgEzTargetsOnlyAVtWithoutAlliesAndWithoutOneNothingHappens()
    {
        foreach (var free in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([GgEz, Ally, Ally], [Ally]);
            var mine = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            Attach(fixture, fixture.Me, Ally, mine, 0);
            Attach(fixture, fixture.Opponent, Ally, theirs, 0);
            var back = free ? fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0)) : null;
            fixture.ToMain(fixture.Me);
            var hand = fixture.Hand(fixture.Me).Count;

            Assert.True(fixture.Play(fixture.Me, GgEz).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(hand - 1 + (free ? 1 : 0), fixture.Hand(fixture.Me).Count);
            Assert.Equal(0, fixture.PowerLevel(fixture.Card(mine.Id)));
            if (back is not null)
                Assert.Equal(1, fixture.PowerLevel(fixture.Card(back.Id)));
        }
    }

    [Fact]
    public void FourplayNeedsFourBackstageVtsOfOneElement()
    {
        foreach (var four in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Fourplay, Fire], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            for (var slot = 0; slot < 4; slot++)
                fixture.Place(fixture.Me, slot == 3 && !four ? Fire : Water, VCardRules.BackstageSlot(fixture.Me, slot));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var (hand, library) = (fixture.Hand(fixture.Me).Count, fixture.Zone(ZoneId.Of(ZoneKind.Library, fixture.Opponent)).Count);

            Assert.True(fixture.Play(fixture.Me, Fourplay).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            // +1 PL to a VT, draw 1, discard their top card, discard 1 from hand: the hand is where it was.
            Assert.Equal(hand - 1, fixture.Hand(fixture.Me).Count);
            Assert.Equal(library - (four ? 1 : 0), fixture.Zone(ZoneId.Of(ZoneKind.Library, fixture.Opponent)).Count);
        }
    }

    [Fact]
    public void SashimiFeedsOnlyWhenTheHitVtHasAnEmptySpotBesideIt()
    {
        foreach (var gap in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Sashimi], []);
            var mine = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            for (var slot = 0; slot < (gap ? 1 : 4); slot++)
                fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, slot));
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Play(fixture.Me, Sashimi).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(gap ? 1 : 0, fixture.Card(mine.Id).CounterTotal(VCardTokens.Food));
        }
    }
}
