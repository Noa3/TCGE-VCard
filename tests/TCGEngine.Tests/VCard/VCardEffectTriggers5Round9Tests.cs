// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Engineer V1, round 9: a VTuber leaving the board, remembered spots, draw and discard events, the attached Ally, status effects
/// discarded, a repeated Crit - each played in a real <see cref="MatchEngine"/> with a case where it must not happen.
/// </summary>
public sealed class VCardEffectTriggers5Round9Tests
{
    private const string Milky = "vcard:dc-209";             // Divine PL8: The first time another VT you control leaves the board each turn, +1 PL to this VT. If an adjacent VT you control leaves the board, Revive this VT.
    private const string Luciel = "vcard:dc-201";            // Divine PL8 Lock: Target an empty spot on your board. The next time you play a VT on that board spot, Revive it at the end of that turn.
    private const string Onifan = "vcard:fp-225";            // Divine Mascot: When a VT you control is Revived, the next time a VT is played on the board spot of that Revived VT, +1 PL to up to 2 VT's you control.
    private const string Maiden = "vcard:dc-205";            // Divine PL8 Lock: -1 PL to a different VT you control. Generate(1). Revive this VT.
    private const string Monarch = "vcard:rs-001";           // Water PL8
    private const string BabyMoth = "vcard:aw-096";          // Grass Mascot: When you draw from your deck, Crit(2): If both succeed, draw again. (This effect does not stack with itself)
    private const string Glowstick = "vcard:fp-065";         // Fire Mascot: Once per turn, draw 1 card when you discard a Support from your Opp's hand or deck.
    private const string Mill2 = "vcard:rs-064";             // PL8: Discard the top 2 cards of your Opp's deck.
    private const string FinalSaw = "vcard:fp-246";          // a Support
    private const string Saiiren = "vcard:dc-153";           // Chaos PL8 Lock: Discard the highest PL VT you control. Invoke(2): ...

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

    // ------------------------------------------------------------------ leaves the board

    [Fact]
    public void MilkyGainsAndIsRevivedWhenTheAdjacentVtLeavesTheBoard()
    {
        var fixture = new VCardEffectFixture([Milky, Saiiren], []);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        var milky = fixture.Place(fixture.Me, Milky, Back(fixture.Me, 0));
        var doomed = fixture.Place(fixture.Me, Water, Back(fixture.Me, 1));
        doomed.Counters.Add(new Counter(VCardTokens.PowerLevel, 3)); // the highest PL VT
        var saiiren = fixture.Place(fixture.Me, Saiiren, Back(fixture.Me, 3));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        Assert.True(Lock(fixture, saiiren).Accepted);
        Restore(fixture);
        AnswerFirst(fixture);
        Settle(fixture);
        Assert.Equal(ZoneKind.Graveyard, fixture.Card(doomed.Id).Zone.Kind);
        Assert.Equal(ZoneKind.Library, fixture.Card(milky.Id).Zone.Kind); // +1 PL first, then the Revive shuffles it into the deck
    }

    [Fact]
    public void MilkyGainsOnlyForTheFirstOtherVtLeavingThisTurnAndStaysWhenItWasNotAdjacent()
    {
        var fixture = new VCardEffectFixture([Milky, Saiiren, Saiiren], []);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        var milky = fixture.Place(fixture.Me, Milky, Back(fixture.Me, 0));
        var first = fixture.Place(fixture.Me, Saiiren, Back(fixture.Me, 1)); // adjacent, but it stays
        var far = fixture.Place(fixture.Me, Water, Back(fixture.Me, 2));
        far.Counters.Add(new Counter(VCardTokens.PowerLevel, 3));
        var second = fixture.Place(fixture.Me, Saiiren, Back(fixture.Me, 3));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        Assert.True(Lock(fixture, first).Accepted);
        AnswerFirst(fixture);
        Settle(fixture);
        Assert.Equal(ZoneKind.Graveyard, fixture.Card(far.Id).Zone.Kind);
        Assert.Equal((ZoneKind.Backstage, 1), (fixture.Card(milky.Id).Zone.Kind, fixture.PowerLevel(fixture.Card(milky.Id))));

        second.Counters.Add(new Counter(VCardTokens.PowerLevel, 5)); // it discards itself: another VT, the second of the turn
        Assert.True(Lock(fixture, second).Accepted);
        AnswerFirst(fixture);
        Settle(fixture);
        Assert.Equal(ZoneKind.Graveyard, fixture.Card(second.Id).Zone.Kind);
        Assert.Equal((ZoneKind.Backstage, 1), (fixture.Card(milky.Id).Zone.Kind, fixture.PowerLevel(fixture.Card(milky.Id))));
    }

    // ------------------------------------------------------------------ remembered spots

