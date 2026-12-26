// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Engineer V1 (round r1223), part two: the watched events beyond Unlock and the end of a turn - a Lock by the turn action, an
/// evolution (any player's, an adjacent VT's), a Decay on an opponent's VT, a Bolster that blocks, a Snap that triggered - each
/// fired in a real <see cref="MatchEngine"/> with a case where it must not fire; the cards whose turn-ledger reads had no test of
/// their own; and the guard that every event the reader reads is one the rules raise.
/// </summary>
public sealed class VCardEffectTriggers5EventTests
{
    // Partners (printed texts in the comments).
    private const string DoubleDown = "vcard:rs-188";        // Boost: +1 PL to 2 of your VT's.
    private const string MidnightSnack = "vcard:fp-247";     // Reinforcement: When your Opp. plays a Boost, search your deck for an Ally.
    private const string CriticalCondition = "vcard:aw-245"; // Ally: +1 PL. Lock: If you have less Points than your Opp., +1 PL to a Backstage VT.
    private const string BatsardCat = "vcard:rs-141";        // Mascot Snap: Decay 1 Opp's VT by 1.
    private const string Coqui = "vcard:rs-028";             // Grass PL8 Snap: Decay 1 Opp's VT by 1.
    private const string Jared = "vcard:dc-140";             // Mascot Lock: +1 PL to a Backstage VT you control for each Boost you have played this turn.
    private const string CyFy = "vcard:dc-181";              // Divine PL8 Lock: Unity(2): ...
    private const string CyYu = "vcard:aw-005";              // Water PL8 Lock: If this VT has at least 13 PL, you may Undertow 1. Crit: Undertow 1.
    private const string Monarch = "vcard:rs-001";           // Water PL8
    private const string MonarchNine = "vcard:rs-002";       // its PL9
    private const string ButchersBlade = "vcard:rs-186";     // Reinforcement: After your Opp. Locks a VT or Ally, -2 PL to that VT.

    // The cards admitted.
    private const string Aicandii = "vcard:aw-173";          // Platinum PL8 Passive: When your Bolster blocks an effect, you may draw 1 card.
    private const string StrombolianCradle = "vcard:aw-220"; // Fire World: After a player evolves a VT, their Opp. discards 1 card from the top of their deck.
    private const string NeonClawcade = "vcard:dc-242";      // Electric World: Cards with Snap now have an additional effect: Jolt: -1 PL to an Opp's VT.
    private const string Berry = "vcard:fp-006";             // Water PL8 Passive: Coastline: When your Opp. Locks a VT or Mascot, +1 PL to an adjacent VT.
    private const string ChickenMono = "vcard:fp-057";       // Mascot Passive: After you Decay an Opp's VT, Crit: On success, +1 PL to a Backstage VT you control. On fail, -1 PL to a VT you control.
    private const string Saeko = "vcard:fp-182";             // Chaos PL8 Passive: After you Lock a card you control, Crit: ... (Max: 3 Crits per turn)
    private const string Nephasis = "vcard:fp-222";          // Divine PL8 Passive: After an adjacent VT evolves, +1 PL to PL9 VT's you control.
    private const string CyberCity = "vcard:fp-235";         // Electric World: The first time a player Locks a VT they control each turn, +1 PL to VT's that player controls that are Unlocked.
    private const string Goonie = "vcard:dc-216";            // Mascot Echo: If you played a Reinforcement last turn, search your discard pile for an Ally.
    private const string Fream = "vcard:fp-050";             // Grass PL8 Lock: If this is your Active VT, Invoke(2): +1 PL to all VT's you control with an attached Ally for each Reinforcement you played during your Opp's last turn.
    private const string BaobbleBuddy = "vcard:fp-193";      // Mascot Echo: If your Opp. triggered an Invoke on their last turn, Generate(1). If you played a Reinforcement on your Opp's last turn, Generate(1).
    private const string LordAethelstan = "vcard:fp-174";
    private const string HeavenlyFather = "vcard:rs-109";    // Platinum PL8 Lock: Bolster a VT you control.
    private const string MonarchTen = "vcard:rs-003";        // Water PL10
    private const string WaifuGardens = "vcard:fp-232";      // Grass World: The first time a player Buffs a VT they control on their turn, they draw 1 card.
    private const string Camila = "vcard:dc-105";            // Chaos PL8 Lock: If a VT evolved in your Active spot this turn, Fracture any VT spot. If a VT evolved to a PL10 VT on your Backstage this turn, Crit: Fracture any VT spot.
    private const string JadeReflection = "vcard:dc-241";    // Water World: Low Tide: Players may only Lock 1 card on their turn. High Tide: Players may only evolve 1 VT on their turn.    // Chaos PL8 Passive: After you play a Boost, you may Crit: On success, +1 PL to this VT. On fail, discard the top card of your Opp's deck.

