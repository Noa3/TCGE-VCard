// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// A match on stacked libraries (dealt in list order) with helpers to put a card on a spot for a fixture and to
/// drive phases while answering what effects ask. Cards are named by id only here, in the tests - never in the module.
/// </summary>
internal sealed class VCardEffectFixture
{
    /// <summary>
    /// The catalogue the fixture plays with: the embedded one in which the two fillers do nothing, whatever the rules learn to
    /// run. The Water filler's text is blanked (its printed effect runs since r1223 round 5); the Fire filler carries
    /// <see cref="UnreadText"/>, so it stays what the tests use it as: a Lockable card whose effect is refused. Id, element,
    /// Power Level and label are the printed ones. The two cards' own tests pass the real catalogue
    /// (<c>catalogue: VCardCatalog.Load()</c>).
    /// </summary>
    public static readonly VCardCatalog Catalogue = WithIdleFillers();

    /// <summary>A sentence no VCard card prints and the reader refuses.</summary>
    public const string UnreadText = "Tell your Opp. a joke.";

    private static VCardCatalog WithIdleFillers()
    {
        using var stream = typeof(VCardCatalog).Assembly.GetManifestResourceStream("TCGEngine.Games.VCard.Data.vcard-cards.json")
            ?? throw new InvalidOperationException("The VCard catalogue resource is missing.");
        var document = System.Text.Json.Nodes.JsonNode.Parse(stream)!;
        var filler = document["cards"]!.AsArray().Single(row => (string?)row!["id"] == WaterFiller)!;
        filler["text"] = "";
        filler["textKind"] = "none";
        document["cards"]!.AsArray().Single(row => (string?)row!["id"] == FireFiller)!["text"] = UnreadText;
        return VCardCatalog.Parse(document.ToJsonString());
    }

    /// <summary>
    /// A Water PL8 that is a blank body: FoxyReine, whose text <see cref="Catalogue"/> blanks (its printed "You may return a VT
    /// you control to your hand." runs since r1223 round 5). Rules versions 8 and 9 used Bao The Whale ("Undertow 1.", then a maybe-rule), whose text
    /// was reviewed as a rule and runs since version 10; versions 10 and 11 used Shylily, which runs since round 4 (cards3:
    /// its High Tide moves Allies, 8.2.2.5). FoxyReine is Paired with no Mascot the tests use (Bro rs-130 only).
    /// <see cref="VCardEffectRound4Tests.TheFixtureFillersAreBlankBodies"/> fails naming the filler that starts to run.
    /// </summary>
    public const string WaterFiller = "vcard:rs-010";

    /// <summary>
    /// A Fire PL8 with a Lock whose text the reader refuses: a blank body (Layna; <see cref="Catalogue"/> gives it
    /// <see cref="UnreadText"/>, so its printed effect may be admitted). Version 8 used Campfire Buffpup, version 9 Punkalopi ("Fuel: Draw 2 cards.", a
    /// maybe-rule then, a reviewed rule that runs since version 10).
    /// </summary>
    public const string FireFiller = "vcard:fp-078";

    public MatchEngine Engine { get; }
    public VCardRules Rules { get; }
    public PlayerId Me { get; }
    public PlayerId Opponent { get; }
    public MatchState State => Engine.State;

