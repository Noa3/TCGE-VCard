// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Engineer V1, round 3: lines kept for later in the same turn or until after combat (one mechanism, <see cref="VCardGateKind.Later"/>),
/// standing rules for both players, and further watched events and turn facts - each played in a real <see cref="MatchEngine"/> with
/// a case where it must not happen.
/// </summary>
public sealed class VCardEffectTriggers5Round3Tests
{
    // Partners (printed texts in the comments).
    private const string DoubleDown = "vcard:rs-188";        // Boost: +1 PL to 2 of your VT's.
    private const string MidnightSnack = "vcard:fp-247";     // Reinforcement: When your Opp. plays a Boost, search your deck for an Ally.
    private const string ShimmeringDepths = "vcard:aw-213";  // Water World
    private const string CrystalCove = "vcard:aw-214";       // Water World
    private const string CosplayCloset = "vcard:fp-243";     // Neutral World: After a VT Unlocks, -2 PL to that VT.
    private const string CriticalCondition = "vcard:aw-245"; // Ally: +1 PL. Lock: ...
    private const string Coqui = "vcard:rs-028";             // Grass PL8 Lock: Decay 1 Opp's VT by 1.
    private const string CyFy = "vcard:dc-181";              // Divine PL8 Lock
    private const string HeavenlyFather = "vcard:rs-109";    // Platinum PL8 Lock: Bolster a VT you control.
    private const string Fream = "vcard:rs-106";             // Platinum PL8 Lock: Spend 1 Coin to swap the position of 2 of your VT's.
    private const string Laimu = "vcard:fp-082";
    private const string TitForTat = "vcard:aw-242";         // Support: Discard an Ally attached to a VT you control. Your Opp. discards an Ally they have attached to one of their VT's.             // Fire PL8: ... Erupt: Discard 1 card from your hand.

    // The cards admitted.
    private const string StackedFormation = "vcard:fp-250";  // Boost: If this is the first Support ..., Crit(2): ... If this is the second Support you played this turn, draw 2 cards at the end of this turn.
    private const string SquChan = "vcard:fp-186";           // Chaos PL8 Lock: Discard the top 2 cards of your deck. Invoke(2): +1 PL to this VT when a World is played until after combat.
    private const string CottontailChaos = "vcard:dc-117";   // Chaos PL8 Lock: If you have less than 8 cards in your hand, you may Invoke(2): -2 PL to your Opp's Active VT when your Opp. plays a Reinforcement until after combat.
    private const string ShiaBun = "vcard:dc-225";           // Divine PL8: If your Active VT and the Active World are the same element, +1 PL to this VT when you trigger an Invoke.
    private const string AtlasPup = "vcard:fp-125";          // Mascot Lock: This Mascot may only be Locked once each turn. +1 PL to a VT you control. This Mascot Unlocks when you spend Coins.
    private const string BabyMoth = "vcard:fp-073";          // Mascot Lock: ... The first time you trigger an Erupt each turn, you may Unlock this Mascot.
    private const string ThePass = "vcard:dc-254";           // Ally: Passive: After combat, you may discard this Ally. When this Ally is discarded from your board, +1 PL to the VT this Ally was attached to.
    private const string SykkCat = "vcard:dc-040";           // Mascot: Decay 1 of your Opp's VT's by 1. If that VT was already Decayed, draw 1 card.
    private const string GuildedParadox = "vcard:dc-247";    // Divine World: Players may not Lock cards they control the turn they are played.
    private const string Sykkuno = "vcard:fp-022";           // Water PL8: VT's that are Submerged cannot have Buffs applied to them.

    private const string ChaosWorld = "vcard:fp-240";        // Chaos World: Reinforcements do not count towards the Support Limit during a player's turn.
    private const string Reaper = "vcard:rs-190";            // Reinforcement: When your Opp. plays a Support, cancel its effect then discard it.

    private const string TimeShift = "vcard:fp-261";         // Support: If you have not played a Mascot this turn, return your Mascot to your hand. That Mascot cannot be played this turn.
    private const string OutToPasture = "vcard:aw-240";      // Support: Discard a VT on your Backstage and all Allies attached to it. You cannot play a VT in that spot this turn.
    private const string Foxcalibur = "vcard:dc-220";        // Divine Mascot Snap: Target an empty spot on your Opp's Backstage. Your Opp. cannot play VT's on that spot until they play a World or until after combat.
    private const string RageQuit = "vcard:fp-249";          // Support: Discard the top card of your deck. Target a VT or Mascot your Opp. controls, that card's Passives do not trigger their effects until the end of your Opp's next turn.
    private const string Pestonini = "vcard:rs-128";         // Water Mascot
    private const string BatsardCat = "vcard:rs-141";        // Grass Mascot
    private const string CottontailVa = "vcard:rs-076";      // Electric PL8 Passive: +1 PL when this VT moves to a new spot.
    private const string WhiteKnight = "vcard:rs-185";       // Boost: Swap the position of 2 of your VT's.

    private const string FinalSaw = "vcard:fp-246";          // Support: Discard 1 Support from your hand, Unlock a VT you control. That VT cannot be Locked this turn.
    private const string Michi = "vcard:fp-210";             // Divine PL8 Lock: Shuffle 1 card from your hand into your deck, draw 1 card. If this is the first VT you Locked this turn, search your deck for a Mascot.
    private const string GoldenGates = "vcard:fp-242";       // Divine World: When this World is discarded, both players may discard up to 3 cards from their hand and draw the same amount ...
    private const string CherubBradley = "vcard:dc-200";     // Divine Mascot Passive: When you evolve a VT, you may discard 1 card from the top of your deck. If you do, +1 PL to an adjacent VT to the VT that evolved.
    private const string Spite = "vcard:dc-057";             // Fire PL8: While your Mascot is Paired with this VT, when a VT you control evolves, +1 PL to a VT adjacent to that VT.
    private const string RawrXd = "vcard:dc-060";            // Fire Mascot, Paired with Spite (4.1.2.6a)
    private const string Monarch = "vcard:rs-001";           // Water PL8
    private const string MonarchNine = "vcard:rs-002";       // its PL9

    private const string CosmicLighthouse = "vcard:aw-215";   // World: After a player Locks a card, their Opp. may move a VT they control to an empty spot.
    private const string VaultedTreasury = "vcard:aw-222";    // World: After your Opp. triggers a Snap, Coin Pile. You may then spend 3 Coins to draw 1 card.
    private const string GrandQuarter = "vcard:aw-223";       // World: When you Lock a VT, Crit: Your Opp. chooses a Backstage VT they control, +1 PL to that VT.

    private const string Guumi = "vcard:aw-152";             // Mascot Lock: If you triggered Fuel this turn, +2 PL to that VT.
    private const string Punkalopi = "vcard:rs-058";         // Fire PL8 Lock: Fuel: Draw 2 cards.
    private const string Borgi = "vcard:fp-129";             // Mascot: If you have at least 6 Coins, you may swap the position of 2 of your VT's and draw 1 card.
    private const string CrimsonBloom = "vcard:dc-121";      // Chaos PL8 Lock: ... You may Invoke(1): Havoc: If your Opp. does not play a Mascot this turn, +2 PL to your Active VT.

