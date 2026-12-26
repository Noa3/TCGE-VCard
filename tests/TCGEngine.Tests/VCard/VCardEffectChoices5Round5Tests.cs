// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round r1223, round 5 (choices5): the cards of the lead's List V2 this round admits, each on its real card in a real
/// <see cref="MatchEngine"/>, with the case where nothing may happen, and a snapshot taken while each new question is open.
/// </summary>
public sealed class VCardEffectChoices5Round5Tests
{
    private const string FoxyReine = "vcard:rs-010";  // Water PL8 Snap: You may return a VT you control to your hand. (the fixture's Water filler)
    private const string Rainhoe = "vcard:rs-091";    // VT Lock: Positive: Unlock a card you control. ... (clarified: not herself)
    private const string Bro = "vcard:rs-130";        // Mascot Snap: +1 PL to a VT you control and move it to an empty spot.
    private const string Guildie = "vcard:aw-120";    // Mascot Snap: Grow: Move your Active VT to an empty spot on your Backstage. +1 PL ... Move a VT ...
    private const string PlaybackError = "vcard:dc-255"; // Support: Discard the top 2 cards of your deck, return your last discarded Ally ...
    private const string Shoto = "vcard:rs-097";      // VT Lock: Return a card from your hand to your deck to take a card from your discard pile. ...
    private const string Monarch8 = "vcard:rs-001";   // Water PL8
    private const string Monarch9 = "vcard:rs-002";   // Water PL9, evolves from it
    private const string CyanideChan = "vcard:rs-181"; // an Ally
    private const string CriticalCondition = "vcard:aw-245"; // an Ally
    private const string Pestonini = "vcard:rs-128";  // a Mascot
    private const string Ikamaru = "vcard:aw-024";    // Mascot Snap: If your Opp. has a Submerged VT, you may discard 1 Support ... -2 PL to that VT.
    private const string Labchat = "vcard:aw-176";    // Mascot Snap: You may spend 3 Coins to trigger a Snap.
    private const string Trickywi = "vcard:rs-064";   // Fire PL8 Snap: Discard the top 2 cards of your Opp's deck.
    private const string Hand0325 = "vcard:dc-124";   // Mascot Lock: Each player chooses a VT they control and Crits: On success, +1 PL ... On fail, -1 PL ...
    private const string Squishies = "vcard:dc-156";  // Mascot Snap: Swap all status effects affecting 2 VT's.
    private const string GassingUp = "vcard:aw-248";  // Support: For each Unlocked VT you control, Crit. For each success, reveal the top card ...
    private const string Toany = "vcard:fp-001";      // Mascot Lock: For each Unlocked VT you control, Crit. For each success, -1 PL to a VT ... with Lock or a Passive.
    private const string Chillbot = "vcard:dc-028";   // Mascot Echo: -1 PL to 2 VT's your Opp. controls that are adjacent and the same element.
    private const string Laimu = "vcard:dc-193";      // Divine PL8 Lock: Unity(1): +1 PL to up to 2 VT's you control with Unity. Crit: ...
    private const string CyFy = "vcard:dc-181";       // Divine PL8 printing Unity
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

    // ------------------------------------------------------------------------------------------ return and move VTs

    [Fact]
    public void FoxyReineReturnsOnlyTheLowestFormAndDiscardsTheRestAndAsksNoFirst()
    {
        var fixture = new VCardEffectFixture([Monarch9, FoxyReine, Monarch8, CyanideChan], [], catalogue: VCardCatalog.Load());
        var lower = fixture.Place(fixture.Me, Monarch8, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, Monarch9).Accepted); // evolves the Active VT
        VCardQuestions.AnswerAll(fixture.Engine);
        var evolved = fixture.Card(fixture.Zone(VCardRules.ActiveSpot(fixture.Me)).Single());
        var ally = Attach(fixture, fixture.Me, CyanideChan, evolved);
        evolved.Counters.Add(new Counter(VCardTokens.Decay, 1));

        Assert.True(fixture.Play(fixture.Me, FoxyReine).Accepted);
        var may = fixture.Question();
        Assert.Equal("no", may.Options[0].Id); // it only costs the asked player a VT on the board
        fixture.Answer("yes");
        var question = RoundTrip(fixture);
        Assert.Equal(fixture.Me, question.Player);
        fixture.Answer(VCardEffectFixture.Option(evolved));
        VCardQuestions.AnswerAll(fixture.Engine); // 1.1.0.5 fills the Active Spot with FoxyReine

