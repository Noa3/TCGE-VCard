// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Engineer V1, round 8: the Buffs a discarded VTuber takes with it, kept lines that remember a card or a spot, event heads -
/// each played in a real <see cref="MatchEngine"/> with a case where it must not happen.
/// </summary>
public sealed class VCardEffectTriggers5Round8Tests
{
    private const string Shoto = "vcard:fp-154";             // Platinum PL8 Passive: When a Bolster token is discarded from a VT you control, +2 PL to your Active VT.
    private const string Saiiren = "vcard:dc-153";           // Chaos PL8 Lock: Discard the highest PL VT you control. Invoke(2): ...
    private const string Maiden = "vcard:dc-205";            // Divine PL8 Lock: -1 PL to a different VT you control. Generate(1). Revive this VT.
    private const string Baobble = "vcard:aw-088";           // Grass Mascot: After you discard Food, Crit: +1 PL to a Backstage VT.
    private const string Dokiment = "vcard:dc-128";          // Chaos Mascot: Search your deck for a PL9 VT. If you play that PL9 VT this turn, you may discard the Active World.
    private const string Monarch = "vcard:rs-001";           // Water PL8
    private const string MonarchNine = "vcard:rs-002";       // its PL9
    private const string KittyPool = "vcard:fp-230";         // a World
    private const string Bun = "vcard:dc-228";               // Divine Mascot: For each Revive you have triggered this turn, reveal the top 2 cards ... Add 1 revealed card to your hand and shuffle the rest back.
    private const string TheAtrium = "vcard:fp-231";         // Grass World: At the start of a player's turn, if that player has more than 7 cards ..., that player targets a Backstage VT and Crits. On success, Feed that VT. On fail, Decay that VT.
    private const string Tomaniac = "vcard:aw-128";          // Grass Mascot: Remove all Food from a VT. +1 PL to that VT for every two Food removed.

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

    private static void AnswerFirst(VCardEffectFixture fixture, Func<DecisionRequest, string[]>? pick = null)
    {
        for (var guard = 0; guard < 12 && fixture.State.PendingDecisions.FirstOrDefault() is { } open; guard++)
            fixture.Answer(pick?.Invoke(open) ?? (open.Kind == DecisionKind.YesNo ? ["no"] : [open.Options.First(option => option.Enabled).Id]));
    }

    private static long Sequence(VCardEffectFixture fixture) => fixture.State.RandomOutcomes.Recent.LastOrDefault()?.Sequence ?? 0;

    // ------------------------------------------------------------------ Buffs discarded with their VT

