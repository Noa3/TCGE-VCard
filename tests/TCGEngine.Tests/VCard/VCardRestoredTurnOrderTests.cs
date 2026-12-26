// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// A restore keeps whose turn comes next. It used to start the turn order again at the first seat, so a match taken
/// back (or resumed) during the second seat's turn gave that seat another turn.
/// </summary>
public sealed class VCardRestoredTurnOrderTests
{
    private static MatchEngine Create(ulong seed)
    {
        var decks = VCardOffer.DeckLists();
        var config = new MatchConfig
        {
            Players =
            [
                new PlayerConfig { DisplayName = "A", DeckListId = VCardStarterDecks.WaterId },
                new PlayerConfig { DisplayName = "B", DeckListId = VCardStarterDecks.FireId },
            ],
            Options = new Dictionary<string, string>(StringComparer.Ordinal) { ["format"] = VCardFormat.Standard.Name },
            RulesVersion = VCardRules.Version,
        };
        return new MatchEngine(config, new VCardRules(VCardCatalog.Load(), decks), decks, seed: seed);
    }

    private static void Play(MatchEngine engine, Func<MatchEngine, bool> stop)
    {
        // A fresh bot for each stretch, so that both matches are continued by the same one.
        var bot = new VCardBot(seed: 5);
        for (var actions = 0; actions < 2000 && engine.Outcome is null && !stop(engine); actions++)
        {
            if (engine.State.PendingDecisions.Count > 0)
            {
                var request = engine.State.PendingDecisions[0];
                Assert.True(engine.SubmitAnswer(bot.DecideDecision(engine.ViewFor(request.Player), request.Id)!).Accepted);
                continue;
            }

            var view = engine.ViewFor(engine.State.PriorityPlayer);
            Assert.True(engine.Submit(bot.DecideAction(view) ?? view.LegalActions.First(offer => offer.Action is PassPriorityAction).Action).Accepted);
        }
    }

    [Theory]
    [InlineData(3UL)] [InlineData(4UL)] [InlineData(8UL)]
    public void TheTurnAfterARestoreBelongsToTheSamePlayerAsWithoutIt(ulong seed)
    {
        var played = Create(seed); var second = played.State.TurnOrder[1];
        // Not the last turn of a round: that one ends in combat, and the winner of combat begins the next round.
        Play(played, engine => engine.State.ActivePlayer == second && engine.State.PendingDecisions.Count == 0
            && engine.State.TurnNumber > 1 && engine.State.Players.Any(player => player.Id != second
                && player.Resources["vcard:turns-taken"] < VCardFormat.Standard.TurnsPerRound));
        Assert.Null(played.Outcome); Assert.Equal(second, played.State.ActivePlayer);
        Assert.Equal(1, played.State.NextTurnPlayerIndex);
        var turn = played.State.TurnNumber;

        var restored = Create(seed);
        Assert.True(MatchSnapshotter.TryRestore(restored, MatchSnapshotter.Capture(played), out var error), error);

        Play(played, engine => engine.State.TurnNumber > turn); Play(restored, engine => engine.State.TurnNumber > turn);
        Assert.Equal(played.State.TurnOrder[0], played.State.ActivePlayer);
        Assert.Equal(played.State.ActivePlayer, restored.State.ActivePlayer);
    }
}
