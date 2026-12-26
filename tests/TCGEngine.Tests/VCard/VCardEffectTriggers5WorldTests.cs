// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Engineer V1 (round r1223), part three: Worlds and the lead's readings of r1223 - a World replaced by a newly played one is
/// discarded by the player who played the new one; playing an Ally and moving or attaching one by an effect are both attaching
/// (8.2.3.3); "Players may use this ability once on their turn" is a Main Phase action on the World - each played in a real
/// <see cref="MatchEngine"/> with a case where it must not happen.
/// </summary>
public sealed class VCardEffectTriggers5WorldTests
{
    // Partners (printed texts in the comments).
    private const string CriticalCondition = "vcard:aw-245"; // Ally: +1 PL. Lock: ...
    private const string Benson = "vcard:rs-145";            // Mascot Snap: Attach one of your discarded Ally's to a Backstage VT you control.
    private const string Rancid = "vcard:rs-143";            // Mascot Snap: Discard the top card of Opp's deck.
    private const string BatsardCat = "vcard:rs-141";        // Grass Mascot Snap: Decay 1 Opp's VT by 1.
    private const string Pestonini = "vcard:rs-128";         // Water Mascot
    private const string ShimmeringDepths = "vcard:aw-213";  // Water World
    private const string CrystalCove = "vcard:aw-214";       // Water World (its own text refused: a World with no effect here)

    // The cards admitted.
    private const string ShitpostersHq = "vcard:dc-251";     // Neutral World: When this World is discarded, both players return their Mascot to their deck.
    private const string Vei = "vcard:dc-233";               // Divine PL8 Snap: If you discarded the Active World this turn, draw 1 card. You may Invoke(1): Your Opp. cannot play a World next turn.
    private const string Ebiko = "vcard:fp-070";             // Fire PL8 Lock: -1 PL to a VT. If you discarded the Active World this turn, -1 PL to a VT. If you discarded a card from your Opp's deck this turn, -1 PL to a VT.
    private const string MorningWood = "vcard:dc-243";       // Grass World: The first time a player attaches an Ally on their turn, they may Crit: Feed a Backstage VT.
    private const string Konbini = "vcard:aw-227";           // Neutral World: Players may use this ability once on their turn. Look at the top card of your deck, you may put it back on the top or bottom of your deck.
    private const string FirePlace = "vcard:fp-234";         // Fire World: Players may use this ability once on their turn. Crit: On success, discard the top card of your Opp's deck. On fail, discard the top card of your deck.
    private const string CountyFair = "vcard:fp-236";        // Electric World: After a player plays a Mascot, their Opp. may search their deck for a PL8 VT. If they do, that player discards 1 card from their hand.

    private const string BatsardCatPlatinum = "vcard:dc-104"; // Mascot Passive: The first time you Crit successfully each turn, +1 PL to a Backstage VT you control.
    private const string CharredDominion = "vcard:dc-244";   // Fire World: The first time an Opp's card is discarded during your turn, +1 PL to a Backstage VT you control.
    private const string CottontailVa = "vcard:rs-076";      // Electric PL8 Passive: +1 PL when this VT moves to a new spot.
    private const string Saeko = "vcard:fp-182";             // Chaos PL8 Passive: After you Lock a card you control, Crit: On success, +1 PL to this VT. On fail, discard 1 card from the top of your deck. (Max: 3 Crits per turn)
    private const string Coqui = "vcard:rs-028";             // Grass PL8 Lock: Decay 1 Opp's VT by 1.
    private const string PirateTrickywi = "vcard:rs-064";    // Fire PL8 Snap: Discard the top 2 cards of your Opp's deck.
    private const string WhiteKnight = "vcard:rs-185";       // Boost: Swap the position of 2 of your VT's.

    private const string Suko = "vcard:aw-121";              // Grass PL8 Bloom: If you attached an Ally to this VT this turn, +1 PL to this VT.
    private const string SukoNine = "vcard:aw-122";          // its PL9

