// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Rules version 10: the Setup Phase of 6.1.1 - the Starting Player (6.1.1.2), the opening hands (6.1.1.4), the Board
/// Setup face down (6.1.1.5) - and the Reveal Phase of each player's first turn (6.1.1.6) with the Erupt timing of 8.1.
/// </summary>
/// <remarks>
/// The fixtures stack their libraries (<see cref="VCardRules.StackedLibraryKey"/>: the first entry is the first card
/// drawn) so a hand is what the test says it is; the coin flip and the assist are measured on shuffled starter decks.
/// The edge cases the owner asked about - no Power Level 8 VTuber anywhere in a deck, a library smaller than the hand - use
/// decks the validator would refuse (5.1.0.1, 5.1.0.2), handed to the rules directly.
/// </remarks>
public sealed class VCardSetupTests
{
    private static readonly VCardCatalog Catalogue = VCardCatalog.Load();

    private const string Bao = "vcard:rs-004";          // Water PL8; Lock only, nothing happens when it is played
    private const string Punkalopi = "vcard:rs-058";    // Fire PL8; Lock only
    private const string Nanoless = "vcard:aw-157";     // Fire PL8; Erupt: look at the top 3 cards of your deck, you may draw 1
    private const string FroggyLoch = "vcard:rs-013";   // Water PL8; Snap: Submerge an Opp's VT
    private const string MonarchNine = "vcard:rs-002";  // Water PL9 (no effect)
    private const string Pestonini = "vcard:rs-128";    // Water Mascot
    private const string WaterShield = "vcard:rs-170";  // Ally

    private static readonly string[] NoPowerLevel8 = [MonarchNine, Pestonini, WaterShield];

    private static List<string> Deck(IEnumerable<string> head, string filler, int size = 50)
    {
        var deck = head.ToList();
        while (deck.Count < size)
            deck.Add(filler);
        return deck;
    }

