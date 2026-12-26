// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round r1223, round 6 (choices5): the cards of the lead's List V2 this round admits, each on its real card in a real
/// <see cref="MatchEngine"/>, with the case where nothing may happen, and a snapshot taken while each new question is open.
/// </summary>
public sealed class VCardEffectChoices5Round6Tests
{
    private const string HotSwap = "vcard:fp-254";     // Support: Swap the position of 2 of your VT's that are different elements. +1 PL to a VT that moved this way.
    private const string Egg = "vcard:aw-065";         // Electric PL8 Snap: You may swap the position of all VT's you control once. If you moved any ...
    private const string PrettyPrivilege = "vcard:aw-238"; // Support: Swap an attached Ally you control with a different Ally from your hand. ...
    private const string Grimmi = "vcard:dc-093";      // Platinum PL8 Snap: Chain: +1 PL to this VT for each adjacent VT with at least 12 PL. Draw 1 card for each ...
    private const string Platinum = "vcard:rs-100";    // a Platinum PL8
    private const string BikiniIkumi = "vcard:dc-005"; // Water PL8 Snap: Low Tide: For each VT you control with at least 1 attached Ally, Crit: +1 PL to that VT. ...
    private const string RestrainingOrder = "vcard:aw-244"; // Reinforcement: When your Opp. attempts to move or swap ..., stop them from moving.
    private const string CyanideChan = "vcard:rs-181"; // an Ally
    private const string CriticalCondition = "vcard:aw-245"; // an Ally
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

    // ------------------------------------------------------------------------------------------ swaps through the move windows

