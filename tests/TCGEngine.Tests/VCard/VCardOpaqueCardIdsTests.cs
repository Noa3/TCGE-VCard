// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests;

/// <summary>
/// A face-down card's id must not name the card. The ids of a new match are dealt out of the deck-list order;
/// a recording made before that keeps the old order, because its actions name those ids.
/// </summary>
public sealed class VCardOpaqueCardIdsTests
{
    private static readonly VCardCatalog Catalogue = VCardCatalog.Load();

    private static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    private static MatchEngine Start(ulong seed, bool opaque)
    {
        var lists = VCardOffer.DeckLists();
        var decks = new Dictionary<string, IReadOnlyList<string>>
        {
            ["a"] = lists[VCardStarterDecks.WaterId].ToList(), ["b"] = lists["fire-ember-court"].ToList(),
        };
        var options = new Dictionary<string, string>();
        if (opaque) options[VCardRules.OpaqueCardIdsKey] = "true";
        var config = new MatchConfig
        {
            Players = [new PlayerConfig { DisplayName = "A", DeckListId = "a" }, new PlayerConfig { DisplayName = "B", DeckListId = "b" }],
            Options = options,
        };
        return new MatchEngine(config, new VCardRules(Catalogue, decks), decks, seed: seed);
    }

    /// <summary>How many of the seat's cards, taken in id order, are the card the list names at that place.</summary>
    private static (int Hits, int Total) ListOrderHits(MatchEngine engine, int seat)
    {
        var list = engine.ExportReplay().Decks.Single(d => d.Player == new PlayerId(seat)).CardIds;
        var ids = engine.State.Cards.All().Where(c => c.Owner == new PlayerId(seat) && !c.IsToken).OrderBy(c => c.Id.Value).ToArray();
        return (ids.Where((card, index) => list[index] == card.DefinitionId).Count(), ids.Length);
    }

    [Fact]
    public void WithoutTheOptionIdsStillFollowTheListAsRecordingsNeed()
    {
        var (hits, total) = ListOrderHits(Start(5, opaque: false), 1);
        Assert.Equal(total, hits);
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    public void WithTheOptionIdsDoNotFollowTheList(ulong seed)
    {
        var engine = Start(seed, opaque: true);
        foreach (var seat in new[] { 0, 1 })
        {
            var (hits, total) = ListOrderHits(engine, seat);
            // Two copies of a card sit side by side in a list, so a few chance hits are expected; a list order is not.
            Assert.True(hits < total / 3, $"seat {seat}: {hits}/{total} ids named their card from the list place");
        }
    }

    [Fact]
    public void TheOptionDealsTheSameSetOfIds()
    {
        var plain = Start(9, opaque: false); var opaque = Start(9, opaque: true);
        Assert.Equal(plain.State.Cards.All().Select(c => c.Id.Value).OrderBy(i => i),
            opaque.State.Cards.All().Select(c => c.Id.Value).OrderBy(i => i));
    }

    [Fact]
    public void ARecordingMadeBeforeTheOptionStillReplaysToTheSameEnd()
    {
        var expected = JsonDocument.Parse(Fixture("ReplayBeforeOpaqueCardIds.expected.json")).RootElement;
        var recording = ReplayJson.Deserialize(Fixture("ReplayBeforeOpaqueCardIds.json"))!;
        Assert.False(recording.Config.Options.ContainsKey(VCardRules.OpaqueCardIdsKey));

        var player = new ReplayPlayer(recording, new VCardRules(Catalogue, new Dictionary<string, IReadOnlyList<string>>()), recording.CardDataVersion);
        var result = player.Run();

        Assert.True(result.Complete, result.Describe());
        Assert.Equal(expected.GetProperty("Actions").GetInt32(), result.TotalSteps);
        Assert.Equal(expected.GetProperty("Outcome").GetString(), result.Outcome?.ToString());
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", player.States[^1]))));
        Assert.Equal(expected.GetProperty("Fingerprint").GetString(), fingerprint);
    }

    [Fact]
    public void ARecordingMadeWithTheOptionReplaysToo()
    {
        var engine = Start(77, opaque: true);
        var bots = new[] { new VCardBot(BotDifficulty.Casual, 1), new VCardBot(BotDifficulty.Casual, 2) };
        for (var step = 0; step < 400 && engine.Outcome is null; step++)
        {
            var pending = engine.State.PendingDecisions.FirstOrDefault();
            if (pending is not null)
            {
                var answer = bots[(int)pending.Player.Value].DecideDecision(engine.ViewFor(pending.Player), pending.Id)!;
                Assert.True(engine.SubmitAnswer(new DecisionAnswer(pending.Id, answer.SelectedOptionIds)).Accepted);
                continue;
            }
            for (var p = 0; p < 2; p++)
            {
                var view = engine.ViewFor(new PlayerId(p));
                if (view.LegalActions.Count == 0) continue;
                Assert.True(engine.Submit(bots[p].DecideAction(view) ?? view.LegalActions[0].Action).Accepted);
                break;
            }
        }

        var recording = ReplayJson.Deserialize(ReplayJson.Serialize(engine.ExportReplay()))!;
        var result = new ReplayPlayer(recording, new VCardRules(Catalogue, new Dictionary<string, IReadOnlyList<string>>()), recording.CardDataVersion).Run();
        Assert.True(result.Complete, result.Describe());
    }
}