    private const string Water = VCardEffectFixture.WaterFiller;
    private const string Fire = VCardEffectFixture.FireFiller;

    private static ZoneId Active(PlayerId player) => VCardRules.ActiveSpot(player);

    private static ZoneId Back(PlayerId player, int slot) => VCardRules.BackstageSlot(player, slot);

    private static ZoneId Library(PlayerId player) => ZoneId.Of(ZoneKind.Library, player);

    private static ZoneId Graveyard(PlayerId player) => ZoneId.Of(ZoneKind.Graveyard, player);

    private static ActionResult Lock(VCardEffectFixture fixture, CardInstance card) =>
        fixture.Engine.Submit(new ActivateAbilityAction { Card = card.Id, AbilityId = VCardRules.LockAbilityId, Player = card.Controller });

    private static ActivateAbilityAction UseWorld(VCardEffectFixture fixture, PlayerId player) =>
        new() { Card = fixture.Zone(VCardRules.WorldSpot).Single(), AbilityId = VCardRules.WorldAbilityId, Player = player };

    private static int TotalLevel(VCardEffectFixture fixture) => fixture.State.Players.Sum(player =>
        new[] { Active(player.Id) }.Concat(Enumerable.Range(0, 4).Select(slot => Back(player.Id, slot)))
            .SelectMany(spot => fixture.Zone(spot)).Sum(id => fixture.PowerLevel(fixture.Card(id))));