    private const string CutiePie = "vcard:aw-140";          // Fire Mascot: At the end of your turn, you may discard this Mascot from your board to cause your Opp. to fail their next Crit.
    private const string Harbinger = "vcard:dc-160";         // Chaos Mascot Snap: Discard the top card of your Opp's deck. The next time your Opp. discards a card from your deck, draw that card instead of discarding it.
    private const string Saiiren = "vcard:dc-153";           // Chaos PL8 Lock: Discard the highest PL VT you control. Invoke(2): Your Opp. reveals cards they draw until after combat.

    private const string PirateTrickywi = "vcard:rs-064";    // Fire PL8 Snap: Discard the top 2 cards of your Opp's deck.

    private const string Water = VCardEffectFixture.WaterFiller;
    private const string Fire = VCardEffectFixture.FireFiller;

    private static ZoneId Active(PlayerId player) => VCardRules.ActiveSpot(player);

    private static ZoneId Back(PlayerId player, int slot) => VCardRules.BackstageSlot(player, slot);

    private static ZoneId Graveyard(PlayerId player) => ZoneId.Of(ZoneKind.Graveyard, player);

    private static ActionResult Lock(VCardEffectFixture fixture, CardInstance card) =>
        fixture.Engine.Submit(new ActivateAbilityAction { Card = card.Id, AbilityId = VCardRules.LockAbilityId, Player = card.Controller });

    private static void Mana(VCardEffectFixture fixture, PlayerId player, int mana) => fixture.State.Player(player).Resources.Set(VCardTokens.Mana, mana);