    private const string Water = VCardEffectFixture.WaterFiller;
    private const string Fire = VCardEffectFixture.FireFiller;

    private static ZoneId Active(PlayerId player) => VCardRules.ActiveSpot(player);

    private static ZoneId Back(PlayerId player, int slot) => VCardRules.BackstageSlot(player, slot);

    private static ActionResult Lock(VCardEffectFixture fixture, CardInstance card) =>
        fixture.Engine.Submit(new ActivateAbilityAction { Card = card.Id, AbilityId = VCardRules.LockAbilityId, Player = card.Controller });

    private static int DeckCount(VCardEffectFixture fixture, PlayerId player) => fixture.Zone(ZoneId.Of(ZoneKind.Library, player)).Count;

    private static int Mana(VCardEffectFixture fixture, PlayerId player) => fixture.State.Player(player).Resources[VCardTokens.Mana];

    /// <summary>Answers every open question with its first options and passes an open Queue; the seats that were asked.</summary>
    private static List<PlayerId> Settle(VCardEffectFixture fixture, Action<VCardEffectFixture>? atPriority = null)
    {
        var asked = new List<PlayerId>();
        for (var guard = 0; guard < 60; guard++)
        {
            if (fixture.State.PendingDecisions.FirstOrDefault() is { } open)
            {
                asked.Add(open.Player);
                var count = Math.Max(open.MinSelections, Math.Min(1, open.MaxSelections));
                Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, open.Options.Where(option => option.Enabled).Take(count)
                    .Select(option => option.Id).ToList())).Accepted);
                continue;
            }

            if (fixture.State.PriorityPlayer == fixture.State.ActivePlayer)
                return asked;
            atPriority?.Invoke(fixture);
            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.PriorityPlayer }).Accepted);
        }

        Assert.Fail("The Queue did not settle.");
        return asked;
    }

    [Fact]
    public void EveryEventTheReaderReadsForASupportedCardIsOneTheRulesRaise()
    {
        var rules = new VCardRules(VCardEffectFixture.Catalogue);
        var read = VCardEffectFixture.Catalogue.Cards.Select(card => rules.ReadingOf(card.Id)).Where(reading => reading.Supported)
            .SelectMany(reading => reading.Program!.Abilities).Where(ability => ability.Trigger == VCardTrigger.Watch)
            .Select(ability => Assert.IsType<VCardWatch>(ability.Watch).Event).ToHashSet(StringComparer.Ordinal);
        Assert.NotEmpty(read);
        Assert.Empty(read.Except(VCardWatchEvents.Raised));
    }

    [Fact]
    public void AicandiiMayDrawWhenItsBolsterBlocksAnOpponentsEffect()
    {
        foreach (var bolstered in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Aicandii], [BatsardCat]);
            var aicandii = fixture.Place(fixture.Me, Aicandii, Active(fixture.Me));
            if (bolstered)
                aicandii.Counters.Add(new Counter(VCardTokens.Bolster, 1));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Opponent);
            var hand = fixture.Hand(fixture.Me).Count;
            Assert.True(fixture.Play(fixture.Opponent, BatsardCat).Accepted); // "Decay 1 Opp's VT by 1": Aicandii is the only one
            var asked = Settle(fixture);
            Assert.Equal(bolstered, asked.Contains(fixture.Me));
            Assert.Equal(hand + (bolstered ? 1 : 0), fixture.Hand(fixture.Me).Count);
            Assert.Equal(bolstered ? 0 : 1, fixture.Card(aicandii.Id).CounterTotal(VCardTokens.Decay));
        }
    }

    [Fact]
    public void StrombolianCradleMillsTheOpponentOfWhoeverEvolvesButNotOnAPlainPlay()
    {
        var fixture = new VCardEffectFixture([StrombolianCradle, Monarch, MonarchNine, Water], [Monarch, MonarchNine]);
        fixture.Place(fixture.Me, StrombolianCradle, VCardRules.WorldSpot);
        fixture.Place(fixture.Me, Monarch, Active(fixture.Me));
        fixture.Place(fixture.Opponent, Monarch, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        var (mine, theirs) = (DeckCount(fixture, fixture.Me), DeckCount(fixture, fixture.Opponent));
        Assert.True(fixture.Play(fixture.Me, Water).Accepted); // a PL8 to the Backstage: no evolution
        Settle(fixture);
        Assert.Equal((mine, theirs), (DeckCount(fixture, fixture.Me), DeckCount(fixture, fixture.Opponent)));

        Assert.True(fixture.Play(fixture.Me, MonarchNine).Accepted);
        Settle(fixture);
        Assert.Equal(theirs - 1, DeckCount(fixture, fixture.Opponent)); // Me's own deck pays only the evolution's draw (4.1.1.5b)

        // The opponent evolves on their turn: "their Opp." is Me (8.3.3.3 does not turn "a player" into the active one's opponent).
        fixture.ToMain(fixture.Opponent);
        mine = DeckCount(fixture, fixture.Me);
        Assert.True(fixture.Play(fixture.Opponent, MonarchNine).Accepted);
        Settle(fixture);
        Assert.Equal(mine - 1, DeckCount(fixture, fixture.Me));
    }

    [Fact]
    public void NeonClawcadeGivesASnapItsJoltOnlyWhenItIsTheFirstCardOfTheTurn()
    {
        foreach (var first in new[] { true, false })
        {
            var fixture = new VCardEffectFixture(first ? [NeonClawcade, BatsardCat] : [NeonClawcade, DoubleDown, BatsardCat], []);
            fixture.Place(fixture.Me, NeonClawcade, VCardRules.WorldSpot);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
            var theirs = fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            if (!first)
            {
                Assert.True(fixture.Play(fixture.Me, DoubleDown).Accepted);
                Settle(fixture);
            }

            Assert.True(fixture.Play(fixture.Me, BatsardCat).Accepted);
            Settle(fixture);
            Assert.Equal(first ? -1 : 0, fixture.PowerLevel(fixture.Card(theirs.Id)));
            Assert.Equal(1, fixture.Card(theirs.Id).CounterTotal(VCardTokens.Decay)); // its own Snap either way
        }
    }

    [Fact]
    public void BerryPumpsAnAdjacentVtWhenTheOpponentLocksButNotWhenItsControllerLocks()
    {
        var fixture = new VCardEffectFixture([Berry, Jared], [CyFy]);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        fixture.Place(fixture.Me, Berry, Back(fixture.Me, 0)); // Coastline: on the Backstage
        var next = fixture.Place(fixture.Me, Water, Back(fixture.Me, 1));
        var jared = fixture.Place(fixture.Me, Jared, VCardRules.MascotSpot(fixture.Me));
        var theirs = fixture.Place(fixture.Opponent, CyFy, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(Lock(fixture, jared).Accepted); // Me's own Mascot: "your Opp. Locks" does not hold
        Settle(fixture);
        Assert.Equal(0, fixture.PowerLevel(fixture.Card(next.Id)));

        fixture.ToMain(fixture.Opponent);
        Assert.True(Lock(fixture, fixture.Card(theirs.Id)).Accepted);
        Settle(fixture);
        Assert.Equal(1, fixture.PowerLevel(fixture.Card(next.Id)));
    }

    [Fact]
    public void ChickenMonoCritsAfterItsControllerDecaysAnOpponentsVtButNotWhenTheOpponentDecays()
    {
        var fixture = new VCardEffectFixture([ChickenMono, Coqui], [BatsardCat]);
        fixture.Place(fixture.Me, ChickenMono, VCardRules.MascotSpot(fixture.Me));
        var coqui = fixture.Place(fixture.Me, Coqui, Back(fixture.Me, 0)); // Lock: "Decay 1 Opp's VT by 1."
        var mine = new[] { fixture.Place(fixture.Me, Water, Active(fixture.Me)), coqui };
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        int Total() => mine.Sum(vt => fixture.PowerLevel(fixture.Card(vt.Id)));

        // The opponent's Decay on Me's VT: "After you Decay an Opp's VT" does not hold for Me.
        fixture.ToMain(fixture.Opponent);
        Assert.True(fixture.Play(fixture.Opponent, BatsardCat).Accepted);
        Settle(fixture);
        Assert.Equal(0, Total());

        // Me's Coqui Decays the opponent's VT: one coin, +1 PL on a success, -1 PL on a fail.
        fixture.ToMain(fixture.Me);
        Assert.True(Lock(fixture, coqui).Accepted);
        Settle(fixture);
        Assert.Equal(1, Math.Abs(Total()));
    }

    [Fact]
    public void SaekoCritsAfterEachLockOfItsControllerAtMostThreeTimesATurn()
    {
        var fixture = new VCardEffectFixture([Saeko, Jared, CyFy, CyFy, CyYu], []);
        var saeko = fixture.Place(fixture.Me, Saeko, Active(fixture.Me));
        var locks = new[]
        {
            fixture.Place(fixture.Me, Jared, VCardRules.MascotSpot(fixture.Me)), fixture.Place(fixture.Me, CyFy, Back(fixture.Me, 0)),
            fixture.Place(fixture.Me, CyFy, Back(fixture.Me, 1)), fixture.Place(fixture.Me, CyYu, Back(fixture.Me, 2)),
        };
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var deck = DeckCount(fixture, fixture.Me);
        foreach (var card in locks)
        {
            Assert.True(Lock(fixture, fixture.Card(card.Id)).Accepted);
            Settle(fixture);
        }

        // Each Crit either pumps Saeko or discards the top card of Me's deck: four Locks, three Crits.
        Assert.Equal(3, fixture.PowerLevel(fixture.Card(saeko.Id)) + deck - DeckCount(fixture, fixture.Me));
    }

    [Fact]
    public void NephasisPumpsPl9sOnlyAfterAnAdjacentVtEvolves()
    {
        foreach (var adjacent in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Nephasis, Monarch, MonarchNine], []);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            fixture.Place(fixture.Me, Nephasis, Back(fixture.Me, 0));
            fixture.Place(fixture.Me, Monarch, Back(fixture.Me, adjacent ? 1 : 2));
            fixture.ToMain(fixture.Me);
            var nine = fixture.InHand(fixture.Me, MonarchNine);
            Assert.True(fixture.Play(fixture.Me, MonarchNine).Accepted);
            Settle(fixture);
            Assert.Equal(adjacent ? 1 : 0, fixture.PowerLevel(fixture.Card(nine)));
        }
    }

    [Fact]
    public void CyberCityPumpsTheLockingPlayersUnlockedVtsOnTheirFirstVtLockOfTheTurnOnBothSeats()
    {
        // "Unlocked" is the state of a card with Lock (4.4.2.5): the VTs here all have Lock.
        var fixture = new VCardEffectFixture([CyberCity, Jared, CyFy, CyFy, CyFy], [CyFy, CyFy]);
        fixture.Place(fixture.Me, CyberCity, VCardRules.WorldSpot);
        var jared = fixture.Place(fixture.Me, Jared, VCardRules.MascotSpot(fixture.Me));
        var active = fixture.Place(fixture.Me, CyFy, Active(fixture.Me));
        var locked = fixture.Place(fixture.Me, CyFy, Back(fixture.Me, 0));
        var water = fixture.Place(fixture.Me, CyFy, Back(fixture.Me, 1));
        var theirs = fixture.Place(fixture.Opponent, CyFy, Active(fixture.Opponent));
        var theirBack = fixture.Place(fixture.Opponent, CyFy, Back(fixture.Opponent, 0));
        fixture.ToMain(fixture.Me);

        Assert.True(Lock(fixture, jared).Accepted); // a Mascot: not "a VT"
        Settle(fixture);
        Assert.Equal(0, fixture.PowerLevel(fixture.Card(water.Id)));
        Assert.True(Lock(fixture, fixture.Card(locked.Id)).Accepted); // the first VT: the Unlocked ones, not the Locked one
        Settle(fixture);
        Assert.Equal((1, 1, 0), (fixture.PowerLevel(fixture.Card(active.Id)), fixture.PowerLevel(fixture.Card(water.Id)),
            fixture.PowerLevel(fixture.Card(locked.Id))));
        Assert.True(Lock(fixture, fixture.Card(active.Id)).Accepted); // the second VT this turn
        Settle(fixture);
        Assert.Equal(1, fixture.PowerLevel(fixture.Card(water.Id)));
        Assert.Equal(0, fixture.PowerLevel(fixture.Card(theirBack.Id)));

        fixture.ToMain(fixture.Opponent);
        Assert.True(Lock(fixture, fixture.Card(theirs.Id)).Accepted); // "that player" is the opponent now
        Settle(fixture);
        Assert.Equal(1, fixture.PowerLevel(fixture.Card(theirBack.Id)));
        Assert.Equal(1, fixture.PowerLevel(fixture.Card(water.Id)));
    }

    [Fact]
    public void ButchersBladeIsNotTriggeredWhenItsHoldersCardIsUndertowed()
    {
        // Clarification: "cannot be triggered when a VT or Ally is Undertowed." Me's CyYu (13 PL) Locks - a Lock the Blade may
        // answer, declined here - and its Lock effect Undertows the opponent's CyFy: no second chance for the Blade.
        var fixture = new VCardEffectFixture([CyYu], [CyFy, ButchersBlade]);
        var cyyu = fixture.Place(fixture.Me, CyYu, Active(fixture.Me));
        cyyu.Counters.Add(new Counter(VCardTokens.PowerLevel, 5));
        var theirs = fixture.Place(fixture.Opponent, CyFy, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(Lock(fixture, cyyu).Accepted);
        Assert.Equal(fixture.Opponent, fixture.State.PriorityPlayer);
        Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.Opponent }).Accepted);
        var offered = 0;
        Settle(fixture, at => offered += at.Rules.GetLegalActions(at.State, at.Opponent).Count(offer => offer.Label == "Play Butcher's Blade"));
        Assert.True(fixture.Card(theirs.Id).IsTapped); // Undertowed
        Assert.Equal(0, offered);
        Assert.Equal(0, fixture.PowerLevel(fixture.Card(cyyu.Id)) - 5);
        Assert.Contains(fixture.InHand(fixture.Opponent, ButchersBlade), fixture.Hand(fixture.Opponent));
    }

    [Fact]
    public void WaifuGardensDrawsOnTheFirstBuffAPlayerAppliesOnTheirTurnOnBothSeats()
    {
        var fixture = new VCardEffectFixture([WaifuGardens, HeavenlyFather, HeavenlyFather], [HeavenlyFather]);
        fixture.Place(fixture.Me, WaifuGardens, VCardRules.WorldSpot);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        var first = fixture.Place(fixture.Me, HeavenlyFather, Back(fixture.Me, 0));
        var second = fixture.Place(fixture.Me, HeavenlyFather, Back(fixture.Me, 1));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        var theirs = fixture.Place(fixture.Opponent, HeavenlyFather, Back(fixture.Opponent, 0));
        fixture.ToMain(fixture.Me);

        var hand = fixture.Hand(fixture.Me).Count;
        Assert.True(Lock(fixture, first).Accepted); // "Bolster a VT you control"
        Settle(fixture);
        Assert.Equal(hand + 1, fixture.Hand(fixture.Me).Count);
        Assert.True(Lock(fixture, second).Accepted); // the second Buff this turn draws nothing
        Settle(fixture);
        Assert.Equal(hand + 1, fixture.Hand(fixture.Me).Count);

        fixture.ToMain(fixture.Opponent);
        var (mine, opponents) = (fixture.Hand(fixture.Me).Count, fixture.Hand(fixture.Opponent).Count);
        Assert.True(Lock(fixture, fixture.Card(theirs.Id)).Accepted); // "they draw": the Buffing player
        Settle(fixture);
        Assert.Equal((mine, opponents + 1), (fixture.Hand(fixture.Me).Count, fixture.Hand(fixture.Opponent).Count));
    }

    [Fact]
    public void CamilaFracturesOnlyAfterAVtEvolvedInItsControllersActiveSpotThisTurn()
    {
        foreach (var evolved in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Camila, Monarch, MonarchNine], []);
            fixture.Place(fixture.Me, Monarch, Active(fixture.Me));
            var camila = fixture.Place(fixture.Me, Camila, Back(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            if (evolved)
            {
                Assert.True(fixture.Play(fixture.Me, MonarchNine).Accepted);
                Settle(fixture);
            }

            Assert.True(Lock(fixture, camila).Accepted);
            Settle(fixture);
            var fractures = fixture.State.Players.Sum(player => new[] { Active(player.Id) }.Concat(Enumerable.Range(0, 4).Select(slot => Back(player.Id, slot)))
                .Sum(spot => player.Resources[VCardTokens.SpotKey(VCardTokens.Fracture, spot)]));
            Assert.Equal(evolved ? 1 : 0, fractures); // no PL10 evolved on the Backstage: the Crit sentence does not trigger
        }
    }

    [Fact]
    public void JadeReflectionCapsLocksAtLowTideAndEvolutionsAtHighTide()
    {
        var fixture = new VCardEffectFixture([JadeReflection, Jared, CyFy, Monarch, Monarch, MonarchNine, MonarchNine, MonarchTen, MonarchTen], []);
        fixture.Place(fixture.Me, JadeReflection, VCardRules.WorldSpot);
        var jared = fixture.Place(fixture.Me, Jared, VCardRules.MascotSpot(fixture.Me));
        var cyfy = fixture.Place(fixture.Me, CyFy, Back(fixture.Me, 2));
        fixture.Place(fixture.Me, Monarch, Active(fixture.Me));
        fixture.Place(fixture.Me, Monarch, Back(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        // Low Tide (the first three turns of the round): one Lock, any number of evolutions.
        Assert.True(Lock(fixture, jared).Accepted);
        Settle(fixture);
        Assert.False(Lock(fixture, cyfy).Accepted);
        Assert.DoesNotContain(fixture.Rules.GetLegalActions(fixture.State, fixture.Me), offer => offer.Action is ActivateAbilityAction locking && locking.Card == cyfy.Id);
        foreach (var _ in new[] { 1, 2 })
        {
            Assert.True(fixture.Play(fixture.Me, MonarchNine).Accepted);
            Settle(fixture);
        }

        // High Tide (turns 4 to 6): one evolution.
        for (var turn = 0; turn < 3; turn++)
        {
            fixture.ToMain(fixture.Opponent);
            fixture.ToMain(fixture.Me);
        }

        Assert.True(fixture.Play(fixture.Me, MonarchTen).Accepted);
        Settle(fixture);
        var refused = fixture.Play(fixture.Me, MonarchTen);
        Assert.False(refused.Accepted);
        Assert.Equal("The Active World lets each player evolve only 1 VT on their turn.", refused.Error);
    }

    // ------------------------------------------------------------------ the turn ledger on cards without a test of their own

    /// <summary>The opponent's turn: a Boost, answered by Me's Midnight Snack (a Reinforcement on the opponent's turn) or not.</summary>
    private static void OpponentsBoost(VCardEffectFixture fixture, bool respond)
    {
        fixture.ToMain(fixture.Opponent);
        Assert.True(fixture.Play(fixture.Opponent, DoubleDown).Accepted);
        if (respond)
        {
            Assert.Equal(fixture.Me, fixture.State.PriorityPlayer);
            Assert.True(fixture.Play(fixture.Me, MidnightSnack).Accepted);
        }

        Settle(fixture);
    }

    [Fact]
    public void GoonieTakesAnAllyFromTheDiscardPileOnlyAfterAReinforcementLastTurn()
    {
        foreach (var respond in new[] { true, false })
        {
            var fixture = new VCardEffectFixture(respond ? [MidnightSnack, Goonie, CriticalCondition] : [Goonie, CriticalCondition], [DoubleDown]);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var ally = fixture.Place(fixture.Me, CriticalCondition, ZoneId.Of(ZoneKind.Graveyard, fixture.Me));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 0));
            OpponentsBoost(fixture, respond);

            fixture.ToMain(fixture.Me);
            Assert.True(fixture.Play(fixture.Me, Goonie).Accepted);
            Settle(fixture);
            Assert.Equal(respond ? ZoneKind.Hand : ZoneKind.Graveyard, fixture.Card(ally.Id).Zone.Kind);
        }
    }

    [Fact]
    public void FreamPumpsItsAllyCarriersPerReinforcementOnTheOpponentsLastTurn()
    {
        foreach (var respond in new[] { true, false })
        {
            var fixture = new VCardEffectFixture(respond ? [Fream, CriticalCondition, MidnightSnack] : [Fream, CriticalCondition], [DoubleDown]);
            var fream = fixture.Place(fixture.Me, Fream, Active(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 0));
            fixture.ToMain(fixture.Me);
            Assert.True(fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Me, CriticalCondition), Player = fixture.Me }).Accepted);
            Settle(fixture);
            OpponentsBoost(fixture, respond);

            fixture.ToMain(fixture.Me);
            var before = fixture.PowerLevel(fixture.Card(fream.Id));
            fixture.State.Player(fixture.Me).Resources.Set(VCardTokens.Mana, 2); // Invoke(2) spends 2 Mana (8.1)
            Assert.True(Lock(fixture, fixture.Card(fream.Id)).Accepted);
            Settle(fixture);
            Assert.Equal(respond ? 1 : 0, fixture.PowerLevel(fixture.Card(fream.Id)) - before);
        }
    }

    [Fact]
    public void BaobbleBuddysSecondSentenceRunsThoughItsFirstConditionFails()
    {
        foreach (var respond in new[] { true, false })
        {
            var fixture = new VCardEffectFixture(respond ? [MidnightSnack, BaobbleBuddy] : [BaobbleBuddy], [DoubleDown]);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 0));
            OpponentsBoost(fixture, respond);

            // The opponent triggered no Invoke: only "If you played a Reinforcement on your Opp's last turn, Generate(1)."
            fixture.ToMain(fixture.Me);
            Assert.True(fixture.Play(fixture.Me, BaobbleBuddy).Accepted);
            Settle(fixture);
            Assert.Equal(respond ? 1 : 0, Mana(fixture, fixture.Me));
        }
    }

    // ------------------------------------------------------------------ the bot and the optional Crit

    [Fact]
    public void TheBotAcceptsAnOptionalCritWhoseSuccessHelpsAndWhoseFailureCostsItNothing()
    {
        // Lord Aethelstan: "On success, +1 PL to this VT. On fail, discard the top card of your Opp's deck."
        var fixture = new VCardEffectFixture([LordAethelstan, DoubleDown], []);
        fixture.Place(fixture.Me, LordAethelstan, Active(fixture.Me));
        fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, DoubleDown).Accepted);
        DecisionRequest? crit = null;
        for (var guard = 0; guard < 20 && crit is null; guard++)
        {
            var open = Assert.Single(fixture.State.PendingDecisions);
            if (open.Prompt.Contains("do you want to Crit", StringComparison.Ordinal))
                crit = open;
            else
                Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, open.Options.Take(Math.Max(1, open.MinSelections)).Select(option => option.Id).ToList())).Accepted);
        }

        Assert.NotNull(crit);
        foreach (var difficulty in new[] { BotDifficulty.Normal, BotDifficulty.Hard })
        {
            var answer = new VCardBot(difficulty, seed: 3).DecideDecision(fixture.Engine.ViewFor(fixture.Me), crit!.Id);
            Assert.Equal(["yes"], Assert.IsAssignableFrom<DecisionAnswer>(answer).SelectedOptionIds);
        }
    }
}
