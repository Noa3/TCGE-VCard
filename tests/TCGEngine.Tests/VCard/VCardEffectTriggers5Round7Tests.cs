// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Engineer V1, round 7: Power Level gained or lost this turn, event heads, kept lines and windows, standing rules - each played in
/// a real <see cref="MatchEngine"/> with a case where it must not happen.
/// </summary>
public sealed class VCardEffectTriggers5Round7Tests
{
    private const string LittleCroc = "vcard:dc-032";        // Grass Mascot Lock: +1 PL to a Backstage VT you control. If that VT already gained PL this turn, draw 1 card.
    private const string Layna = "vcard:fp-078";             // Fire PL8 Lock: If you had to reshuffle ... this turn, +1 PL to this VT for every VT your Opp. controls that lost PL this turn.
    private const string Juniper = "vcard:aw-153";           // Fire PL8 Lock: +1 PL to an adjacent VT of a different Element. ...
    private const string PyroPup = "vcard:rs-149";           // Fire Mascot: -1 PL to target Backstage VT.
    private const string Lilyggoth = "vcard:fp-170";         // Chaos PL8: If your Mascot is Paired, discard 1 card from your Opp's hand. Havoc: When your Opp. plays a VT this turn, -1 PL to your Opp's Active VT.
    private const string Cosmate = "vcard:fp-189";           // Chaos Mascot: Discard 1 card from your hand and draw 1 card. Havoc: After your Opp. swaps ... this turn or Locks a card, Fracture any VT spot.
    private const string Cimp = "vcard:fp-097";              // Electric Mascot: At the end of this turn, if you have 2 or more empty spots on your Backstage, you may swap ... If you swapped VT's this way, draw 1 card.
    private const string DiamondHeist = "vcard:dc-085";      // Platinum PL8: If you triggered Greed this turn, search your discard pile for a VT and shuffle it into your deck. Crit: Draw 1 card.
    private const string Saruei = "vcard:aw-205";            // Greed 1. Discard the top card of you and your Opp's deck.
    private const string ReBlin = "vcard:fp-101";            // Electric Mascot: Invoke(2): Trigger Jolt on all VT's you control with Jolt at the end of this turn.
    private const string CyYu = "vcard:rs-079";              // Electric PL8: Jolt: +1 PL to Adjacent VT's.
    private const string Coqui = "vcard:rs-028";             // Grass PL8 Lock: Decay 1 Opp's VT by 1.
    private const string Monarch = "vcard:rs-001";           // Water PL8

    private const string Water = VCardEffectFixture.WaterFiller;
    private const string Fire = VCardEffectFixture.FireFiller;

    private static ZoneId Active(PlayerId player) => VCardRules.ActiveSpot(player);

    private static ZoneId Back(PlayerId player, int slot) => VCardRules.BackstageSlot(player, slot);

    private static ZoneId Graveyard(PlayerId player) => ZoneId.Of(ZoneKind.Graveyard, player);

    private static ZoneId Library(PlayerId player) => ZoneId.Of(ZoneKind.Library, player);

    private static ActionResult Lock(VCardEffectFixture fixture, CardInstance card) =>
        fixture.Engine.Submit(new ActivateAbilityAction { Card = card.Id, AbilityId = VCardRules.LockAbilityId, Player = card.Controller });

