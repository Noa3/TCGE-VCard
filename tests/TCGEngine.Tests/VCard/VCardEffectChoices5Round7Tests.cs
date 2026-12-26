// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round r1223, round 7 (choices5): the last cards of the lead's List V2, each on its real card in a real
/// <see cref="MatchEngine"/>, with the case where nothing may happen, and a snapshot taken while each new question is open.
/// </summary>
public sealed class VCardEffectChoices5Round7Tests
{
    private const string Zentreya = "vcard:fp-094";   // Fire PL8: At the start of your turn, you may Fuel: Reveal the top 3 ... Draw any Worlds and Boosts revealed, return the rest to the top or bottom ...
    private const string K9kuro = "vcard:dc-049";     // Fire PL8 Snap: Discard a PL9 VT you control. If the discarded VT was Fire, draw 1 card. Erupt: ...
    private const string Woodchat = "vcard:dc-012";   // Water Mascot Lock: Discard the Active World. If the discarded World was not Water, Low Tide: +1 PL to 2 Backstage VT's. High Tide: ...
    private const string Fire9 = "vcard:rs-050";      // Fire PL9, evolves from rs-049
    private const string Fire8 = "vcard:rs-049";      // Fire PL8
    private const string Water9 = "vcard:rs-002";     // Water PL9
    private const string WaterWorld = "vcard:aw-214"; // Crystal Cove
    private const string ElectricWorld = "vcard:aw-215"; // Cosmic Lighthouse
    private const string Boost = "vcard:rs-180";      // a Boost
    private const string CyanideChan = "vcard:rs-181"; // an Ally
    private const string Water = VCardEffectFixture.WaterFiller;
    private const string Fire = VCardEffectFixture.FireFiller;

    private static ZoneId Library(PlayerId player) => ZoneId.Of(ZoneKind.Library, player);

    private static ZoneId Pile(PlayerId player) => ZoneId.Of(ZoneKind.Graveyard, player);

    private static ZoneId Hand(PlayerId player) => ZoneId.Of(ZoneKind.Hand, player);

    private static ActivateAbilityAction LockOf(CardInstance card) =>
        new() { Card = card.Id, AbilityId = VCardRules.LockAbilityId, Player = card.Controller };