    public VCardEffectFixture(IReadOnlyList<string> mine, IReadOnlyList<string> theirs, VCardFormat? format = null, ulong seed = 11,
        VCardCatalog? catalogue = null)
    {
        var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["me"] = Fill(mine, WaterFiller),
            ["them"] = Fill(theirs, FireFiller),
        };
        var config = new MatchConfig
        {
            Players =
            [
                new PlayerConfig { DisplayName = "Me", DeckListId = "me" },
                new PlayerConfig { DisplayName = "Them", DeckListId = "them" },
            ],
            Options = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["format"] = (format ?? VCardFormat.Standard).Name,
                [VCardRules.StackedLibraryKey] = "true",
                // Effect families are pinned from an empty board: rules version 9's start (VCardRules.OpenStartKey).
                [VCardRules.OpenStartKey] = "true",
            },
            RulesVersion = VCardRules.Version,
        };
        Rules = new VCardRules(catalogue ?? Catalogue, decks);
        Engine = new MatchEngine(config, Rules, decks, seed: seed);
        Me = State.Players[0].Id;
        Opponent = State.Players[1].Id;
    }

    private static List<string> Fill(IReadOnlyList<string> head, string filler)
    {
        var deck = head.ToList();
        while (deck.Count < 50)
            deck.Add(filler);
        return deck;
    }

    public List<CardInstanceId> Zone(ZoneId zone) => State.Zone(zone).Order.ToList();

    public List<CardInstanceId> Hand(PlayerId player) => Zone(ZoneId.Of(ZoneKind.Hand, player));

    public CardInstance Card(CardInstanceId id) => State.Cards.Get(id);

    /// <summary>Puts one copy of a card from the player's library or hand onto a spot - fixture setup, not a play.</summary>
    public CardInstance Place(PlayerId player, string cardId, ZoneId spot)
    {
        var id = Zone(ZoneId.Of(ZoneKind.Library, player)).Concat(Hand(player))
            .First(candidate => State.Cards.GetDefinition(candidate).Id == cardId);
        Engine.Runtime.MoveCard(id, spot);
        return Card(id);
    }

    public CardInstanceId InHand(PlayerId player, string cardId) =>
        Hand(player).First(id => State.Cards.GetDefinition(id).Id == cardId);

    /// <summary>Plays a card from hand (it must be there); returns the result without answering questions.</summary>
    public ActionResult Play(PlayerId player, string cardId) =>
        Engine.Submit(new PlayCardAction { Card = InHand(player, cardId), Player = player });

    /// <summary>Passes (answering every question first) until it is this player's Main Phase.</summary>
    public void ToMain(PlayerId player)
    {
        for (var guard = 0; guard < 400; guard++)
        {
            VCardQuestions.AnswerAll(Engine);
            if (State.Phase == VCardRules.PhaseMain && State.ActivePlayer == player)
                return;
            var result = Engine.Submit(new PassPriorityAction { Player = State.ActivePlayer });
            Assert.True(result.Accepted, result.Error);
        }

        Assert.Fail($"Never reached {player}'s Main Phase (turn {State.TurnNumber}, phase {State.Phase}).");
    }

    /// <summary>Passes, answering questions, until <paramref name="condition"/> holds.</summary>
    public void PassUntil(Func<bool> condition, string what, int max = 400)
    {
        for (var guard = 0; guard < max; guard++)
        {
            VCardQuestions.AnswerAll(Engine);
            if (condition())
                return;
            var result = Engine.Submit(new PassPriorityAction { Player = State.ActivePlayer });
            Assert.True(result.Accepted, result.Error);
        }

        Assert.Fail($"Never reached: {what} (turn {State.TurnNumber}, phase {State.Phase}).");
    }

    public DecisionRequest Question() => Assert.Single(State.PendingDecisions);

    public void Answer(params string[] options)
    {
        var request = Question();
        var result = Engine.SubmitAnswer(new DecisionAnswer(request.Id, options));
        Assert.True(result.Accepted, result.Error);
    }

    public int PowerLevel(CardInstance card) => card.CounterTotal(VCardTokens.PowerLevel);

    public static string Option(CardInstance card) => $"card:{card.Id.Value}";
}

