// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Engineer V1, round 6: the "targets" event, Power Level gained or lost this turn, event heads, kept lines, standing rules and
/// Worlds - each played in a real <see cref="MatchEngine"/> with a case where it must not happen.
/// </summary>
public sealed class VCardEffectTriggers5Round6Tests
{
    private const string Chestplate = "vcard:dc-245";        // World: The first time your Opp. targets a VT you control during their turn, +1 PL to a different VT you control.
    private const string PyroPup = "vcard:rs-149";           // Fire Mascot: -1 PL to target Backstage VT.
    private const string Coqui = "vcard:rs-028";             // Grass PL8 Lock: Decay 1 Opp's VT by 1.
    private const string Goro = "vcard:fp-109";              // Electric Mascot: If a VT targeted an adjacent VT this turn, +2 PL to a Backstage VT.
    private const string KittyPool = "vcard:fp-230";         // World: When a player plays a Mascot, +1 PL to a VT that matches the element of that Mascot.
    private const string Rancid = "vcard:rs-143";            // Fire Mascot: Discard the top card of Opp's deck.
    private const string Clumsy = "vcard:dc-113";            // Chaos PL8 Passive: The first time you evolve a VT each turn, Crit: On success, +1 PL to your left-most Backstage VT. On fail, ... right-most ...
    private const string Monarch = "vcard:rs-001";           // Water PL8
    private const string MonarchNine = "vcard:rs-002";       // its PL9
    private const string Shoto = "vcard:fp-154";             // Platinum PL8 Passive: When a Bolster token is discarded from a VT you control, +2 PL to your Active VT.
    private const string PetalPals = "vcard:aw-164";         // Fire Mascot: If your Opp. has to reshuffle their discard pile into their deck, -1 PL to 3 of their VT's.
    private const string Heavenite = "vcard:dc-204";         // Mascot Lock: Unity(3): Generate(2). -1 PL to a VT you control. At the end of your turn, you and your Opp. discard 1 card from your hands.
    private const string SpringPath = "vcard:aw-218";        // World: After combat, players with 1 or less Points may draw 2 cards
    private const string Chatblin = "vcard:rs-161";          // Mascot Passive: Store 1 Coin for after combat.
    private const string Cerberus = "vcard:aw-208";          // Mascot: You may return a VT you control that triggered Chain this turn to your hand.
    private const string Linker = "vcard:rs-121";            // Platinum PL8 Snap: Chain: +1 PL to 2 of your VT's.
    private const string Shoto2 = "vcard:fp-154";            // Platinum PL8 (its Passive does not act here)
    private const string Juniper = "vcard:aw-153";           // Fire PL8 Lock: +1 PL to an adjacent VT of a different Element. ...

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

    // ------------------------------------------------------------------ "targets"