        Assert.Equal(Hand(fixture.Me), fixture.Card(lower.Id).Zone);
        Assert.Empty(fixture.Card(lower.Id).Counters);
        Assert.Equal(Pile(fixture.Me), fixture.Card(evolved.Id).Zone);
        Assert.Equal(Pile(fixture.Me), fixture.Card(ally.Id).Zone);
        Assert.Single(fixture.Zone(VCardRules.ActiveSpot(fixture.Me)));
    }

    [Fact]
    public void FoxyReineDeclinedReturnsNothing()
    {
        var fixture = new VCardEffectFixture([FoxyReine, Monarch8], [], catalogue: VCardCatalog.Load());
        var active = fixture.Place(fixture.Me, Monarch8, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, FoxyReine).Accepted);
        fixture.Answer("no");
        Assert.Empty(fixture.State.PendingDecisions);
        Assert.Equal(VCardRules.ActiveSpot(fixture.Me), fixture.Card(active.Id).Zone);
    }

    [Fact]
    public void BroPumpsAVtAndMovesItToAChosenEmptySpotPayingExalt()
    {
        var fixture = new VCardEffectFixture([Bro], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var back = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        back.Counters.Add(new Counter(VCardTokens.Exalt, 1)); // 8.1 Exalt: -1 PL per move

        Assert.True(fixture.Play(fixture.Me, Bro).Accepted);
        fixture.Answer(VCardEffectFixture.Option(back)); // the +1 PL target
        var spots = RoundTrip(fixture);
        Assert.Equal(["own-spot:backstage:1", "own-spot:backstage:2", "own-spot:backstage:3"], spots.Options.Select(option => option.Id));
        fixture.Answer("own-spot:backstage:3");
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(VCardRules.BackstageSlot(fixture.Me, 3), fixture.Card(back.Id).Zone);
        Assert.Equal(0, fixture.PowerLevel(fixture.Card(back.Id))); // +1, then -1 for the Exalted move
    }

    [Fact]
    public void BroWithoutAnEmptySpotOnlyPumps()
    {
        var fixture = new VCardEffectFixture([Bro], []);
        var vts = new[] { VCardRules.ActiveSpot(fixture.Me) }.Concat(Enumerable.Range(0, 4).Select(slot => VCardRules.BackstageSlot(fixture.Me, slot)))
            .Select(spot => fixture.Place(fixture.Me, Water, spot)).ToList();
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, Bro).Accepted);
        fixture.Answer(VCardEffectFixture.Option(vts[2]));
        Assert.Empty(fixture.State.PendingDecisions); // no empty spot: no move question
        Assert.Equal(1, fixture.PowerLevel(fixture.Card(vts[2].Id)));
        Assert.Equal(VCardRules.BackstageSlot(fixture.Me, 1), fixture.Card(vts[2].Id).Zone);
    }

    [Fact]
    public void GuildiesGrowMovesTheActiveVtBackPumpsItAndFillsTheActiveSpotWithTheChosenVt()
    {
        var fixture = new VCardEffectFixture([Guildie], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 1));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, Guildie).Accepted);

        var spot = PassUntilAsked(fixture, "Guildie"); // Grow: the start of my next turn
        var active = fixture.Card(fixture.Zone(VCardRules.ActiveSpot(fixture.Me)).Single());
        var level = fixture.PowerLevel(active);
        Assert.Equal(spot.Id, RoundTrip(fixture).Id);
        Assert.All(spot.Options, option => Assert.StartsWith("own-spot:backstage:", option.Id));
        fixture.Answer(spot.Options[0].Id);
        Assert.Equal(level + 1, fixture.PowerLevel(fixture.Card(active.Id))); // "+1 PL to that VT"
        Assert.True(fixture.Zone(VCardRules.ActiveSpot(fixture.Me)).Count == 0); // no refill between the card's sentences

        var who = RoundTrip(fixture); // "Move a VT you control to your Active spot": the moved one too
        Assert.Contains(who.Options, option => option.Id == VCardEffectFixture.Option(active));
        var other = who.Options.First(option => option.Id != VCardEffectFixture.Option(active));
        fixture.Answer(other.Id);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(other.Id, VCardEffectFixture.Option(fixture.Card(fixture.Zone(VCardRules.ActiveSpot(fixture.Me)).Single())));
        Assert.Equal(ZoneKind.Backstage, fixture.Card(active.Id).Zone.Kind);
    }

    // ------------------------------------------------------------------------------------------ Rainhoe's clarification

    [Fact]
    public void RainhoesPositiveUnlocksAnotherCardButNeverHerself()
    {
        foreach (var other in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Rainhoe], []);
            var rainhoe = fixture.Place(fixture.Me, Rainhoe, VCardRules.ActiveSpot(fixture.Me));
            var back = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            back.IsTapped = other;

            Assert.True(fixture.Engine.Submit(LockOf(rainhoe)).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.True(fixture.Card(rainhoe.Id).IsTapped); // not herself
            Assert.False(fixture.Card(back.Id).IsTapped);
        }
    }

    // ------------------------------------------------------------------------------------------ the card the effect returned

    [Fact]
    public void PlaybackErrorReturnsTheLastDiscardedAllyWhichCannotBePlayedThisTurn()
    {
        foreach (var milled in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([PlaybackError, CriticalCondition, .. Deep(Water, CyanideChan)], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var older = fixture.Place(fixture.Me, CriticalCondition, Pile(fixture.Me));
            fixture.ToMain(fixture.Me);
            var ally = milled ? OnTop(fixture, fixture.Me, CyanideChan) : null;
            if (milled)
                OnTop(fixture, fixture.Me, Water); // the Ally is the second card discarded

            Assert.True(fixture.Play(fixture.Me, PlaybackError).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            var returned = milled ? ally! : older; // the last Ally into the pile
            Assert.True(Hand(fixture.Me) == fixture.Card(returned.Id).Zone, $"{milled}: " + string.Join("\n", fixture.State.EventLines.TakeLast(10)));
            var play = fixture.Engine.Submit(new PlayCardAction { Card = returned.Id, Player = fixture.Me, Targets = [fixture.Zone(VCardRules.ActiveSpot(fixture.Me)).Single()] });
            Assert.False(play.Accepted);
            Assert.DoesNotContain(fixture.Engine.ViewFor(fixture.Me).LegalActions, offer => offer.Action is PlayCardAction { } offered && offered.Card == returned.Id);
        }
    }

    [Fact]
    public void ShotoReturnsAHandCardToTakeOneFromThePileBarredUntilAfterCombat()
    {
        var fixture = new VCardEffectFixture([Shoto, Water, Water, Pestonini], []);
        var shoto = fixture.Place(fixture.Me, Shoto, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var mascot = fixture.Place(fixture.Me, Pestonini, Pile(fixture.Me));
        fixture.ToMain(fixture.Me);
        var (hand, library) = (fixture.Hand(fixture.Me).Count, fixture.Zone(Library(fixture.Me)).Count);

        Assert.True(fixture.Engine.Submit(LockOf(shoto)).Accepted);
        var give = RoundTrip(fixture);
        Assert.Equal(fixture.Me, give.Player);
        fixture.Answer(give.Options[0].Id);
        VCardQuestions.AnswerAll(fixture.Engine); // the only card in the pile is taken
        Assert.Equal(Hand(fixture.Me), fixture.Card(mascot.Id).Zone);
        Assert.Equal(hand, fixture.Hand(fixture.Me).Count);
        Assert.Equal(library + 1, fixture.Zone(Library(fixture.Me)).Count);
        Assert.False(fixture.Play(fixture.Me, Pestonini).Accepted);
        Assert.DoesNotContain(fixture.Engine.ViewFor(fixture.Me).LegalActions, offer => offer.Action is PlayCardAction { } offered && offered.Card == mascot.Id);

        fixture.ToMain(fixture.Opponent);
        Assert.False(fixture.Play(fixture.Me, Pestonini).Accepted); // not a this-turn bar: it lasts to the combat
        ToCombat(fixture);
        fixture.ToMain(fixture.Me);
        var after = fixture.Card(mascot.Id).Zone == Hand(fixture.Me) ? fixture.Play(fixture.Me, Pestonini) : null;
        Assert.True(after is null or { Accepted: true }, after?.Error); // the bar ended with combat
    }

    [Fact]
    public void ShotoWithAnEmptyDiscardPileReturnsNothing()
    {
        var fixture = new VCardEffectFixture([Shoto, Water], []);
        var shoto = fixture.Place(fixture.Me, Shoto, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var hand = fixture.Hand(fixture.Me).Count;

        Assert.True(fixture.Engine.Submit(LockOf(shoto)).Accepted);
        Assert.Empty(fixture.State.PendingDecisions);
        Assert.Equal(hand, fixture.Hand(fixture.Me).Count);
    }

    // ------------------------------------------------------------------------------------------ choose, pay, swap, trigger

    [Fact]
    public void IkamaruAsksForTheSubmergedVtFirstThenTheDiscardAndAlwaysHitsIt()
    {
        foreach (var pay in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Ikamaru, CyanideChan], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var active = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var back = fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, 0));
            fixture.ToMain(fixture.Me);
            active.Counters.Add(new Counter(VCardTokens.Submerge, 1));
            back.Counters.Add(new Counter(VCardTokens.Submerge, 1));

            Assert.True(fixture.Play(fixture.Me, Ikamaru).Accepted);
            var which = RoundTrip(fixture);
            Assert.Equal(fixture.Me, which.Player);
            fixture.Answer(VCardEffectFixture.Option(back));
            var may = fixture.Question();
            Assert.Equal("no", may.Options[0].Id); // the discard only helps the opponent's VT
            fixture.Answer(pay ? "yes" : "no");
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(pay ? 0 : 1, fixture.Card(back.Id).CounterTotal(VCardTokens.Submerge));
            Assert.Equal(pay ? Pile(fixture.Me) : Hand(fixture.Me), fixture.Card(fixture.State.Cards.All().First(card => fixture.State.Cards.GetDefinition(card.Id).Id == CyanideChan).Id).Zone);
            Assert.Equal(-2, fixture.PowerLevel(fixture.Card(back.Id))); // a sentence of its own (4.5.2.3)
            Assert.Equal(1, fixture.Card(active.Id).CounterTotal(VCardTokens.Submerge));
        }
    }

    [Fact]
    public void IkamaruWithoutASubmergedVtDoesNothing()
    {
        var fixture = new VCardEffectFixture([Ikamaru, CyanideChan], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, Ikamaru).Accepted);
        Assert.Empty(fixture.State.PendingDecisions);
        Assert.Equal(0, fixture.PowerLevel(fixture.Card(theirs.Id)));
    }

    [Fact]
    public void LabchatSpendsThreeCoinsToTriggerAnotherSnapItsPlayerControls()
    {
        foreach (var coins in new[] { 3, 2 })
        {
            var fixture = new VCardEffectFixture([Labchat, Trickywi], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Me, Trickywi, VCardRules.BackstageSlot(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            fixture.State.Player(fixture.Me).Resources.Set(VCardTokens.Coins, coins);
            var library = fixture.Zone(Library(fixture.Opponent)).Count;

            Assert.True(fixture.Play(fixture.Me, Labchat).Accepted);
            if (coins >= 3)
            {
                Assert.Equal(fixture.Me, RoundTrip(fixture).Player);
                fixture.Answer("yes");
            }

            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(coins >= 3 ? 0 : coins, fixture.State.Player(fixture.Me).Resources[VCardTokens.Coins]);
            Assert.Equal(library - (coins >= 3 ? 2 : 0), fixture.Zone(Library(fixture.Opponent)).Count); // Trickywi's Snap
        }
    }

    [Fact]
    public void H4ndLetsEachPlayerChooseThenFlipForTheirOwnVt()
    {
        var fixture = new VCardEffectFixture([Hand0325], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var mine = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, 0));
        var mascot = fixture.Place(fixture.Me, Hand0325, VCardRules.MascotSpot(fixture.Me));
        fixture.ToMain(fixture.Me);
        var lines = fixture.State.EventLines.Count;

        Assert.True(fixture.Engine.Submit(LockOf(mascot)).Accepted);
        var first = RoundTrip(fixture);
        Assert.Equal(fixture.Me, first.Player);
        Assert.DoesNotContain(fixture.State.EventLines.Skip(lines), line => line.Contains("Crit", StringComparison.Ordinal)); // chosen before the flip
        fixture.Answer(VCardEffectFixture.Option(mine));
        var second = RoundTrip(fixture);
        Assert.Equal(fixture.Opponent, second.Player);
        Assert.All(second.Options, option => Assert.NotEqual(VCardEffectFixture.Option(mine), option.Id));
        fixture.Answer(VCardEffectFixture.Option(theirs));
        VCardQuestions.AnswerAll(fixture.Engine);

        var flips = fixture.State.EventLines.Skip(lines).Where(line => line.Contains("Crit: success.", StringComparison.Ordinal) || line.Contains("Crit: fail.", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, flips.Count);
        Assert.Equal(flips[0].Contains("success", StringComparison.Ordinal) ? 1 : -1, fixture.PowerLevel(fixture.Card(mine.Id)));
        Assert.Equal(flips[1].Contains("success", StringComparison.Ordinal) ? 1 : -1, fixture.PowerLevel(fixture.Card(theirs.Id)));
    }

    [Fact]
    public void SquishiesSwapsTheVtsOwnStatusesAndLeavesTheSpotsTokens()
    {
        var fixture = new VCardEffectFixture([Squishies], []);
        var mine = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, 0));
        fixture.ToMain(fixture.Me);
        mine.Counters.Add(new Counter(VCardTokens.Decay, 2));
        theirs.Counters.Add(new Counter(VCardTokens.Exalt, 1));
        var burn = VCardTokens.SpotKey(VCardTokens.Burn, VCardRules.ActiveSpot(fixture.Me));
        fixture.State.Player(fixture.Me).Resources.Set(burn, 1);

        Assert.True(fixture.Play(fixture.Me, Squishies).Accepted);
        var first = RoundTrip(fixture);
        Assert.Equal(VCardEffectFixture.Option(mine), first.Options[0].Id); // the resolver's own status first
        fixture.Answer(VCardEffectFixture.Option(mine));
        var second = RoundTrip(fixture);
        fixture.Answer(VCardEffectFixture.Option(theirs));
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal((0, 1), (fixture.Card(mine.Id).CounterTotal(VCardTokens.Decay), fixture.Card(mine.Id).CounterTotal(VCardTokens.Exalt)));
        Assert.Equal((2, 0), (fixture.Card(theirs.Id).CounterTotal(VCardTokens.Decay), fixture.Card(theirs.Id).CounterTotal(VCardTokens.Exalt)));
        Assert.Equal(1, fixture.State.Player(fixture.Me).Resources[burn]);
    }

    [Fact]
    public void SquishiesWithoutAnyStatusAsksNothing()
    {
        var fixture = new VCardEffectFixture([Squishies], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, Squishies).Accepted);
        Assert.Empty(fixture.State.PendingDecisions);
    }

    // ------------------------------------------------------------------------------------------ a counted Crit read by the next sentence

    [Fact]
    public void ToanyHitsAnOpposingLockOrPassiveVtOncePerSuccessOfItsUnlockedVts()
    {
        var seen = new HashSet<bool>();
        for (ulong seed = 1; seed <= 24 && seen.Count < 2; seed++)
        {
            var fixture = new VCardEffectFixture([Toany, Fire], [], seed: seed);
            fixture.Place(fixture.Me, Fire, VCardRules.ActiveSpot(fixture.Me)); // a Lock VT, Unlocked: one coin
            var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent)); // a Lock VT
            var toany = fixture.Place(fixture.Me, Toany, VCardRules.MascotSpot(fixture.Me));
            fixture.ToMain(fixture.Me);
            var lines = fixture.State.EventLines.Count;

            Assert.True(fixture.Engine.Submit(LockOf(toany)).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            var success = fixture.State.EventLines.Skip(lines).Any(line => line.Contains("Crit: success.", StringComparison.Ordinal)
                                                                           || line.Contains("Crit(1): 1 success", StringComparison.Ordinal));
            seen.Add(success);
            Assert.Equal(success ? -1 : 0, fixture.PowerLevel(fixture.Card(theirs.Id)));
        }

        Assert.Equal(2, seen.Count);
    }

    [Fact]
    public void GassingUpRevealsOneOpposingCardPerSuccessAndMayDiscardOneReturningTheRest()
    {
        for (ulong seed = 1; seed <= 24; seed++)
        {
            var fixture = new VCardEffectFixture([GassingUp, Fire, Fire], [], seed: seed);
            fixture.Place(fixture.Me, Fire, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Me, Fire, VCardRules.BackstageSlot(fixture.Me, 0)); // two Unlocked Lock VTs: Crit(2)
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var (library, pile) = (fixture.Zone(Library(fixture.Opponent)).Count, fixture.Zone(Pile(fixture.Opponent)).Count);
            var top = fixture.Zone(Library(fixture.Opponent)).Take(2).ToList();
            var lines = fixture.State.EventLines.Count;

            Assert.True(fixture.Play(fixture.Me, GassingUp).Accepted);
            var successes = fixture.State.EventLines.Skip(lines).Select(line => System.Text.RegularExpressions.Regex.Match(line, @"Crit\(2\): (\d) success"))
                .Where(match => match.Success).Select(match => int.Parse(match.Groups[1].Value)).Single();
            if (successes == 0)
            {
                Assert.Empty(fixture.State.PendingDecisions);
                continue;
            }

            var may = RoundTrip(fixture);
            Assert.Equal(fixture.Me, may.Player);
            Assert.Equal(0, may.MinSelections); // "You may discard one"
            Assert.Equal(successes, may.Options.Count); // one revealed card per success
            fixture.Answer(may.Options[0].Id);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(pile + 1, fixture.Zone(Pile(fixture.Opponent)).Count);
            Assert.Equal(library - 1, fixture.Zone(Library(fixture.Opponent)).Count);
            Assert.Contains(fixture.Zone(Pile(fixture.Opponent))[0], top.Take(successes));
            return;
        }

        Assert.Fail("no seed flipped a success");
    }

    // ------------------------------------------------------------------------------------------ pairs and keyword targets

    [Fact]
    public void ChillbotOffersOnlyAdjacentSameElementPairsOfTheOpponent()
    {
        var fixture = new VCardEffectFixture([Chillbot], [Water, Water]);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var backs = new[] { Fire, Fire, Water, Water }.Select((card, slot) => fixture.Place(fixture.Opponent, card, VCardRules.BackstageSlot(fixture.Opponent, slot))).ToList();
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, Chillbot).Accepted);
        var question = RoundTrip(fixture); // spots 1+2 (Fire) and 3+4 (Water); 2+3 differ
        Assert.Equal(2, question.Options.Count);
        Assert.All(question.Options, option => Assert.StartsWith("pair:", option.Id));
        var water = $"pair:{backs[2].Id.Value}:{backs[3].Id.Value}";
        Assert.Contains(question.Options, option => option.Id == water);
        fixture.Answer(water);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal([0, 0, -1, -1], backs.Select(vt => fixture.PowerLevel(fixture.Card(vt.Id))));
    }

    [Fact]
    public void ChillbotWithoutSuchAPairDoesNothing()
    {
        var fixture = new VCardEffectFixture([Chillbot], [Water]);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var backs = new[] { Fire, Water }.Select((card, slot) => fixture.Place(fixture.Opponent, card, VCardRules.BackstageSlot(fixture.Opponent, slot))).ToList();
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, Chillbot).Accepted);
        Assert.Empty(fixture.State.PendingDecisions);
        Assert.All(backs, vt => Assert.Equal(0, fixture.PowerLevel(fixture.Card(vt.Id))));
    }

    [Fact]
    public void LaimuPumpsUpToTwoOfItsPlayersUnityVtsOnly()
    {
        var fixture = new VCardEffectFixture([Laimu, CyFy], []);
        var laimu = fixture.Place(fixture.Me, Laimu, VCardRules.ActiveSpot(fixture.Me));
        var cyfy = fixture.Place(fixture.Me, CyFy, VCardRules.BackstageSlot(fixture.Me, 0));
        var plain = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 1));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Engine.Submit(LockOf(laimu)).Accepted);
        var question = RoundTrip(fixture);
        Assert.Equal(new[] { laimu, cyfy }.Select(VCardEffectFixture.Option).Order(), question.Options.Select(option => option.Id).Order());
        fixture.Answer(VCardEffectFixture.Option(laimu), VCardEffectFixture.Option(cyfy));
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal((1, 1, 0), (fixture.PowerLevel(fixture.Card(laimu.Id)), fixture.PowerLevel(fixture.Card(cyfy.Id)), fixture.PowerLevel(fixture.Card(plain.Id))));
    }
}