/// <summary>
/// Every effect family the reader admits, run through <see cref="MatchEngine"/> with real catalogue cards and
/// submitted actions, each with a case where it must not happen. Questions are answered in the test.
/// </summary>
public sealed class VCardEffectEngineTests
{
    private const string Monarch = "vcard:rs-001";            // Vt Snap: Move your Opp's Mascot to their deck.
    private const string LockLowTideMascot = "vcard:rs-128";  // Mascot Lock: Low Tide: +1 PL to your Active VT. High Tide: Draw a card
    private const string Vexoria = "vcard:aw-169";            // Vt Lock: -1 PL to all VT's.
    private const string MillEcho = "vcard:rs-143";           // Mascot Echo: Discard the top card of Opp's deck.
    private const string DrawAndTarget = "vcard:rs-129";      // Mascot Snap: Draw 1 card. -1 PL to target Backstage VT.
    private const string FeedTwice = "vcard:rs-140";          // Mascot Snap: Feed a VT twice.
    private const string SubmergeVt = "vcard:rs-013";         // Vt Snap: Submerge an Opp's VT.
    private const string DecayMascot = "vcard:rs-141";        // Mascot Snap: Decay 1 Opp's VT by 1.
    private const string CoinMascot = "vcard:rs-160";         // Mascot Lock: Discard a card from your hand. Coin Pile.
    private const string JoltDraw = "vcard:rs-154";           // Mascot Snap: Jolt: You and your Opp. draw 1 card.
    private const string GrowMascot = "vcard:rs-142";         // Mascot Snap: Grow: +1 PL to 2 VT's.
    private const string AllyCoins = "vcard:aw-192";          // Mascot Passive: When your Opp. plays an Ally, Coin Pile.
    private const string FireAlly = "vcard:rs-169";           // Support Ally: Fire Shield (read since round 4, cards3: attaches to a Fire VT only)

    // [cards3] An Ally whose text the reader still refuses ("Additional Allies cannot be attached to this VT.").
    private const string RefusedAlly = "vcard:aw-237"; // its text is made unreadable below: since final6 no printed Ally is refused

    /// <summary>The fixture's catalogue (its two idle fillers) with <see cref="RefusedAlly"/>'s text one the reader refuses.</summary>
    private static VCardCatalog WithRefusedAlly()
    {
        using var stream = typeof(VCardCatalog).Assembly.GetManifestResourceStream("TCGEngine.Games.VCard.Data.vcard-cards.json")
            ?? throw new InvalidOperationException("The VCard catalogue resource is missing.");
        var document = System.Text.Json.Nodes.JsonNode.Parse(stream)!;
        var water = document["cards"]!.AsArray().Single(row => (string?)row!["id"] == VCardEffectFixture.WaterFiller)!;
        water["text"] = "";
        water["textKind"] = "none";
        document["cards"]!.AsArray().Single(row => (string?)row!["id"] == VCardEffectFixture.FireFiller)!["text"] = VCardEffectFixture.UnreadText;
        document["cards"]!.AsArray().Single(row => (string?)row!["id"] == RefusedAlly)!["text"] = VCardEffectFixture.UnreadText;
        return VCardCatalog.Parse(document.ToJsonString());
    }
    private const string BoostTwo = "vcard:rs-188";           // Support Boost: +1 PL to 2 of your VT's.
    private const string PlusOneAlly = "vcard:aw-245";        // Support Ally: +1 PL. Lock: If you have less Points ...
    private const string Reinforcement = "vcard:aw-229";      // Support Reinforcement: When your Opp. plays two Boosts in the same turn, Crit(2): ...
    private const string MayUndertow = "vcard:aw-005";        // Vt Lock: If this VT has at least 13 PL, you may Undertow 1. Crit: Undertow 1.