    private static void Restore(VCardEffectFixture fixture)
    {
        var snapshot = MatchSnapshotter.Capture(fixture.Engine);
        Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out var error), error);
    }

    /// <summary>Answers the open questions with their first options and passes an open Queue until the active player may act.</summary>
    private static void Settle(VCardEffectFixture fixture, (string Unused, string Also)? _ = null, bool yes = true)
    {
        for (var guard = 0; guard < 60; guard++)
        {
            if (fixture.State.PendingDecisions.FirstOrDefault() is { } open)
            {
                if (open.Kind == DecisionKind.YesNo)
                {
                    Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, [yes ? "yes" : "no"])).Accepted);
                    continue;
                }

                var count = Math.Max(open.MinSelections, Math.Min(1, open.MaxSelections));
                Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, open.Options.Where(option => option.Enabled).Take(count)
                    .Select(option => option.Id).ToList())).Accepted);
                continue;
            }

            if (fixture.State.PriorityPlayer == fixture.State.ActivePlayer)
                return;
            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.PriorityPlayer }).Accepted);
        }

        Assert.Fail("The Queue did not settle.");
    }

    // ------------------------------------------------------------------ kept for later

    [Fact]
    public void StackedFormationDrawsTwoAtTheEndOfTheTurnOnlyAsTheSecondSupportAndSurvivesASnapshot()
    {
        foreach (var second in new[] { true, false })
        {
            var fixture = new VCardEffectFixture(second ? [DoubleDown, StackedFormation] : [StackedFormation], []);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            if (second)
            {
                Assert.True(fixture.Play(fixture.Me, DoubleDown).Accepted);
                Settle(fixture);
            }

            Assert.True(fixture.Play(fixture.Me, StackedFormation).Accepted);
            Settle(fixture);
            var hand = fixture.Hand(fixture.Me).Count;
            Restore(fixture); // the kept line survives a snapshot taken before it runs
            Assert.Equal(hand, fixture.Hand(fixture.Me).Count);
            fixture.ToMain(fixture.Opponent); // Me's End of Turn Phase: "draw 2 cards at the end of this turn"
            Assert.Equal(hand + (second ? 2 : 0), fixture.Hand(fixture.Me).Count);
        }
    }

    [Fact]
    public void SquChanGainsForEveryWorldPlayedUntilAfterCombatAfterItsInvoke()
    {
        foreach (var paid in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([SquChan, ShimmeringDepths, CosplayCloset], [CrystalCove]);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var squ = fixture.Place(fixture.Me, SquChan, Back(fixture.Me, 0)); // the Backstage: combat does not discard it
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            Mana(fixture, fixture.Me, paid ? 2 : 0);
            Assert.True(Lock(fixture, squ).Accepted);
            Settle(fixture);
            Assert.Equal(0, fixture.PowerLevel(fixture.Card(squ.Id)));
            Assert.True(fixture.Play(fixture.Me, ShimmeringDepths).Accepted); // a World played this turn
            Settle(fixture);
            Assert.Equal(paid ? 1 : 0, fixture.PowerLevel(fixture.Card(squ.Id)));

            fixture.ToMain(fixture.Opponent);
            Restore(fixture);
            Assert.True(fixture.Play(fixture.Opponent, CrystalCove).Accepted); // either player's World, until after combat
            Settle(fixture);
            Assert.Equal(paid ? 2 : 0, fixture.PowerLevel(fixture.Card(squ.Id)));

            // 7.1.0.1: combat comes after each player's sixth turn; it ends the line (still running before it).
            fixture.PassUntil(() => fixture.State.TurnNumber > 2 * 6 && fixture.State.Phase == VCardRules.PhaseMain
                                    && fixture.State.ActivePlayer == fixture.Me, "the first Main Phase after combat");
            var level = fixture.PowerLevel(fixture.Card(squ.Id));
            var closet = new[] { ZoneKind.Library, ZoneKind.Hand, ZoneKind.Graveyard }.SelectMany(kind => fixture.Zone(ZoneId.Of(kind, fixture.Me)))
                .First(id => fixture.State.Cards.GetDefinition(id).Id == CosplayCloset);
            fixture.Engine.Runtime.MoveCard(closet, ZoneId.Of(ZoneKind.Hand, fixture.Me));
            Assert.True(fixture.Play(fixture.Me, CosplayCloset).Accepted);
            Settle(fixture);
            Assert.Equal(level, fixture.PowerLevel(fixture.Card(squ.Id)));
        }
    }

    [Fact]
    public void CottontailHitsTheOpponentsActiveVtWhenTheOpponentPlaysAReinforcementAfterItsInvoke()
    {
        foreach (var paid in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([CottontailChaos, DoubleDown], [MidnightSnack]);
            var cottontail = fixture.Place(fixture.Me, CottontailChaos, Active(fixture.Me));
            fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
            var theirs = fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            Mana(fixture, fixture.Me, paid ? 2 : 0);
            Assert.True(Lock(fixture, cottontail).Accepted);
            Settle(fixture); // "you may Invoke(2)": yes when it can be paid
            Assert.Equal(0, fixture.PowerLevel(fixture.Card(theirs.Id)));

            Assert.True(fixture.Play(fixture.Me, DoubleDown).Accepted); // the opponent answers the Boost with a Reinforcement
            Assert.Equal(fixture.Opponent, fixture.State.PriorityPlayer);
            Assert.True(fixture.Play(fixture.Opponent, MidnightSnack).Accepted);
            Settle(fixture);
            Assert.Equal(paid ? -2 : 0, fixture.PowerLevel(fixture.Card(theirs.Id)));
        }
    }

    // ------------------------------------------------------------------ watched events

    [Fact]
    public void ShiaBunGainsWhenItsControllerTriggersAnInvokeOnlyWhileTheActiveVtMatchesTheWorld()
    {
        foreach (var matches in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([ShiaBun, SquChan, matches ? ShimmeringDepths : CosplayCloset], []);
            fixture.Place(fixture.Me, matches ? ShimmeringDepths : CosplayCloset, VCardRules.WorldSpot);
            fixture.Place(fixture.Me, Water, Active(fixture.Me)); // Water, as Shimmering Depths
            var shia = fixture.Place(fixture.Me, ShiaBun, Back(fixture.Me, 0));
            var squ = fixture.Place(fixture.Me, SquChan, Back(fixture.Me, 1));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            Mana(fixture, fixture.Me, 2);
            Assert.True(Lock(fixture, squ).Accepted); // "Invoke(2): ..." triggers an Invoke
            Settle(fixture);
            Assert.Equal(matches ? 1 : 0, fixture.PowerLevel(fixture.Card(shia.Id)));
        }
    }

    [Fact]
    public void AtlasPupUnlocksWhenItsControllerSpendsCoinsButIsLockedOnlyOnceATurn()
    {
        var fixture = new VCardEffectFixture([AtlasPup, Fream], []);
        var pup = fixture.Place(fixture.Me, AtlasPup, VCardRules.MascotSpot(fixture.Me));
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        var fream = fixture.Place(fixture.Me, Fream, Back(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        Assert.True(Lock(fixture, pup).Accepted);
        Settle(fixture);
        fixture.State.Player(fixture.Me).Resources.Set(VCardTokens.Coins, 1);
        Assert.True(Lock(fixture, fream).Accepted); // "Spend 1 Coin to swap ..."
        Settle(fixture);
        Assert.False(fixture.Card(pup.Id).IsTapped); // Unlocked by the Coin spent
        var again = Lock(fixture, fixture.Card(pup.Id));
        Assert.False(again.Accepted);
        Assert.DoesNotContain(fixture.Rules.GetLegalActions(fixture.State, fixture.Me),
            offer => offer.Action is ActivateAbilityAction locking && locking.Card == pup.Id);

        fixture.ToMain(fixture.Opponent);
        fixture.ToMain(fixture.Me);
        Assert.True(Lock(fixture, fixture.Card(pup.Id)).Accepted);
    }

    [Fact]
    public void BabyMothMayUnlockOnItsControllersFirstEruptOfTheTurn()
    {
        var fixture = new VCardEffectFixture([BabyMoth, Laimu], []);
        var moth = fixture.Place(fixture.Me, BabyMoth, VCardRules.MascotSpot(fixture.Me));
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        Assert.True(Lock(fixture, moth).Accepted);
        Settle(fixture);
        Assert.True(fixture.Card(moth.Id).IsTapped);

        fixture.ToMain(fixture.Opponent);
        Assert.True(fixture.Card(moth.Id).IsTapped); // the opponent's turn: no Erupt of Me's
        var laimu = fixture.Zone(ZoneId.Of(ZoneKind.Library, fixture.Me)).Concat(fixture.Hand(fixture.Me))
            .First(id => fixture.State.Cards.GetDefinition(id).Id == Laimu);
        fixture.Engine.Runtime.MoveCardToLibraryTop(laimu, fixture.Me); // the top card of Me's deck
        fixture.ToMain(fixture.Me); // the Draw Phase draws it: Erupt
        Assert.False(fixture.Card(moth.Id).IsTapped);
    }

    private static void AttachFromHand(VCardEffectFixture fixture, CardInstanceId ally, CardInstance host)
    {
        var offer = fixture.Rules.GetLegalActions(fixture.State, fixture.Me)
            .Select(candidate => candidate.Action).OfType<PlayCardAction>()
            .FirstOrDefault(play => play.Card == ally && play.Targets.Contains(host.Id))
            ?? fixture.Rules.GetLegalActions(fixture.State, fixture.Me).Select(candidate => candidate.Action).OfType<PlayCardAction>().First(play => play.Card == ally);
        Assert.True(fixture.Engine.Submit(offer).Accepted);
        for (var guard = 0; guard < 10 && fixture.State.PendingDecisions.FirstOrDefault() is { } open; guard++)
        {
            var on = open.Options.FirstOrDefault(option => option.Id == $"card:{host.Id.Value}") ?? open.Options[0];
            Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, [on.Id])).Accepted);
        }

        Settle(fixture);
        Assert.Equal(host.Id, fixture.Card(ally).AttachedTo);
    }

    [Fact]
    public void ThePassPumpsItsVtWhenItIsDiscardedFromTheBoardButNotWhenAnotherAllyIs()
    {
        foreach (var passDiscarded in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([ThePass, CriticalCondition, TitForTat], []);
            var host = fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var other = fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var pass = fixture.InHand(fixture.Me, ThePass);
            var ally = fixture.InHand(fixture.Me, CriticalCondition);
            AttachFromHand(fixture, pass, host);
            AttachFromHand(fixture, ally, other);

            var hostBefore = fixture.PowerLevel(fixture.Card(host.Id));
            fixture.State.Player(fixture.Me).Resources.Set("vcard:supports-played", 0); // set-up: a third Support this turn (6.2.2.2b)
            Assert.True(fixture.Play(fixture.Me, TitForTat).Accepted); // "Discard an Ally attached to a VT you control."
            var discarded = passDiscarded ? pass : ally;
            for (var guard = 0; guard < 10 && fixture.State.PendingDecisions.FirstOrDefault() is { } open; guard++)
            {
                var pick = open.Options.FirstOrDefault(option => option.Id == $"card:{discarded.Value}") ?? open.Options[0];
                Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, [pick.Id])).Accepted);
            }

            Settle(fixture);
            Assert.Equal(ZoneKind.Graveyard, fixture.Card(discarded).Zone.Kind);
            Assert.Equal(ZoneKind.AttachedSupport, fixture.Card(passDiscarded ? ally : pass).Zone.Kind);
            // Critical Condition's own "+1 PL" leaves with it; The Pass's gives +1 PL to the VT it was attached to.
            Assert.Equal(hostBefore + (passDiscarded ? 1 : 0), fixture.PowerLevel(fixture.Card(host.Id)));
        }
    }

    // ------------------------------------------------------------------ turn facts

    [Fact]
    public void SykkCatDrawsOnlyWhenTheVtItDecayedWasAlreadyDecayed()
    {
        foreach (var already in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([SykkCat], []);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var theirs = fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            if (already)
                theirs.Counters.Add(new Counter(VCardTokens.Decay, 1));
            fixture.ToMain(fixture.Me);
            var hand = fixture.Hand(fixture.Me).Count;
            Assert.True(fixture.Play(fixture.Me, SykkCat).Accepted);
            Settle(fixture);
            Assert.Equal(already ? 2 : 1, fixture.Card(theirs.Id).CounterTotal(VCardTokens.Decay));
            Assert.Equal(hand - 1 + (already ? 1 : 0), fixture.Hand(fixture.Me).Count);
        }
    }

    // ------------------------------------------------------------------ standing rules

    [Fact]
    public void GuildedParadoxStopsALockOfACardPlayedThisTurnForBothPlayers()
    {
        var fixture = new VCardEffectFixture([GuildedParadox, CyFy], [Coqui]);
        fixture.Place(fixture.Me, GuildedParadox, VCardRules.WorldSpot);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var cyfy = fixture.InHand(fixture.Me, CyFy);
        Assert.True(fixture.Play(fixture.Me, CyFy).Accepted);
        Settle(fixture);
        Assert.False(Lock(fixture, fixture.Card(cyfy)).Accepted);
        Assert.DoesNotContain(fixture.Rules.GetLegalActions(fixture.State, fixture.Me),
            offer => offer.Action is ActivateAbilityAction locking && locking.Card == cyfy);

        fixture.ToMain(fixture.Opponent);
        var coqui = fixture.InHand(fixture.Opponent, Coqui);
        Assert.True(fixture.Play(fixture.Opponent, Coqui).Accepted);
        Settle(fixture);
        Assert.False(Lock(fixture, fixture.Card(coqui)).Accepted);
        fixture.ToMain(fixture.Me);
        Assert.True(Lock(fixture, fixture.Card(cyfy)).Accepted); // a later turn
    }

    [Fact]
    public void SykkunoKeepsBuffsOffSubmergedVtsWhileItIsOnTheBoard()
    {
        foreach (var sykkuno in new[] { true, false })
        {
            var fixture = new VCardEffectFixture(sykkuno ? [Sykkuno, HeavenlyFather] : [HeavenlyFather], []);
            var submerged = fixture.Place(fixture.Me, Water, Active(fixture.Me));
            submerged.Counters.Add(new Counter(VCardTokens.Submerge, 1));
            var father = fixture.Place(fixture.Me, HeavenlyFather, Back(fixture.Me, 0));
            if (sykkuno)
                fixture.Place(fixture.Me, Sykkuno, Back(fixture.Me, 1));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            Assert.True(Lock(fixture, father).Accepted); // "Bolster a VT you control"
            var targets = fixture.State.PendingDecisions.SingleOrDefault()?.Options.Select(option => option.Id).ToList() ?? [];
            Assert.Equal(!sykkuno, targets.Contains(VCardEffectFixture.Option(submerged)));
            Settle(fixture);
        }
    }

    [Fact]
    public void TheChaosWorldLeavesTheActivePlayersReinforcementOutOfTheSupportLimit()
    {
        foreach (var world in new[] { true, false })
        {
            var fixture = new VCardEffectFixture(world ? [ChaosWorld, DoubleDown, Reaper, DoubleDown] : [DoubleDown, Reaper, DoubleDown], [Reaper]);
            if (world)
                fixture.Place(fixture.Me, ChaosWorld, VCardRules.WorldSpot);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            Assert.True(fixture.Play(fixture.Me, DoubleDown).Accepted); // Support 1
            Assert.True(fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Opponent, Reaper), Player = fixture.Opponent }).Accepted);
            Assert.True(fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Me, Reaper), Player = fixture.Me }).Accepted); // Support 2, a Reinforcement
            Settle(fixture);
            Assert.Equal(2, fixture.State.Player(fixture.Me).Resources["vcard:supports-played"]); // still counted as played (limit only)
            var second = fixture.Play(fixture.Me, DoubleDown);
            Assert.Equal(world, second.Accepted);
            if (!world)
                Assert.Equal("Rule 6.2.2.2b: at most 2 Supports may be played in a Main Phase.", second.Error);
        }
    }

    // ------------------------------------------------------------------ bars on a card or spot ("that ...")

    private static List<PlayCardAction> Offers(VCardEffectFixture fixture, PlayerId player, CardInstanceId card) =>
        fixture.Rules.GetLegalActions(fixture.State, player).Select(offer => offer.Action).OfType<PlayCardAction>()
            .Where(play => play.Card == card).ToList();

    [Fact]
    public void TimeShiftReturnsTheMascotThatCannotBePlayedAgainThisTurnUnlessAMascotWasPlayed()
    {
        foreach (var mascotPlayed in new[] { false, true })
        {
            var fixture = new VCardEffectFixture(mascotPlayed ? [Pestonini, BatsardCat, TimeShift] : [Pestonini, TimeShift], []);
            var mascot = fixture.Place(fixture.Me, Pestonini, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            if (mascotPlayed)
            {
                Assert.True(fixture.Play(fixture.Me, BatsardCat).Accepted); // replaces Pestonini (4.1.2.3)
                Settle(fixture);
                mascot = fixture.Card(fixture.Zone(VCardRules.MascotSpot(fixture.Me)).Single());
            }

            Assert.True(fixture.Play(fixture.Me, TimeShift).Accepted);
            Settle(fixture);
            Assert.Equal(mascotPlayed ? VCardRules.MascotSpot(fixture.Me) : ZoneId.Of(ZoneKind.Hand, fixture.Me), fixture.Card(mascot.Id).Zone);
            if (mascotPlayed)
                continue;
            Restore(fixture);
            var again = fixture.Engine.Submit(new PlayCardAction { Card = mascot.Id, Player = fixture.Me });
            Assert.False(again.Accepted);
            Assert.Equal("An effect stops this card from being played this turn.", again.Error);
            Assert.Empty(Offers(fixture, fixture.Me, mascot.Id));
            fixture.ToMain(fixture.Opponent);
            fixture.ToMain(fixture.Me);
            Assert.True(fixture.Engine.Submit(new PlayCardAction { Card = mascot.Id, Player = fixture.Me }).Accepted);
        }
    }

    [Fact]
    public void OutToPastureBarsTheSpotOfTheDiscardedVtForTheRestOfTheTurn()
    {
        var fixture = new VCardEffectFixture([OutToPasture, Water, Water], []);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        var gone = fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
        var stays = fixture.Place(fixture.Me, Water, Back(fixture.Me, 1));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, OutToPasture).Accepted);
        for (var guard = 0; guard < 5 && fixture.State.PendingDecisions.FirstOrDefault() is { } open; guard++)
            Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, [$"card:{gone.Id.Value}"])).Accepted);
        Settle(fixture);
        Assert.Equal(ZoneKind.Graveyard, fixture.Card(gone.Id).Zone.Kind);
        Assert.Equal(Back(fixture.Me, 1), fixture.Card(stays.Id).Zone);

        var pl8 = fixture.Hand(fixture.Me).First(id => fixture.State.Cards.GetDefinition(id).Id == Water);
        var offers = Offers(fixture, fixture.Me, pl8);
        Assert.NotEmpty(offers); // spots 3 and 4 are free
        Assert.All(offers, play => Assert.DoesNotContain(play.ChosenModes, mode => mode.EndsWith("0", StringComparison.Ordinal)));
        Assert.All(offers, play => Assert.NotEmpty(play.ChosenModes)); // the plain offer (the left-most free spot, the barred one) is not made
        var barred = fixture.Engine.Submit(new PlayCardAction { Card = pl8, Player = fixture.Me });
        Assert.False(barred.Accepted);
        Assert.Equal("An effect stops this player from playing a VT onto that spot.", barred.Error);
        Assert.True(fixture.Engine.Submit(offers[0]).Accepted);
    }

    [Fact]
    public void FoxcaliburBarsTheTargetedSpotUntilTheOpponentPlaysAWorld()
    {
        var fixture = new VCardEffectFixture([Foxcalibur], [Fire, CrystalCove]);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, Foxcalibur).Accepted);
        var asked = fixture.State.PendingDecisions.Single();
        Assert.Equal(4, asked.Options.Count); // the opponent's four empty Backstage Spots
        Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(asked.Id, ["spot:backstage:0"])).Accepted);
        Settle(fixture);
        var spotOwner = fixture.State.Player(fixture.Opponent).DisplayName; // the same line for both players
        Assert.All(new[] { fixture.Me, fixture.Opponent }, reader => Assert.Contains($"Foxcalibur targets {spotOwner}'s Backstage Spot 1.",
            fixture.Engine.ViewFor(reader).Log));

        fixture.ToMain(fixture.Opponent);
        Restore(fixture);
        var pl8 = fixture.Hand(fixture.Opponent).First(id => fixture.State.Cards.GetDefinition(id).Id == Fire);
        Assert.False(fixture.Engine.Submit(new PlayCardAction { Card = pl8, Player = fixture.Opponent }).Accepted);
        Assert.All(Offers(fixture, fixture.Opponent, pl8), play => Assert.DoesNotContain(play.ChosenModes, mode => mode.EndsWith("0", StringComparison.Ordinal)));
        Assert.True(fixture.Play(fixture.Opponent, CrystalCove).Accepted); // "until they play a World"
        Settle(fixture);
        Assert.True(fixture.Engine.Submit(new PlayCardAction { Card = pl8, Player = fixture.Opponent }).Accepted);
        Assert.Equal(Back(fixture.Opponent, 0), fixture.Card(pl8).Zone);
    }

    [Fact]
    public void RageQuitSilencesTheChosenPassiveUntilTheEndOfTheOpponentsNextTurn()
    {
        var fixture = new VCardEffectFixture([RageQuit], [CottontailVa, WhiteKnight, WhiteKnight]);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        var cottontail = fixture.Place(fixture.Opponent, CottontailVa, Back(fixture.Opponent, 0));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, RageQuit).Accepted);
        var asked = fixture.State.PendingDecisions.Single();
        Assert.Equal($"card:{cottontail.Id.Value}", asked.Options[0].Id); // the card with a Passive first
        Settle(fixture);

        fixture.ToMain(fixture.Opponent);
        Restore(fixture);
        Assert.True(fixture.Play(fixture.Opponent, WhiteKnight).Accepted); // the swap moves it: silenced
        Settle(fixture);
        Assert.Equal(0, fixture.PowerLevel(fixture.Card(cottontail.Id)));

        fixture.ToMain(fixture.Me);
        fixture.ToMain(fixture.Opponent); // the opponent's next turn has ended: it triggers again
        Assert.True(fixture.Play(fixture.Opponent, WhiteKnight).Accepted);
        Settle(fixture);
        Assert.Equal(1, fixture.PowerLevel(fixture.Card(cottontail.Id)));
    }

    // ------------------------------------------------------------------ comma chains (1.1.0.3) and both players

    [Fact]
    public void FinalSawUnlocksOnlyAVtAfterTheDiscardAndThatVtCannotBeLockedAgainThisTurn()
    {
        foreach (var support in new[] { true, false })
        {
            var fixture = new VCardEffectFixture(support ? [FinalSaw, DoubleDown, Coqui, Pestonini] : [FinalSaw, Coqui, Pestonini], []);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var coqui = fixture.Place(fixture.Me, Coqui, Back(fixture.Me, 0));
            var mascot = fixture.Place(fixture.Me, Pestonini, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            coqui.IsTapped = true;
            mascot.IsTapped = true;
            Assert.True(fixture.Play(fixture.Me, FinalSaw).Accepted);
            Settle(fixture);
            Assert.True(fixture.Card(mascot.Id).IsTapped); // "a VT": never the Mascot
            Assert.Equal(!support, fixture.Card(coqui.Id).IsTapped); // 1.1.0.3: no Support to discard, nothing happens
            if (!support)
                continue;
            var again = Lock(fixture, fixture.Card(coqui.Id));
            Assert.False(again.Accepted);
            Assert.Equal("An effect stopped this card's Lock: it cannot be Locked this turn.", again.Error);
        }
    }

    [Fact]
    public void MichiShufflesAHandCardIntoTheDeckAndDrawsButNotWithAnEmptyHand()
    {
        foreach (var card in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Michi], []);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var michi = fixture.Place(fixture.Me, Michi, Back(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var hand = fixture.Hand(fixture.Me).ToList();
            foreach (var id in card ? hand.Skip(1) : hand)
                fixture.Engine.Runtime.MoveCard(id, ZoneId.Of(ZoneKind.Graveyard, fixture.Me));
            var kept = card ? hand[0] : default;
            Assert.True(Lock(fixture, michi).Accepted);
            Settle(fixture);
            var now = fixture.Hand(fixture.Me).ToList();
            if (card)
            {
                Assert.Equal(ZoneKind.Library, fixture.Card(kept).Zone.Kind);
                Assert.InRange(now.Count, 1, 2); // one drawn, and a Mascot if the search found one
            }
            else
            {
                Assert.All(now, id => Assert.Equal(VCardCardKind.Mascot, VCardEffectFixture.Catalogue.Require(fixture.State.Cards.GetDefinition(id).Id).Kind));
            }
        }
    }

    [Fact]
    public void GoldenGatesAsksTheActivePlayerFirstAndEachDrawsWhatTheyDiscarded()
    {
        var fixture = new VCardEffectFixture([GoldenGates, CrystalCove], []);
        fixture.Place(fixture.Me, GoldenGates, VCardRules.WorldSpot);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, CrystalCove).Accepted); // replaces Golden Gates: it is discarded
        var (mine, theirs) = (fixture.Hand(fixture.Me).Count, fixture.Hand(fixture.Opponent).Count);
        var first = fixture.State.PendingDecisions.Single();
        Assert.Equal((fixture.Me, 0, 3), (first.Player, first.MinSelections, first.MaxSelections));
        var two = first.Options.Take(2).Select(option => option.Id).ToList();
        Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(first.Id, two)).Accepted);
        var second = fixture.State.PendingDecisions.Single();
        Assert.Equal(fixture.Opponent, second.Player); // Me's choice does not stop the opponent's
        Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(second.Id, [])).Accepted);
        Settle(fixture);
        Assert.Equal((mine, theirs), (fixture.Hand(fixture.Me).Count, fixture.Hand(fixture.Opponent).Count));
        Assert.All(two, option => Assert.Equal(ZoneKind.Graveyard, fixture.Card(new CardInstanceId(long.Parse(option["card:".Length..]))).Zone.Kind));
    }

    private static void Evolve(VCardEffectFixture fixture, CardInstance lower, string higher)
    {
        var card = fixture.InHand(fixture.Me, higher);
        var offers = fixture.Rules.GetLegalActions(fixture.State, fixture.Me).Select(offer => offer.Action).OfType<PlayCardAction>()
            .Where(offer => offer.Card == card).ToList();
        // The offer without a target evolves the first lower form (VCardRules.Board PlayOffers); the others name theirs.
        var play = offers.FirstOrDefault(offer => offer.Targets.Contains(lower.Id)) ?? offers.Single(offer => offer.Targets.Count == 0);
        Assert.True(fixture.Engine.Submit(play).Accepted);
    }

    [Fact]
    public void CherubBradleyPumpsAVtAdjacentToTheEvolvedOneOnlyAfterTheDiscard()
    {
        foreach (var yes in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([CherubBradley, Monarch, MonarchNine], []);
            fixture.Place(fixture.Me, CherubBradley, VCardRules.MascotSpot(fixture.Me));
            var active = fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var left = fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
            var monarch = fixture.Place(fixture.Me, Monarch, Back(fixture.Me, 1));
            var right = fixture.Place(fixture.Me, Water, Back(fixture.Me, 2));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var library = fixture.Zone(ZoneId.Of(ZoneKind.Library, fixture.Me)).Count;
            Evolve(fixture, monarch, MonarchNine);
            Settle(fixture, ("Yes", "x"), yes);
            Assert.Equal(library - 1 - (yes ? 1 : 0), fixture.Zone(ZoneId.Of(ZoneKind.Library, fixture.Me)).Count); // 4.1.1.5b: the evolution draws 1
            Assert.Equal(yes ? 1 : 0, fixture.PowerLevel(fixture.Card(left.Id)) + fixture.PowerLevel(fixture.Card(right.Id)));
            Assert.Equal(0, fixture.PowerLevel(fixture.Card(active.Id)));
        }
    }

    [Fact]
    public void SpitePumpsAVtAdjacentToTheEvolvedVtOnlyWhilePaired()
    {
        foreach (var paired in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([paired ? RawrXd : Pestonini, Spite, Monarch, MonarchNine], []);
            fixture.Place(fixture.Me, paired ? RawrXd : Pestonini, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var spite = fixture.Place(fixture.Me, Spite, Back(fixture.Me, 0));
            var monarch = fixture.Place(fixture.Me, Monarch, Back(fixture.Me, 1));
            var right = fixture.Place(fixture.Me, Water, Back(fixture.Me, 2));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            Evolve(fixture, monarch, MonarchNine);
            Settle(fixture);
            Assert.Equal(paired ? 1 : 0, fixture.PowerLevel(fixture.Card(spite.Id)) + fixture.PowerLevel(fixture.Card(right.Id)));
        }
    }

    // ------------------------------------------------------------------ Worlds: the other player resolves (the lead's reading, r1223)

    [Fact]
    public void CrystalCovePumpsTheOtherPlayersVtWhenAPlayerPlaysAnAllyOnBothSeats()
    {
        var fixture = new VCardEffectFixture([CrystalCove, CriticalCondition, DoubleDown], [CriticalCondition]);
        fixture.Place(fixture.Me, CrystalCove, VCardRules.WorldSpot);
        var mine = fixture.Place(fixture.Me, Water, Active(fixture.Me));
        var theirs = fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, DoubleDown).Accepted); // a Boost: nothing
        Settle(fixture);
        var (mineBefore, theirsBefore) = (fixture.PowerLevel(fixture.Card(mine.Id)), fixture.PowerLevel(fixture.Card(theirs.Id)));
        Assert.True(fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Me, CriticalCondition), Player = fixture.Me }).Accepted);
        Settle(fixture);
        Assert.Equal(theirsBefore + 1, fixture.PowerLevel(fixture.Card(theirs.Id))); // the opponent of the Ally's player
        var mineAfter = fixture.PowerLevel(fixture.Card(mine.Id));
        Assert.Equal(mineBefore, mineAfter); // the Ally's player gets nothing from the World

        fixture.ToMain(fixture.Opponent);
        Assert.True(fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Opponent, CriticalCondition), Player = fixture.Opponent }).Accepted);
        Settle(fixture);
        Assert.Equal(mineAfter + 1, fixture.PowerLevel(fixture.Card(mine.Id)));
    }

    [Fact]
    public void VaultedTreasuryGivesTheOtherPlayerACoinPileAndADrawForThreeCoins()
    {
        foreach (var coins in new[] { 3, 0 })
        {
            var fixture = new VCardEffectFixture([VaultedTreasury, Monarch], []);
            fixture.Place(fixture.Me, VaultedTreasury, VCardRules.WorldSpot);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            fixture.State.Player(fixture.Opponent).Resources.Set(VCardTokens.Coins, coins);
            var (myHand, theirHand, myCoins) = (fixture.Hand(fixture.Me).Count, fixture.Hand(fixture.Opponent).Count, fixture.State.Player(fixture.Me).Resources[VCardTokens.Coins]);
            Assert.True(fixture.Play(fixture.Me, Monarch).Accepted); // a Snap
            var asked = new List<PlayerId>();
            for (var guard = 0; guard < 20 && fixture.State.PendingDecisions.FirstOrDefault() is { } open; guard++)
            {
                asked.Add(open.Player);
                Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, [open.Options[0].Id])).Accepted);
            }

            Settle(fixture);
            Assert.All(asked, seat => Assert.Equal(fixture.Opponent, seat));
            Assert.Equal(myCoins, fixture.State.Player(fixture.Me).Resources[VCardTokens.Coins]);
            Assert.Equal(theirHand + (coins >= 3 ? 1 : 0), fixture.Hand(fixture.Opponent).Count);
            Assert.Equal(myHand - 1, fixture.Hand(fixture.Me).Count);
        }
    }

    [Fact]
    public void CosmicLighthouseLetsTheOtherPlayerMoveOneOfTheirVtsAfterALockAndSurvivesASnapshot()
    {
        var fixture = new VCardEffectFixture([CosmicLighthouse, Coqui], []);
        fixture.Place(fixture.Me, CosmicLighthouse, VCardRules.WorldSpot);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        var coqui = fixture.Place(fixture.Me, Coqui, Back(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        var theirBack = fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 0));
        theirBack.Counters.Add(new Counter(VCardTokens.Exalt, 2));
        fixture.ToMain(fixture.Me);
        var before = fixture.PowerLevel(fixture.Card(theirBack.Id));
        Assert.True(Lock(fixture, coqui).Accepted);
        var seen = new List<(PlayerId, DecisionKind)>();
        for (var guard = 0; guard < 20 && fixture.State.PendingDecisions.FirstOrDefault() is { } open; guard++)
        {
            seen.Add((open.Player, open.Kind));
            if (open.Kind == DecisionKind.ChooseTarget && open.Options.Any(option => option.Id.StartsWith("spot:", StringComparison.Ordinal)))
            {
                Restore(fixture); // the move waits for its spot
                open = fixture.State.PendingDecisions.Single();
                Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, ["spot:backstage:2"])).Accepted);
                continue;
            }

            var pick = open.Kind == DecisionKind.YesNo ? "yes" : open.Options.FirstOrDefault(option => option.Id == $"card:{theirBack.Id.Value}")?.Id ?? open.Options[0].Id;
            Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, [pick])).Accepted);
        }

        Settle(fixture);
        Assert.Contains(seen, question => question.Item1 == fixture.Opponent && question.Item2 == DecisionKind.YesNo);
        Assert.DoesNotContain(seen, question => question.Item1 == fixture.Me && question.Item2 == DecisionKind.YesNo);
        Assert.Equal(Back(fixture.Opponent, 2), fixture.Card(theirBack.Id).Zone);
        Assert.Equal(before - 2, fixture.PowerLevel(fixture.Card(theirBack.Id))); // Exalt: one Power Level per token on a move (8.1)
        Assert.Equal(2, fixture.Card(theirBack.Id).CounterTotal(VCardTokens.Exalt)); // the tokens stay
        Assert.Equal(Back(fixture.Me, 0), fixture.Card(coqui.Id).Zone);
    }

    [Fact]
    public void GrandQuarterLetsTheOpponentChooseTheirBackstageVtOnASuccessAndNothingForAMascotLock()
    {
        for (var seed = 0; seed < 6; seed++)
        {
            var fixture = new VCardEffectFixture([GrandQuarter, Coqui, Pestonini], []);
            fixture.Place(fixture.Me, GrandQuarter, VCardRules.WorldSpot);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var coqui = fixture.Place(fixture.Me, Coqui, Back(fixture.Me, 0));
            var mascot = fixture.Place(fixture.Me, Pestonini, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            var a = fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 0));
            var b = fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 1));
            fixture.ToMain(fixture.Me);
            int Crits() => fixture.Engine.ViewFor(fixture.Me).Log.Count(line => line.StartsWith("Crit:", StringComparison.Ordinal));
            Assert.True(Lock(fixture, mascot).Accepted); // a Mascot: no Crit
            Settle(fixture);
            var before = Crits();
            Assert.True(Lock(fixture, coqui).Accepted);
            var asked = new List<PlayerId>();
            for (var guard = 0; guard < 20 && fixture.State.PendingDecisions.FirstOrDefault() is { } open; guard++)
            {
                asked.Add(open.Player);
                Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, [open.Options[0].Id])).Accepted);
            }

            Settle(fixture);
            Assert.Equal(before + 1, Crits());
            var gained = fixture.PowerLevel(fixture.Card(a.Id)) + fixture.PowerLevel(fixture.Card(b.Id));
            var success = fixture.Engine.ViewFor(fixture.Me).Log.Last(line => line.StartsWith("Crit:", StringComparison.Ordinal)) == "Crit: success.";
            Assert.Equal(success ? 1 : 0, gained);
            Assert.Equal(success, asked.Contains(fixture.Opponent));
        }
    }

    // ------------------------------------------------------------------ the lead's readings of round 4: Fuel, swap and draw, Havoc's turn

    [Fact]
    public void GuumiPumpsTheVtWhoseFuelTriggeredThisTurnAndNothingWithoutAFuel()
    {
        foreach (var fuel in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Guumi, Punkalopi, CriticalCondition], []);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var punk = fixture.Place(fixture.Me, Punkalopi, Back(fixture.Me, 0));
            var guumi = fixture.Place(fixture.Me, Guumi, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            AttachFromHand(fixture, fixture.InHand(fixture.Me, CriticalCondition), punk);
            if (fuel)
            {
                Assert.True(Lock(fixture, punk).Accepted); // "Fuel: Draw 2 cards." - the Ally is discarded
                Settle(fixture);
            }

            Assert.True(Lock(fixture, guumi).Accepted);
            Settle(fixture);
            Assert.Equal(fuel ? 2 : 0, fixture.PowerLevel(fixture.Card(punk.Id)));
        }
    }

    [Fact]
    public void BorgiSwapsAndDrawsTogetherOnlyWithSixCoinsAndTwoVts()
    {
        foreach (var (coins, second) in new[] { (6, true), (5, true), (6, false) })
        {
            var fixture = new VCardEffectFixture([Borgi], []);
            var active = fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var back = second ? fixture.Place(fixture.Me, Water, Back(fixture.Me, 0)) : null;
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            fixture.State.Player(fixture.Me).Resources.Set(VCardTokens.Coins, coins);
            var hand = fixture.Hand(fixture.Me).Count;
            Assert.True(fixture.Play(fixture.Me, Borgi).Accepted);
            var asked = fixture.State.PendingDecisions.Any(open => open.Kind == DecisionKind.YesNo);
            Settle(fixture);
            var did = coins >= 6 && second;
            Assert.Equal(did, asked);
            Assert.Equal(hand - 1 + (did ? 1 : 0), fixture.Hand(fixture.Me).Count);
            Assert.Equal(did ? Back(fixture.Me, 0) : Active(fixture.Me), fixture.Card(active.Id).Zone);
        }
    }

    [Fact]
    public void CrimsonBloomsHavocIsJudgedAtTheEndOfTheOpponentsTurn()
    {
        foreach (var mascot in new[] { false, true })
        {
            var fixture = new VCardEffectFixture([CrimsonBloom], [Pestonini]);
            var active = fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var bloom = fixture.Place(fixture.Me, CrimsonBloom, Back(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            Mana(fixture, fixture.Me, 1);
            Assert.True(Lock(fixture, bloom).Accepted);
            Settle(fixture); // "You may Invoke(1)": yes
            Assert.Equal(0, fixture.State.Player(fixture.Me).Resources[VCardTokens.Mana]);

            fixture.ToMain(fixture.Opponent); // the Havoc fires at the start of their turn: kept until its end
            Assert.Equal(0, fixture.PowerLevel(fixture.Card(active.Id)));
            Restore(fixture);
            if (mascot)
            {
                Assert.True(fixture.Play(fixture.Opponent, Pestonini).Accepted);
                Settle(fixture);
            }

            fixture.ToMain(fixture.Me);
            Assert.Equal(mascot ? 0 : 2, fixture.PowerLevel(fixture.Card(active.Id)));
        }
    }

    // ------------------------------------------------------------------ pending until used: the next Crit, the next discard, revealed draws

    /// <summary>Passes the active player's priority until a question is open (no answers given).</summary>
    private static DecisionRequest UntilAsked(VCardEffectFixture fixture)
    {
        for (var guard = 0; guard < 60; guard++)
        {
            if (fixture.State.PendingDecisions.FirstOrDefault() is { } open)
                return open;
            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.PriorityPlayer }).Accepted);
        }

        throw new InvalidOperationException("No question.");
    }

    [Fact]
    public void CutiePieDiscardedMakesTheOpponentsNextCritFailWithEveryCoinAndOnlyThatOne()
    {
        var fixture = new VCardEffectFixture([CutiePie, GrandQuarter], [Coqui, Coqui]);
        fixture.Place(fixture.Me, GrandQuarter, VCardRules.WorldSpot);
        var pie = fixture.Place(fixture.Me, CutiePie, VCardRules.MascotSpot(fixture.Me));
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        var first = fixture.Place(fixture.Opponent, Coqui, Back(fixture.Opponent, 0));
        fixture.ToMain(fixture.Me);
        var asked = UntilAsked(fixture); // Me's End of Turn Phase
        Assert.Equal((fixture.Me, "no"), (asked.Player, asked.Options[0].Id)); // best-first: keeping the Mascot
        Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(asked.Id, ["yes"])).Accepted);
        fixture.ToMain(fixture.Opponent);
        Assert.Equal(ZoneKind.Graveyard, fixture.Card(pie.Id).Zone.Kind);
        Restore(fixture); // the pending failure survives a snapshot

        var sequence = fixture.State.RandomOutcomes.Recent.LastOrDefault()?.Sequence ?? 0;
        Assert.True(Lock(fixture, first).Accepted); // Grand Quarter: "When you Lock a VT, Crit: ..."
        Settle(fixture);
        var log = fixture.Engine.ViewFor(fixture.Me).Log;
        Assert.Contains(log, line => line.EndsWith("'s Crit fails: an effect made it fail.", StringComparison.Ordinal));
        Assert.Equal("Crit: fail.", log.Last(line => line.StartsWith("Crit:", StringComparison.Ordinal)));
        var shown = fixture.State.RandomOutcomes.Recent.Last(); // still shown, as failed
        Assert.True(shown.Sequence > sequence);
        Assert.Equal(fixture.Opponent, shown.Who);
        Assert.All(shown.Results, face => Assert.Equal(2, face));
    }

    [Fact]
    public void HarbingerDrawsTheNextCardTheOpponentWouldDiscardFromItsOwnersDeckExactlyOnce()
    {
        var fixture = new VCardEffectFixture([Harbinger], [PirateTrickywi]);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var theirPile = fixture.Zone(Graveyard(fixture.Opponent)).Count;
        Assert.True(fixture.Play(fixture.Me, Harbinger).Accepted); // its own mill: the opponent's card
        Settle(fixture);
        Assert.Equal(theirPile + 1, fixture.Zone(Graveyard(fixture.Opponent)).Count);

        fixture.ToMain(fixture.Opponent);
        Restore(fixture);
        var (hand, pile, deck) = (fixture.Hand(fixture.Me).Count, fixture.Zone(Graveyard(fixture.Me)).Count, fixture.Zone(ZoneId.Of(ZoneKind.Library, fixture.Me)).Count);
        Assert.True(fixture.Play(fixture.Opponent, PirateTrickywi).Accepted); // "Discard the top 2 cards of your Opp's deck."
        Settle(fixture);
        Assert.Equal((hand + 1, pile + 1, deck - 2), (fixture.Hand(fixture.Me).Count, fixture.Zone(Graveyard(fixture.Me)).Count,
            fixture.Zone(ZoneId.Of(ZoneKind.Library, fixture.Me)).Count));
        Assert.DoesNotContain(fixture.Engine.ViewFor(fixture.Opponent).Log, line => line.Contains("draws the card instead", StringComparison.Ordinal)
            && line.Contains(fixture.State.Cards.GetDefinition(fixture.Hand(fixture.Me)[0]).Name, StringComparison.Ordinal));
    }

    [Fact]
    public void SaiirenDiscardsTheHighestVtByTheResolversPickAndTheOpponentRevealsDrawsUntilAfterCombat()
    {
        foreach (var paid in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Saiiren], []);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var saiiren = fixture.Place(fixture.Me, Saiiren, Back(fixture.Me, 0));
            var x = fixture.Place(fixture.Me, Water, Back(fixture.Me, 1));
            var y = fixture.Place(fixture.Me, Water, Back(fixture.Me, 2));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            x.Counters.Add(new Counter(VCardTokens.PowerLevel, 5)); // x and y tie for the highest PL
            y.Counters.Add(new Counter(VCardTokens.PowerLevel, 5));
            Mana(fixture, fixture.Me, paid ? 2 : 0);
            Assert.True(Lock(fixture, saiiren).Accepted);
            var asked = fixture.State.PendingDecisions.Single(); // the tie: the resolving player picks
            Assert.Equal(fixture.Me, asked.Player);
            Assert.Equal(new[] { VCardEffectFixture.Option(x), VCardEffectFixture.Option(y) }.Order(), asked.Options.Select(option => option.Id).Order());
            Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(asked.Id, [VCardEffectFixture.Option(y)])).Accepted);
            Settle(fixture); // "Invoke(2)": yes when it can be paid
            Assert.Equal((ZoneKind.Graveyard, Back(fixture.Me, 1)), (fixture.Card(y.Id).Zone.Kind, fixture.Card(x.Id).Zone));

            fixture.ToMain(fixture.Opponent); // their Draw Phase draw
            var drawn = fixture.Hand(fixture.Opponent)[0];
            var line = $"{fixture.State.Player(fixture.Opponent).DisplayName} reveals {fixture.State.Cards.GetDefinition(drawn).Name}, drawn.";
            Assert.Equal(paid, fixture.Engine.ViewFor(fixture.Me).Log.Contains(line));
            if (!paid)
                continue;
            fixture.PassUntil(() => fixture.State.TurnNumber > 2 * 6 && fixture.State.Phase == VCardRules.PhaseMain
                                    && fixture.State.ActivePlayer == fixture.Opponent, "the opponent's first Main Phase after combat");
            int Reveals() => fixture.Engine.ViewFor(fixture.Me).Log.Count(entry => entry.EndsWith(", drawn.", StringComparison.Ordinal));
            var before = Reveals();
            fixture.ToMain(fixture.Me);
            fixture.ToMain(fixture.Opponent); // a draw after combat: not revealed any more
            Assert.True(Reveals() <= before);
        }
    }

    [Fact]
    public void TheRound3HeadsAreEventsTheRulesRaise()
    {
        var rules = new VCardRules(VCardEffectFixture.Catalogue);
        foreach (var id in new[] { ShiaBun, AtlasPup, BabyMoth, ThePass })
            Assert.All(rules.ReadingOf(id).Program!.Abilities.Where(ability => ability.Watch is not null),
                ability => Assert.Contains(ability.Watch!.Event, VCardWatchEvents.Raised));
        foreach (var id in new[] { StackedFormation, SquChan, CottontailChaos })
            Assert.All(rules.ReadingOf(id).Program!.Abilities.SelectMany(ability => ability.Lines).SelectMany(line => line.Gates)
                .Where(gate => gate.Kind == VCardGateKind.Later), gate => Assert.Contains(gate.Later!.Event, VCardWatchEvents.Raised));
    }
}
