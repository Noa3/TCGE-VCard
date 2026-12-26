// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;
using TCGEngine.Server;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// The VCard bot: it plays only what the engine offers its seat, it builds the board the rules count, and a
/// VCard room seats it instead of another game's bot.
/// </summary>
/// <remarks>
/// <b>Why the room test exists.</b> Before the bot, <c>MatchRoom.CreateBot</c> gave a VCard seat another game's bot:
/// every move of that bot was refused by the VCard rules and the seat stood still, so nobody could play VCard against
/// the computer. The room test starts a real room through <see cref="LobbyRegistry"/> and lets the room's own bot
/// loop (<see cref="MatchRoom.TryRunOneBotAction"/>) play.
/// </remarks>
public sealed class VCardBotTests
{
    private static VCardCatalog Catalogue { get; } = VCardCatalog.Load();

    private static MatchEngine CreateMatch(IReadOnlyList<string> first, IReadOnlyList<string> second, VCardFormat format, ulong seed)
    {
        var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["first"] = first,
            ["second"] = second,
        };
        var config = new MatchConfig
        {
            Players =
            [
                new PlayerConfig { DisplayName = "A", DeckListId = "first" },
                new PlayerConfig { DisplayName = "B", DeckListId = "second" },
            ],
            Options = new Dictionary<string, string>(StringComparer.Ordinal) { ["format"] = format.Name },
            RulesVersion = VCardRules.Version,
        };
        return new MatchEngine(config, new VCardRules(Catalogue, decks), decks, seed: seed);
    }

    private static IReadOnlyList<string> Starter(string id) => VCardOffer.DeckLists()[id];

    /// <summary>One action for the seat that must act, chosen by its bot from that seat's own view.</summary>
    private static GameAction Step(MatchEngine engine, IReadOnlyDictionary<PlayerId, VCardBot> bots)
    {
        // A question an effect or the After Combat Phase asked is answered first, by the asked seat's bot from
        // its own view (IPlayerViewDecisionBot) - the same order a room uses.
        while (engine.State.PendingDecisions.Count > 0 && engine.Outcome is null)
        {
            var request = engine.State.PendingDecisions[0];
            var answer = bots[request.Player].DecideDecision(engine.ViewFor(request.Player), request.Id);
            Assert.NotNull(answer);
            var answered = engine.SubmitAnswer(answer!);
            Assert.True(answered.Accepted, answered.Error);
        }

        if (engine.Outcome is not null)
            return new PassPriorityAction { Player = engine.State.PriorityPlayer };

        var seat = engine.State.PriorityPlayer;
        var view = engine.ViewFor(seat);
        var chosen = bots[seat].DecideAction(view)
                     ?? view.LegalActions.First(offer => offer.Action is PassPriorityAction).Action;

        // The contract: an exact instance of this view's offers, for this seat.
        Assert.Contains(view.LegalActions, offer => ReferenceEquals(offer.Action, chosen));
        Assert.Equal(seat, chosen.Player);

        var result = engine.Submit(chosen);
        Assert.True(result.Accepted, result.Error);
        return chosen;
    }

    private static int CardsIn(MatchEngine engine, ZoneId zone) => engine.State.Zone(zone).Count;

    [Fact]
    public void TwoBotsPlayTheStarterDecksToADecisionOnlyThroughOfferedActions()
    {
        var engine = CreateMatch(Starter(VCardStarterDecks.WaterId), Starter(VCardStarterDecks.FireId), VCardFormat.Standard, 2026);
        var players = engine.State.Players.Select(player => player.Id).ToArray();
        var bots = players.ToDictionary(id => id, id => new VCardBot(seed: (int)id.Value + 7));
        var everActive = new HashSet<PlayerId>();
        var everMascot = new HashSet<PlayerId>();
        var plays = 0;

        for (var actions = 0; actions < 20_000 && engine.Outcome is null; actions++)
        {
            if (Step(engine, bots) is PlayCardAction)
                plays++;

            foreach (var player in players)
            {
                if (CardsIn(engine, VCardRules.ActiveSpot(player)) > 0) everActive.Add(player);
                if (CardsIn(engine, VCardRules.MascotSpot(player)) > 0) everMascot.Add(player);
            }
        }

        Assert.True(engine.Outcome is not null,
            $"Two bots did not finish a Standard match within the cap (turn {engine.State.TurnNumber}, "
            + $"scores {string.Join("/", players.Select(id => engine.Rules.ScoreSystem.ScoreOf(engine.State, id)))}).");
        Assert.Equal(players.Length, everActive.Count);
        Assert.True(plays > 10, $"The bots played only {plays} cards.");
        // Both starter decks carry two Mascots of their own element; a bot that drew one played it.
        Assert.NotEmpty(everMascot);
    }

    [Fact]
    public void TheBotEvolvesItsActiveVTuberWhenTheEngineOffersIt()
    {
        // One Water line with all three stages, three copies each, and the line's own fillers: the bot should
        // take PL8 -> PL9 -> PL10 whenever the evolution is offered (4.1.1.3b), because it is the largest step.
        var lines = Catalogue.Cards
            .Where(card => card is { Kind: VCardCardKind.Vt, PowerLevel: 10, Playable: true, Element: "Water" })
            .Select(ten => (Ten: ten, Nine: Catalogue.Find(ten.EvolvesFrom ?? ""), Eight: Catalogue.Find(Catalogue.Find(ten.EvolvesFrom ?? "")?.EvolvesFrom ?? "")))
            .Where(line => line.Nine is { Playable: true } && line.Eight is { Playable: true, PowerLevel: 8 })
            .OrderBy(line => line.Eight!.Id, StringComparer.Ordinal)
            .Take(4)
            .ToList();
        Assert.True(lines.Count == 4, $"Expected four complete Water lines in the catalogue, found {lines.Count}.");

        var deck = new List<string>();
        foreach (var (ten, nine, eight) in lines)
        foreach (var id in new[] { eight!.Id, nine!.Id, ten.Id })
            deck.AddRange(Enumerable.Repeat(id, 3));
        foreach (var support in Catalogue.Cards.Where(card => card is { Kind: VCardCardKind.Support, Playable: true })
                     .OrderBy(card => card.Id, StringComparer.Ordinal))
            for (var copy = 0; copy < 3 && deck.Count < VCardFormat.Standard.DeckSize; copy++)
                deck.Add(support.Id);
        Assert.Null(VCardDeckValidator.Validate(VCardFormat.Standard, deck.Select(Catalogue.Require).ToList()));

        var engine = CreateMatch(deck, Starter(VCardStarterDecks.FireId), VCardFormat.Marathon, 77);
        var learner = engine.State.Players[0].Id;
        var bots = engine.State.Players.ToDictionary(player => player.Id, player => new VCardBot(seed: 3));
        var highest = 0;

        for (var actions = 0; actions < 20_000 && engine.Outcome is null && highest < 10; actions++)
        {
            Step(engine, bots);
            foreach (var id in engine.State.Zone(VCardRules.ActiveSpot(learner)).Order)
                highest = Math.Max(highest, Catalogue.Require(engine.State.Cards.GetDefinition(id).Id).PowerLevel ?? 0);
        }

        Assert.Equal(10, highest);
    }

    [Fact]
    public void TheBotPassesWhenItHasNothingToPlay()
    {
        // Outside the Main Phase the only offer is the pass; the bot answers null and the caller passes, as the
        // room does. In the Main Phase with nothing worth playing it picks the pass itself.
        var engine = CreateMatch(Starter(VCardStarterDecks.WaterId), Starter(VCardStarterDecks.FireId), VCardFormat.Standard, 5);

        // Rules version 10: the match begins with the Board Setup (6.1.1.5), a question to each seat in turn, which the
        // bot answers from its own view; then the Starting Player's Reveal Phase (6.1.1.6) - still not the Main Phase.
        Assert.Equal(VCardRules.PhaseSetup, engine.State.Phase);
        var bot = new VCardBot(seed: 1);
        for (var guard = 0; guard < 40 && engine.State.PendingDecisions.Count > 0; guard++)
        {
            var asked = engine.State.PendingDecisions[0].Player;
            var answer = bot.DecideAction(engine.ViewFor(asked));
            Assert.IsType<ApplyDecisionAction>(answer);
            Assert.True(engine.Submit(answer!).Accepted);
        }

        Assert.Empty(engine.State.PendingDecisions);
        var seat = engine.State.PriorityPlayer;
        Assert.Equal(VCardRules.PhaseReveal, engine.State.Phase);

        var view = engine.ViewFor(seat);
        var chosen = bot.DecideAction(view);
        Assert.True(chosen is null or PassPriorityAction, $"Outside the Main Phase the bot chose {chosen}.");
    }

    private sealed class Sink : ISessionSink
    {
        public void Send(ServerMessage message) { }
    }

    [Fact]
    public void AVCardRoomSeatsTheVCardBotAndItPlaysItsTurns()
    {
        var games = new SpielRegistry();
        Assert.True(VCardOffer.RegisterIn(games, out var registration), registration);
        var registry = new LobbyRegistry(VCardOffer.Pool(), spiele: games);
        var host = registry.CreateSession("Host");
        host.Sink = new Sink();

        var lobby = registry.CreateLobby(host, "VCard", LobbyFormat.Duel, 2, false, false, VCardStarterDecks.WaterId,
            false, 0, 7, false, false, null, out var created, VCardFormat.Standard.Name, 300, 300);
        Assert.True(created is null, created);
        Assert.True(registry.TrySetBot(host, lobby.LobbyId, 1, true, out var botError), botError);
        Assert.True(registry.TryAssignBotDeck(host, lobby.LobbyId, 1, VCardStarterDecks.FireId, out var deckError), deckError);
        Assert.True(registry.TrySetReady(host, true, out var ready), ready);

        var room = registry.GetRoom(lobby.LobbyId)!;
        Assert.True(room.TryStart(host.Id, out var started), started);
        var engine = room.Engine!;
        var botSeat = new PlayerId(1);
        var botActions = 0;
        var hostAnswers = 0;

        for (var step = 0; step < 4_000 && engine.Outcome is null && engine.State.TurnNumber < 8; step++)
        {
            if (room.BotSollHandeln(out var seat))
            {
                Assert.Equal(botSeat, seat);
                // A failure is reported through the out text while the call still returns true (the room keeps the
                // state); either one means the bot could not act. The registry's own pump (a 25 ms tick) drives bot
                // seats too and may take the move between the two calls: when it is no longer the bot's move, nothing
                // is stuck (rules version 10's coin flip lets the bot start, which made that race common).
                var ran = room.TryRunOneBotAction(out var failure);
                if (!ran && failure is null && !room.BotSollHandeln(out _))
                    continue;
                // The message is built only for a failure: it reads the open questions, which that pump may be changing right now.
                if (!ran || failure is not null)
                    Assert.Fail($"The bot could not act: {failure ?? "(no reason)"}; turn {engine.State.TurnNumber}, phase {engine.State.Phase}, " +
                        $"pending: {string.Join("; ", engine.State.PendingDecisions.Select(d => $"{d.Player} {d.Kind} '{d.Prompt}'"))}");
                botActions++;
                continue;
            }

            // A card effect of the bot may ask the host (Sun Goddess Silvervale: "Your Opp. chooses to either ...");
            // the host answers as a client would, through the room.
            if (engine.State.PendingDecisions.Count > 0 && engine.State.PendingDecisions[0].Player == new PlayerId(0))
            {
                var prompt = engine.State.PendingDecisions[0].Prompt;
                var answer = new VCardBot(seed: 3).DecideAction(engine.ViewFor(new PlayerId(0)));
                Assert.IsType<ApplyDecisionAction>(answer);
                Assert.True(room.Submit(host.Id, answer!, out _).Accepted, prompt);
                hostAnswers++;
                continue;
            }

            // The host plays its turn by passing; the result is the room's, the way a client's command is.
            var pass = engine.ViewFor(new PlayerId(0)).LegalActions.FirstOrDefault(offer => offer.Action is PassPriorityAction)?.Action;
            var pending = string.Join("; ", engine.State.PendingDecisions.Select(d => $"{d.Player} {d.Kind} '{d.Prompt}'"));
            Assert.True(pass is not null, $"No pass for the host: turn {engine.State.TurnNumber}, phase {engine.State.Phase}, pending: {pending}");
            Assert.True(room.Submit(host.Id, pass!, out _).Accepted, $"Pass refused: pending: {pending}");
        }

        Assert.True(botActions > 8, $"The bot acted {botActions} times (the host answered {hostAnswers} questions).");
        Assert.Equal(1, CardsIn(engine, VCardRules.ActiveSpot(botSeat)));
    }

    [Fact]
    public void TheBotAnswersEveryKindOfQuestionTheRulesAskFromItsOwnView()
    {
        // A target (ChooseTarget), a yes/no for "may" (YesNo), cards from the hand (ChooseCard) and the After Combat
        // move-up (ChooseTarget): each one answered by VCardBot.DecideDecision and accepted by the engine.
        var kinds = new HashSet<DecisionKind>();
        var bot = new VCardBot(seed: 5);

        void AnswerWithBot(VCardEffectFixture fixture)
        {
            while (fixture.State.PendingDecisions.Count > 0 && fixture.Engine.Outcome is null)
            {
                var request = fixture.State.PendingDecisions[0];
                var answer = bot.DecideDecision(fixture.Engine.ViewFor(request.Player), request.Id);
                Assert.NotNull(answer);
                Assert.True(fixture.Engine.SubmitAnswer(answer!).Accepted, request.Prompt);
                kinds.Add(request.Kind);
            }
        }

        var target = new VCardEffectFixture(["vcard:rs-129"], []);
        target.Place(target.Opponent, VCardEffectFixture.FireFiller, VCardRules.BackstageSlot(target.Opponent, 0));
        target.Place(target.Opponent, VCardEffectFixture.FireFiller, VCardRules.BackstageSlot(target.Opponent, 1));
        target.ToMain(target.Me);
        Assert.True(target.Play(target.Me, "vcard:rs-129").Accepted);
        AnswerWithBot(target);

        var may = new VCardEffectFixture(["vcard:aw-005"], ["vcard:aw-169"]);
        var vt = may.Place(may.Me, "vcard:aw-005", VCardRules.ActiveSpot(may.Me));
        may.Place(may.Opponent, "vcard:aw-169", VCardRules.ActiveSpot(may.Opponent));
        vt.Counters.Add(new Counter(VCardTokens.PowerLevel, 5));
        may.ToMain(may.Me);
        Assert.True(may.Engine.Submit(new ActivateAbilityAction { Card = vt.Id, AbilityId = VCardRules.LockAbilityId, Player = may.Me }).Accepted);
        AnswerWithBot(may);

        var hand = new VCardEffectFixture(["vcard:rs-160"], []);
        var mascot = hand.Place(hand.Me, "vcard:rs-160", VCardRules.MascotSpot(hand.Me));
        hand.ToMain(hand.Me);
        Assert.True(hand.Engine.Submit(new ActivateAbilityAction { Card = mascot.Id, AbilityId = VCardRules.LockAbilityId, Player = hand.Me }).Accepted);
        AnswerWithBot(hand);

        var combat = new VCardEffectFixture([], []);
        combat.Place(combat.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(combat.Me));
        combat.Place(combat.Me, VCardEffectFixture.WaterFiller, VCardRules.BackstageSlot(combat.Me, 0));
        combat.Place(combat.Me, VCardEffectFixture.WaterFiller, VCardRules.BackstageSlot(combat.Me, 1));
        for (var guard = 0; guard < 400 && combat.State.TurnNumber <= 2 * VCardFormat.Standard.TurnsPerRound; guard++)
        {
            AnswerWithBot(combat);
            Assert.True(combat.Engine.Submit(new PassPriorityAction { Player = combat.State.ActivePlayer }).Accepted);
        }

        AnswerWithBot(combat);
        Assert.Single(combat.Zone(VCardRules.ActiveSpot(combat.Me))); // a Backstage VTuber moved up (7.4.1.2)

        Assert.Contains(DecisionKind.ChooseTarget, kinds);
        Assert.Contains(DecisionKind.YesNo, kinds);
        Assert.Contains(DecisionKind.ChooseCard, kinds);
    }
}