    /// <summary>
    /// Answers the open questions - with <paramref name="answer"/>'s option for a prompt naming its fragment, else the first options -
    /// and passes an open Queue; the prompts that were asked, with the seat asked.
    /// </summary>
    private static List<(PlayerId Seat, string Prompt)> Settle(VCardEffectFixture fixture, (string Fragment, string Option)? answer = null)
    {
        var asked = new List<(PlayerId, string)>();
        for (var guard = 0; guard < 60; guard++)
        {
            if (fixture.State.PendingDecisions.FirstOrDefault() is { } open)
            {
                asked.Add((open.Player, open.Prompt));
                var count = Math.Max(open.MinSelections, Math.Min(1, open.MaxSelections));
                var chosen = answer is { } wanted && open.Prompt.Contains(wanted.Fragment, StringComparison.Ordinal)
                    ? [wanted.Option]
                    : open.Options.Where(option => option.Enabled).Take(count).Select(option => option.Id).ToList();
                Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, chosen)).Accepted);
                continue;
            }

            if (fixture.State.PriorityPlayer == fixture.State.ActivePlayer)
                return asked;
            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.PriorityPlayer }).Accepted);
        }

        Assert.Fail("The Queue did not settle.");
        return asked;
    }

    // ------------------------------------------------------------------ "When this World is discarded"

    [Fact]
    public void ShitpostersHqReturnsBothMascotsWhenAnotherWorldReplacesIt()
    {
        var fixture = new VCardEffectFixture([ShitpostersHq, CrystalCove, Pestonini], [BatsardCat]);
        var hq = fixture.Place(fixture.Me, ShitpostersHq, VCardRules.WorldSpot);
        var mine = fixture.Place(fixture.Me, Pestonini, VCardRules.MascotSpot(fixture.Me));
        var theirs = fixture.Place(fixture.Opponent, BatsardCat, VCardRules.MascotSpot(fixture.Opponent));
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, CrystalCove).Accepted);
        Settle(fixture);
        Assert.Equal(Graveyard(fixture.Me), fixture.Card(hq.Id).Zone);
        Assert.Equal((Library(fixture.Me), Library(fixture.Opponent)), (fixture.Card(mine.Id).Zone, fixture.Card(theirs.Id).Zone));
        Assert.Equal(1, fixture.State.EventLines.Count(line => line.Contains($"Card=C{hq.Id.Value}|", StringComparison.Ordinal)
            && line.Contains("|To=Graveyard", StringComparison.Ordinal)));
    }

    [Fact]
    public void ShitpostersHqDoesNothingWhileItStaysAndAsTheWorldThatIsPlayed()
    {
        var fixture = new VCardEffectFixture([ShitpostersHq, Pestonini], []);
        var mine = fixture.Place(fixture.Me, Pestonini, VCardRules.MascotSpot(fixture.Me));
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, ShitpostersHq).Accepted); // onto an empty World Spot: nothing is discarded
        Settle(fixture);
        Assert.Equal(VCardRules.MascotSpot(fixture.Me), fixture.Card(mine.Id).Zone);
    }

    // ------------------------------------------------------------------ "If you discarded the Active World this turn"

    [Fact]
    public void VeiDrawsOnlyAfterItsControllerReplacedTheActiveWorldAndItsInvokeBarsTheOpponentsWorld()
    {
        foreach (var replaced in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([ShimmeringDepths, CrystalCove, Vei], [ShimmeringDepths]);
            fixture.Place(fixture.Me, ShimmeringDepths, VCardRules.WorldSpot);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            if (replaced)
            {
                Assert.True(fixture.Play(fixture.Me, CrystalCove).Accepted);
                Settle(fixture);
            }

            fixture.State.Player(fixture.Me).Resources.Set(VCardTokens.Mana, 1);
            var hand = fixture.Hand(fixture.Me).Count;
            Assert.True(fixture.Play(fixture.Me, Vei).Accepted);
            Settle(fixture); // "You may Invoke(1)": yes
            Assert.Equal(hand - 1 + (replaced ? 1 : 0), fixture.Hand(fixture.Me).Count);
            Assert.Equal(0, fixture.State.Player(fixture.Me).Resources[VCardTokens.Mana]);

            fixture.ToMain(fixture.Opponent);
            var barred = fixture.Play(fixture.Opponent, ShimmeringDepths);
            Assert.False(barred.Accepted);
            Assert.Equal("An effect stops this player from playing a World this turn.", barred.Error);
        }
    }

    [Fact]
    public void EbikoAddsALineForTheReplacedWorldAndOneForACardDiscardedFromTheOpponentsDeck()
    {
        int Loss(bool world, bool mill)
        {
            var fixture = new VCardEffectFixture(world ? [ShimmeringDepths, Ebiko, CrystalCove, Rancid] : [ShimmeringDepths, Ebiko, Rancid], []);
            fixture.Place(fixture.Me, ShimmeringDepths, VCardRules.WorldSpot);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var ebiko = fixture.Place(fixture.Me, Ebiko, Back(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 0));
            fixture.ToMain(fixture.Me);
            if (world)
            {
                Assert.True(fixture.Play(fixture.Me, CrystalCove).Accepted);
                Settle(fixture);
            }

            if (mill)
            {
                Assert.True(fixture.Play(fixture.Me, Rancid).Accepted); // "Discard the top card of Opp's deck."
                Settle(fixture);
            }

            var before = TotalLevel(fixture);
            Assert.True(Lock(fixture, ebiko).Accepted);
            Settle(fixture);
            return before - TotalLevel(fixture);
        }

        Assert.Equal(1, Loss(world: false, mill: false));
        Assert.Equal(2, Loss(world: true, mill: false));
        Assert.Equal(2, Loss(world: false, mill: true));
        Assert.Equal(3, Loss(world: true, mill: true));
    }

    // ------------------------------------------------------------------ attaching (8.2.3.3)

    [Fact]
    public void MorningWoodAsksTheAttachingPlayerOnTheirFirstAttachOfTheTurnOnBothSeats()
    {
        var fixture = new VCardEffectFixture([MorningWood, CriticalCondition, CriticalCondition], [CriticalCondition]);
        fixture.Place(fixture.Me, MorningWood, VCardRules.WorldSpot);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        var back = fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        var theirBack = fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 0));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Me, CriticalCondition), Player = fixture.Me }).Accepted);
        var asked = Settle(fixture);
        Assert.Contains((fixture.Me, asked.Single(question => question.Prompt.Contains("do you want to Crit", StringComparison.Ordinal)).Prompt), asked);
        Assert.True(fixture.Card(back.Id).CounterTotal(VCardTokens.Food) <= 1); // a success Feeds Me's only Backstage VT
        Assert.Equal(0, fixture.Card(theirBack.Id).CounterTotal(VCardTokens.Food)); // 8.2.6.1: never the opponent's

        Assert.True(fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Me, CriticalCondition), Player = fixture.Me }).Accepted);
        Assert.DoesNotContain(Settle(fixture), question => question.Prompt.Contains("do you want to Crit", StringComparison.Ordinal));

        fixture.ToMain(fixture.Opponent);
        Assert.True(fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Opponent, CriticalCondition), Player = fixture.Opponent }).Accepted);
        asked = Settle(fixture, ("do you want to Crit", "no"));
        Assert.Equal(fixture.Opponent, asked.Single(question => question.Prompt.Contains("do you want to Crit", StringComparison.Ordinal)).Seat);
        Assert.Equal(0, fixture.Card(theirBack.Id).CounterTotal(VCardTokens.Food)); // declined
    }

    [Fact]
    public void MorningWoodAlsoTriggersOnAnAllyAttachedByAnEffect()
    {
        var fixture = new VCardEffectFixture([MorningWood, Benson, CriticalCondition], []);
        fixture.Place(fixture.Me, MorningWood, VCardRules.WorldSpot);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        var back = fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
        var ally = fixture.Place(fixture.Me, CriticalCondition, Graveyard(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, Benson).Accepted); // "Attach one of your discarded Ally's to a Backstage VT you control."
        var asked = Settle(fixture);
        Assert.Equal(back.Id, fixture.Card(ally.Id).AttachedTo);
        Assert.Contains(asked, question => question.Seat == fixture.Me && question.Prompt.Contains("do you want to Crit", StringComparison.Ordinal));
    }

    // ------------------------------------------------------------------ "Players may use this ability once on their turn"

    [Fact]
    public void KonbiniIsOfferedOnceATurnToTheActivePlayerAndSurvivesASnapshot()
    {
        var fixture = new VCardEffectFixture([Konbini], []);
        var konbini = fixture.Place(fixture.Me, Konbini, VCardRules.WorldSpot);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        var offer = Assert.Single(fixture.Rules.GetLegalActions(fixture.State, fixture.Me),
            candidate => candidate.Action is ActivateAbilityAction { AbilityId: VCardRules.WorldAbilityId });
        Assert.Equal("Use Konbini: \"Players may use this ability once on their turn. Look at the top card of your deck, you may put it back "
                     + "on the top or bottom of your deck.\"", offer.Label);
        Assert.DoesNotContain(fixture.Rules.GetLegalActions(fixture.State, fixture.Opponent),
            candidate => candidate.Action is ActivateAbilityAction { AbilityId: VCardRules.WorldAbilityId });

        var top = fixture.Zone(Library(fixture.Me)).Last();
        Assert.True(fixture.Engine.Submit(UseWorld(fixture, fixture.Me)).Accepted);
        var asked = Settle(fixture);
        Assert.Contains(asked, question => question.Seat == fixture.Me);
        Assert.Equal(Library(fixture.Me), fixture.Card(top).Zone);

        var snapshot = MatchSnapshotter.Capture(fixture.Engine);
        Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out var error), error);
        var again = fixture.Engine.Submit(UseWorld(fixture, fixture.Me));
        Assert.False(again.Accepted);
        Assert.Equal("Players may use this ability once on their turn.", again.Error);
        Assert.DoesNotContain(fixture.Rules.GetLegalActions(fixture.State, fixture.Me),
            candidate => candidate.Action is ActivateAbilityAction { AbilityId: VCardRules.WorldAbilityId });

        fixture.ToMain(fixture.Opponent); // each player once on their turn
        Assert.True(fixture.Engine.Submit(UseWorld(fixture, fixture.Opponent)).Accepted);
        Assert.Equal(VCardRules.WorldSpot, fixture.Card(konbini.Id).Zone);
    }

    [Fact]
    public void TheFirePlaceMillsOneOfTheTwoDecksByItsCoin()
    {
        var fixture = new VCardEffectFixture([FirePlace], []);
        fixture.Place(fixture.Me, FirePlace, VCardRules.WorldSpot);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var decks = fixture.Zone(Library(fixture.Me)).Count + fixture.Zone(Library(fixture.Opponent)).Count;
        Assert.True(fixture.Engine.Submit(UseWorld(fixture, fixture.Me)).Accepted);
        Settle(fixture);
        Assert.Equal(decks - 1, fixture.Zone(Library(fixture.Me)).Count + fixture.Zone(Library(fixture.Opponent)).Count);
    }

    [Theory]
    [InlineData(BotDifficulty.Normal)]
    [InlineData(BotDifficulty.Hard)]
    public void TheBotUsesKonbiniButNotTheFirePlace(BotDifficulty difficulty)
    {
        foreach (var (world, used) in new[] { (Konbini, true), (FirePlace, false) })
        {
            var fixture = new VCardEffectFixture([world], []);
            fixture.Place(fixture.Me, world, VCardRules.WorldSpot);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var bot = new VCardBot(difficulty, seed: 5);
            var chosen = new List<GameAction>();
            for (var guard = 0; guard < 40 && fixture.State.ActivePlayer == fixture.Me && fixture.State.Phase == VCardRules.PhaseMain; guard++)
            {
                if (fixture.State.PendingDecisions.FirstOrDefault() is { } open)
                {
                    Assert.True(fixture.Engine.SubmitAnswer(bot.DecideDecision(fixture.Engine.ViewFor(open.Player), open.Id)!).Accepted);
                    continue;
                }

                var action = bot.DecideAction(fixture.Engine.ViewFor(fixture.State.PriorityPlayer))!;
                chosen.Add(action);
                Assert.True(fixture.Engine.Submit(action).Accepted);
            }

            Assert.Equal(used ? 1 : 0, chosen.Count(action => action is ActivateAbilityAction { AbilityId: VCardRules.WorldAbilityId }));
        }
    }

    // ------------------------------------------------------------------ "After a player plays a Mascot" on a World

    [Fact]
    public void CountyFairLetsTheOpponentSearchAndThenThePlayerOfTheMascotDiscards()
    {
        foreach (var search in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([CountyFair, Pestonini, Water, Water], [Fire]);
            fixture.Place(fixture.Me, CountyFair, VCardRules.WorldSpot);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var (mine, theirs) = (fixture.Hand(fixture.Me).Count, fixture.Hand(fixture.Opponent).Count);
            Assert.True(fixture.Play(fixture.Me, Pestonini).Accepted);
            var asked = Settle(fixture, search ? null : ("search", "no"));
            Assert.Equal(fixture.Opponent, asked.First().Seat); // "their Opp." of the player who played the Mascot
            Assert.Equal(theirs + (search ? 1 : 0), fixture.Hand(fixture.Opponent).Count);
            Assert.Equal(mine - 1 - (search ? 1 : 0), fixture.Hand(fixture.Me).Count); // "that player discards 1 card from their hand"
        }
    }

    // ------------------------------------------------------------------ more watched events

    [Fact]
    public void BatsardCatPumpsOnceOnTheFirstSuccessfulCritOfTheTurn()
    {
        var fixture = new VCardEffectFixture([BatsardCatPlatinum, Saeko, Coqui, Coqui, Coqui], []);
        fixture.Place(fixture.Me, BatsardCatPlatinum, VCardRules.MascotSpot(fixture.Me));
        var saeko = fixture.Place(fixture.Me, Saeko, Active(fixture.Me));
        var coquis = Enumerable.Range(0, 3).Select(slot => fixture.Place(fixture.Me, Coqui, Back(fixture.Me, slot))).ToList();
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        foreach (var coqui in coquis)
        {
            Assert.True(Lock(fixture, fixture.Card(coqui.Id)).Accepted); // each Lock: one Saeko Crit
            Settle(fixture);
        }

        var successes = fixture.PowerLevel(fixture.Card(saeko.Id)); // a success pumps Saeko, a fail mills
        Assert.Equal(successes > 0 ? 1 : 0, coquis.Sum(coqui => fixture.PowerLevel(fixture.Card(coqui.Id))));
    }

    [Fact]
    public void CharredDominionPumpsTheActivePlayerOnTheFirstDiscardOfAnOpponentsCardOnBothSeats()
    {
        var fixture = new VCardEffectFixture([CharredDominion, PirateTrickywi, Rancid], [PirateTrickywi]);
        fixture.Place(fixture.Me, CharredDominion, VCardRules.WorldSpot);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        var mine = fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        var theirs = fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 0));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, PirateTrickywi).Accepted); // two of the opponent's cards: the first one counts
        Settle(fixture);
        Assert.Equal((1, 0), (fixture.PowerLevel(fixture.Card(mine.Id)), fixture.PowerLevel(fixture.Card(theirs.Id))));
        Assert.True(fixture.Play(fixture.Me, Rancid).Accepted); // a third one, still the same turn
        Settle(fixture);
        Assert.Equal(1, fixture.PowerLevel(fixture.Card(mine.Id)));

        fixture.ToMain(fixture.Opponent); // now Me's cards are the active player's opponent's
        Assert.True(fixture.Play(fixture.Opponent, PirateTrickywi).Accepted);
        Settle(fixture);
        Assert.Equal((1, 1), (fixture.PowerLevel(fixture.Card(mine.Id)), fixture.PowerLevel(fixture.Card(theirs.Id))));
    }

    [Fact]
    public void CottontailGainsWhenItMovesAndTheVtItSwapsWithDoesNot()
    {
        var fixture = new VCardEffectFixture([CottontailVa, WhiteKnight, WhiteKnight], []);
        var active = fixture.Place(fixture.Me, Water, Active(fixture.Me));
        var cottontail = fixture.Place(fixture.Me, CottontailVa, Back(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        Assert.Equal(0, fixture.PowerLevel(fixture.Card(cottontail.Id))); // placing it on the board is no move
        foreach (var expected in new[] { 1, 2 })
        {
            Assert.True(fixture.Play(fixture.Me, WhiteKnight).Accepted); // "Swap the position of 2 of your VT's."
            Settle(fixture);
            Assert.Equal(expected, fixture.PowerLevel(fixture.Card(cottontail.Id)));
        }

        Assert.Equal((Back(fixture.Me, 0), 0), (fixture.Card(cottontail.Id).Zone, fixture.PowerLevel(fixture.Card(active.Id))));
    }

    [Fact]
    public void SukosBloomPumpsOnlyAfterAnAllyWasAttachedToItThisTurn()
    {
        foreach (var attached in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Suko, SukoNine, CriticalCondition], []);
            fixture.Place(fixture.Me, Suko, Active(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            if (attached)
            {
                Assert.True(fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Me, CriticalCondition), Player = fixture.Me }).Accepted);
                Settle(fixture);
            }

            var nine = fixture.InHand(fixture.Me, SukoNine);
            Assert.True(fixture.Play(fixture.Me, SukoNine).Accepted); // the evolution keeps the Ally (4.1.1.3): still "this VT"
            Settle(fixture);
            Assert.Equal(attached ? 1 : 0, fixture.PowerLevel(fixture.Card(nine)));
        }
    }
}