    private static List<string> Deep(string filler, params string[] cards) => Enumerable.Repeat(filler, 10).Concat(cards).ToList();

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
        var restored = fixture.Question();
        Assert.Equal(question.Id, restored.Id);
        Assert.Equal(question.Player, restored.Player);
        Assert.Equal(question.Options.Select(option => option.Id), restored.Options.Select(option => option.Id));
        return restored;
    }

    private static CardInstance Attach(VCardEffectFixture fixture, PlayerId player, string ally, CardInstance host)
    {
        var slot = host.Zone.Kind == ZoneKind.ActiveSpot ? 0 : host.Zone.Slot + 1;
        var zone = ZoneId.OfSlot(ZoneKind.AttachedSupport, player, slot);
        if (!fixture.State.TryGetZone(zone, out _))
            fixture.State.RegisterZone(zone);
        var card = fixture.Place(player, ally, zone);
        card.AttachedTo = host.Id;
        return card;
    }

    /// <summary>Passes until the round's combat (7.0) has been fought and its After Combat Phase answered.</summary>
    private static void ToCombat(VCardEffectFixture fixture)
    {
        var target = 1 + 2 * VCardFormat.Standard.TurnsPerRound;
        for (var guard = 0; guard < 400 && fixture.State.TurnNumber < target; guard++)
        {
            if (VCardQuestions.AnswerAll(fixture.Engine) > 0)
                continue;
            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.ActivePlayer }).Accepted);
        }

        VCardQuestions.AnswerAll(fixture.Engine);
    }

    /// <summary>Passes and answers every other question until <paramref name="card"/>'s own question is open.</summary>
    private static DecisionRequest PassUntilAsked(VCardEffectFixture fixture, string card)
    {
        for (var guard = 0; guard < 600; guard++)
        {
            if (fixture.State.PendingDecisions.FirstOrDefault() is { } open)
            {
                if (open.Prompt.StartsWith(card + ":", StringComparison.Ordinal))
                    return open;
                var count = Math.Max(open.MinSelections, Math.Min(1, open.MaxSelections));
                Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id,
                    open.Options.Where(option => option.Enabled).Take(count).Select(option => option.Id).ToList())).Accepted);
                continue;
            }

            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.ActivePlayer }).Accepted);
        }

        throw new InvalidOperationException($"{card} never asked.");
    }


    /// <summary>The opponent plays the offered Reinforcement; whoever holds priority then passes, so it resolves.</summary>
    private static void Respond(VCardEffectFixture fixture, string reinforcement)
    {
        Assert.Equal(fixture.Opponent, fixture.State.PriorityPlayer);
        var offer = fixture.Rules.GetLegalActions(fixture.State, fixture.Opponent)
            .First(offer => offer.Action is PlayCardAction play && fixture.State.Cards.GetDefinition(play.Card).Id == reinforcement);
        Assert.True(fixture.Engine.Submit(offer.Action).Accepted);
        for (var guard = 0; guard < 8 && fixture.State.PendingDecisions.Count == 0
                            && fixture.Rules.GetLegalActions(fixture.State, fixture.State.PriorityPlayer) is { Count: > 0 } offers
                            && offers.Any(candidate => candidate.Label == "Pass"); guard++)
            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.PriorityPlayer }).Accepted);
    }

    private static ActivateAbilityAction LockOf(VCardEffectFixture fixture, CardInstance card) =>
        new() { Card = card.Id, AbilityId = VCardRules.LockAbilityId, Player = fixture.Me };

    /// <summary>The player's copy of <paramref name="cardId"/>, from the hand or the deck, put on top of the deck.</summary>
    private static CardInstance ToTop(VCardEffectFixture fixture, string cardId)
    {
        var from = new[] { Hand(fixture.Me), Library(fixture.Me) }.First(zone => fixture.Zone(zone).Any(id => fixture.State.Cards.GetDefinition(id).Id == cardId));
        var card = fixture.Zone(from).First(id => fixture.State.Cards.GetDefinition(id).Id == cardId);
        fixture.State.Zone(from).Remove(card);
        fixture.State.Zone(Library(fixture.Me)).InsertAtTop(card);
        fixture.Card(card).Zone = Library(fixture.Me);
        return fixture.Card(card);
    }

    private static CardInstance Under(VCardEffectFixture fixture, PlayerId player, string cardId, int slot)
    {
        var zone = ZoneId.OfSlot(ZoneKind.OutsideTheGame, player, slot);
        if (!fixture.State.TryGetZone(zone, out _))
            fixture.State.RegisterZone(zone);
        return fixture.Place(player, cardId, zone);
    }

    // ------------------------------------------------------------------------------------------ revealed cards placed together

    [Fact]
    public void ZentreyaFuelsAtTheStartOfTheTurnDrawsTheWorldsAndBoostsAndPutsTheRestTogetherInRevealedOrder()
    {
        foreach (var bottom in new[] { false, true })
        {
            var fixture = new VCardEffectFixture([Zentreya, CyanideChan, WaterWorld, Boost], []);
            var zentreya = fixture.Place(fixture.Me, Zentreya, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var ally = Attach(fixture, fixture.Me, CyanideChan, zentreya);
            fixture.ToMain(fixture.Me);

            var fuel = PassUntilAsked(fixture, "Eternal Flamed Zentreya");
            Assert.Equal(fixture.Me, fuel.Player);
            var library = fixture.State.Zone(Library(fixture.Me));
            var drawn = ToTop(fixture, bottom ? WaterWorld : Boost); // top: a World or a Boost, then two cards that stay
            var (rest, rest2) = (library.Order[1], library.Order[2]);
            fixture.Answer("yes");

            var where = RoundTrip(fixture);
            Assert.Equal(new[] { "top", "bottom" }, where.Options.Select(option => option.Id));
            fixture.Answer(bottom ? "bottom" : "top");
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(Pile(fixture.Me), fixture.Card(ally.Id).Zone); // Fuel discarded the Ally
            Assert.Equal(Hand(fixture.Me), fixture.Card(drawn.Id).Zone);
            var order = fixture.State.Zone(Library(fixture.Me)).Order;
            if (bottom)
                Assert.Equal(new[] { rest, rest2 }, order.TakeLast(2)); // still in revealed order, the first above the second
            else
                Assert.Equal(new[] { rest, rest2 }, order.Take(2));
        }
    }

    // ------------------------------------------------------------------------------------------ discard a PL9 VT; the discarded World

    [Fact]
    public void K9kuroDiscardsAWholePl9VtAndDrawsOnlyIfItWasFire()
    {
        foreach (var fire in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([K9kuro, Fire9, Fire8, Water9], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var lower = Under(fixture, fixture.Me, Fire8, 1);
            var fire9 = fixture.Place(fixture.Me, Fire9, VCardRules.BackstageSlot(fixture.Me, 0));
            var water9 = fixture.Place(fixture.Me, Water9, VCardRules.BackstageSlot(fixture.Me, 1));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var hand = fixture.Hand(fixture.Me).Count;

            Assert.True(fixture.Play(fixture.Me, K9kuro).Accepted);
            var which = RoundTrip(fixture);
            Assert.Equal(new[] { fire9, water9 }.Select(VCardEffectFixture.Option).Order(), which.Options.Select(option => option.Id).Order()); // PL8s are not PL9
            fixture.Answer(VCardEffectFixture.Option(fire ? fire9 : water9));
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(Pile(fixture.Me), fixture.Card((fire ? fire9 : water9).Id).Zone);
            Assert.Equal(fire ? Pile(fixture.Me) : ZoneId.OfSlot(ZoneKind.OutsideTheGame, fixture.Me, 1), fixture.Card(lower.Id).Zone);
            Assert.Equal(hand - 1 + (fire ? 1 : 0), fixture.Hand(fixture.Me).Count);
        }

        var none = new VCardEffectFixture([K9kuro], []);
        none.Place(none.Me, Water, VCardRules.ActiveSpot(none.Me));
        none.Place(none.Opponent, Fire, VCardRules.ActiveSpot(none.Opponent));
        none.ToMain(none.Me);
        Assert.True(none.Play(none.Me, K9kuro).Accepted);
        Assert.Empty(none.State.PendingDecisions);
    }

    [Fact]
    public void WoodchatsLowTideNeedsADiscardedWorldThatWasNotWater()
    {
        foreach (var world in new[] { ElectricWorld, WaterWorld, null })
        {
            var fixture = new VCardEffectFixture(world is null ? [Woodchat] : [Woodchat, world], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var mine = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
            var mine2 = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 1));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, 0));
            var woodchat = fixture.Place(fixture.Me, Woodchat, VCardRules.MascotSpot(fixture.Me));
            if (world is not null)
                fixture.Place(fixture.Me, world, VCardRules.WorldSpot);
            fixture.ToMain(fixture.Me); // the first turn of the round: Low Tide

            Assert.True(fixture.Engine.Submit(LockOf(fixture, woodchat)).Accepted);
            if (world == ElectricWorld)
            {
                var two = RoundTrip(fixture);
                Assert.Equal(new[] { mine, mine2, theirs }.Select(VCardEffectFixture.Option).Order(), two.Options.Select(option => option.Id).Order()); // any Backstage VT
                fixture.Answer(VCardEffectFixture.Option(mine), VCardEffectFixture.Option(theirs));
            }

            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Empty(fixture.State.Zone(VCardRules.WorldSpot).Order);
            var pumped = world == ElectricWorld ? 1 : 0;
            Assert.Equal((pumped, 0, pumped), (fixture.PowerLevel(fixture.Card(mine.Id)), fixture.PowerLevel(fixture.Card(mine2.Id)), fixture.PowerLevel(fixture.Card(theirs.Id))));
        }
    }

    // ------------------------------------------------------------------------------------------ order questions

    private const string Exposed = "vcard:rs-180";   // Boost: Reveal the top 2 cards of your Opp's deck, you may put them both on top or bottom in any order.
    private const string Freakbot = "vcard:aw-056";  // Mascot: When your Opp. plays an Ally, Surge: Look at the top X ... discard any number of them, then put the rest back on top in any order.

    [Fact]
    public void ExposedAsksOnceWhereBothRevealedCardsGoAndInWhichOrder()
    {
        foreach (var bottom in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Exposed], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var theirs = fixture.State.Zone(Library(fixture.Opponent));
            var (a, b) = (theirs.Order[0], theirs.Order[1]);

            Assert.True(fixture.Play(fixture.Me, Exposed).Accepted);
            var where = RoundTrip(fixture);
            Assert.Equal(fixture.Me, where.Player);
            Assert.Equal(new[] { $"bottom:{a.Value}:{b.Value}", $"bottom:{b.Value}:{a.Value}", $"top:{a.Value}:{b.Value}", $"top:{b.Value}:{a.Value}" },
                where.Options.Select(option => option.Id)); // the opponent's cards: the bottom first
            fixture.Answer(bottom ? $"bottom:{b.Value}:{a.Value}" : $"top:{b.Value}:{a.Value}");
            VCardQuestions.AnswerAll(fixture.Engine);
            var order = fixture.State.Zone(Library(fixture.Opponent)).Order;
            Assert.Equal(new[] { b, a }, bottom ? order.TakeLast(2) : order.Take(2));
            var (me, opponent) = (fixture.State.Player(fixture.Me).DisplayName, fixture.State.Player(fixture.Opponent).DisplayName);
            Assert.Contains(fixture.State.EventLines, line => line.Contains(bottom
                ? $"{me} puts the revealed cards at the bottom of {opponent}'s deck." : $"{me} puts the revealed cards back on top of {opponent}'s deck.", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void FreakbotLooksAtXDiscardsAnyAndOrdersTheRestOnTopInOneQuestionOnlyItsOwnerSees()
    {
        var fixture = new VCardEffectFixture([Freakbot], [CyanideChan]);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Me, Freakbot, VCardRules.MascotSpot(fixture.Me));
        var host = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Opponent);
        fixture.State.Player(fixture.Opponent).Life = 2; // Surge: X = 2 (3 Points would have won the match)
        var mine = fixture.State.Zone(Library(fixture.Me));
        var (x, y, z) = (mine.Order[0], mine.Order[1], mine.Order[2]);

        var played = fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Opponent, CyanideChan), Player = fixture.Opponent, Targets = [host.Id] });
        Assert.True(played.Accepted, played.Error);
        var discard = RoundTrip(fixture);
        Assert.Equal(fixture.Me, discard.Player);
        Assert.Equal(new[] { $"card:{x.Value}", $"card:{y.Value}" }, discard.Options.Select(option => option.Id));
        Assert.Empty(fixture.Engine.ViewFor(fixture.Opponent).PendingDecisions); // the looked-at cards are not shown to the opponent
        fixture.Answer(); // discard none
        var order = RoundTrip(fixture);
        Assert.True(order.RequiresOrdering);
        Assert.Equal(new[] { $"card:{x.Value}", $"card:{y.Value}" }, order.Options.Select(option => option.Id));
        fixture.Answer($"card:{y.Value}", $"card:{x.Value}");
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(new[] { y, x, z }, fixture.State.Zone(Library(fixture.Me)).Order.Take(3));
        Assert.DoesNotContain(fixture.State.EventLines, line => line.Contains(fixture.State.Cards.GetDefinition(x).Name + ",", StringComparison.Ordinal)
            && line.Contains("puts", StringComparison.Ordinal));
    }
}