    private static void Restore(VCardEffectFixture fixture)
    {
        var snapshot = MatchSnapshotter.Capture(fixture.Engine);
        Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out var error), error);
    }

    /// <summary>Answers the open questions (never with a card of <paramref name="keep"/>) and passes until the active player may act.</summary>
    private static void Settle(VCardEffectFixture fixture, params string[] keep)
    {
        for (var guard = 0; guard < 80; guard++)
        {
            if (fixture.State.PendingDecisions.FirstOrDefault() is { } open)
            {
                if (open.Kind == DecisionKind.YesNo)
                {
                    Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, ["yes"])).Accepted);
                    continue;
                }

                var count = Math.Max(open.MinSelections, Math.Min(1, open.MaxSelections));
                var options = open.Options.Where(option => option.Enabled)
                    .OrderBy(option => Kept(fixture, option, keep) ? 1 : 0);
                Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, options.Take(count).Select(option => option.Id).ToList())).Accepted);
                continue;
            }

            if (fixture.State.PriorityPlayer == fixture.State.ActivePlayer)
                return;
            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.PriorityPlayer }).Accepted);
        }

        Assert.Fail("The Queue did not settle.");
    }

    private static bool Kept(VCardEffectFixture fixture, DecisionOption option, string[] keep)
    {
        var id = option.Card ?? (option.Id.StartsWith("card:", StringComparison.Ordinal) && long.TryParse(option.Id[5..], out var value)
            ? new CardInstanceId(value) : (CardInstanceId?)null);
        return id is { } card && fixture.State.Cards.TryGet(card) is not null && keep.Contains(fixture.State.Cards.GetDefinition(card).Id);
    }

    private static void AttachFromHand(VCardEffectFixture fixture, CardInstanceId ally, CardInstance host)
    {
        var offers = fixture.Rules.GetLegalActions(fixture.State, fixture.Me).Select(candidate => candidate.Action).OfType<PlayCardAction>().ToList();
        var offer = offers.FirstOrDefault(play => play.Card == ally && play.Targets.Contains(host.Id)) ?? offers.First(play => play.Card == ally);
        Assert.True(fixture.Engine.Submit(offer).Accepted);
        for (var guard = 0; guard < 10 && fixture.State.PendingDecisions.FirstOrDefault() is { } open; guard++)
        {
            var on = open.Options.FirstOrDefault(option => option.Id == VCardEffectFixture.Option(host)) ?? open.Options[0];
            Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, [on.Id])).Accepted);
        }

        Settle(fixture);
    }

    /// <summary>Puts <paramref name="count"/> copies of a card of the player's library on top of it - fixture setup.</summary>
    private static void OnTop(VCardEffectFixture fixture, PlayerId player, string cardId, int count)
    {
        var library = fixture.State.Zone(Library(player));
        foreach (var id in library.Order.Where(id => fixture.State.Cards.GetDefinition(id).Id == cardId).Take(count).ToList())
        {
            library.Remove(id);
            library.InsertAtTop(id);
        }
    }

    /// <summary>Moves a card of the player's library into the hand without a draw - fixture setup.</summary>
    private static void ToHand(VCardEffectFixture fixture, PlayerId player, string cardId)
    {
        if (fixture.Hand(player).Any(id => fixture.State.Cards.GetDefinition(id).Id == cardId))
            return;
        var id = fixture.Zone(Library(player)).First(candidate => fixture.State.Cards.GetDefinition(candidate).Id == cardId);
        fixture.State.Zone(Library(player)).Remove(id);
        fixture.State.Zone(ZoneId.Of(ZoneKind.Hand, player)).InsertAtTop(id);
        fixture.State.Cards.Get(id).Zone = ZoneId.Of(ZoneKind.Hand, player);
    }

    private static int Mine(VCardEffectFixture fixture) =>
        new[] { Active(fixture.Me) }.Concat(Enumerable.Range(0, VCardRules.BackstageSlots).Select(slot => Back(fixture.Me, slot)))
            .SelectMany(fixture.Zone).Sum(id => fixture.PowerLevel(fixture.Card(id)));

    /// <summary>Moves a player's whole deck to their discard pile - fixture setup for 8.2.10.1.</summary>
    private static void EmptyDeck(VCardEffectFixture fixture, PlayerId player)
    {
        var pile = ZoneId.Of(ZoneKind.Graveyard, player);
        foreach (var id in fixture.Zone(Library(player)))
        {
            fixture.State.Zone(Library(player)).Remove(id);
            fixture.State.Zone(pile).InsertAtTop(id);
            fixture.State.Cards.Get(id).Zone = pile;
        }
    }

    // ------------------------------------------------------------------ gained / lost PL this turn

    [Fact]
    public void LittleCrocDrawsOnlyWhenTheVtGainedPlBeforeItsOwnPlusOne()
    {
        foreach (var before in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([LittleCroc, Juniper], []);
            var croc = fixture.Place(fixture.Me, LittleCroc, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var water = fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
            var juniper = fixture.Place(fixture.Me, Juniper, Back(fixture.Me, 1));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            if (before)
            {
                Assert.True(Lock(fixture, juniper).Accepted); // +1 PL to the adjacent Water VT
                Settle(fixture);
                Assert.Equal(1, fixture.PowerLevel(fixture.Card(water.Id)));
            }

            var hand = fixture.Hand(fixture.Me).Count;
            Assert.True(Lock(fixture, croc).Accepted);
            var asked = fixture.Question(); // two Backstage VTs: which one
            Restore(fixture);
            fixture.Answer(VCardEffectFixture.Option(water));
            Settle(fixture);
            Assert.Equal(before ? 2 : 1, fixture.PowerLevel(fixture.Card(water.Id)));
            Assert.Equal(hand + (before ? 1 : 0), fixture.Hand(fixture.Me).Count);
        }
    }

    [Fact]
    public void LaynaCountsTheOpposingVtsThatLostPlThisTurnOnlyAfterItsOwnersReshuffle()
    {
        foreach (var reshuffled in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Layna, PyroPup], [], catalogue: VCardCatalog.Load());
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var layna = fixture.Place(fixture.Me, Layna, Back(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            var hit = fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 0));
            fixture.ToMain(fixture.Me);
            fixture.ToMain(fixture.Opponent);
            if (reshuffled)
                EmptyDeck(fixture, fixture.Me);
            fixture.ToMain(fixture.Me); // the Draw Phase: 8.2.10.1 or a plain draw
            Assert.True(fixture.Play(fixture.Me, PyroPup).Accepted);
            if (fixture.State.PendingDecisions.FirstOrDefault() is { } asked)
                fixture.Answer(VCardEffectFixture.Option(hit));
            Settle(fixture);
            Assert.Equal(-1, fixture.PowerLevel(fixture.Card(hit.Id)));
            Restore(fixture);
            var before = fixture.PowerLevel(fixture.Card(layna.Id));
            Assert.True(Lock(fixture, layna).Accepted);
            Settle(fixture);
            Assert.Equal(before + (reshuffled ? 1 : 0), fixture.PowerLevel(fixture.Card(layna.Id)));
        }
    }

    // ------------------------------------------------------------------ Havoc windows

    [Fact]
    public void LilyggothsHavocHitsTheOpponentsActiveVtForEveryVtTheyPlayInThatTurnOnly()
    {
        var fixture = new VCardEffectFixture([Lilyggoth], [Monarch, Monarch, Monarch]);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        var theirs = fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, Lilyggoth).Accepted);
        Settle(fixture);
        Assert.Equal(0, fixture.PowerLevel(fixture.Card(theirs.Id)));
        fixture.ToMain(fixture.Opponent); // the Havoc fires: kept for this turn
        Restore(fixture);
        foreach (var _ in new[] { 1, 2 })
        {
            Assert.True(fixture.Play(fixture.Opponent, Monarch).Accepted);
            Settle(fixture);
        }

        Assert.Equal(-2, fixture.PowerLevel(fixture.Card(theirs.Id)));
        fixture.ToMain(fixture.Me);
        fixture.ToMain(fixture.Opponent);
        Assert.True(fixture.Play(fixture.Opponent, Monarch).Accepted); // a later turn: the window is closed
        Settle(fixture);
        Assert.Equal(-2, fixture.PowerLevel(fixture.Card(theirs.Id)));
    }

    [Fact]
    public void AbyssalCosmateFracturesAnOpposingSpotEachTimeTheOpponentLocksInTheHavocTurn()
    {
        foreach (var havoc in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Cosmate, Coqui], [Coqui]);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var mine = fixture.Place(fixture.Me, Coqui, Back(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            var theirs = fixture.Place(fixture.Opponent, Coqui, Back(fixture.Opponent, 0));
            fixture.ToMain(fixture.Me);
            if (havoc)
            {
                Assert.True(fixture.Play(fixture.Me, Cosmate).Accepted);
                Settle(fixture);
            }

            Assert.True(Lock(fixture, mine).Accepted); // my own Lock: never the window
            Settle(fixture);
            fixture.ToMain(fixture.Opponent);
            Restore(fixture);
            Assert.True(Lock(fixture, theirs).Accepted);
            Settle(fixture);
            int Fractures() => new[] { Active(fixture.Opponent) }.Concat(Enumerable.Range(0, VCardRules.BackstageSlots).Select(slot => Back(fixture.Opponent, slot)))
                .Sum(spot => fixture.State.Player(fixture.Opponent).Resources[VCardTokens.SpotKey(VCardTokens.Fracture, spot)]);
            Assert.Equal(havoc ? 1 : 0, Fractures());
            Assert.Equal(0, new[] { Active(fixture.Me) }.Concat(Enumerable.Range(0, VCardRules.BackstageSlots).Select(slot => Back(fixture.Me, slot)))
                .Sum(spot => fixture.State.Player(fixture.Me).Resources[VCardTokens.SpotKey(VCardTokens.Fracture, spot)]));
        }
    }

    // ------------------------------------------------------------------ kept lines

    [Fact]
    public void CimpAsksAtTheEndOfTheTurnWithTwoEmptySpotsThenSwapsAndDraws()
    {
        foreach (var crowded in new[] { false, true })
        {
            var fixture = new VCardEffectFixture([Cimp], []);
            var active = fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var back = fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            Assert.True(fixture.Play(fixture.Me, Cimp).Accepted);
            Settle(fixture);
            Assert.Empty(fixture.State.PendingDecisions); // nothing before the end of the turn
            if (crowded)
            {
                fixture.Place(fixture.Me, Water, Back(fixture.Me, 1)); // judged at the end: one empty spot left
                fixture.Place(fixture.Me, Water, Back(fixture.Me, 2));
            }

            var hand = fixture.Hand(fixture.Me).Count;
            var turn = fixture.State.TurnNumber;
            DecisionRequest? asked = null;
            for (var guard = 0; guard < 40 && asked is null && fixture.State.TurnNumber == turn; guard++)
            {
                asked = fixture.State.PendingDecisions.FirstOrDefault();
                if (asked is null)
                    Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.PriorityPlayer }).Accepted);
            }

            if (crowded)
            {
                Assert.True(asked is null || !asked.Prompt.Contains("swap", StringComparison.Ordinal));
                continue;
            }

            Assert.NotNull(asked);
            Assert.Equal((fixture.Me, DecisionKind.YesNo), (asked!.Player, asked.Kind));
            Restore(fixture);
            fixture.Answer("yes");
            if (fixture.State.PendingDecisions.FirstOrDefault() is { } which)
                fixture.Answer(which.Options.Take(which.MaxSelections).Select(option => option.Id).ToArray());
            Settle(fixture);
            Assert.Equal((Back(fixture.Me, 0), Active(fixture.Me)), (fixture.Card(active.Id).Zone, fixture.Card(back.Id).Zone));
            Assert.Equal(hand + 1, fixture.Hand(fixture.Me).Count);
        }
    }

    [Fact]
    public void DiamondHeistShufflesADiscardedVtBackOnlyAfterAGreedThisTurn()
    {
        foreach (var greed in new[] { 1, 0 })
        {
            var fixture = new VCardEffectFixture([Saruei, DiamondHeist], []);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            var gone = fixture.Place(fixture.Me, Water, ZoneId.Of(ZoneKind.Graveyard, fixture.Me));
            fixture.ToMain(fixture.Me);
            var heist = fixture.InHand(fixture.Me, DiamondHeist);
            Assert.True(fixture.Play(fixture.Me, Saruei).Accepted);
            var paid = fixture.Question();
            fixture.Answer(paid.Options.Where(option => option.Enabled && option.Id != $"card:{heist.Value}").Take(greed).Select(option => option.Id).ToArray());
            VCardQuestions.AnswerAll(fixture.Engine);
            Restore(fixture);
            Assert.True(fixture.Play(fixture.Me, DiamondHeist).Accepted);
            for (var guard = 0; guard < 10 && fixture.State.PendingDecisions.FirstOrDefault() is { } open; guard++)
                fixture.Answer(open.Options.Any(option => option.Id == $"card:{gone.Id.Value}") ? [$"card:{gone.Id.Value}"] : [open.Options.First(option => option.Enabled).Id]);
            Settle(fixture);
            Assert.Equal(greed > 0 ? ZoneKind.Library : ZoneKind.Graveyard, fixture.Card(gone.Id).Zone.Kind);
        }
    }

    [Fact]
    public void ReBlinTriggersEveryJoltOfYoursAtTheEndOfTheTurnOnlyWhenTheInvokeWasPaid()
    {
        foreach (var paid in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([ReBlin, CyYu], []);
            var mascot = fixture.Place(fixture.Me, ReBlin, VCardRules.MascotSpot(fixture.Me));
            var vts = new[] { fixture.Place(fixture.Me, Water, Active(fixture.Me)), fixture.Place(fixture.Me, CyYu, Back(fixture.Me, 0)),
                fixture.Place(fixture.Me, Water, Back(fixture.Me, 1)) };
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            fixture.State.Player(fixture.Me).Resources.Set(VCardTokens.Mana, paid ? 2 : 0);
            Assert.True(Lock(fixture, mascot).Accepted);
            for (var guard = 0; guard < 10 && fixture.State.PendingDecisions.FirstOrDefault() is { } open; guard++)
                fixture.Answer(open.Kind == DecisionKind.YesNo ? "yes" : open.Options.First(option => option.Enabled).Id);
            Settle(fixture);
            int Others() => vts.Where(vt => vt.DefinitionId != CyYu).Sum(vt => fixture.PowerLevel(fixture.Card(vt.Id)));
            Assert.Equal(0, Others()); // nothing before the end of the turn
            Restore(fixture);
            fixture.PassUntil(() => fixture.State.ActivePlayer == fixture.Opponent, "the opponent's turn");
            Assert.Equal(paid, Others() > 0);
            Assert.Equal(0, fixture.PowerLevel(fixture.Card(vts[1].Id))); // CyYu pumps its neighbours, not itself
        }
    }
}