    [Fact]
    public void GymBroShotoPumpsTheActiveVtWhenABolsteredVtOfYoursIsDiscardedByAnEffect()
    {
        foreach (var bolster in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Shoto, Saiiren], []);
            var active = fixture.Place(fixture.Me, Water, Active(fixture.Me));
            fixture.Place(fixture.Me, Shoto, Back(fixture.Me, 0));
            var saiiren = fixture.Place(fixture.Me, Saiiren, Back(fixture.Me, 1));
            var doomed = fixture.Place(fixture.Me, Water, Back(fixture.Me, 2));
            doomed.Counters.Add(new Counter(VCardTokens.PowerLevel, 3)); // the highest PL VT
            if (bolster)
                doomed.Counters.Add(new Counter(VCardTokens.Bolster, 1));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            Assert.True(Lock(fixture, saiiren).Accepted);
            Restore(fixture);
            AnswerFirst(fixture);
            Settle(fixture);
            Assert.Equal(ZoneKind.Graveyard, fixture.Card(doomed.Id).Zone.Kind);
            Assert.Equal(bolster ? 2 : 0, fixture.PowerLevel(fixture.Card(active.Id)));
        }
    }

    [Fact]
    public void GymBroShotoDoesNothingWhenTheBolsteredVtIsRevived()
    {
        var fixture = new VCardEffectFixture([Shoto, Maiden], []);
        var active = fixture.Place(fixture.Me, Water, Active(fixture.Me));
        fixture.Place(fixture.Me, Shoto, Back(fixture.Me, 0));
        var maiden = fixture.Place(fixture.Me, Maiden, Back(fixture.Me, 1));
        var other = fixture.Place(fixture.Me, Water, Back(fixture.Me, 2));
        maiden.Counters.Add(new Counter(VCardTokens.Bolster, 1));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        Assert.True(Lock(fixture, maiden).Accepted);
        AnswerFirst(fixture, open => open.Options.Any(option => option.Id == VCardEffectFixture.Option(other))
            ? [VCardEffectFixture.Option(other)] : [open.Options.First(option => option.Enabled).Id]);
        Settle(fixture);
        Assert.Equal(ZoneKind.Library, fixture.Card(maiden.Id).Zone.Kind); // Revived: shuffled into the deck, not discarded
        Assert.Equal((0, -1), (fixture.PowerLevel(fixture.Card(active.Id)), fixture.PowerLevel(fixture.Card(other.Id))));
    }

    [Fact]
    public void GymBroShotoAtTheAfterCombatDiscardOfABolsteredActiveVt()
    {
        var fixture = new VCardEffectFixture([Shoto], []);
        var active = fixture.Place(fixture.Me, Water, Active(fixture.Me));
        active.Counters.Add(new Counter(VCardTokens.Bolster, 1));
        var shoto = fixture.Place(fixture.Me, Shoto, Back(fixture.Me, 0));
        var back = fixture.Place(fixture.Me, Water, Back(fixture.Me, 1));
        var theirs = fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        theirs.Counters.Add(new Counter(VCardTokens.PowerLevel, 5));
        fixture.ToMain(fixture.Me);
        fixture.PassUntil(() => fixture.State.TurnNumber > 2 * 6 && fixture.State.Phase == VCardRules.PhaseMain, "the first Main Phase after combat");
        // The lead's reading (r1223): 7.4.1.2 moves the left-most Backstage VT up "immediately", so what 7.4.1.1 triggered resolves
        // with the new Active VT there (Shoto itself here), like every other discard trigger of that step: it gets the +2.
        Assert.Equal(ZoneKind.Graveyard, fixture.Card(active.Id).Zone.Kind);
        Assert.Equal((ZoneKind.ActiveSpot, 2), (fixture.Card(shoto.Id).Zone.Kind, fixture.PowerLevel(fixture.Card(shoto.Id))));
        Assert.Equal(0, fixture.PowerLevel(fixture.Card(back.Id)));
    }

    // ------------------------------------------------------------------ "After you discard Food"

    [Theory]
    [InlineData(11UL)]
    [InlineData(12UL)]
    public void BaobbleBuddyCritsOnceWhenAFedVtOfYoursIsDiscardedByAnEffect(ulong seed)
    {
        foreach (var food in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Baobble, Saiiren], [], seed: seed);
            fixture.Place(fixture.Me, Baobble, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var saiiren = fixture.Place(fixture.Me, Saiiren, Back(fixture.Me, 0));
            var doomed = fixture.Place(fixture.Me, Water, Back(fixture.Me, 1));
            doomed.Counters.Add(new Counter(VCardTokens.PowerLevel, 3));
            if (food)
                doomed.Counters.Add(new Counter(VCardTokens.Food, 2)); // two tokens, one event
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var sequence = Sequence(fixture);
            Assert.True(Lock(fixture, saiiren).Accepted);
            Restore(fixture);
            AnswerFirst(fixture, open => open.Options.Any(option => option.Id == VCardEffectFixture.Option(saiiren))
                ? [VCardEffectFixture.Option(saiiren)] : open.Kind == DecisionKind.YesNo ? ["no"] : [open.Options.First(option => option.Enabled).Id]);
            Settle(fixture);
            var flips = fixture.State.RandomOutcomes.Recent.Where(outcome => outcome.Sequence > sequence).ToList();
            Assert.Equal(food ? 1 : 0, flips.Count);
            var success = food && flips[0].Results.Single() == 1;
            Assert.Equal(success ? 1 : 0, fixture.PowerLevel(fixture.Card(saiiren.Id)));
        }
    }

    [Fact]
    public void BaobbleBuddyIgnoresFoodTheOpponentRemoves()
    {
        var fixture = new VCardEffectFixture([Baobble], [Tomaniac]);
        fixture.Place(fixture.Me, Baobble, VCardRules.MascotSpot(fixture.Me));
        var tomaniac = fixture.Place(fixture.Opponent, Tomaniac, VCardRules.MascotSpot(fixture.Opponent));
        var fed = fixture.Place(fixture.Me, Water, Active(fixture.Me));
        fed.Counters.Add(new Counter(VCardTokens.Food, 2));
        fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Opponent);
        var sequence = Sequence(fixture);
        Assert.True(Lock(fixture, tomaniac).Accepted); // "Remove all Food from a VT": the opponent names my Active VT
        AnswerFirst(fixture, open => open.Options.Any(option => option.Id == VCardEffectFixture.Option(fed))
            ? [VCardEffectFixture.Option(fed)] : [open.Options.First(option => option.Enabled).Id]);
        Settle(fixture);
        Assert.Equal(0, fixture.Card(fed.Id).CounterTotal(VCardTokens.Food)); // the opponent's effect removed it
        Assert.Empty(fixture.State.RandomOutcomes.Recent.Where(outcome => outcome.Sequence > sequence));
    }

    // ------------------------------------------------------------------ kept lines that remember a card

    [Fact]
    public void JovialDokimentAsksForTheWorldOnlyWhenTheSearchedPl9IsPlayedThatTurn()
    {
        foreach (var play in new[] { "that", "other", "none" })
        {
            var fixture = new VCardEffectFixture([Dokiment, Monarch, MonarchNine, KittyPool, Water], []);
            var world = fixture.Place(fixture.Me, KittyPool, VCardRules.WorldSpot);
            var monarch = fixture.Place(fixture.Me, Monarch, Back(fixture.Me, 0));
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var nine = fixture.InHand(fixture.Me, MonarchNine);
            fixture.Engine.Runtime.MoveCard(nine, Library(fixture.Me)); // the only PL9, in the deck for the search
            Assert.True(fixture.Play(fixture.Me, Dokiment).Accepted);
            AnswerFirst(fixture);
            Settle(fixture);
            Assert.Equal(ZoneKind.Hand, fixture.Card(nine).Zone.Kind);
            Restore(fixture);
            if (play == "that")
            {
                var offers = fixture.Rules.GetLegalActions(fixture.State, fixture.Me).Select(offer => offer.Action).OfType<PlayCardAction>()
                    .Where(offer => offer.Card == nine).ToList();
                Assert.True(fixture.Engine.Submit(offers.FirstOrDefault(offer => offer.Targets.Contains(monarch.Id)) ?? offers.First()).Accepted);
            }
            else if (play == "other")
                Assert.True(fixture.Play(fixture.Me, Water).Accepted);
            AnswerFirst(fixture, open => open.Prompt.Contains("Active World", StringComparison.Ordinal) ? ["yes"] : [open.Options.First(option => option.Enabled).Id]);
            Settle(fixture);
            Assert.Equal(play == "that" ? ZoneKind.Graveyard : ZoneKind.WorldZone, fixture.Card(world.Id).Zone.Kind);
        }
    }

    [Fact]
    public void JovialDokimentKeepsNothingWhenTheSearchFindsNothingAndAsksNothingWithoutAWorld()
    {
        foreach (var found in new[] { false, true })
        {
            var fixture = new VCardEffectFixture([Dokiment, Monarch, MonarchNine], []);
            var monarch = fixture.Place(fixture.Me, Monarch, Back(fixture.Me, 0));
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var nine = fixture.InHand(fixture.Me, MonarchNine);
            if (found)
                fixture.Engine.Runtime.MoveCard(nine, Library(fixture.Me));
            Assert.True(fixture.Play(fixture.Me, Dokiment).Accepted);
            AnswerFirst(fixture);
            Settle(fixture);
            var offers = fixture.Rules.GetLegalActions(fixture.State, fixture.Me).Select(offer => offer.Action).OfType<PlayCardAction>()
                .Where(offer => offer.Card == nine).ToList();
            Assert.True(fixture.Engine.Submit(offers.FirstOrDefault(offer => offer.Targets.Contains(monarch.Id)) ?? offers.First()).Accepted);
            Assert.DoesNotContain(fixture.State.PendingDecisions, open => open.Prompt.Contains("Active World", StringComparison.Ordinal));
            Settle(fixture);
            Assert.Equal(ZoneKind.Backstage, fixture.Card(nine).Zone.Kind);
        }
    }

    // ------------------------------------------------------------------ "For each Revive you have triggered this turn"

    [Fact]
    public void BunRevealsTwoCardsPerReviveThisTurnAndAddsOne()
    {
        foreach (var revives in new[] { 2, 0 })
        {
            var fixture = new VCardEffectFixture([Bun, Maiden, Maiden], []);
            var bun = fixture.Place(fixture.Me, Bun, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var maidens = new[] { fixture.Place(fixture.Me, Maiden, Back(fixture.Me, 0)), fixture.Place(fixture.Me, Maiden, Back(fixture.Me, 1)) };
            fixture.Place(fixture.Me, Water, Back(fixture.Me, 2));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            foreach (var maiden in maidens.Take(revives))
            {
                Assert.True(Lock(fixture, maiden).Accepted);
                AnswerFirst(fixture);
                Settle(fixture);
                Assert.Equal(ZoneKind.Library, fixture.Card(maiden.Id).Zone.Kind);
            }

            var (hand, deck) = (fixture.Hand(fixture.Me).Count, fixture.Zone(Library(fixture.Me)).Count);
            Assert.True(Lock(fixture, bun).Accepted);
            if (revives == 0)
            {
                Settle(fixture);
                Assert.Equal((hand, deck), (fixture.Hand(fixture.Me).Count, fixture.Zone(Library(fixture.Me)).Count));
                continue;
            }

            var asked = fixture.Question(); // the four revealed cards: one to the hand
            Assert.Equal((fixture.Me, 2 * revives), (asked.Player, asked.Options.Count(option => option.Enabled)));
            Restore(fixture);
            fixture.Answer(fixture.State.PendingDecisions.Single().Options.First(option => option.Enabled).Id);
            Settle(fixture);
            Assert.Equal((hand + 1, deck - 1), (fixture.Hand(fixture.Me).Count, fixture.Zone(Library(fixture.Me)).Count));
        }
    }

    // ------------------------------------------------------------------ The Atrium

    [Theory]
    [InlineData(11UL, true)]
    [InlineData(12UL, true)]
    [InlineData(13UL, false)]
    [InlineData(14UL, false)]
    public void TheAtriumMakesAPlayerWithMoreThanSevenCardsTargetABackstageVtAndCrit(ulong seed, bool own)
    {
        foreach (var crowded in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([TheAtrium], [], seed: seed);
            fixture.Place(fixture.Me, TheAtrium, VCardRules.WorldSpot);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var mine = fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            var theirs = fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 0));
            fixture.ToMain(fixture.Opponent);
            var target = crowded ? 7 : 6; // the Draw Phase adds one: more than 7 at the start of the turn only when crowded
            while (fixture.Hand(fixture.Me).Count < target + 1)
                fixture.Engine.Runtime.MoveCard(fixture.Zone(Library(fixture.Me)).First(), ZoneId.Of(ZoneKind.Hand, fixture.Me));
            while (fixture.Hand(fixture.Me).Count > target + 1)
                fixture.Engine.Runtime.MoveCard(fixture.Hand(fixture.Me).First(), Library(fixture.Me));
            var sequence = Sequence(fixture);
            DecisionRequest? asked = null;
            for (var guard = 0; guard < 40 && asked is null && !(fixture.State.ActivePlayer == fixture.Me && fixture.State.Phase == VCardRules.PhaseMain); guard++)
            {
                asked = fixture.State.PendingDecisions.FirstOrDefault();
                if (asked is null)
                    Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.PriorityPlayer }).Accepted);
            }

            if (!crowded)
            {
                Assert.Null(asked);
                continue;
            }

            Assert.NotNull(asked);
            Assert.Equal(fixture.Me, asked!.Player); // the player whose turn it is, not the World's owner by default
            Assert.Contains(asked.Options, option => option.Id == VCardEffectFixture.Option(theirs)); // either board
            Restore(fixture);
            var chosen = own ? mine : theirs;
            fixture.Answer(VCardEffectFixture.Option(chosen));
            Settle(fixture);
            var flip = fixture.State.RandomOutcomes.Recent.Where(outcome => outcome.Sequence > sequence).ToList();
            Assert.Single(flip);
            var success = flip[0].Results.Single() == 1;
            // 8.2.6.1 / 8.2.7.1: Food only on the player's own VT, Decay only on the other player's.
            Assert.Equal(success && own ? 1 : 0, fixture.Card(chosen.Id).CounterTotal(VCardTokens.Food));
            Assert.Equal(!success && !own ? 1 : 0, fixture.Card(chosen.Id).CounterTotal(VCardTokens.Decay));
        }
    }
}
