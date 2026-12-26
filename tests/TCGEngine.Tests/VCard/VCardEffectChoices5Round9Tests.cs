// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round r1223, round 9 (choices5): the last ten cards, each on its real card in a real
/// <see cref="MatchEngine"/>, with the case where nothing may happen, and a snapshot taken while each new question is open.
/// </summary>
public sealed class VCardEffectChoices5Round9Tests
{
    private const string Rosedoodle = "vcard:dc-033";   // Grass PL8: Bloom: Return an adjacent PL10 VT to your deck. That adjacent VT cannot evolve until ...
    private const string Rosedoodle9 = "vcard:dc-034";  // its PL9
    private const string Ebiko = "vcard:rs-007";        // Water PL8 Snap: If your Opp. evolved a VT last turn, return that card to their deck.
    private const string Fire8 = "vcard:rs-049";
    private const string Fire9 = "vcard:rs-050";
    private const string Fire10 = "vcard:rs-051";
    private const string Other8 = "vcard:rs-052";
    private const string Other9 = "vcard:rs-053";
    private const string Other10 = "vcard:rs-054";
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

    private const string GymRat = "vcard:fp-153"; // Mascot Lock: If you control a Buffed VT, you may Greed(2): Remove a status effect or +1 PL to a VT you control that is Buffed.