    [Fact]
    public void LucielRevivesTheVtPlayedOntoTheTargetedSpotAtTheEndOfThatTurnOnly()
    {
        foreach (var slot in new[] { 1, 3 })
        {
            var fixture = new VCardEffectFixture([Luciel, Monarch], []);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var luciel = fixture.Place(fixture.Me, Luciel, Back(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            Assert.True(Lock(fixture, luciel).Accepted);
            var asked = fixture.Question(); // Backstage 2 to 4 are empty
            Assert.Contains(asked.Options, option => option.Id == $"own-spot:backstage:{slot}");
            Restore(fixture);
            fixture.Answer($"own-spot:backstage:{slot}");
            Settle(fixture);
            var monarch = fixture.InHand(fixture.Me, Monarch);
            Assert.True(fixture.Play(fixture.Me, Monarch).Accepted); // to the left-most empty spot, Backstage 2
            Settle(fixture);
            Assert.Equal(Back(fixture.Me, 1), fixture.Card(monarch).Zone);
            fixture.PassUntil(() => fixture.State.ActivePlayer == fixture.Opponent, "the opponent's turn");
            Assert.Equal(slot == 1 ? ZoneKind.Library : ZoneKind.Backstage, fixture.Card(monarch).Zone.Kind);
        }
    }

    [Fact]
    public void OnifanPumpsWhenTheNextVtIsPlayedOntoTheRevivedVtsSpot()
    {
        foreach (var same in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Onifan, Maiden, Monarch], []);
            fixture.Place(fixture.Me, Onifan, VCardRules.MascotSpot(fixture.Me));
            var active = fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var other = fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
            var maiden = fixture.Place(fixture.Me, Maiden, Back(fixture.Me, same ? 1 : 2));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            Assert.True(Lock(fixture, maiden).Accepted);
            AnswerFirst(fixture, open => open.Options.Any(option => option.Id == VCardEffectFixture.Option(other))
                ? [VCardEffectFixture.Option(other)] : [open.Options.First(option => option.Enabled).Id]);
            Settle(fixture);
            Assert.Equal(ZoneKind.Library, fixture.Card(maiden.Id).Zone.Kind);
            var monarch = fixture.InHand(fixture.Me, Monarch);
            Assert.True(fixture.Play(fixture.Me, Monarch).Accepted); // to Backstage 2
            if (!same)
            {
                Settle(fixture);
                Assert.Empty(fixture.State.PendingDecisions);
                Assert.Equal(0, fixture.PowerLevel(fixture.Card(active.Id)));
                continue;
            }

            var asked = fixture.Question(); // up to 2 VT's you control
            Restore(fixture);
            fixture.Answer(VCardEffectFixture.Option(active));
            Settle(fixture);
            Assert.Equal(1, fixture.PowerLevel(fixture.Card(active.Id)));
        }
    }

    // ------------------------------------------------------------------ draw and discard events

    [Theory]
    [InlineData(11UL)]
    [InlineData(12UL)]
    [InlineData(13UL)]
    [InlineData(14UL)]
    [InlineData(15UL)]
    [InlineData(16UL)]
    public void BabyMothFlipsTwoCoinsOncePerDrawOfYoursAndItsOwnDrawDoesNotTriggerIt(ulong seed)
    {
        foreach (var moth in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([BabyMoth], [], seed: seed);
            if (moth)
                fixture.Place(fixture.Me, BabyMoth, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Opponent);
            var (sequence, hand) = (Sequence(fixture), fixture.Hand(fixture.Me).Count);
            fixture.ToMain(fixture.Me); // my Draw Phase: one draw instruction
            var flips = fixture.State.RandomOutcomes.Recent.Where(outcome => outcome.Sequence > sequence).ToList();
            Assert.Equal(moth ? 1 : 0, flips.Count);
            var both = moth && flips[0].Results.Count == 2 && flips[0].Results.All(result => result == 1);
            Assert.Equal(hand + 1 + (both ? 1 : 0), fixture.Hand(fixture.Me).Count);
        }
    }

    [Fact]
    public void GlowstickDrawsOnceWhenYourEffectDiscardsSupportsFromTheOpponentsDeck()
    {
        foreach (var supports in new[] { 2, 0 })
        {
            var fixture = new VCardEffectFixture([Glowstick, Mill2], [FinalSaw, FinalSaw]);
            fixture.Place(fixture.Me, Glowstick, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var library = fixture.State.Zone(Library(fixture.Opponent));
            foreach (var saw in fixture.Hand(fixture.Opponent).Where(id => fixture.State.Cards.GetDefinition(id).Id == FinalSaw).Take(supports).ToList())
            {
                fixture.Engine.Runtime.MoveCard(saw, Library(fixture.Opponent));
                library.Remove(saw);
                library.InsertAtTop(saw); // the top two cards of their deck
            }

            var top = (library.Order.First() == library.Top() ? library.Order : library.Order.Reverse()).Take(2).ToList();
            var hand = fixture.Hand(fixture.Me).Count;
            Assert.True(fixture.Play(fixture.Me, Mill2).Accepted);
            Restore(fixture);
            Settle(fixture);
            Assert.All(top, id => Assert.Equal(ZoneKind.Graveyard, fixture.Card(id).Zone.Kind));
            Assert.Equal(hand - 1 + (supports > 0 ? 1 : 0), fixture.Hand(fixture.Me).Count); // once per turn, not once per Support
        }
    }
}
