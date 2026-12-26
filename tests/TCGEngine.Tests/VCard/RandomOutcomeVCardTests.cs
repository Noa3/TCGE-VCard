// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;
using TCGEngine.Server;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// VCard's Crit coins (8.1) in every seat's view: one throw with every coin of a Crit(X), under the card's name,
/// and the effect follows the shown successes.
/// </summary>
public sealed class RandomOutcomeVCardTests
{
    /// <summary>Support Boost: "Crit(2): Draw 1 card for each success. If both fail, discard the top card of your deck."</summary>
    private const string PressYourLuck = "vcard:aw-228";

    [Fact]
    public void ACritShowsBothCoinsUnderTheCardsNameAndTheDrawFollowsTheShownSuccesses()
    {
        var successes = new HashSet<int>();
        for (ulong seed = 1; seed <= 30 && successes.Count < 3; seed++)
        {
            var fixture = new VCardEffectFixture([PressYourLuck], [], seed: seed);
            Assert.True(fixture.Rules.ReadingOf(PressYourLuck).Program is not null, "Press Your Luck must be a card the reader runs.");
            fixture.Place(fixture.Me, VCardEffectFixture.WaterFiller, VCardRules.ActiveSpot(fixture.Me));
            fixture.ToMain(fixture.Me);
            var library = ZoneId.Of(ZoneKind.Library, fixture.Me);
            var (hand, deck) = (fixture.Hand(fixture.Me).Count, fixture.Zone(library).Count);
            var top = fixture.Zone(library)[0];
            var before = fixture.State.RandomOutcomes.LastSequence;

            Assert.True(fixture.Play(fixture.Me, PressYourLuck).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);

            var entry = Assert.Single(fixture.State.RandomOutcomes.Recent, shown => shown.Sequence > before);
            Assert.Equal((fixture.Me, RandomOutcomeKind.Coin, 2, "Press Your Luck"), (entry.Who, entry.Kind, entry.Sides, entry.Why));
            Assert.Equal(2, entry.Results.Count);
            var heads = entry.Results.Count(result => result == 1);
            // The rules used these coins: one card per success; two fails discard the top card of the deck.
            Assert.Equal(hand - 1 + heads, fixture.Hand(fixture.Me).Count);
            Assert.Equal(deck - Math.Max(heads, 1), fixture.Zone(library).Count);
            if (heads == 0)
                Assert.Equal(ZoneKind.Graveyard, fixture.Card(top).Zone.Kind);
            // The log keeps the Crit's own sentence.
            Assert.Contains(fixture.State.Events.OfType<LogLineEvent>(), line =>
                line.Message.StartsWith($"{fixture.Me} tosses for ", StringComparison.Ordinal) && !line.Message.Contains("Press Your Luck", StringComparison.Ordinal));

            fixture.Engine.LeereViewCache();
            var feeds = new[] { fixture.Me, fixture.Opponent }.Select(seat => fixture.Engine.ViewFor(seat).RandomOutcomes).ToArray();
            Assert.Single(feeds.Select(feed => WireProtocol.Serialize(feed)).Distinct());
            Assert.Equal(WireProtocol.Serialize(entry), WireProtocol.Serialize(feeds[0]!.Recent[^1]));
            successes.Add(heads);
        }

        Assert.Equal(3, successes.Count);
    }

    /// <summary>
    /// Bot matches of the two starter decks, which hold Crit, Crit(2) and ChaChaYourVmom's "for each Opp's VT Crit":
    /// after every action, every coin the feed gained matches the log line of the toss the rules made, face for face
    /// and in order, and both seats see the same feed.
    /// </summary>
    [Fact]
    public void InBotMatchesEveryShownCoinIsATossTheRulesLoggedAndBothSeatsSeeTheSameFeed()
    {
        var catalogue = VCardEffectFixture.Catalogue;
        var whys = new HashSet<string>(StringComparer.Ordinal);
        var coins = 0;
        foreach (var seed in new ulong[] { 2, 4 })
        {
            var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                [VCardStarterDecks.WaterId] = VCardOffer.DeckLists()[VCardStarterDecks.WaterId],
                [VCardStarterDecks.FireId] = VCardOffer.DeckLists()[VCardStarterDecks.FireId],
            };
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
            var engine = new MatchEngine(config, new VCardRules(catalogue, decks), decks, seed: seed);
            var bots = engine.State.Players.ToDictionary(player => player.Id, player => new VCardBot(seed: (int)seed + player.Id.Value));
            var shown = 0L;
            for (var actions = 0; actions < 5000 && engine.Outcome is null; actions++)
            {
                var events = engine.State.Events.Count;
                ActionResult result;
                if (engine.State.PendingDecisions.FirstOrDefault() is { } pending)
                    result = engine.SubmitAnswer(bots[pending.Player].DecideDecision(engine.ViewFor(pending.Player), pending.Id)
                        ?? throw new InvalidOperationException($"The bot did not answer '{pending.Prompt}'."));
                else
                {
                    var view = engine.ViewFor(engine.State.PriorityPlayer);
                    result = engine.Submit(bots[view.Viewer].DecideAction(view) ?? view.LegalActions.First(offer => offer.Action is PassPriorityAction).Action);
                }

                Assert.True(result.Accepted, result.Error);
                var added = engine.State.RandomOutcomes.Recent.Where(entry => entry.Sequence > shown).ToArray();
                var tosses = engine.State.Events.Skip(events).OfType<LogLineEvent>()
                    .Where(line => line.Message.Contains(" tosses for ", StringComparison.Ordinal)).ToArray();
                var faces = added.SelectMany(entry => entry.Results.Select(face => (entry.Who, Face: face))).ToArray();
                Assert.Equal(tosses.Length, faces.Length);
                foreach (var (line, (who, face)) in tosses.Zip(faces))
                {
                    Assert.StartsWith($"{who} tosses for ", line.Message, StringComparison.Ordinal);
                    Assert.EndsWith(face == 1 ? ": heads." : ": tails.", line.Message, StringComparison.Ordinal);
                }

                if (added.Length == 0)
                    continue;
                shown = added[^1].Sequence;
                coins += faces.Length;
                foreach (var entry in added)
                    whys.Add(entry.Why);
                Assert.Single(engine.State.Players.Select(player => WireProtocol.Serialize(engine.ViewFor(player.Id).RandomOutcomes)).Distinct());
            }
        }

        // Crit, Crit(2) and the one coin per opposing VTuber all came up, each under its card's name.
        Assert.Contains("Press Your Luck", whys);
        Assert.Contains("ChaChaYourVmom", whys);
        Assert.True(coins >= 10, $"only {coins} coins were shown");
    }
}
