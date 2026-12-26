// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// The Hard VCard bot keeps the bot contract: it plays only the offers of its own view, answers only with the options of
/// its own questions, finishes a match, and replays the same match for the same seed. Its strength is measured by
/// <c>tools/VCardBotStrength</c>, not here (a strength run is minutes, not a unit test).
/// </summary>
public sealed class VCardHardBotTests
{
    private static VCardCatalog Catalogue { get; } = VCardCatalog.Load();

    private static MatchEngine CreateMatch(string first, string second, VCardFormat format, ulong seed)
    {
        var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["first"] = VCardOffer.DeckLists()[first],
            ["second"] = VCardOffer.DeckLists()[second],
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

    /// <summary>Plays a match Hard (seat 0) against Normal (seat 1), checking every move, and returns its event lines.</summary>
    private static IReadOnlyList<string> Play(string first, string second, VCardFormat format, ulong seed)
    {
        var engine = CreateMatch(first, second, format, seed);
        var seats = engine.State.Players.Select(player => player.Id).ToArray();
        var bots = new Dictionary<PlayerId, VCardBot>
        {
            [seats[0]] = new(BotDifficulty.Hard, (int)seed),
            [seats[1]] = new(BotDifficulty.Normal, (int)seed + 1),
        };

        for (var actions = 0; actions < 20_000 && engine.Outcome is null; actions++)
        {
            if (engine.State.PendingDecisions.Count > 0)
            {
                var request = engine.State.PendingDecisions[0];
                var view = engine.ViewFor(request.Player);
                var question = Assert.Single(view.PendingDecisions, asked => asked.Id == request.Id);
                var answer = bots[request.Player].DecideDecision(view, request.Id);
                Assert.NotNull(answer);
                Assert.All(answer!.SelectedOptionIds, id => Assert.Contains(question.Options, option => option.Id == id && option.Enabled));
                Assert.InRange(answer.SelectedOptionIds.Count, question.MinSelections, question.MaxSelections);
                var answered = engine.SubmitAnswer(answer);
                Assert.True(answered.Accepted, answered.Error);
                continue;
            }

            var seat = engine.State.PriorityPlayer;
            var seatView = engine.ViewFor(seat);
            var chosen = bots[seat].DecideAction(seatView)
                         ?? seatView.LegalActions.First(offer => offer.Action is PassPriorityAction).Action;
            Assert.Contains(seatView.LegalActions, offer => ReferenceEquals(offer.Action, chosen));
            var result = engine.Submit(chosen);
            Assert.True(result.Accepted, result.Error);
        }

        Assert.NotNull(engine.Outcome);
        return engine.Fingerprint();
    }

    [Theory]
    [InlineData(VCardStarterDecks.WaterId, VCardStarterDecks.FireId, "vcard-standard", 11UL)]
    [InlineData(VCardStarterDecks.FireId, VCardStarterDecks.WaterId, "vcard-quick", 12UL)]
    [InlineData(VCardStarterDecks.FireId, VCardStarterDecks.FireId, "vcard-marathon", 13UL)]
    [InlineData(VCardStarterDecks.WaterId, VCardStarterDecks.WaterId, "vcard-standard", 14UL)]
    public void TheHardBotFinishesAMatchThroughOfferedActionsAndOwnOptionsOnly(string first, string second, string format, ulong seed) =>
        Assert.NotEmpty(Play(first, second, VCardFormat.ByName(format)!, seed));

    [Fact]
    public void TheSameSeedReplaysTheSameHardMatch()
    {
        var once = Play(VCardStarterDecks.WaterId, VCardStarterDecks.FireId, VCardFormat.Marathon, 4242);
        var again = Play(VCardStarterDecks.WaterId, VCardStarterDecks.FireId, VCardFormat.Marathon, 4242);
        Assert.Equal(once, again);
    }
}