    [Fact]
    public void ChestplateChamberGivesTheTargetedPlayerOnePlOnAnotherVtForTheFirstTargetingOfTheTurnOnly()
    {
        foreach (var world in new[] { true, false })
        {
            var fixture = new VCardEffectFixture(world ? [PyroPup, Coqui, Chestplate] : [PyroPup, Coqui], []);
            if (world)
                fixture.Place(fixture.Me, Chestplate, VCardRules.WorldSpot);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var coqui = fixture.Place(fixture.Me, Coqui, Back(fixture.Me, 0));
            var theirActive = fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            var targeted = fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 0));
            fixture.ToMain(fixture.Me);
            Assert.True(fixture.Play(fixture.Me, PyroPup).Accepted); // "-1 PL to target Backstage VT"
            if (fixture.State.PendingDecisions.FirstOrDefault() is { } asked)
            {
                Restore(fixture);
                Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(fixture.State.PendingDecisions.Single().Id, [VCardEffectFixture.Option(targeted)])).Accepted);
            }

            Settle(fixture);
            Assert.Equal((-1, world ? 1 : 0), (fixture.PowerLevel(fixture.Card(targeted.Id)), fixture.PowerLevel(fixture.Card(theirActive.Id))));
            Restore(fixture);

            Assert.True(Lock(fixture, coqui).Accepted); // a second targeting effect this turn: nothing more
            Settle(fixture);
            Assert.Equal(world ? 1 : 0, fixture.PowerLevel(fixture.Card(theirActive.Id)));
        }
    }

    [Fact]
    public void GoroPumpsOnlyAfterAVtOfYoursHitTheVtNextToIt()
    {
        foreach (var adjacent in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Goro, Juniper], []);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var neighbour = fixture.Place(fixture.Me, Water, Back(fixture.Me, adjacent ? 0 : 3));
            var juniper = fixture.Place(fixture.Me, Juniper, Back(fixture.Me, 1));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            Assert.True(Lock(fixture, juniper).Accepted); // "+1 PL to an adjacent VT of a different Element"
            Settle(fixture);
            Assert.Equal(adjacent ? 1 : 0, fixture.PowerLevel(fixture.Card(neighbour.Id)));
            Restore(fixture);
            var before = Mine(fixture);
            Assert.True(fixture.Play(fixture.Me, Goro).Accepted);
            Settle(fixture);
            Assert.Equal(before + (adjacent ? 2 : 0), Mine(fixture));
        }
    }

    // ------------------------------------------------------------------ event heads

    [Fact]
    public void KittyPoolOffersOnlyVtsOfThePlayedMascotsElementOnBothBoards()
    {
        foreach (var world in new[] { true, false })
        {
            var fixture = new VCardEffectFixture(world ? [KittyPool, Rancid, Fire] : [Rancid, Fire], []);
            if (world)
                fixture.Place(fixture.Me, KittyPool, VCardRules.WorldSpot);
            var water = fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var mine = fixture.Place(fixture.Me, Fire, Back(fixture.Me, 0));
            var theirs = fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            Assert.True(fixture.Play(fixture.Me, Rancid).Accepted); // a Fire Mascot
            Settle(fixture, Rancid);
            if (world)
            {
                Assert.True(fixture.State.PendingDecisions.Count == 0);
            }

            Assert.Equal(0, fixture.PowerLevel(fixture.Card(water.Id)));
            Assert.Equal(world ? 1 : 0, fixture.PowerLevel(fixture.Card(mine.Id)) + fixture.PowerLevel(fixture.Card(theirs.Id)));
        }
    }

    [Fact]
    public void KittyPoolAsksTheMascotsPlayerBetweenTheMatchingVtsAndSurvivesASnapshot()
    {
        var fixture = new VCardEffectFixture([KittyPool, Rancid, Fire], []);
        fixture.Place(fixture.Me, KittyPool, VCardRules.WorldSpot);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        var mine = fixture.Place(fixture.Me, Fire, Back(fixture.Me, 0));
        var theirs = fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, Rancid).Accepted);
        DecisionRequest? asked = null;
        for (var guard = 0; guard < 20 && asked is null; guard++)
        {
            asked = fixture.State.PendingDecisions.FirstOrDefault(open => open.Options.Any(option => option.Id == VCardEffectFixture.Option(mine)));
            if (asked is null)
                Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.PriorityPlayer }).Accepted);
        }

        Assert.NotNull(asked);
        Assert.Equal(fixture.Me, asked!.Player);
        Assert.Equal(new[] { VCardEffectFixture.Option(mine), VCardEffectFixture.Option(theirs) }.Order(), asked.Options.Select(option => option.Id).Order());
        Restore(fixture);
        Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(fixture.State.PendingDecisions.Single().Id, [VCardEffectFixture.Option(theirs)])).Accepted);
        Settle(fixture);
        Assert.Equal((0, 1), (fixture.PowerLevel(fixture.Card(mine.Id)), fixture.PowerLevel(fixture.Card(theirs.Id))));
    }

    private static void Evolve(VCardEffectFixture fixture, CardInstance lower, string higher)
    {
        var card = fixture.InHand(fixture.Me, higher);
        var offers = fixture.Rules.GetLegalActions(fixture.State, fixture.Me).Select(offer => offer.Action).OfType<PlayCardAction>()
            .Where(offer => offer.Card == card).ToList();
        var play = offers.FirstOrDefault(offer => offer.Targets.Contains(lower.Id)) ?? offers.Single(offer => offer.Targets.Count == 0);
        Assert.True(fixture.Engine.Submit(play).Accepted);
    }

    [Theory]
    [InlineData(11UL)]
    [InlineData(12UL)]
    [InlineData(13UL)]
    [InlineData(14UL)]
    public void ClumsyTotlessPumpsTheLeftMostBackstageVtOnSuccessAndTheRightMostOnFail(ulong seed)
    {
        var fixture = new VCardEffectFixture([Clumsy, Monarch, MonarchNine], [], seed: seed);
        var active = fixture.Place(fixture.Me, Water, Active(fixture.Me));
        var left = fixture.Place(fixture.Me, Clumsy, Back(fixture.Me, 0));
        var monarch = fixture.Place(fixture.Me, Monarch, Back(fixture.Me, 1));
        var right = fixture.Place(fixture.Me, Water, Back(fixture.Me, 3));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var sequence = fixture.State.RandomOutcomes.Recent.LastOrDefault()?.Sequence ?? 0;
        Evolve(fixture, monarch, MonarchNine);
        Settle(fixture);
        var flips = fixture.State.RandomOutcomes.Recent.Where(outcome => outcome.Sequence > sequence).ToList();
        var success = Assert.Single(flips).Results.Single() == 1;
        Assert.Equal((success ? 1 : 0, success ? 0 : 1, 0), (fixture.PowerLevel(fixture.Card(left.Id)), fixture.PowerLevel(fixture.Card(right.Id)),
            fixture.PowerLevel(fixture.Card(active.Id))));
    }

    [Fact]
    public void GymBroShotoPumpsTheActiveVtWhenABolsterOfYoursIsDiscardedByBlocking()
    {
        foreach (var bolster in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Shoto], [PyroPup]);
            var active = fixture.Place(fixture.Me, Water, Active(fixture.Me));
            fixture.Place(fixture.Me, Shoto, Back(fixture.Me, 0));
            var guarded = fixture.Place(fixture.Me, Water, Back(fixture.Me, 1));
            if (bolster)
                guarded.Counters.Add(new Counter(VCardTokens.Bolster, 1));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Opponent);
            Assert.True(fixture.Play(fixture.Opponent, PyroPup).Accepted); // "-1 PL to target Backstage VT"
            var asked = fixture.State.PendingDecisions.Single();
            Restore(fixture);
            Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(fixture.State.PendingDecisions.Single().Id, [VCardEffectFixture.Option(guarded)])).Accepted);
            Settle(fixture);
            Assert.Equal((bolster ? 0 : -1, 0), (fixture.PowerLevel(fixture.Card(guarded.Id)), fixture.Card(guarded.Id).CounterTotal(VCardTokens.Bolster)));
            Assert.Equal(bolster ? 2 : 0, fixture.PowerLevel(fixture.Card(active.Id)));
        }
    }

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

    [Fact]
    public void PetalPalsHitsThreeOpposingVtsWhenTheOpponentReshufflesAndNotOnItsOwnersReshuffle()
    {
        foreach (var whose in new[] { "theirs", "mine" })
        {
            var fixture = new VCardEffectFixture([PetalPals], []);
            fixture.Place(fixture.Me, PetalPals, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var theirs = new[]
            {
                fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent)), fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 0)),
                fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 1)),
            };
            fixture.ToMain(fixture.Me);
            Restore(fixture);
            EmptyDeck(fixture, whose == "theirs" ? fixture.Opponent : fixture.Me);
            fixture.ToMain(whose == "theirs" ? fixture.Opponent : fixture.Me); // the Draw Phase finds no card (8.2.10.1)
            Settle(fixture);
            Assert.All(theirs, vt => Assert.Equal(whose == "theirs" ? -1 : 0, fixture.PowerLevel(fixture.Card(vt.Id))));
        }
    }

    // ------------------------------------------------------------------ kept lines

    [Fact]
    public void HeaveniteMakesBothPlayersDiscardOneOfTheirChoiceAtTheEndOfThatTurnYouFirst()
    {
        var fixture = new VCardEffectFixture([Heavenite], []);
        var heavenite = fixture.Place(fixture.Me, Heavenite, VCardRules.MascotSpot(fixture.Me));
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        Assert.True(Lock(fixture, heavenite).Accepted); // a Lock is a turn action of your own turn (6.2.2.2g)
        Settle(fixture);
        var (mine, theirs) = (fixture.Hand(fixture.Me).Count, fixture.Hand(fixture.Opponent).Count);
        var askedPlayers = new List<PlayerId>();
        var turn = fixture.State.TurnNumber;
        for (var guard = 0; guard < 60 && askedPlayers.Count < 2; guard++)
        {
            if (fixture.State.PendingDecisions.FirstOrDefault() is { } open)
            {
                Assert.Contains("choose 1 card to discard from your hand", open.Prompt, StringComparison.Ordinal);
                Assert.Equal(turn, fixture.State.TurnNumber); // the end of this turn, not later
                Assert.All(open.Options, option => Assert.Equal(open.Player, fixture.Card(option.Card!.Value).Owner)); // own hand only
                askedPlayers.Add(open.Player);
                if (askedPlayers.Count == 1)
                    Restore(fixture);
                var request = fixture.State.PendingDecisions.Single();
                Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(request.Id, [request.Options[0].Id])).Accepted);
                continue;
            }

            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.PriorityPlayer }).Accepted);
        }

        Assert.Equal(new[] { fixture.Me, fixture.Opponent }, askedPlayers);
        Assert.Equal(mine - 1, fixture.Hand(fixture.Me).Count);
        Assert.Equal(theirs - 1, fixture.Hand(fixture.Opponent).Count);
        fixture.ToMain(fixture.Opponent);
        fixture.ToMain(fixture.Me); // once: the next turn ends without a question
        Assert.Empty(fixture.State.PendingDecisions);
    }

    // ------------------------------------------------------------------ Worlds

    [Fact]
    public void SpringPathOffersTwoCardsInEachPlayersAfterCombatPhaseOnlyWithOneOrLessPoints()
    {
        var fixture = new VCardEffectFixture([SpringPath], []);
        fixture.Place(fixture.Me, SpringPath, VCardRules.WorldSpot);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        fixture.State.Player(fixture.Opponent).Life = 2;
        Restore(fixture);
        var asked = new List<PlayerId>();
        var points = new Dictionary<PlayerId, long>();
        for (var guard = 0; guard < 2000 && fixture.State.TurnNumber <= 13; guard++)
        {
            if (fixture.State.PendingDecisions.FirstOrDefault() is { } open)
            {
                if (open.Kind == DecisionKind.YesNo && open.Prompt.Contains("draw 2 cards", StringComparison.Ordinal))
                {
                    asked.Add(open.Player);
                    points[open.Player] = fixture.State.Player(open.Player).Life;
                    var hand = fixture.Hand(open.Player).Count;
                    Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, ["yes"])).Accepted);
                    Assert.Equal(hand + 2, fixture.Hand(open.Player).Count);
                    continue;
                }

                var count = Math.Max(open.MinSelections, Math.Min(1, open.MaxSelections));
                Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, open.Options.Where(option => option.Enabled).Take(count).Select(option => option.Id).ToList())).Accepted);
                continue;
            }

            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.PriorityPlayer }).Accepted);
        }

        Assert.NotEmpty(asked);
        Assert.All(asked, player => Assert.True(points[player] <= 1));
        Assert.DoesNotContain(fixture.Opponent, asked); // two Points: not asked
    }

    [Fact]
    public void ChatblinKeepsOneCoinOfItsControllerThroughTheAfterCombatDiscard()
    {
        foreach (var mascot in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Chatblin], []);
            if (mascot)
                fixture.Place(fixture.Me, Chatblin, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            fixture.State.Player(fixture.Me).Resources.Set(VCardTokens.Coins, 3);
            fixture.State.Player(fixture.Opponent).Resources.Set(VCardTokens.Coins, 2);
            Restore(fixture);
            fixture.PassUntil(() => fixture.State.TurnNumber > 12 && fixture.State.Phase == VCardRules.PhaseMain, "the Main Phase after the first combat");
            Assert.Equal((mascot ? 1 : 0, 0), (fixture.State.Player(fixture.Me).Resources[VCardTokens.Coins], fixture.State.Player(fixture.Opponent).Resources[VCardTokens.Coins]));
        }
    }

    [Fact]
    public void CerberusReturnsOnlyTheVtWhoseChainTriggeredThisTurn()
    {
        foreach (var chained in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Cerberus, Linker, Shoto2], [], catalogue: VCardCatalog.Load());
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var partner = fixture.Place(fixture.Me, Shoto2, Back(fixture.Me, chained ? 0 : 3)); // the Linker lands left-most
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var linker = fixture.InHand(fixture.Me, Linker);
            Assert.True(fixture.Play(fixture.Me, Linker).Accepted); // Chain: adjacent to a Platinum VT or not
            Settle(fixture);
            Assert.True(IsVtSpot(fixture.Card(linker).Zone));
            Restore(fixture);
            Assert.True(fixture.Play(fixture.Me, Cerberus).Accepted);
            Settle(fixture); // "You may": yes
            Assert.Equal(chained ? ZoneKind.Hand : ZoneKind.Backstage, fixture.Card(linker).Zone.Kind);
            Assert.Equal(ZoneKind.Backstage, fixture.Card(partner.Id).Zone.Kind);
        }
    }

    private static bool IsVtSpot(ZoneId zone) => zone.Kind is ZoneKind.ActiveSpot or ZoneKind.Backstage;
}
