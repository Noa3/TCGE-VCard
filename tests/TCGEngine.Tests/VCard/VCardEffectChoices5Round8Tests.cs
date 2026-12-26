// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round r1223, round 8 (choices5): the last cards of the lead's List V2 and the two moved to it, each on its real card in a real
/// <see cref="MatchEngine"/>, with the case where nothing may happen, and a snapshot taken while each new question is open.
/// </summary>
public sealed class VCardEffectChoices5Round8Tests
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

    // ------------------------------------------------------------------------------------------ return only the top form

    [Fact]
    public void RosedoodlesBloomReturnsOnlyTheAdjacentPl10AndBarsTheFormBelowFromEvolving()
    {
        var fixture = new VCardEffectFixture([Rosedoodle, Rosedoodle9, Fire8, Fire9, Fire10, Fire10, Other8, Other9, Other10, CyanideChan], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var lowest = Under(fixture, fixture.Me, Fire8, 1);
        var nine = Under(fixture, fixture.Me, Fire9, 1);
        var ten = fixture.Place(fixture.Me, Fire10, VCardRules.BackstageSlot(fixture.Me, 0));
        var rosedoodle = fixture.Place(fixture.Me, Rosedoodle, VCardRules.BackstageSlot(fixture.Me, 1));
        Under(fixture, fixture.Me, Other8, 3);
        Under(fixture, fixture.Me, Other9, 3);
        var otherTen = fixture.Place(fixture.Me, Other10, VCardRules.BackstageSlot(fixture.Me, 2));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var ally = Attach(fixture, fixture.Me, CyanideChan, ten);
        ten.Counters.Add(new Counter(VCardTokens.PowerLevel, 2));
        ten.IsTapped = true;
        fixture.ToMain(fixture.Me);

        var evolve = fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Me, Rosedoodle9), Player = fixture.Me, Targets = [rosedoodle.Id] });
        Assert.True(evolve.Accepted, evolve.Error);
        var which = RoundTrip(fixture);
        Assert.Equal(new[] { ten, otherTen }.Select(VCardEffectFixture.Option).Order(), which.Options.Select(option => option.Id).Order());
        fixture.Answer(VCardEffectFixture.Option(ten));
        VCardQuestions.AnswerAll(fixture.Engine);

        Assert.Equal(Library(fixture.Me), fixture.Card(ten.Id).Zone);
        Assert.Equal(VCardRules.BackstageSlot(fixture.Me, 0), fixture.Card(nine.Id).Zone); // the form below takes the spot back
        Assert.Equal(ZoneId.OfSlot(ZoneKind.OutsideTheGame, fixture.Me, 1), fixture.Card(lowest.Id).Zone);
        Assert.Equal(nine.Id, fixture.Card(ally.Id).AttachedTo);
        Assert.Equal(ZoneKind.AttachedSupport, fixture.Card(ally.Id).Zone.Kind);
        Assert.Equal(2, fixture.PowerLevel(fixture.Card(nine.Id)));
        Assert.True(fixture.Card(nine.Id).IsTapped);
        Assert.Equal(0, fixture.PowerLevel(fixture.Card(ten.Id)));

        // "That adjacent VT cannot evolve ...": neither offered nor accepted, with the reason.
        var second = fixture.Zone(Hand(fixture.Me)).First(id => fixture.State.Cards.GetDefinition(id).Id == Fire10);
        Assert.DoesNotContain(fixture.Rules.GetLegalActions(fixture.State, fixture.Me),
            offer => offer.Action is PlayCardAction play && play.Card == second && play.Targets.Contains(nine.Id));
        var barred = fixture.Engine.Submit(new PlayCardAction { Card = second, Player = fixture.Me, Targets = [nine.Id] });
        Assert.False(barred.Accepted);
        Assert.Contains("evolving", barred.Error);
    }

    [Fact]
    public void EbikoReturnsTheTopCardOfAVtThatEvolvedInTheOpponentsLastTurnOnly()
    {
        var fixture = new VCardEffectFixture([Ebiko], [Fire8, Other8, Fire9, Other9]);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var eight = fixture.Place(fixture.Opponent, Fire8, VCardRules.BackstageSlot(fixture.Opponent, 0));
        var otherEight = fixture.Place(fixture.Opponent, Other8, VCardRules.BackstageSlot(fixture.Opponent, 1));
        fixture.ToMain(fixture.Opponent);
        var nine = fixture.Card(fixture.InHand(fixture.Opponent, Fire9));
        var otherNine = fixture.Card(fixture.InHand(fixture.Opponent, Other9));
        foreach (var (card, onto) in new[] { (nine, eight), (otherNine, otherEight) })
        {
            var evolved = fixture.Engine.Submit(new PlayCardAction { Card = card.Id, Player = fixture.Opponent, Targets = [onto.Id] });
            Assert.True(evolved.Accepted, evolved.Error);
            VCardQuestions.AnswerAll(fixture.Engine);
        }

        fixture.PassUntil(() => fixture.State.ActivePlayer == fixture.Me && fixture.State.Phase == VCardRules.PhaseMain, "Me's Main Phase");
        Assert.True(fixture.Play(fixture.Me, Ebiko).Accepted);
        var which = RoundTrip(fixture);
        Assert.Equal(fixture.Me, which.Player);
        Assert.Equal(new[] { nine, otherNine }.Select(VCardEffectFixture.Option).Order(), which.Options.Select(option => option.Id).Order());
        fixture.Answer(VCardEffectFixture.Option(nine));
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(Library(fixture.Opponent), fixture.Card(nine.Id).Zone);
        Assert.Equal(VCardRules.BackstageSlot(fixture.Opponent, 0), fixture.Card(eight.Id).Zone);
        Assert.Equal(VCardRules.BackstageSlot(fixture.Opponent, 1), fixture.Card(otherNine.Id).Zone);

        var quiet = new VCardEffectFixture([Ebiko], []);
        quiet.Place(quiet.Me, Water, VCardRules.ActiveSpot(quiet.Me));
        quiet.Place(quiet.Opponent, Fire, VCardRules.ActiveSpot(quiet.Opponent));
        quiet.ToMain(quiet.Me);
        Assert.True(quiet.Play(quiet.Me, Ebiko).Accepted);
        Assert.Empty(quiet.State.PendingDecisions);
    }

    // ------------------------------------------------------------------------------------------ an instruction or a Crit

    private const string Narrator = "vcard:dc-265";   // Ally: Lock: -1 PL to an Opp's Backstage VT. You may remove a status effect on this VT or Crit: Draw 1 card.
    private const string Droid = "vcard:fp-149";      // Mascot: When you play an Ally, Coin Pile or Crit: Draw 1 card.

    [Fact]
    public void NarratorAsksOnceRemoveAStatusOfItsHostOrCritOrNothing()
    {
        foreach (var answer in new[] { "status", "crit", "none" })
        {
            var fixture = new VCardEffectFixture([Narrator], []);
            var host = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, 0));
            var narrator = Attach(fixture, fixture.Me, Narrator, host);
            host.Counters.Add(new Counter(VCardTokens.Decay, 1));
            fixture.ToMain(fixture.Me);
            var (hand, lines) = (fixture.Hand(fixture.Me).Count, fixture.State.EventLines.Count);

            Assert.True(fixture.Engine.Submit(LockOf(fixture, narrator)).Accepted);
            var which = RoundTrip(fixture);
            Assert.Equal(new[] { $"status:{host.Id.Value}:{VCardTokens.Decay}", "crit", "none" }, which.Options.Select(option => option.Id));
            fixture.Answer(answer == "status" ? which.Options[0].Id : answer);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(-1, fixture.PowerLevel(fixture.Card(theirs.Id)));
            Assert.Equal(answer == "status" ? 0 : 1, fixture.Card(host.Id).CounterTotal(VCardTokens.Decay));
            var heads = fixture.State.EventLines.Skip(lines).Count(line => line.EndsWith(": heads.", StringComparison.Ordinal));
            Assert.Equal(hand + (answer == "crit" ? heads : 0), fixture.Hand(fixture.Me).Count);
        }
    }

    [Fact]
    public void DroidOffersCoinPileOrCritWhenAnAllyIsPlayed()
    {
        foreach (var crit in new[] { false, true })
        {
            var fixture = new VCardEffectFixture([Droid, CyanideChan], []);
            var host = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Me, Droid, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var (hand, lines) = (fixture.Hand(fixture.Me).Count, fixture.State.EventLines.Count);

            Assert.True(fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Me, CyanideChan), Player = fixture.Me, Targets = [host.Id] }).Accepted);
            var which = RoundTrip(fixture);
            Assert.Equal(new[] { "choice:0", "crit" }, which.Options.Select(option => option.Id));
            fixture.Answer(crit ? "crit" : "choice:0");
            VCardQuestions.AnswerAll(fixture.Engine);
            var after = fixture.State.EventLines.Skip(lines).ToList();
            var heads = after.Count(line => line.EndsWith(": heads.", StringComparison.Ordinal));
            Assert.Equal(hand - 1 + (crit ? heads : 0), fixture.Hand(fixture.Me).Count);
            Assert.Contains(after, line => line.Contains(crit ? "chooses to Crit." : "chooses: Coin Pile.", StringComparison.Ordinal));
        }
    }

    // ------------------------------------------------------------------------------------------ remembered hosts, tokens and targets

    private const string DragonPals = "vcard:dc-224"; // Mascot Lock: Discard up to 3 attached Allies you control. Invoke(2): +2 PL to each VT you discarded an Ally from.
    private const string Pokattos = "vcard:dc-232";   // Mascot Snap: You may remove up to 2 Exalt tokens from your Opp's VT's. For each ..., -1 PL to those VT's and Generate(1).
    private const string Alluux = "vcard:dc-021";     // Grass PL8 Snap: Target all VT's you control. For each VT you targeted this way, you may Crit: ...
    private const string CriticalCondition = "vcard:aw-245"; // an Ally

    private static int Mana(VCardEffectFixture fixture) => fixture.State.Player(fixture.Me).Resources[VCardTokens.Mana];

    [Fact]
    public void DragonPalsPumpsEachVtItDiscardedAnAllyFromOnce()
    {
        var fixture = new VCardEffectFixture([DragonPals, CyanideChan, CriticalCondition, CyanideChan], []);
        var a = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var b = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
        var pals = fixture.Place(fixture.Me, DragonPals, VCardRules.MascotSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var x = Attach(fixture, fixture.Me, CyanideChan, a);
        var y = Attach(fixture, fixture.Me, CriticalCondition, a);
        var z = Attach(fixture, fixture.Me, CyanideChan, b);
        fixture.ToMain(fixture.Me);
        fixture.State.Player(fixture.Me).Resources.Set(VCardTokens.Mana, 2);

        Assert.True(fixture.Engine.Submit(LockOf(fixture, pals)).Accepted);
        var which = RoundTrip(fixture);
        Assert.Equal(new[] { x, y, z }.Select(VCardEffectFixture.Option).Order(), which.Options.Select(option => option.Id).Order());
        fixture.Answer(VCardEffectFixture.Option(x), VCardEffectFixture.Option(y));
        while (fixture.State.PendingDecisions.FirstOrDefault() is { Kind: DecisionKind.YesNo })
            fixture.Answer("yes");
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal((Pile(fixture.Me), Pile(fixture.Me)), (fixture.Card(x.Id).Zone, fixture.Card(y.Id).Zone));
        Assert.Equal(2, fixture.PowerLevel(fixture.Card(a.Id))); // two Allies from one VT: +2 once
        Assert.Equal(0, fixture.PowerLevel(fixture.Card(b.Id)));
        Assert.Equal(0, Mana(fixture));
    }

    [Fact]
    public void PokattosRemovesUpToTwoExaltTokensAndHitsTheVtEachCameFrom()
    {
        foreach (var take in new[] { 2, 0 })
        {
            var fixture = new VCardEffectFixture([Pokattos], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var twice = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var once = fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, 0));
            twice.Counters.Add(new Counter(VCardTokens.Exalt, 2));
            once.Counters.Add(new Counter(VCardTokens.Exalt, 1));
            fixture.ToMain(fixture.Me);
            var mana = Mana(fixture);

            Assert.True(fixture.Play(fixture.Me, Pokattos).Accepted);
            var which = RoundTrip(fixture);
            Assert.Equal(new[] { $"exalt:{twice.Id.Value}:0", $"exalt:{twice.Id.Value}:1", $"exalt:{once.Id.Value}:0" }, which.Options.Select(option => option.Id));
            Assert.Equal((0, 2), (which.MinSelections, which.MaxSelections));
            fixture.Answer(which.Options.Take(take).Select(option => option.Id).ToArray());
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(2 - take, fixture.Card(twice.Id).CounterTotal(VCardTokens.Exalt));
            Assert.Equal(-take, fixture.PowerLevel(fixture.Card(twice.Id)));
            Assert.Equal((1, 0), (fixture.Card(once.Id).CounterTotal(VCardTokens.Exalt), fixture.PowerLevel(fixture.Card(once.Id))));
            Assert.Equal(mana + take, Mana(fixture));
        }
    }

    [Fact]
    public void AlluuxAsksPerTargetedVtInBoardOrderAndFeedsOrMillsByTheCoin()
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var fixture = new VCardEffectFixture([Alluux], [], seed: seed);
            var a = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var b = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var (pile, lines) = (fixture.Zone(Pile(fixture.Me)).Count, fixture.State.EventLines.Count);

            Assert.True(fixture.Play(fixture.Me, Alluux).Accepted);
            var first = RoundTrip(fixture);
            Assert.Equal(DecisionKind.YesNo, first.Kind);
            Assert.Contains(fixture.State.Cards.GetDefinition(a.Id).Name, first.Prompt);
            fixture.Answer("yes");
            var second = RoundTrip(fixture); // b, then Alluux itself: all your VTs are targeted
            fixture.Answer("no");
            fixture.Answer("no");
            VCardQuestions.AnswerAll(fixture.Engine);
            var heads = fixture.State.EventLines.Skip(lines).Count(line => line.EndsWith(": heads.", StringComparison.Ordinal));
            Assert.Equal(heads, fixture.Card(a.Id).CounterTotal(VCardTokens.Food));
            Assert.Equal(0, fixture.Card(b.Id).CounterTotal(VCardTokens.Food));
            Assert.Equal(pile + 1 - heads, fixture.Zone(Pile(fixture.Me)).Count);
        }
    }

    private const string Yuzu = "vcard:fp-122"; // Electric PL8 Lock: Positive: ... Negative: Swap the position of 2 attached Allies you control.

    [Fact]
    public void YuzusNegativeSwapsTwoAlliesOfDifferentVtsAndAttachesBoth()
    {
        var fixture = new VCardEffectFixture([Yuzu, CyanideChan, CriticalCondition, CyanideChan], []);
        var a = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var yuzu = fixture.Place(fixture.Me, Yuzu, VCardRules.BackstageSlot(fixture.Me, 0));
        var b = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 1));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var x = Attach(fixture, fixture.Me, CyanideChan, a);
        var y = Attach(fixture, fixture.Me, CriticalCondition, b);
        var z = Attach(fixture, fixture.Me, CyanideChan, b);
        fixture.ToMain(fixture.Me);
        var (zoneA, zoneB) = (x.Zone, y.Zone);

        Assert.True(fixture.Engine.Submit(LockOf(fixture, yuzu)).Accepted);
        var which = RoundTrip(fixture);
        Assert.Equal(new[] { $"pair:{x.Id.Value}:{y.Id.Value}", $"pair:{x.Id.Value}:{z.Id.Value}" }.Order(), which.Options.Select(option => option.Id).Order()); // never y with z: one host
        fixture.Answer($"pair:{x.Id.Value}:{y.Id.Value}");
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal((zoneB, b.Id), (fixture.Card(x.Id).Zone, fixture.Card(x.Id).AttachedTo!.Value));
        Assert.Equal((zoneA, a.Id), (fixture.Card(y.Id).Zone, fixture.Card(y.Id).AttachedTo!.Value));
        Assert.Equal(b.Id, fixture.Card(z.Id).AttachedTo);
    }

    private const string Ein = "vcard:aw-189"; // Platinum PL8 Snap: Chain. Reveal the top 2 cards of you and your Opp's deck. You may discard 1 ... or draw 1 ...

    [Fact]
    public void EinRevealsFourCardsAndAsksOnceDiscardOneOfTheirsDrawOneOfMineOrNothing()
    {
        foreach (var answer in new[] { "draw", "discard", "none" })
        {
            var fixture = new VCardEffectFixture([Ein, "vcard:rs-100"], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Me, "vcard:rs-100", VCardRules.BackstageSlot(fixture.Me, 1)); // a Platinum VT: Ein takes Backstage Spot 1 beside it, Chain
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var mine = fixture.State.Zone(Library(fixture.Me)).Order.Take(2).ToList();
            var theirs = fixture.State.Zone(Library(fixture.Opponent)).Order.Take(2).ToList();
            var (hand, pile) = (fixture.Hand(fixture.Me).Count, fixture.Zone(Pile(fixture.Opponent)).Count);

            Assert.True(fixture.Play(fixture.Me, Ein).Accepted);
            var which = RoundTrip(fixture);
            Assert.Equal(theirs.Select(id => $"discard:{id.Value}").Concat(mine.Select(id => $"draw:{id.Value}")).Append("none"),
                which.Options.Select(option => option.Id));
            fixture.Answer(answer switch { "draw" => $"draw:{mine[0].Value}", "discard" => $"discard:{theirs[0].Value}", _ => "none" });
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(hand - 1 + (answer == "draw" ? 1 : 0), fixture.Hand(fixture.Me).Count);
            Assert.Equal(pile + (answer == "discard" ? 1 : 0), fixture.Zone(Pile(fixture.Opponent)).Count);
            Assert.Equal(answer == "draw" ? ZoneKind.Hand : ZoneKind.Library, fixture.Card(mine[0]).Zone.Kind);
        }
    }

    private const string Cottontail = "vcard:fp-038"; // Grass PL8 Lock: ... Grow: Search your deck for 2 Supports of different subtypes. Your Opp. may search ...
    private const string Reinforcement = "vcard:aw-244"; // Restraining Order, a Reinforcement
    private const string Boost = "vcard:rs-180";          // Exposed, a Boost

    [Fact]
    public void CottontailsGrowSearchesTwoSubtypesThenTheOpponentMaySearchTheThird()
    {
        string[] supports = [Boost, Boost, CyanideChan, CyanideChan, Reinforcement, Reinforcement];
        var fixture = new VCardEffectFixture([Cottontail, .. supports], supports);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var cottontail = fixture.Place(fixture.Me, Cottontail, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        foreach (var player in new[] { fixture.Me, fixture.Opponent }) // the Supports belong in the decks, under the cards the turns draw
        {
            foreach (var id in fixture.Hand(player).Where(id => supports.Contains(fixture.State.Cards.GetDefinition(id).Id)).ToList())
            {
                fixture.State.Zone(Hand(player)).Remove(id);
                fixture.State.Zone(Library(player)).InsertAtBottom(id);
                fixture.Card(id).Zone = Library(player);
            }
        }

        Assert.True(fixture.Engine.Submit(LockOf(fixture, cottontail)).Accepted);
        Assert.Empty(fixture.State.PendingDecisions); // Grow: nothing until the start of the next turn, the opponent's half neither
        var first = PassUntilAsked(fixture, "CottontailVA");
        Assert.Equal(fixture.Me, first.Player);
        string Subtype(string option) => fixture.State.Cards.GetDefinition(new CardInstanceId(long.Parse(option["card:".Length..]))).Id;
        Assert.Equal(new[] { Boost, CyanideChan, Reinforcement }.Order(), first.Options.Select(option => Subtype(option.Id)).Order());
        RoundTrip(fixture);
        fixture.Answer(first.Options.First(option => Subtype(option.Id) == Boost).Id);
        var second = RoundTrip(fixture);
        Assert.Equal(new[] { CyanideChan, Reinforcement }.Order(), second.Options.Select(option => Subtype(option.Id)).Order());
        fixture.Answer(second.Options.First(option => Subtype(option.Id) == CyanideChan).Id);

        var theirs = RoundTrip(fixture);
        Assert.Equal(fixture.Opponent, theirs.Player);
        Assert.Equal("none", theirs.Options[^1].Id);
        Assert.Equal(new[] { Reinforcement }, theirs.Options.SkipLast(1).Select(option => Subtype(option.Id)));
        var hand = fixture.Hand(fixture.Opponent).Count;
        fixture.Answer(theirs.Options[0].Id);
        Assert.Equal(hand + 1, fixture.Hand(fixture.Opponent).Count);
    }

    private const string Baobble = "vcard:dc-072"; // Mascot Snap: Search your deck for a PL10 VT. You may use it to evolve a PL9 VT you played this turn. ...

    [Fact]
    public void BaobbleEvolvesAPl9PlayedThisTurnWithTheFoundPl10AndThatEvolutionDrawsOne()
    {
        var fixture = new VCardEffectFixture([Baobble, Fire8, Fire9, Fire9, Fire10], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var eight = fixture.Place(fixture.Me, Fire8, VCardRules.BackstageSlot(fixture.Me, 0));
        var placedNine = fixture.Place(fixture.Me, Fire9, VCardRules.BackstageSlot(fixture.Me, 1)); // on the board, not played this turn
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        foreach (var id in fixture.Hand(fixture.Me).Where(id => fixture.State.Cards.GetDefinition(id).Id == Fire10).ToList())
        {
            fixture.State.Zone(Hand(fixture.Me)).Remove(id);
            fixture.State.Zone(Library(fixture.Me)).InsertAtBottom(id);
            fixture.Card(id).Zone = Library(fixture.Me);
        }

        var nine = fixture.Card(fixture.InHand(fixture.Me, Fire9));
        var evolved = fixture.Engine.Submit(new PlayCardAction { Card = nine.Id, Player = fixture.Me, Targets = [eight.Id] });
        Assert.True(evolved.Accepted, evolved.Error);
        VCardQuestions.AnswerAll(fixture.Engine);
        var hand = fixture.Hand(fixture.Me).Count;

        Assert.True(fixture.Play(fixture.Me, Baobble).Accepted);
        var which = RoundTrip(fixture);
        Assert.Equal(new[] { VCardEffectFixture.Option(nine) }, which.Options.Select(option => option.Id)); // the placed PL9 was not played
        Assert.Equal(0, which.MinSelections);
        fixture.Answer(VCardEffectFixture.Option(nine));
        VCardQuestions.AnswerAll(fixture.Engine);
        var ten = fixture.Card(fixture.Zone(VCardRules.BackstageSlot(fixture.Me, 0)).Single());
        Assert.Equal(Fire10, fixture.State.Cards.GetDefinition(ten.Id).Id);
        Assert.Equal(ZoneKind.OutsideTheGame, fixture.Card(nine.Id).Zone.Kind);
        Assert.Equal(hand - 1 + 1, fixture.Hand(fixture.Me).Count); // the Mascot played, the PL10 found and used, one card drawn
        Assert.Equal(VCardRules.BackstageSlot(fixture.Me, 1), fixture.Card(placedNine.Id).Zone);
    }

    private const string Guumi = "vcard:dc-008";   // Water Mascot Snap: Submerge an Opp's VT. While that VT is Submerged this way, -1 PL to 2 VT's ... when that VT moves.
    private const string HotSwap = "vcard:fp-254"; // Support: Swap the position of 2 of your VT's that are different elements. ...

    [Fact]
    public void GuumiHitsTwoOpposingVtsEachTimeTheVtItSubmergedMoves()
    {
        var fixture = new VCardEffectFixture([Guumi], [HotSwap, Water]);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var a = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var b = fixture.Place(fixture.Opponent, Water, VCardRules.BackstageSlot(fixture.Opponent, 0));
        var c = fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, 1));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, Guumi).Accepted);
        var submerge = RoundTrip(fixture);
        fixture.Answer(VCardEffectFixture.Option(b));
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(1, fixture.Card(b.Id).CounterTotal(VCardTokens.Submerge));
        Assert.Equal((0, 0, 0), (fixture.PowerLevel(fixture.Card(a.Id)), fixture.PowerLevel(fixture.Card(b.Id)), fixture.PowerLevel(fixture.Card(c.Id))));

        fixture.PassUntil(() => fixture.State.ActivePlayer == fixture.Opponent && fixture.State.Phase == VCardRules.PhaseMain, "the Opp's Main Phase");
        var swap = fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Opponent, HotSwap), Player = fixture.Opponent });
        Assert.True(swap.Accepted, swap.Error);
        var pairs = fixture.Question();
        fixture.Answer($"pair:{a.Id.Value}:{b.Id.Value}");
        var hit = PassUntilAsked(fixture, "Abyssal Guumi");
        Assert.Equal(fixture.Me, hit.Player);
        RoundTrip(fixture);
        fixture.Answer(VCardEffectFixture.Option(a), VCardEffectFixture.Option(c));
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(VCardRules.ActiveSpot(fixture.Opponent), fixture.Card(b.Id).Zone);
        Assert.Equal(-1, fixture.PowerLevel(fixture.Card(c.Id)));
        Assert.True(fixture.PowerLevel(fixture.Card(a.Id)) <= 0); // -1, and Hot Swap's +1 may have gone to it
    }

    private const string SpringBao = "vcard:aw-085"; // Grass PL8 Lock: Feed 1 VT. If this VT participates in combat, return an attached Ally to your hand instead ...

    [Fact]
    public void SpringBaoReturnsOneOfItsAlliesToTheHandWhenItFightsAsTheActiveVt()
    {
        var fixture = new VCardEffectFixture([SpringBao, CyanideChan, CriticalCondition], []);
        var bao = fixture.Place(fixture.Me, SpringBao, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var x = Attach(fixture, fixture.Me, CyanideChan, bao);
        var y = Attach(fixture, fixture.Me, CriticalCondition, bao);
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Engine.Submit(LockOf(fixture, bao)).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine); // Feed 1 VT
        DecisionRequest? asked = null;
        for (var guard = 0; guard < 800 && asked is null; guard++)
        {
            if (fixture.State.PendingDecisions.FirstOrDefault() is { } open)
            {
                if (open.Prompt.Contains("attached Ally to return", StringComparison.Ordinal))
                {
                    asked = open;
                    break;
                }

                var count = Math.Max(open.MinSelections, Math.Min(1, open.MaxSelections));
                Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, open.Options.Where(option => option.Enabled).Take(count).Select(option => option.Id).ToList())).Accepted);
                continue;
            }

            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.PriorityPlayer }).Accepted);
        }

        Assert.NotNull(asked);
        Assert.Equal(fixture.Me, asked!.Player);
        var which = RoundTrip(fixture);
        Assert.Equal(new[] { x, y }.Select(VCardEffectFixture.Option).Order(), which.Options.Select(option => option.Id).Order());
        fixture.Answer(VCardEffectFixture.Option(y));
        VCardQuestions.AnswerAll(fixture.Engine);
        // The hand limit of the same After Combat Phase (7.4.1.4) may discard it again: the move to the hand is what this checks.
        Assert.Contains(fixture.State.EventLines, line => line.Contains($"Card={y.Id}|CardName={fixture.State.Cards.GetDefinition(y.Id).Name}|From=AttachedSupport:P0|To=Hand:P0", StringComparison.Ordinal));
        Assert.Contains(fixture.State.EventLines, line => line.Contains($"returns {fixture.State.Cards.GetDefinition(y.Id).Name} to their hand instead of discarding it.", StringComparison.Ordinal));
        Assert.Equal(Pile(fixture.Me), fixture.Card(x.Id).Zone);
    }
}