    [Fact]
    public void HotSwapOffersOnlyPairsOfDifferentElementsAndPumpsOneThatMoved()
    {
        var fixture = new VCardEffectFixture([HotSwap, Fire], []);
        var water = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var water2 = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
        var fire = fixture.Place(fixture.Me, Fire, VCardRules.BackstageSlot(fixture.Me, 1));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, HotSwap).Accepted);
        var pairs = RoundTrip(fixture);
        Assert.Equal(2, pairs.Options.Count); // Water/Fire twice; never the two Water VTs
        Assert.DoesNotContain(pairs.Options, option => option.Id.Contains(water.Id.Value.ToString()) && option.Id.Contains(water2.Id.Value.ToString()));
        var chosen = pairs.Options.First(option => option.Id == $"pair:{water.Id.Value}:{fire.Id.Value}");
        fixture.Answer(chosen.Id);
        var pump = RoundTrip(fixture); // "+1 PL to a VT that moved this way": one of the two
        Assert.Equal(new[] { water, fire }.Select(VCardEffectFixture.Option).Order(), pump.Options.Select(option => option.Id).Order());
        fixture.Answer(VCardEffectFixture.Option(fire));
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(VCardRules.ActiveSpot(fixture.Me), fixture.Card(fire.Id).Zone);
        Assert.Equal(VCardRules.BackstageSlot(fixture.Me, 1), fixture.Card(water.Id).Zone);
        Assert.Equal(1, fixture.PowerLevel(fixture.Card(fire.Id)));
    }

    [Fact]
    public void HotSwapIsStoppedByTheMoveWindowAndWithoutAPairDoesNothing()
    {
        var fixture = new VCardEffectFixture([HotSwap, Fire], [RestrainingOrder]);
        var water = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var fire = fixture.Place(fixture.Me, Fire, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, HotSwap).Accepted); // one pair: no question, then the window
        Respond(fixture, RestrainingOrder);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(VCardRules.ActiveSpot(fixture.Me), fixture.Card(water.Id).Zone);
        Assert.Equal(VCardRules.BackstageSlot(fixture.Me, 0), fixture.Card(fire.Id).Zone);
        Assert.Equal((0, 0), (fixture.PowerLevel(fixture.Card(water.Id)), fixture.PowerLevel(fixture.Card(fire.Id))));

        var same = new VCardEffectFixture([HotSwap], []);
        same.Place(same.Me, Water, VCardRules.ActiveSpot(same.Me));
        same.Place(same.Me, Water, VCardRules.BackstageSlot(same.Me, 0));
        same.Place(same.Opponent, Fire, VCardRules.ActiveSpot(same.Opponent));
        same.ToMain(same.Me);
        Assert.True(same.Play(same.Me, HotSwap).Accepted);
        Assert.Empty(same.State.PendingDecisions);
    }

    [Fact]
    public void EggSwapsPairByPairEachVtOnceUntilDoneAndThenBarsSwapsUntilAfterCombat()
    {
        var fixture = new VCardEffectFixture([Egg, HotSwap, Fire], []);
        var a = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var b = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
        var c = fixture.Place(fixture.Me, Fire, VCardRules.BackstageSlot(fixture.Me, 1));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, Egg).Accepted); // Egg itself takes Backstage Spot 3: four VTs
        var first = RoundTrip(fixture);
        Assert.Equal("swap:done", first.Options[0].Id); // a swap only costs: "done" first
        Assert.Equal(1 + 6, first.Options.Count);
        fixture.Answer($"pair:{a.Id.Value}:{c.Id.Value}");
        var second = RoundTrip(fixture);
        Assert.Equal(1 + 1, second.Options.Count); // only b and Egg are left
        fixture.Answer("swap:done");
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(VCardRules.ActiveSpot(fixture.Me), fixture.Card(c.Id).Zone);
        Assert.Equal(VCardRules.BackstageSlot(fixture.Me, 1), fixture.Card(a.Id).Zone);
        Assert.Equal(VCardRules.BackstageSlot(fixture.Me, 0), fixture.Card(b.Id).Zone);

        Assert.True(fixture.Play(fixture.Me, HotSwap).Accepted); // "cannot swap your VT's again until after combat"
        Assert.Empty(fixture.State.PendingDecisions);
        Assert.Equal(VCardRules.ActiveSpot(fixture.Me), fixture.Card(c.Id).Zone);
    }

    [Fact]
    public void EggAnsweredDoneSwapsNothingAndBarsNothing()
    {
        var fixture = new VCardEffectFixture([Egg, HotSwap, Fire], []);
        var a = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var c = fixture.Place(fixture.Me, Fire, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, Egg).Accepted);
        fixture.Answer("swap:done");
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(VCardRules.ActiveSpot(fixture.Me), fixture.Card(a.Id).Zone);
        Assert.True(fixture.Play(fixture.Me, HotSwap).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(VCardRules.ActiveSpot(fixture.Me) == fixture.Card(a.Id).Zone, false); // Hot Swap still swaps
    }

    // ------------------------------------------------------------------------------------------ an Ally from the hand

    [Fact]
    public void PrettyPrivilegeSwapsAnAttachedAllyForOneFromTheHandUnplayedAndBarsTheReturnedOne()
    {
        var fixture = new VCardEffectFixture([PrettyPrivilege, CyanideChan, CriticalCondition], []);
        var host = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var old = Attach(fixture, fixture.Me, CyanideChan, host);
        old.IsTapped = true;
        fixture.ToMain(fixture.Me);
        var incoming = fixture.Card(fixture.InHand(fixture.Me, CriticalCondition));

        Assert.True(fixture.Play(fixture.Me, PrettyPrivilege).Accepted); // one attached Ally, one in hand: no question
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(Hand(fixture.Me), fixture.Card(old.Id).Zone);
        Assert.Equal(host.Id, fixture.Card(incoming.Id).AttachedTo);
        Assert.Equal(ZoneKind.AttachedSupport, fixture.Card(incoming.Id).Zone.Kind);
        Assert.False(fixture.Card(incoming.Id).IsTapped);
        Assert.False(fixture.Engine.Submit(new PlayCardAction { Card = old.Id, Player = fixture.Me, Targets = [host.Id] }).Accepted);
        Assert.DoesNotContain(fixture.Engine.ViewFor(fixture.Me).LegalActions, offer => offer.Action is PlayCardAction { } play && play.Card == old.Id);
    }

    [Fact]
    public void PrettyPrivilegeAsksForBothAlliesAndWithoutAnAllyInHandDoesNothing()
    {
        var fixture = new VCardEffectFixture([PrettyPrivilege, CyanideChan, CriticalCondition, CyanideChan], []);
        var host = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var back = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        Attach(fixture, fixture.Me, CyanideChan, host);
        var second = Attach(fixture, fixture.Me, CriticalCondition, back);
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, PrettyPrivilege).Accepted);
        var which = RoundTrip(fixture);
        Assert.Equal(2, which.Options.Count);
        fixture.Answer(VCardEffectFixture.Option(second));
        VCardQuestions.AnswerAll(fixture.Engine); // the only Ally in hand: a Cyanide-Chan, the same name as the other attached one
        Assert.Equal(Hand(fixture.Me), fixture.Card(second.Id).Zone);
        Assert.Contains(fixture.Zone(ZoneId.OfSlot(ZoneKind.AttachedSupport, fixture.Me, 1)), id => fixture.State.Cards.GetDefinition(id).Id == CyanideChan);

        var empty = new VCardEffectFixture([PrettyPrivilege, CyanideChan], []);
        var lone = empty.Place(empty.Me, Water, VCardRules.ActiveSpot(empty.Me));
        empty.Place(empty.Opponent, Fire, VCardRules.ActiveSpot(empty.Opponent));
        var ally = Attach(empty, empty.Me, CyanideChan, lone);
        empty.ToMain(empty.Me);
        Assert.True(empty.Play(empty.Me, PrettyPrivilege).Accepted);
        Assert.Empty(empty.State.PendingDecisions);
        Assert.Equal(ZoneKind.AttachedSupport, empty.Card(ally.Id).Zone.Kind);
    }

    // ------------------------------------------------------------------------------------------ counts and per-VT coins

    [Fact]
    public void GrimmiCountsTheAdjacentStrongVtsThenDrawsForTheOthersAfterItsOwnPump()
    {
        var fixture = new VCardEffectFixture([Grimmi, Platinum, Platinum, Platinum], []);
        var active = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var left = fixture.Place(fixture.Me, Platinum, VCardRules.BackstageSlot(fixture.Me, 0));
        var right = fixture.Place(fixture.Me, Platinum, VCardRules.BackstageSlot(fixture.Me, 2));
        var far = fixture.Place(fixture.Me, Platinum, VCardRules.BackstageSlot(fixture.Me, 3));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        foreach (var vt in new[] { active, left, right, far })
            vt.Counters.Add(new Counter(VCardTokens.PowerLevel, 4)); // 12 PL each
        fixture.ToMain(fixture.Me);
        var hand = fixture.Hand(fixture.Me).Count;

        Assert.True(fixture.Play(fixture.Me, Grimmi).Accepted); // Backstage Spot 2, between left and right: Chain holds
        VCardQuestions.AnswerAll(fixture.Engine);
        var grimmi = fixture.Card(fixture.Zone(VCardRules.BackstageSlot(fixture.Me, 1)).Single());
        Assert.Equal(2, fixture.PowerLevel(grimmi)); // two adjacent VTs with 12 PL
        Assert.Equal(hand - 1 + 2, fixture.Hand(fixture.Me).Count); // the Active VT and Backstage 4; Grimmi has 10 PL
    }

    [Fact]
    public void BikiniIkumiFlipsOneCoinForEachOfItsVtsWithAnAllyAndPumpsThatVtOnASuccess()
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var fixture = new VCardEffectFixture([BikiniIkumi, CyanideChan, CriticalCondition], [], seed: seed);
            var allied = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var bare = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
            var other = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 1));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            Attach(fixture, fixture.Me, CyanideChan, allied);
            Attach(fixture, fixture.Me, CriticalCondition, other);
            fixture.ToMain(fixture.Me); // the first turn of the round: Low Tide
            var lines = fixture.State.EventLines.Count;

            Assert.True(fixture.Play(fixture.Me, BikiniIkumi).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            var coins = fixture.State.EventLines.Skip(lines).Where(line => line.Contains("Crit", StringComparison.Ordinal)).ToList();
            Assert.Equal(2, coins.Count);
            Assert.Equal(0, fixture.PowerLevel(fixture.Card(bare.Id)));
            var successes = fixture.PowerLevel(fixture.Card(allied.Id)) + fixture.PowerLevel(fixture.Card(other.Id));
            Assert.Equal(coins.Count(line => line.Contains("Heads", StringComparison.OrdinalIgnoreCase) || line.Contains("success", StringComparison.OrdinalIgnoreCase)), successes);
        }
    }

    // ------------------------------------------------------------------------------------------ round 6, part 2

    private const string FarmerVienna = "vcard:rs-046"; // Snap: If your Opp's Active VT is Decayed, +1 PL to this VT and Grow: Discard the top card of your Opp's deck.
    private const string Nyanners = "vcard:aw-201";     // Snap: Greed 1. Crit: +1 PL to this VT.
    private const string BanditAce = "vcard:dc-088";    // Mascot Echo: ... +1 PL to a VT you control with at least 1 attached Ally, Crit: +1 PL to another ...
    private const string GoldenBlin = "vcard:dc-192";   // Mascot Lock: If you control a Backstage VT with a Passive, Exalt 1 of your Opp's VT's by 1. If that VT is Locked, draw 1 card.
    private const string LuckyPull = "vcard:dc-256";    // Ally Lock: Reveal the top 2 ..., add 1 to your hand, Crit: On success, put the other back on top ... On fail, ... bottom ...
    private const string PirateWhisper = "vcard:fp-009"; // Mascot Snap: Low Tide: Invoke(1): +1 PL to VT's you control with Tide. High Tide: ...
    private const string Momotexx = "vcard:fp-086";     // Lock: For every Burn token on your Opp's board, Generate(1) (Max: Generate(3)). If this Generated at least twice, draw 1 card.
    private const string MegacorpRainhoe = "vcard:fp-150"; // Snap: Chain: ... You may Invoke(1): Return up to 2 cards with Snap from your discard pile to your deck.
    private const string PassiveVt = "vcard:aw-009";    // a VT labelled Passive
    private const string TideVt = "vcard:rs-019";       // a VT printing Low Tide

    private static ActivateAbilityAction LockOf(VCardEffectFixture fixture, CardInstance card) =>
        new() { Card = card.Id, AbilityId = VCardRules.LockAbilityId, Player = fixture.Me };

    private static int Mana(VCardEffectFixture fixture) => fixture.State.Player(fixture.Me).Resources[VCardTokens.Mana];

    [Fact]
    public void FarmerViennaReadsTheDecayWhenPlayedAndMillsAtTheStartOfTheNextTurnOnlyThen()
    {
        foreach (var decayed in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([FarmerVienna], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            if (decayed)
                theirs.Counters.Add(new Counter(VCardTokens.Decay, 1));
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Play(fixture.Me, FarmerVienna).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            var vienna = fixture.Card(fixture.Zone(VCardRules.BackstageSlot(fixture.Me, 0)).Single());
            Assert.Equal(decayed ? 1 : 0, fixture.PowerLevel(vienna));
            if (!decayed)
                fixture.Card(theirs.Id).Counters.Add(new Counter(VCardTokens.Decay, 1)); // too late: the condition was read on play
            var pile = fixture.Zone(Pile(fixture.Opponent)).Count;
            var turn = fixture.State.TurnNumber;
            fixture.PassUntil(() => fixture.State.TurnNumber > turn + 1 && fixture.State.ActivePlayer == fixture.Me
                                    && fixture.State.Phase == VCardRules.PhaseMain, "Me's next Main Phase");
            Assert.Equal(pile + (decayed ? 1 : 0), fixture.Zone(Pile(fixture.Opponent)).Count);
        }
    }

    [Fact]
    public void NyannersFlipsOneCritForEveryCardDiscardedToGreed()
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var fixture = new VCardEffectFixture([Nyanners, Water, Water, Water], [], seed: seed);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var lines = fixture.State.EventLines.Count;

            Assert.True(fixture.Play(fixture.Me, Nyanners).Accepted);
            var greed = RoundTrip(fixture);
            fixture.Answer(greed.Options.Where(option => option.Enabled).Take(2).Select(option => option.Id).ToArray());
            VCardQuestions.AnswerAll(fixture.Engine);
            var coins = fixture.State.EventLines.Skip(lines).Where(line => line.Contains("tosses for Crit", StringComparison.Ordinal)).ToList();
            Assert.True(coins.Count == 2, string.Join(" / ", coins));
            var nyanners = fixture.Card(fixture.Zone(VCardRules.BackstageSlot(fixture.Me, 0)).Single());
            Assert.Equal(coins.Count(line => line.EndsWith(": heads.", StringComparison.Ordinal)),
                fixture.PowerLevel(nyanners));
        }
    }

    [Fact]
    public void BanditAcesCritPumpsAnotherAlliedVtNeverTheFirstOne()
    {
        var successes = 0;
        for (ulong seed = 1; seed <= 8; seed++)
        {
            var fixture = new VCardEffectFixture([BanditAce, CyanideChan, CriticalCondition, CyanideChan], [], seed: seed);
            var a = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var b = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
            var c = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 1));
            var bare = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 2));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            Attach(fixture, fixture.Me, CyanideChan, a);
            Attach(fixture, fixture.Me, CriticalCondition, b);
            Attach(fixture, fixture.Me, CyanideChan, c);
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Play(fixture.Me, BanditAce).Accepted);
            var first = RoundTrip(fixture);
            Assert.Equal(new[] { a, b, c }.Select(VCardEffectFixture.Option).Order(), first.Options.Select(option => option.Id).Order());
            fixture.Answer(VCardEffectFixture.Option(a));
            if (fixture.State.PendingDecisions.Count > 0)
            {
                var another = RoundTrip(fixture);
                Assert.Equal(new[] { b, c }.Select(VCardEffectFixture.Option).Order(), another.Options.Select(option => option.Id).Order());
                fixture.Answer(VCardEffectFixture.Option(c));
                successes++;
                Assert.Equal(1, fixture.PowerLevel(fixture.Card(c.Id)));
            }

            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(1, fixture.PowerLevel(fixture.Card(a.Id)));
            Assert.Equal(0, fixture.PowerLevel(fixture.Card(bare.Id)));
        }

        Assert.InRange(successes, 1, 7);
    }

    [Fact]
    public void GoldenBlinDrawsOnlyWhenTheVtItExaltedIsLockedAndNeedsABackstagePassive()
    {
        foreach (var (passive, pickLocked) in new[] { (true, true), (true, false), (false, true) })
        {
            var fixture = new VCardEffectFixture([GoldenBlin, PassiveVt], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            if (passive)
                fixture.Place(fixture.Me, PassiveVt, VCardRules.BackstageSlot(fixture.Me, 0));
            var blin = fixture.Place(fixture.Me, GoldenBlin, VCardRules.MascotSpot(fixture.Me));
            var locked = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var open = fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, 0));
            locked.IsTapped = true;
            fixture.ToMain(fixture.Me);
            var hand = fixture.Hand(fixture.Me).Count;

            Assert.True(fixture.Engine.Submit(LockOf(fixture, blin)).Accepted);
            if (passive)
            {
                var which = RoundTrip(fixture);
                Assert.Equal(fixture.Me, which.Player);
                fixture.Answer(VCardEffectFixture.Option(pickLocked ? locked : open));
            }

            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(passive && pickLocked ? 1 : 0, fixture.Card(locked.Id).CounterTotal(VCardTokens.Exalt));
            Assert.Equal(hand + (passive && pickLocked ? 1 : 0), fixture.Hand(fixture.Me).Count);
        }
    }

    [Fact]
    public void LuckyPullKeepsOneRevealedCardAndTheCritDecidesTopOrBottomForTheOther()
    {
        var places = new HashSet<string>();
        for (ulong seed = 1; seed <= 8; seed++)
        {
            var fixture = new VCardEffectFixture([LuckyPull], [], seed: seed);
            var host = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var ally = Attach(fixture, fixture.Me, LuckyPull, host);
            fixture.ToMain(fixture.Me);
            var library = fixture.State.Zone(Library(fixture.Me));
            var (top, second) = (library.Order[0], library.Order[1]);
            var lines = fixture.State.EventLines.Count;

            Assert.True(fixture.Engine.Submit(LockOf(fixture, ally)).Accepted);
            var keep = RoundTrip(fixture);
            Assert.Equal(new[] { $"card:{top.Value}", $"card:{second.Value}" }.Order(), keep.Options.Select(option => option.Id).Order());
            fixture.Answer($"card:{second.Value}");
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(ZoneKind.Hand, fixture.Card(second).Zone.Kind);
            var order = fixture.State.Zone(Library(fixture.Me)).Order;
            var onTop = order[0] == top;
            Assert.True(onTop || order[^1] == top);
            var success = fixture.State.EventLines.Skip(lines).Any(line => line.EndsWith("Crit: success.", StringComparison.Ordinal));
            Assert.True(success == onTop, string.Join(" / ", fixture.State.EventLines.Skip(lines)));
            places.Add(onTop ? "top" : "bottom");
        }

        Assert.Equal(2, places.Count);
    }

    [Fact]
    public void PirateWhispersLowTidePumpsOnlyVtsPrintingTide()
    {
        var fixture = new VCardEffectFixture([PirateWhisper, TideVt], []);
        var plain = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var tide = fixture.Place(fixture.Me, TideVt, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me); // the first turn of the round: Low Tide
        fixture.State.Player(fixture.Me).Resources.Set(VCardTokens.Mana, 1);

        Assert.True(fixture.Play(fixture.Me, PirateWhisper).Accepted);
        while (fixture.State.PendingDecisions.FirstOrDefault() is { } open)
            fixture.Answer(open.Options.Any(option => option.Id == "yes") ? "yes" : open.Options[0].Id);
        Assert.Equal(1, fixture.PowerLevel(fixture.Card(tide.Id)));
        Assert.Equal(0, fixture.PowerLevel(fixture.Card(plain.Id)));
        Assert.Equal(0, Mana(fixture));
    }

    [Fact]
    public void MomotexxGeneratesOncePerOpposingBurnUpToThreeAndDrawsFromTheSecond()
    {
        foreach (var (burns, mana, draw) in new[] { (4, 3, 1), (2, 2, 1), (1, 1, 0), (0, 0, 0) })
        {
            var fixture = new VCardEffectFixture([Momotexx], []);
            var momo = fixture.Place(fixture.Me, Momotexx, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var spots = new[] { VCardRules.ActiveSpot(fixture.Opponent) }.Concat(Enumerable.Range(0, 3).Select(slot => VCardRules.BackstageSlot(fixture.Opponent, slot)));
            foreach (var spot in spots.Take(burns))
                fixture.State.Player(fixture.Opponent).Resources.Set(VCardTokens.SpotKey(VCardTokens.Burn, spot), 1);
            fixture.State.Player(fixture.Me).Resources.Set(VCardTokens.SpotKey(VCardTokens.Burn, VCardRules.BackstageSlot(fixture.Me, 0)), 1); // my own: not counted
            fixture.ToMain(fixture.Me);
            var (before, hand) = (Mana(fixture), fixture.Hand(fixture.Me).Count);

            Assert.True(fixture.Engine.Submit(LockOf(fixture, momo)).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(before + mana, Mana(fixture));
            Assert.Equal(hand + draw, fixture.Hand(fixture.Me).Count);
        }
    }

    [Fact]
    public void MegacorpRainhoeShufflesUpToTwoSnapCardsFromTheDiscardPileIntoTheDeck()
    {
        var fixture = new VCardEffectFixture([MegacorpRainhoe, Nyanners, FarmerVienna, Momotexx], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var nyanners = fixture.Place(fixture.Me, Nyanners, Pile(fixture.Me));
        var vienna = fixture.Place(fixture.Me, FarmerVienna, Pile(fixture.Me));
        var momo = fixture.Place(fixture.Me, Momotexx, Pile(fixture.Me));
        fixture.ToMain(fixture.Me);
        fixture.State.Player(fixture.Me).Resources.Set(VCardTokens.Mana, 1);

        Assert.True(fixture.Play(fixture.Me, MegacorpRainhoe).Accepted);
        var may = RoundTrip(fixture);
        Assert.Contains(may.Options, option => option.Id == "yes");
        fixture.Answer("yes");
        var pick = RoundTrip(fixture);
        Assert.Equal(new[] { nyanners, vienna }.Select(VCardEffectFixture.Option).Order(), pick.Options.Select(option => option.Id).Order()); // Lock is not Snap
        fixture.Answer(VCardEffectFixture.Option(nyanners), VCardEffectFixture.Option(vienna));
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(Library(fixture.Me), fixture.Card(nyanners.Id).Zone);
        Assert.Equal(Library(fixture.Me), fixture.Card(vienna.Id).Zone);
        Assert.Equal(Pile(fixture.Me), fixture.Card(momo.Id).Zone);
        Assert.Equal(0, Mana(fixture));
    }
}