    [Fact]
    public void GymRatAsksOncePerGreedTriggerEachOnTheBoardAsItThenIs()
    {
        var fixture = new VCardEffectFixture([GymRat, Water, Water, Water, Water], []);
        var a = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var b = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
        var c = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 1)); // not Buffed: never a target
        var rat = fixture.Place(fixture.Me, GymRat, VCardRules.MascotSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        a.Counters.Add(new Counter(VCardTokens.Food, 1));
        a.Counters.Add(new Counter(VCardTokens.Decay, 1));
        b.Counters.Add(new Counter(VCardTokens.Food, 1));
        c.Counters.Add(new Counter(VCardTokens.Decay, 1));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Engine.Submit(LockOf(fixture, rat)).Accepted);
        var greed = RoundTrip(fixture);
        fixture.Answer(greed.Options.Where(option => option.Enabled).Take(4).Select(option => option.Id).ToArray()); // two triggers
        var first = RoundTrip(fixture);
        Assert.Equal(new[] { "choice:0", "choice:1" }, first.Options.Select(option => option.Id));
        fixture.Answer("choice:0"); // the only status on a Buffed VT is A's Decay: removed without a further question
        Assert.Equal(0, fixture.Card(a.Id).CounterTotal(VCardTokens.Decay));
        Assert.Equal(1, fixture.Card(c.Id).CounterTotal(VCardTokens.Decay));

        // The second trigger: no status left on a Buffed VT, so only the +1 PL can happen - no choice, only its target.
        var target = RoundTrip(fixture);
        Assert.Equal(new[] { a, b }.Select(VCardEffectFixture.Option).Order(), target.Options.Select(option => option.Id).Order());
        fixture.Answer(VCardEffectFixture.Option(b));
        Assert.Empty(fixture.State.PendingDecisions);
        Assert.Equal((0, 1, 0), (fixture.PowerLevel(fixture.Card(a.Id)), fixture.PowerLevel(fixture.Card(b.Id)), fixture.PowerLevel(fixture.Card(c.Id))));
        Assert.Contains(fixture.State.EventLines, line => line.Contains($"{fixture.State.Player(fixture.Me).DisplayName} chooses: Remove a status effect.", StringComparison.Ordinal));
    }

    [Fact]
    public void GymRatDoesNothingWithoutABuffedVt()
    {
        var fixture = new VCardEffectFixture([GymRat, Water, Water], []);
        var a = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        a.Counters.Add(new Counter(VCardTokens.Decay, 1));
        var rat = fixture.Place(fixture.Me, GymRat, VCardRules.MascotSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var hand = fixture.Hand(fixture.Me).Count;

        Assert.True(fixture.Engine.Submit(LockOf(fixture, rat)).Accepted);
        Assert.Empty(fixture.State.PendingDecisions);
        Assert.Equal(hand, fixture.Hand(fixture.Me).Count);
        Assert.Equal(1, fixture.Card(a.Id).CounterTotal(VCardTokens.Decay));
    }

    private const string Camila = "vcard:rs-100";  // Platinum PL8 Lock: If this VT is on your Backstage, you may store up to 3 coins after combat.
    private const string Camila9 = "vcard:rs-101";

    /// <summary>Passes and answers every other question until a question whose prompt contains <paramref name="prompt"/> is open.</summary>
    private static DecisionRequest? PassUntilPrompt(VCardEffectFixture fixture, string prompt, int turns = 40, string? stayBackstage = null)
    {
        for (var guard = 0; guard < 1200 && fixture.State.TurnNumber < turns; guard++)
        {
            if (fixture.State.PendingDecisions.FirstOrDefault() is { } open)
            {
                if (open.Prompt.Contains(prompt, StringComparison.Ordinal))
                    return open;
                var count = Math.Max(open.MinSelections, Math.Min(1, open.MaxSelections));
                var offered = open.Options.Where(option => option.Enabled && !(stayBackstage is not null && open.Prompt.Contains("moves to your Active Spot", StringComparison.Ordinal)
                    && option.Card is { } card && fixture.State.Cards.GetDefinition(card).Name == stayBackstage));
                var answered = fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, offered.Take(count).Select(option => option.Id).ToList()));
                Assert.True(answered.Accepted, $"{open.Kind} {open.Prompt}: {answered.Error}");
                continue;
            }

            var passed = fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.PriorityPlayer });
            if (!passed.Accepted)
                return null; // the match is over
        }

        return null;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CamilaLockedOnTheBackstageStoresUpToThreeCoinsInItsAfterCombatStep(bool evolvedInBetween)
    {
        var fixture = new VCardEffectFixture([Camila, Camila9], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0)); // moves up after combat (7.4.1.2), so Camila stays Backstage
        var camila = fixture.Place(fixture.Me, Camila, VCardRules.BackstageSlot(fixture.Me, 1));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Engine.Submit(LockOf(fixture, camila)).Accepted);
        Assert.Empty(fixture.State.PendingDecisions); // nothing is asked on the Lock: the amount waits for after combat
        if (evolvedInBetween)
        {
            var evolved = fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Me, Camila9), Player = fixture.Me, Targets = [camila.Id] });
            Assert.True(evolved.Accepted, evolved.Error);
            VCardQuestions.AnswerAll(fixture.Engine);
        }

        fixture.State.Player(fixture.Me).Resources.Set(VCardTokens.Coins, 5);
        var asked = PassUntilPrompt(fixture, "how many Coins do you store for after combat", stayBackstage: "Camila");
        Assert.NotNull(asked);
        Assert.Equal(fixture.Me, asked!.Player);
        var coins = fixture.State.Player(fixture.Me).Resources[VCardTokens.Coins];
        var amounts = RoundTrip(fixture);
        Assert.Equal(Enumerable.Range(0, Math.Min(3, coins) + 1).Reverse().Select(n => $"store:{n}"), amounts.Options.Select(option => option.Id));
        fixture.Answer("store:2");
        for (var guard = 0; guard < 50 && fixture.State.PendingDecisions.Count > 0; guard++)
            VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(Math.Min(2, coins), fixture.State.Player(fixture.Me).Resources[VCardTokens.Coins]);
        Assert.Contains(fixture.State.EventLines, line => line.Contains($"{fixture.State.Player(fixture.Me).DisplayName} stores 2 Coins for after combat.", StringComparison.Ordinal));
    }

    [Fact]
    public void CamilaLockedAsTheActiveVtStoresNothing()
    {
        var fixture = new VCardEffectFixture([Camila], []);
        var camila = fixture.Place(fixture.Me, Camila, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Engine.Submit(LockOf(fixture, camila)).Accepted);
        fixture.State.Player(fixture.Me).Resources.Set(VCardTokens.Coins, 5);
        Assert.Null(PassUntilPrompt(fixture, "how many Coins do you store for after combat", 1 + 2 * VCardFormat.Standard.TurnsPerRound + 1));
    }

    private const string Atlas = "vcard:dc-004";   // Mascot Snap: Low Tide: Crit(2): ... High Tide: Crit(2): If both fail, your Opp. cannot swap their VT's next turn. Otherwise, draw 1 card.
    private const string HotSwap = "vcard:fp-254"; // Support: Swap the position of 2 of your VT's that are different elements. ...

    [Fact]
    public void AtlasOnHighTideBarsTheOppsSwapsWhenBothCoinsFailAndDrawsOtherwise()
    {
        var (barred, drew) = (false, false);
        for (ulong seed = 1; seed <= 16 && !(barred && drew); seed++)
        {
            var fixture = new VCardEffectFixture([Atlas], [HotSwap, Water], seed: seed);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var a = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var b = fixture.Place(fixture.Opponent, Water, VCardRules.BackstageSlot(fixture.Opponent, 0));
            fixture.ToMain(fixture.Me);
            fixture.State.Player(fixture.Me).Resources.Set("vcard:turns-taken", 3); // the fourth turn of the round: High Tide (8.1)
            var lines = fixture.State.EventLines.Count;
            var hand = fixture.Hand(fixture.Me).Count;

            Assert.True(fixture.Play(fixture.Me, Atlas).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            var coins = fixture.State.EventLines.Skip(lines).Where(line => line.Contains(" tosses for High Tide: Crit(2)", StringComparison.Ordinal)).ToList();
            Assert.True(coins.Count == 2, string.Join(" / ", fixture.State.EventLines.Skip(lines)));
            var heads = coins.Count(line => line.EndsWith(": heads.", StringComparison.Ordinal));
            if (heads > 0)
            {
                drew = true;
                Assert.Equal(hand, fixture.Hand(fixture.Me).Count); // Atlas played, one card drawn
                continue;
            }

            barred = true;
            Assert.Equal(hand - 1, fixture.Hand(fixture.Me).Count);
            fixture.PassUntil(() => fixture.State.ActivePlayer == fixture.Opponent && fixture.State.Phase == VCardRules.PhaseMain, "the Opp's Main Phase");
            var swap = fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Opponent, HotSwap), Player = fixture.Opponent });
            if (swap.Accepted)
                VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal((VCardRules.ActiveSpot(fixture.Opponent), VCardRules.BackstageSlot(fixture.Opponent, 0)), (fixture.Card(a.Id).Zone, fixture.Card(b.Id).Zone));
        }

        Assert.True(barred && drew, $"barred {barred}, drew {drew}");
    }

    private const string Megalodon = "vcard:fp-054"; // Water PL8 Snap: If you triggered a Bloom this turn, reveal the top 2 cards ... trigger a Bloom you control. ...
    private const string Milky = "vcard:aw-101";     // Grass PL8 Bloom: Feed a VT you control.
    private const string Milky9 = "vcard:aw-102";    // its PL9, no Bloom of its own

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MegalodonAfterABloomRevealsTwoAndTriggersABloomItsOwnerPicksWhenAVtWasRevealed(bool bloomed)
    {
        var fixture = new VCardEffectFixture([Megalodon, Milky, Milky, Milky9, Water, CyanideChan], []);
        var active = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var first = fixture.Place(fixture.Me, Milky, VCardRules.BackstageSlot(fixture.Me, 0));
        var second = fixture.Place(fixture.Me, Milky, VCardRules.BackstageSlot(fixture.Me, 1));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        if (bloomed)
        {
            var evolved = fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Me, Milky9), Player = fixture.Me, Targets = [first.Id] });
            Assert.True(evolved.Accepted, evolved.Error);
            VCardQuestions.AnswerAll(fixture.Engine); // Milky's Bloom: Feed a VT you control
        }

        var support = ToTop(fixture, CyanideChan);
        var vt = ToTop(fixture, Water); // the top two: a VT, then a Support
        var food = fixture.Card(second.Id).CounterTotal(VCardTokens.Food);
        Assert.True(fixture.Play(fixture.Me, Megalodon).Accepted);
        if (!bloomed)
        {
            Assert.Empty(fixture.State.PendingDecisions); // no Bloom this turn: nothing is revealed
            Assert.Equal(new[] { vt.Id, support.Id }, fixture.Zone(Library(fixture.Me)).Take(2));
            return;
        }

        for (var guard = 0; guard < 4 && fixture.State.PendingDecisions.FirstOrDefault() is { } open && !open.Prompt.Contains("trigger a Bloom you control", StringComparison.Ordinal); guard++)
            fixture.Answer(open.Options.Where(option => option.Enabled).Take(Math.Max(1, open.MinSelections)).Select(option => option.Id).ToArray()); // the reveal
        var which = RoundTrip(fixture);
        Assert.Equal(fixture.Me, which.Player);
        // The evolved Milky's PL9 prints only flavour text, so the VTuber keeps the effect of its lower form, Bloom included.
        var evolvedMilky = fixture.Card(fixture.Zone(VCardRules.BackstageSlot(fixture.Me, 0)).Single());
        Assert.Equal(new[] { evolvedMilky, second }.Select(VCardEffectFixture.Option), which.Options.Select(option => option.Id));
        fixture.Answer(VCardEffectFixture.Option(second));
        // The lead's reading: the player puts the two revealed cards back on top in an order of their choice.
        var order = RoundTrip(fixture);
        Assert.Equal(fixture.Me, order.Player);
        Assert.Equal(new[] { $"card:{vt.Id.Value}", $"card:{support.Id.Value}" }, order.Options.Select(option => option.Id).OrderBy(id => id == $"card:{vt.Id.Value}" ? 0 : 1));
        fixture.Answer($"card:{support.Id.Value}", $"card:{vt.Id.Value}");
        Assert.Equal(new[] { support.Id, vt.Id }, fixture.Zone(Library(fixture.Me)).Take(2)); // the Support now on top
        var feed = RoundTrip(fixture); // Milky's Bloom, triggered: "Feed a VT you control"
        // 8.1 Feed: a VTuber with Feed only feeds VTubers other than itself.
        Assert.DoesNotContain(feed.Options, option => option.Id == VCardEffectFixture.Option(second));
        var activeFood = fixture.Card(active.Id).CounterTotal(VCardTokens.Food);
        fixture.Answer(VCardEffectFixture.Option(active));
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(activeFood + 1, fixture.Card(active.Id).CounterTotal(VCardTokens.Food));
        Assert.Equal(food, fixture.Card(second.Id).CounterTotal(VCardTokens.Food));
        Assert.Contains(fixture.State.EventLines, line => line.Contains($"{fixture.State.Player(fixture.Me).DisplayName} triggers the Bloom of Milky.", StringComparison.Ordinal));
    }
}