    [Fact]
    public void SnapMovesTheOpponentsMascotIntoTheirDeckAndDoesNothingWithoutOne()
    {
        var fixture = new VCardEffectFixture([Monarch, Monarch], [LockLowTideMascot]);
        var mascot = fixture.Place(fixture.Opponent, LockLowTideMascot, VCardRules.MascotSpot(fixture.Opponent));
        var library = fixture.Zone(ZoneId.Of(ZoneKind.Library, fixture.Opponent)).Count;
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, Monarch).Accepted);

        // 4.4.3.1: on play. The Mascot went into its owner's deck (8.2.11), which was shuffled.
        Assert.Empty(fixture.Zone(VCardRules.MascotSpot(fixture.Opponent)));
        Assert.Equal(ZoneKind.Library, mascot.Zone.Kind);
        Assert.Equal(library + 1, fixture.Zone(ZoneId.Of(ZoneKind.Library, fixture.Opponent)).Count);

        // No Mascot: no target (4.5.1.3), nothing else moves, no question.
        Assert.True(fixture.Play(fixture.Me, Monarch).Accepted);
        Assert.Equal(library + 1, fixture.Zone(ZoneId.Of(ZoneKind.Library, fixture.Opponent)).Count);
        Assert.Empty(fixture.State.PendingDecisions);
    }

    [Fact]
    public void LockIsATurnActionThatRotatesTheCardRunsItsEffectAndCannotRepeat()
    {
        var fixture = new VCardEffectFixture([Vexoria, Monarch], []);
        var vexoria = fixture.Place(fixture.Me, Vexoria, VCardRules.ActiveSpot(fixture.Me));
        var monarch = fixture.Place(fixture.Me, Monarch, VCardRules.BackstageSlot(fixture.Me, 0));
        var theirs = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        var offers = fixture.Rules.GetLegalActions(fixture.State, fixture.Me)
            .Where(offer => offer.Action is ActivateAbilityAction).ToList();
        var offer = Assert.Single(offers); // Monarch is Snap: it has no Lock (4.4.2.7).
        Assert.Equal(vexoria.Id, ((ActivateAbilityAction)offer.Action).Card);
        Assert.Equal("Lock Vexoria the Sun Eater", offer.Label);

        Assert.True(fixture.Engine.Submit(offer.Action).Accepted);

        // 4.4.2.3-4: rotated, and "-1 PL to all VT's" hit every VTuber on the board.
        Assert.True(vexoria.IsTapped);
        Assert.Contains(VCardRules.LockedTag, fixture.Rules.GetCardKeywordsForView(fixture.State, vexoria)!);
        Assert.Equal(-1, fixture.PowerLevel(vexoria));
        Assert.Equal(-1, fixture.PowerLevel(monarch));
        Assert.Equal(-1, fixture.PowerLevel(theirs));
        Assert.Equal(7, fixture.Rules.PowerLevelOf(fixture.State, fixture.Me).Total);

        // A Locked card cannot be Locked again (4.4.2.5) and is no longer offered.
        var again = fixture.Engine.Submit(new ActivateAbilityAction { Card = vexoria.Id, AbilityId = VCardRules.LockAbilityId, Player = fixture.Me });
        Assert.False(again.Accepted);
        Assert.Contains("4.4.2.5", again.Error);
        Assert.DoesNotContain(fixture.Rules.GetLegalActions(fixture.State, fixture.Me), candidate => candidate.Action is ActivateAbilityAction);

        // And a card without Lock is refused by rule (4.4.2.7).
        var snap = fixture.Engine.Submit(new ActivateAbilityAction { Card = monarch.Id, AbilityId = VCardRules.LockAbilityId, Player = fixture.Me });
        Assert.False(snap.Accepted);
        Assert.Contains("4.4.2.7", snap.Error);
    }

    [Fact]
    public void LowTideRunsInTheFirstThreeTurnsOfTheRoundAndHighTideDoesNot()
    {
        var fixture = new VCardEffectFixture([LockLowTideMascot], []);
        var vt = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
        var mascot = fixture.Place(fixture.Me, LockLowTideMascot, VCardRules.MascotSpot(fixture.Me));
        fixture.ToMain(fixture.Me);
        var hand = fixture.Hand(fixture.Me).Count;

        Assert.True(fixture.Engine.Submit(new ActivateAbilityAction { Card = mascot.Id, AbilityId = VCardRules.LockAbilityId, Player = fixture.Me }).Accepted);

        // Turn one of the round: Low Tide (+1 PL to the Active VTuber); the High Tide draw does not happen.
        Assert.Equal(1, fixture.PowerLevel(vt));
        Assert.Equal(hand, fixture.Hand(fixture.Me).Count);
    }

    [Fact]
    public void EchoTriggersOnPlayAndAgainAtTheEndOfTheAfterCombatPhase()
    {
        var fixture = new VCardEffectFixture([MillEcho], []);
        fixture.ToMain(fixture.Me);
        var library = ZoneId.Of(ZoneKind.Library, fixture.Opponent);
        var before = fixture.Zone(library).Count;

        Assert.True(fixture.Play(fixture.Me, MillEcho).Accepted);
        Assert.Equal(before - 1, fixture.Zone(library).Count); // 4.4.4.1: on play.

        // One round: the opponent draws in each of its six turns, then combat (a complete tie: no VTuber anywhere)
        // and the After Combat Phase, at whose end the Echo triggers again (4.4.4.2).
        fixture.PassUntil(() => fixture.State.TurnNumber == 1 + 2 * VCardFormat.Standard.TurnsPerRound, "the second round");
        Assert.Equal(before - 1 - VCardFormat.Standard.TurnsPerRound - 1, fixture.Zone(library).Count);
    }

    [Fact]
    public void ATargetQuestionIsAskedWhenThereIsAChoiceAndTheAnswerDecides()
    {
        var fixture = new VCardEffectFixture([DrawAndTarget], []);
        fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
        var left = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.BackstageSlot(fixture.Opponent, 0));
        var right = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.BackstageSlot(fixture.Opponent, 1));
        fixture.ToMain(fixture.Me);
        var hand = fixture.Hand(fixture.Me).Count;

        Assert.True(fixture.Play(fixture.Me, DrawAndTarget).Accepted);

        // "Draw 1 card." resolved; "-1 PL to target Backstage VT." waits for its target.
        Assert.Equal(hand, fixture.Hand(fixture.Me).Count); // one played, one drawn
        var question = fixture.Question();
        Assert.Equal(DecisionKind.ChooseTarget, question.Kind);
        Assert.Equal(fixture.Me, question.Player);
        Assert.Contains("-1 PL to target Backstage VT", question.Prompt);
        Assert.Equal([VCardEffectFixture.Option(left), VCardEffectFixture.Option(right)], question.Options.Select(option => option.Id));

        // Everything else waits (4.6.4.7) - a pass is refused while the question is open.
        Assert.False(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.Me }).Accepted);

        fixture.Answer(VCardEffectFixture.Option(right));
        Assert.Equal(-1, fixture.PowerLevel(right));
        Assert.Equal(0, fixture.PowerLevel(left));
        Assert.Empty(fixture.State.PendingDecisions);
    }

    [Fact]
    public void ASentenceWithoutATargetDoesNothingWhileTheSeparateOneBeforeItStillResolves()
    {
        var fixture = new VCardEffectFixture([DrawAndTarget], []);
        fixture.ToMain(fixture.Me);
        var hand = fixture.Hand(fixture.Me).Count;

        Assert.True(fixture.Play(fixture.Me, DrawAndTarget).Accepted);

        // 4.5.2.3: the period separates the effects; the draw happened, the -1 PL had no target (4.5.1.4).
        Assert.Equal(hand, fixture.Hand(fixture.Me).Count);
        Assert.Empty(fixture.State.PendingDecisions);
    }

    [Fact]
    public void FeedPutsFoodOnAVtYouControlAndFoodCountsAsPowerLevel()
    {
        var fixture = new VCardEffectFixture([FeedTwice, FeedTwice], []);
        var vt = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
        var theirs = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, FeedTwice).Accepted);

        // "Feed a VT twice.": Food is a Buff, only on a VTuber you control (8.2.6.1), so the opponent's is not offered.
        Assert.Equal(2, vt.CounterTotal(VCardTokens.Food));
        Assert.Equal(0, theirs.CounterTotal(VCardTokens.Food));
        var breakdown = fixture.Rules.PowerLevelOf(fixture.State, fixture.Me);
        Assert.Equal(2, breakdown.ValueOf("PowerLevelCounters"));
        Assert.Equal(8 + 2 + breakdown.ValueOf("MascotElementBonus") + breakdown.ValueOf("MascotPairing")
                     + breakdown.ValueOf("ElementalAdvantage"), breakdown.Total);
    }

    [Fact]
    public void SubmergeIsAStatusOnAnOpponentsVtAndADifferentStatusBlocksIt()
    {
        var fixture = new VCardEffectFixture([SubmergeVt, SubmergeVt, DecayMascot], []);
        var theirs = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        // Decay first: 8.2.7.4 - a VTuber that has a Status Effect cannot get a different one.
        Assert.True(fixture.Play(fixture.Me, DecayMascot).Accepted);
        Assert.Equal(1, theirs.CounterTotal(VCardTokens.Decay));

        Assert.True(fixture.Play(fixture.Me, SubmergeVt).Accepted);
        Assert.Equal(0, theirs.CounterTotal(VCardTokens.Submerge));

        // Without the Decay the Submerge lands.
        theirs.Counters.RemoveAll(counter => counter.Type == VCardTokens.Decay);
        Assert.True(fixture.Play(fixture.Me, SubmergeVt).Accepted);
        Assert.Equal(1, theirs.CounterTotal(VCardTokens.Submerge));
    }

    [Fact]
    public void ADiscardFromHandAsksWhichCardAndCoinPileGivesACoinEitherWay()
    {
        var fixture = new VCardEffectFixture([CoinMascot], []);
        var mascot = fixture.Place(fixture.Me, CoinMascot, VCardRules.MascotSpot(fixture.Me));
        fixture.ToMain(fixture.Me);
        var hand = fixture.Hand(fixture.Me);
        var lockIt = new ActivateAbilityAction { Card = mascot.Id, AbilityId = VCardRules.LockAbilityId, Player = fixture.Me };

        Assert.True(fixture.Engine.Submit(lockIt).Accepted);

        var question = fixture.Question();
        Assert.Equal(DecisionKind.ChooseCard, question.Kind);
        Assert.Equal(hand.Count, question.Options.Count);
        var discarded = hand[3];
        fixture.Answer($"card:{discarded.Value}");

        Assert.Equal(ZoneKind.Graveyard, fixture.Card(discarded).Zone.Kind);
        Assert.Equal(1, fixture.State.Player(fixture.Me).Resources[VCardTokens.Coins]);
    }

    [Fact]
    public void JoltRunsOnlyForTheFirstCardOfTheTurn()
    {
        var fixture = new VCardEffectFixture([JoltDraw, VCardEffectFixture.WaterFiller], []);
        fixture.ToMain(fixture.Me);
        var mine = fixture.Hand(fixture.Me).Count;
        var theirs = fixture.Hand(fixture.Opponent).Count;

        Assert.True(fixture.Play(fixture.Me, JoltDraw).Accepted);
        Assert.Equal(mine, fixture.Hand(fixture.Me).Count); // -1 played, +1 drawn
        Assert.Equal(theirs + 1, fixture.Hand(fixture.Opponent).Count);

        var second = new VCardEffectFixture([VCardEffectFixture.WaterFiller, JoltDraw], []);
        second.ToMain(second.Me);
        Assert.True(second.Play(second.Me, VCardEffectFixture.WaterFiller).Accepted);
        var before = second.Hand(second.Opponent).Count;
        Assert.True(second.Play(second.Me, JoltDraw).Accepted);
        Assert.Equal(before, second.Hand(second.Opponent).Count);
    }

    [Fact]
    public void GrowWaitsForTheStartOfYourNextTurn()
    {
        var fixture = new VCardEffectFixture([GrowMascot], []);
        var mine = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
        var theirs = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, GrowMascot).Accepted);
        Assert.Equal(0, fixture.PowerLevel(mine));

        // The opponent's turn passes without it; at the start of my next turn (6.2.1.1) both VTubers - the only
        // two, so no choice - get +1 PL.
        fixture.PassUntil(() => fixture.State.ActivePlayer == fixture.Opponent && fixture.State.Phase == VCardRules.PhaseMain, "their Main");
        Assert.Equal(0, fixture.PowerLevel(mine));
        fixture.PassUntil(() => fixture.State.ActivePlayer == fixture.Me && fixture.State.Phase == VCardRules.PhaseDraw, "my next Draw");
        Assert.Equal(1, fixture.PowerLevel(mine));
        Assert.Equal(1, fixture.PowerLevel(theirs));
    }

    [Fact]
    public void APassiveWatchesTheOpponentsPlaysOfItsSubtypeOnly()
    {
        var fixture = new VCardEffectFixture([AllyCoins], [FireAlly, BoostTwo]);
        fixture.Place(fixture.Me, AllyCoins, VCardRules.MascotSpot(fixture.Me));
        fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Opponent);

        Assert.True(fixture.Play(fixture.Opponent, BoostTwo).Accepted);
        Assert.Equal(0, fixture.State.Player(fixture.Me).Resources[VCardTokens.Coins]);

        Assert.True(fixture.Play(fixture.Opponent, FireAlly).Accepted);
        Assert.Equal(1, fixture.State.Player(fixture.Me).Resources[VCardTokens.Coins]);
    }

    [Fact]
    public void ABoostThatRunsIsDiscardedAndARefusedSupportStillPlaysAsBefore()
    {
        var fixture = new VCardEffectFixture([BoostTwo, Reinforcement, RefusedAlly], [], catalogue: WithRefusedAlly());
        var active = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
        var back = fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.ToMain(fixture.Me);
        var boost = fixture.InHand(fixture.Me, BoostTwo);

        Assert.True(fixture.Play(fixture.Me, BoostTwo).Accepted);
        Assert.Equal(1, fixture.PowerLevel(active));
        Assert.Equal(1, fixture.PowerLevel(back));
        Assert.Equal(ZoneKind.Graveyard, fixture.Card(boost).Zone.Kind); // 4.1.3.4c

        // Rules version 10: a Reinforcement is played in response to the opponent (4.6.3.1), never as a Main Phase
        // play of its own - it is not offered, and playing it anyway is refused with the rule.
        var reinforcement = fixture.InHand(fixture.Me, Reinforcement);
        Assert.DoesNotContain(fixture.Rules.GetLegalActions(fixture.State, fixture.Me),
            offer => offer.Action is PlayCardAction play && play.Card == reinforcement);
        var refused = fixture.Play(fixture.Me, Reinforcement);
        Assert.False(refused.Accepted);
        Assert.Contains("4.6.3.1", refused.Error);
        Assert.Equal(ZoneKind.Hand, fixture.Card(reinforcement).Zone.Kind);

        // A Support whose text the reader refuses still plays as a blank body, and the refusal is visible on it.
        Assert.False(fixture.Rules.ReadingOf(RefusedAlly).Supported);
        var ally = fixture.InHand(fixture.Me, RefusedAlly);
        Assert.True(fixture.Play(fixture.Me, RefusedAlly).Accepted);
        Assert.Equal(ZoneKind.AttachedSupport, fixture.Card(ally).Zone.Kind);
        Assert.Contains(fixture.Rules.GetCardKeywordsForView(fixture.State, fixture.Card(ally))!,
            keyword => keyword.StartsWith(VCardRules.RefusedTagPrefix, StringComparison.Ordinal));
    }

    [Fact]
    public void AnAllysPrintedBonusIsTheAlliesTerm()
    {
        var fixture = new VCardEffectFixture([PlusOneAlly], []);
        fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
        fixture.ToMain(fixture.Me);
        Assert.Equal(0, fixture.Rules.PowerLevelOf(fixture.State, fixture.Me).ValueOf("Allies"));

        Assert.True(fixture.Play(fixture.Me, PlusOneAlly).Accepted);

        Assert.Equal(1, fixture.Rules.PowerLevelOf(fixture.State, fixture.Me).ValueOf("Allies"));
        Assert.Equal(9, fixture.Rules.PowerLevelOf(fixture.State, fixture.Me).Total);
    }

    [Fact]
    public void MayAsksYesOrNoAndOnlyWhenItsConditionHolds()
    {
        var fixture = new VCardEffectFixture([MayUndertow], [Vexoria]);
        var vt = fixture.Place(fixture.Me, MayUndertow, VCardRules.ActiveSpot(fixture.Me));
        var target = fixture.Place(fixture.Opponent, Vexoria, VCardRules.ActiveSpot(fixture.Opponent));
        vt.Counters.Add(new Counter(VCardTokens.PowerLevel, 5)); // 13 PL: "If this VT has at least 13 PL"
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Engine.Submit(new ActivateAbilityAction { Card = vt.Id, AbilityId = VCardRules.LockAbilityId, Player = fixture.Me }).Accepted);

        var question = fixture.Question();
        Assert.Equal(DecisionKind.YesNo, question.Kind);
        Assert.Equal(["yes", "no"], question.Options.Select(option => option.Id));
        fixture.Answer("yes");

        // 8.1 Undertow: the opponent's only Unlocked card with Lock is forced into the Locked state.
        Assert.True(target.IsTapped);
        VCardQuestions.AnswerAll(fixture.Engine);

        // At 8 PL the condition fails and nobody is asked (the Crit line may still Undertow on its own).
        var low = new VCardEffectFixture([MayUndertow], [Vexoria]);
        var lowVt = low.Place(low.Me, MayUndertow, VCardRules.ActiveSpot(low.Me));
        low.Place(low.Opponent, Vexoria, VCardRules.ActiveSpot(low.Opponent));
        low.ToMain(low.Me);
        Assert.True(low.Engine.Submit(new ActivateAbilityAction { Card = lowVt.Id, AbilityId = VCardRules.LockAbilityId, Player = low.Me }).Accepted);
        Assert.DoesNotContain(low.State.PendingDecisions, decision => decision.Kind == DecisionKind.YesNo);
    }

    [Fact]
    public void AQuestionSurvivesASnapshotAndTheRestoredMatchFinishesTheEffect()
    {
        var fixture = new VCardEffectFixture([DrawAndTarget], []);
        // 1.1.0.5 (rules version 10): a Backstage VTuber moves up into an empty Active Spot, so the Active Spot is filled.
        fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.BackstageSlot(fixture.Opponent, 0));
        var right = fixture.Place(fixture.Opponent, VCardEffectFixture.FireFiller, VCardRules.BackstageSlot(fixture.Opponent, 1));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, DrawAndTarget).Accepted);
        var question = fixture.Question();

        var snapshot = MatchSnapshotter.Capture(fixture.Engine);
        Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out var error), error);

        Assert.IsType<VCardEffectContext>(fixture.State.PhaseContext);
        Assert.Equal(question.Id, fixture.Question().Id);
        fixture.Answer(VCardEffectFixture.Option(right));
        Assert.Equal(-1, fixture.PowerLevel(fixture.Card(right.Id)));
        Assert.Empty(Assert.IsType<VCardEffectContext>(fixture.State.PhaseContext).Queue); // this turn's history stays
        Assert.DoesNotContain(fixture.State.Player(fixture.Me).Resources.Amounts.Keys, key => key.StartsWith("vcard:turn", StringComparison.Ordinal));
    }
}