    private static MatchEngine Create(IReadOnlyList<string> ann, IReadOnlyList<string> ben, ulong seed = 7,
        params (string Key, string Value)[] options)
    {
        var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["ann"] = ann, ["ben"] = ben };
        var config = new MatchConfig
        {
            Players =
            [
                new PlayerConfig { DisplayName = "Ann", DeckListId = "ann" },
                new PlayerConfig { DisplayName = "Ben", DeckListId = "ben" },
            ],
            Options = options.ToDictionary(option => option.Key, option => option.Value, StringComparer.Ordinal),
            RulesVersion = VCardRules.Version,
        };
        return new MatchEngine(config, new VCardRules(Catalogue, decks), decks, seed: seed);
    }

    private static (string, string) Stacked => (VCardRules.StackedLibraryKey, "true");
    private static (string, string) AnnStarts => (VCardRules.StartingPlayerKey, "0");
    private static (string, string) Assist => (VCardRules.OpeningHandAssistKey, "true");
    private static (string, string) Quick => ("format", VCardFormat.Quick.Name);

    private static IReadOnlyList<string> Starter(string id) => VCardOffer.DeckLists()[id];

    private static List<string> Log(MatchEngine engine) => engine.ViewFor(engine.State.Players[0].Id).Log.ToList();

    private static List<CardInstance> Cards(MatchEngine engine, ZoneId zone) =>
        engine.State.Zone(zone).Order.Select(engine.State.Cards.Get).ToList();

    private static List<CardInstance> Hand(MatchEngine engine, PlayerId player) => Cards(engine, ZoneId.Of(ZoneKind.Hand, player));

    private static bool IsPowerLevel8(CardInstance card) => Catalogue.Require(card.DefinitionId) is { Kind: VCardCardKind.Vt, PowerLevel: 8 };

    private static void Answer(MatchEngine engine, params string[] options)
    {
        var request = engine.State.PendingDecisions[0];
        var result = engine.SubmitAnswer(new DecisionAnswer(request.Id, options));
        Assert.True(result.Accepted, result.Error);
    }

    private static string Option(CardInstance card) => $"card:{card.Id.Value}";

    /// <summary>
    /// The first-offer policy of the soak: answer questions, then the seat with priority plays its first offered card,
    /// else passes. Returns the actions taken; throws (fails) on any refused action.
    /// </summary>
    private static int PlayOut(MatchEngine engine, int cap)
    {
        var actions = 0;
        for (; actions < cap && engine.Outcome is null; actions++)
        {
            VCardQuestions.AnswerAll(engine);
            if (engine.Outcome is not null)
                break;
            var legal = engine.Rules.GetLegalActions(engine.State, engine.State.PriorityPlayer);
            Assert.NotEmpty(legal);
            var chosen = legal.FirstOrDefault(offer => offer.Action is PlayCardAction)?.Action
                         ?? legal.First(offer => offer.Action is PassPriorityAction).Action;
            var result = engine.Submit(chosen);
            Assert.True(result.Accepted, result.Error);
        }

        return actions;
    }

    // ------------------------------------------------------------------ 6.1.1.2 the Starting Player

    [Fact]
    public void TheStartingPlayerIsACoinFlipFromTheMatchSeedAndTheLogSaysWhoWon()
    {
        var starters = new HashSet<PlayerId>();
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var engine = Create(Starter(VCardStarterDecks.WaterId), Starter(VCardStarterDecks.FireId), seed);
            var again = Create(Starter(VCardStarterDecks.WaterId), Starter(VCardStarterDecks.FireId), seed);

            // Deterministic per seed (a replay starts with the same player), first in the turn order, named in the log.
            var starter = engine.State.ActivePlayer;
            Assert.Equal(starter, again.State.ActivePlayer);
            Assert.Equal(starter, engine.State.TurnOrder.First());
            Assert.Equal(VCardRules.PhaseSetup, engine.State.Phase);
            var name = engine.State.Player(starter).DisplayName;
            Assert.Contains($"{name} wins the coin flip and goes first.", Log(engine));
            starters.Add(starter);
        }

        // Not always the first seat: the host of a room no longer always begins.
        Assert.Equal(2, starters.Count);
    }

    [Fact]
    public void AnAgreedStartingPlayerGoesFirstWithoutACoinFlip()
    {
        var engine = Create(Starter(VCardStarterDecks.WaterId), Starter(VCardStarterDecks.FireId), 3, (VCardRules.StartingPlayerKey, "1"));
        var ben = engine.State.Players[1].Id;
        Assert.Equal(ben, engine.State.ActivePlayer);
        Assert.Equal(ben, engine.State.TurnOrder.First());
        Assert.Contains("Ben goes first.", Log(engine));
        Assert.DoesNotContain(Log(engine), line => line.Contains("coin flip", StringComparison.Ordinal));
    }

    // ------------------------------------------------------------------ 6.1.1.4 the opening hand

    [Fact]
    public void AnOpeningHandWithoutAPowerLevel8VtuberIsRevealedShuffledBackAndRedrawn()
    {
        // Ann's first seven cards hold no PL8 VTuber; the deck behind them does (Bao The Whale).
        var ann = Deck([MonarchNine, MonarchNine, Pestonini, WaterShield, WaterShield, MonarchNine, Pestonini], Bao);
        var engine = Create(ann, Deck([], Punkalopi), 5, Stacked, AnnStarts);
        var annId = engine.State.Players[0].Id;

        Assert.Contains(Log(engine), line => line.StartsWith("Ann reveals an opening hand without a Power Level 8 VTuber: ", StringComparison.Ordinal));

        // The redrawn hand holds one: Board Setup places it (a question when there are several).
        VCardQuestions.AnswerAll(engine);
        var active = Assert.Single(Cards(engine, VCardRules.ActiveSpot(annId)));
        Assert.True(IsPowerLevel8(active));
        var total = Hand(engine, annId).Count
                    + engine.State.Zone(ZoneId.Of(ZoneKind.Library, annId)).Count
                    + Enumerable.Range(0, VCardRules.BackstageSlots).Sum(slot => engine.State.Zone(VCardRules.BackstageSlot(annId, slot)).Count)
                    + 1;
        Assert.Equal(50, total);
    }

    [Fact]
    public void TheOpeningHandAssistDealsAPowerLevel8VtuberWithoutARedraw()
    {
        // One PL8 VTuber in fifty cards: the official rule would usually redraw; the room's assist deals it at once.
        var ann = Deck([Bao], MonarchNine);
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var engine = Create(ann, Starter(VCardStarterDecks.FireId), seed, Assist, AnnStarts);
            var annId = engine.State.Players[0].Id;
            Assert.DoesNotContain(Log(engine), line => line.StartsWith("Ann reveals an opening hand", StringComparison.Ordinal));

            // The only PL8 was dealt and is the one the Board Setup placed (alone, so without a question).
            var active = Assert.Single(Cards(engine, VCardRules.ActiveSpot(annId)));
            Assert.Equal(Bao, active.DefinitionId);
            Assert.Equal(6, Hand(engine, annId).Count);
        }

        // The official path with the same deck still ends with the PL8 in hand, however many redraws it took.
        var official = Create(ann, Starter(VCardStarterDecks.FireId), 2, AnnStarts);
        Assert.Equal(Bao, Assert.Single(Cards(official, VCardRules.ActiveSpot(official.State.Players[0].Id))).DefinitionId);
    }

    // ------------------------------------------------------------------ The owner's edge cases: no PL8, a short library

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADeckWithoutAnyPowerLevel8VtuberKeepsItsHandPlacesNothingAndTheMatchStillEnds(bool assist)
    {
        // A deck the validator refuses (5.1.0.2), handed to the rules directly: neither path may loop or throw.
        var ann = Deck(NoPowerLevel8, WaterShield);
        var options = new List<(string, string)> { AnnStarts, Quick };
        if (assist)
            options.Add(Assist);
        var engine = Create(ann, Starter(VCardStarterDecks.FireId), 9, options.ToArray());
        var annId = engine.State.Players[0].Id;

        Assert.Contains("Ann has no Power Level 8 VTuber in their deck; the opening hand stands.", Log(engine));
        Assert.Equal(7, Hand(engine, annId).Count);

        // Board Setup: Ann cannot meet 6.1.1.5a's "must play one PL8 VTuber", so she places nothing and the setup goes on.
        Assert.Contains("Ann has no Power Level 8 VTuber in hand and places no VTuber.", Log(engine));
        VCardQuestions.AnswerAll(engine);
        Assert.Empty(Cards(engine, VCardRules.ActiveSpot(annId)));
        Assert.NotEqual(VCardRules.PhaseSetup, engine.State.Phase);

        // The match is not stuck: an empty Active Spot fights at nothing, and the other seat wins the Quick format.
        PlayOut(engine, 3_000);
        Assert.Equal(MatchOutcome.PlayerBWin, engine.Outcome);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALibrarySmallerThanTheOpeningHandIsDealtWhatItHolds(bool assist)
    {
        var options = new List<(string, string)> { AnnStarts };
        if (assist)
            options.Add(Assist);

        // Three cards, one of them a PL8 VTuber (5.1.0.1 refuses the deck; the rules must not throw).
        var engine = Create([Bao, MonarchNine, Pestonini], Starter(VCardStarterDecks.FireId), 4, options.ToArray());
        var annId = engine.State.Players[0].Id;
        Assert.Empty(engine.State.Zone(ZoneId.Of(ZoneKind.Library, annId)).Order);
        Assert.Equal(Bao, Assert.Single(Cards(engine, VCardRules.ActiveSpot(annId))).DefinitionId);
        Assert.Equal(2, Hand(engine, annId).Count);

        // Two cards and no PL8 at all: both cases at once.
        var none = Create([MonarchNine, Pestonini], Starter(VCardStarterDecks.FireId), 4, options.ToArray());
        Assert.Equal(2, Hand(none, none.State.Players[0].Id).Count);
        Assert.Contains("Ann has no Power Level 8 VTuber in their deck; the opening hand stands.", Log(none));

        // Both matches keep running on an empty deck (8.2.10.1 is not a loss).
        foreach (var match in new[] { engine, none })
        {
            var turn = match.State.TurnNumber;
            PlayOut(match, 200);
            Assert.True(match.State.TurnNumber > turn + 4 || match.Outcome is not null);
        }
    }

    // ------------------------------------------------------------------ 6.1.1.5 Board Setup

    [Fact]
    public void TheBoardSetupAsksTheStartingPlayerFirstAndPlacesTheChosenVtubersFaceDown()
    {
        var ann = Deck([Bao, FroggyLoch, Punkalopi, MonarchNine, Pestonini, WaterShield, WaterShield], MonarchNine);
        var ben = Deck([Punkalopi, Punkalopi, MonarchNine, MonarchNine, Pestonini, WaterShield, WaterShield], MonarchNine);
        var engine = Create(ann, ben, 1, Stacked, AnnStarts);
        var (annId, benId) = (engine.State.Players[0].Id, engine.State.Players[1].Id);

        // 6.1.1.1: the Setup Phase is not a turn; its questions are its only moves.
        Assert.Equal(VCardRules.PhaseSetup, engine.State.Phase);
        Assert.Empty(engine.Rules.GetLegalActions(engine.State, annId));
        Assert.False(engine.Rules.Validate(engine.State, new PassPriorityAction { Player = annId }).Accepted);

        // The Starting Player first: exactly one PL8 VTuber for the Active Spot.
        var active = engine.State.PendingDecisions.Single();
        Assert.Equal(annId, active.Player);
        Assert.Equal(annId, engine.State.PriorityPlayer);
        Assert.Equal(DecisionKind.ChooseCard, active.Kind);
        Assert.Equal((1, 1), (active.MinSelections, active.MaxSelections));
        Assert.Equal("Board Setup: choose the Power Level 8 VTuber you place face down in your Active Spot.", active.Prompt);
        var pl8 = Hand(engine, annId).Where(IsPowerLevel8).ToList();
        Assert.Equal(pl8.Select(Option).Order(), active.Options.Select(option => option.Id).Order());

        var bao = pl8.Single(card => card.DefinitionId == Bao);
        Answer(engine, Option(bao));
        Assert.True(bao.IsFaceDown);
        Assert.Equal(VCardRules.ActiveSpot(annId), bao.Zone);

        // Then up to four more onto the Backstage, one VTuber at a time (none finishes), each onto the Backstage Spot the
        // player chooses (rules version 11, G16; asked while more than one spot is free).
        var backstage = engine.State.PendingDecisions.Single();
        Assert.Equal((0, 1), (backstage.MinSelections, backstage.MaxSelections));
        Assert.Equal("Board Setup: choose a Power Level 8 VTuber to place face down on your Backstage, or none to finish.", backstage.Prompt);
        var (froggy, punk) = (pl8.Single(card => card.DefinitionId == FroggyLoch), pl8.Single(card => card.DefinitionId == Punkalopi));
        Answer(engine, Option(froggy));
        var spot = engine.State.PendingDecisions.Single();
        Assert.Equal("Board Setup: choose the Backstage Spot for this VTuber.", spot.Prompt);
        Assert.Equal(["backstage:0", "backstage:1", "backstage:2", "backstage:3"], spot.Options.Select(option => option.Id));
        Assert.Equal("Backstage Spot 3", spot.Options[2].Label);
        Answer(engine, "backstage:2");
        Assert.Equal(VCardRules.BackstageSlot(annId, 2), froggy.Zone);
        Answer(engine, Option(punk));
        Answer(engine, "backstage:0");
        Assert.Equal(VCardRules.BackstageSlot(annId, 0), punk.Zone);
        Assert.True(froggy.IsFaceDown && punk.IsFaceDown);

        // The log names nobody's card.
        Assert.Contains("Ann places a VTuber face down in their Active Spot.", Log(engine));
        Assert.Contains("Ann places 2 VTubers face down on their Backstage.", Log(engine));
        Assert.DoesNotContain(Log(engine), line => line.Contains("Bao The Whale", StringComparison.Ordinal));

        // Then the other player, who holds priority while they set up.
        Assert.Equal(benId, engine.State.PendingDecisions.Single().Player);
        Assert.Equal(benId, engine.State.PriorityPlayer);
        Assert.Equal(VCardRules.PhaseSetup, engine.State.Phase);
    }

    // ------------------------------------------------------------------ 6.1.1.6 the Reveal Phase, 8.1 Erupt

    [Fact]
    public void TheRevealPhaseFlipsTheActiveVtuberThenTheBackstageLeftToRightAndPlaysEach()
    {
        var ann = Deck([Bao, FroggyLoch, Punkalopi, MonarchNine, Pestonini, WaterShield, WaterShield], MonarchNine);
        var ben = Deck([Punkalopi, MonarchNine, MonarchNine, MonarchNine, Pestonini, WaterShield, WaterShield], MonarchNine);
        var engine = Create(ann, ben, 1, Stacked, AnnStarts);
        var (annId, benId) = (engine.State.Players[0].Id, engine.State.Players[1].Id);
        var hand = Hand(engine, annId);
        Answer(engine, Option(hand.Single(card => card.DefinitionId == Bao)));
        Answer(engine, Option(hand.Single(card => card.DefinitionId == FroggyLoch)));
        Answer(engine, "backstage:0");
        Answer(engine, Option(hand.Single(card => card.DefinitionId == Punkalopi)));
        Answer(engine, "backstage:1");

        // Ben holds one PL8 VTuber: it goes to his Active Spot without a question, and the setup ends (6.1.1.5b).
        var benActive = Assert.Single(Cards(engine, VCardRules.ActiveSpot(benId)));
        Assert.True(benActive.IsFaceDown);

        // Ann's first turn begins with her Reveal Phase: the Active VTuber first, then the left-most Backstage one (6.1.1.6b/c).
        Assert.Equal(VCardRules.PhaseReveal, engine.State.Phase);
        Assert.Equal(annId, engine.State.ActivePlayer);
        var reveals = Log(engine).Where(line => line.StartsWith("Ann reveals ", StringComparison.Ordinal)).ToList();
        Assert.Equal(
        [
            "Ann reveals Bao The Whale in their Active Spot.",
            "Ann reveals FroggyLoch on Backstage Spot 1.",
            "Ann reveals Punkalopi on Backstage Spot 2.",
        ], reveals);
        Assert.All(Cards(engine, VCardRules.ActiveSpot(annId)).Concat(Cards(engine, VCardRules.BackstageSlot(annId, 0))),
            card => Assert.False(card.IsFaceDown));

        // "as if played" (6.1.1.6b): FroggyLoch's Snap ran - and Submerged Ben's face-down VTuber, a target that needs no
        // further information (6.1.1.6e).
        Assert.Equal(1, benActive.CounterTotal(VCardTokens.Submerge));
        Assert.True(benActive.IsFaceDown);

        // 6.1.1.6d: passing ends the Reveal Phase and the turn goes on to the Draw Phase.
        Assert.True(engine.Submit(new PassPriorityAction { Player = annId }).Accepted);
        Assert.Equal(VCardRules.PhaseDraw, engine.State.Phase);
    }

    [Fact]
    public void AnEruptDrawnInTheSetupWaitsForTheEndOfItsOwnersRevealPhase()
    {
        var ann = Deck([Bao, Nanoless, MonarchNine, MonarchNine, Pestonini, WaterShield, WaterShield], MonarchNine);
        var ben = Deck([Punkalopi, Nanoless, MonarchNine, MonarchNine, Pestonini, WaterShield, WaterShield], MonarchNine);
        var engine = Create(ann, ben, 1, Stacked, AnnStarts);
        var (annId, benId) = (engine.State.Players[0].Id, engine.State.Players[1].Id);

        // Setup: Bao (Ann) and Punkalopi (Ben) to the Active Spots, Nanoless stays in each hand. No Erupt asks yet (8.1).
        Answer(engine, Option(Hand(engine, annId).Single(card => card.DefinitionId == Bao)));
        Answer(engine); // Ann: no Backstage VTuber
        Assert.Equal(benId, engine.State.PendingDecisions.Single().Player);
        Assert.Equal(VCardRules.PhaseSetup, engine.State.Phase);
        Answer(engine, Option(Hand(engine, benId).Single(card => card.DefinitionId == Punkalopi)));
        Answer(engine); // Ben: no Backstage VTuber

        // The end of Ann's Reveal Phase: her Nanoless's Erupt asks her - and only her.
        var erupt = engine.State.PendingDecisions.Single();
        Assert.Equal(annId, erupt.Player);
        Assert.Equal(VCardRules.PhaseReveal, engine.State.Phase);
        Assert.Equal(1, engine.State.TurnNumber);
        VCardQuestions.AnswerAll(engine);

        // Ben's Nanoless waits for the end of his own Reveal Phase, in his first turn.
        for (var guard = 0; guard < 10 && engine.State.ActivePlayer == annId; guard++)
        {
            Assert.Empty(engine.State.PendingDecisions);
            Assert.True(engine.Submit(new PassPriorityAction { Player = annId }).Accepted);
        }

        var his = engine.State.PendingDecisions.Single();
        Assert.Equal(benId, his.Player);
        Assert.Equal(VCardRules.PhaseReveal, engine.State.Phase);
        Assert.Equal(2, engine.State.TurnNumber);
        Assert.False(Assert.Single(Cards(engine, VCardRules.ActiveSpot(benId))).IsFaceDown);
    }

    [Fact]
    public void TheBotSetsUpRevealsAndPlaysAMatchFromTheRealSetup()
    {
        // The bot answers the Board Setup from its own view: one PL8 VTuber for the Active Spot, every other one it may
        // for the Backstage (a VTuber kept in hand neither counts in a tie nor moves up after combat).
        var engine = Create(Starter(VCardStarterDecks.WaterId), Starter(VCardStarterDecks.FireId), 21, Quick);
        var bots = engine.State.Players.ToDictionary(player => player.Id, player => new VCardBot(seed: 5 + player.Id.Value));
        var second = engine.State.TurnOrder.Last();
        var checkedSetup = false;
        for (var actions = 0; actions < 4_000 && engine.Outcome is null; actions++)
        {
            if (engine.State.PendingDecisions.Count > 0)
            {
                var request = engine.State.PendingDecisions[0];
                Assert.True(engine.SubmitAnswer(bots[request.Player].DecideDecision(engine.ViewFor(request.Player), request.Id)!).Accepted);
                continue;
            }

            if (!checkedSetup)
            {
                // Right after the setup: both Active Spots filled, and the second player (whose VTubers are still face
                // down) kept no PL8 VTuber in hand while a Backstage Spot was free.
                checkedSetup = true;
                Assert.All(engine.State.Players, player => Assert.Single(Cards(engine, VCardRules.ActiveSpot(player.Id))));
                var free = Enumerable.Range(0, VCardRules.BackstageSlots).Count(slot => engine.State.Zone(VCardRules.BackstageSlot(second, slot)).Count == 0);
                Assert.True(free == 0 || !Hand(engine, second).Any(IsPowerLevel8));
                Assert.All(Cards(engine, VCardRules.ActiveSpot(second)), card => Assert.True(card.IsFaceDown));
            }

            var seat = engine.State.PriorityPlayer;
            var view = engine.ViewFor(seat);
            Assert.True(engine.Submit(bots[seat].DecideAction(view) ?? view.LegalActions.First(offer => offer.Action is PassPriorityAction).Action).Accepted);
        }

        Assert.True(checkedSetup);
        Assert.NotNull(engine.Outcome);
    }
}
