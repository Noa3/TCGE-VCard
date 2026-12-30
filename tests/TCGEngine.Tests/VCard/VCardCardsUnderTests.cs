// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// The lower forms of an evolved VTuber lie under it, in view of both seats, as at a real table; what lies under a face-down
/// VTuber is told to nobody but its owner.
/// </summary>
public sealed class VCardCardsUnderTests
{
    private const string Monarch = "vcard:rs-001";       // Water PL8
    private const string MonarchNine = "vcard:rs-002";   // Water PL9, evolves from Monarch
    private const string Bao = VCardEffectFixture.WaterFiller;

    private static (VCardEffectFixture Fixture, CardInstanceId Nine, CardInstanceId Lower) Evolved(int backstage = 0)
    {
        var fixture = new VCardEffectFixture([MonarchNine, Monarch], []);
        fixture.Place(fixture.Me, Bao, VCardRules.ActiveSpot(fixture.Me));
        var lower = fixture.Place(fixture.Me, Monarch, VCardRules.BackstageSlot(fixture.Me, backstage));
        fixture.ToMain(fixture.Me);
        var nine = fixture.InHand(fixture.Me, MonarchNine);
        var offer = fixture.Rules.GetLegalActions(fixture.State, fixture.Me).First(candidate => candidate.Action is PlayCardAction play && play.Card == nine);
        Assert.True(fixture.Engine.Submit(offer.Action).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        return (fixture, nine, lower.Id);
    }

    private static ZoneId Under(PlayerId owner, int backstage = 0) => ZoneId.OfSlot(ZoneKind.OutsideTheGame, owner, backstage + 1);

    [Fact]
    public void BothSeatsReadTheLowerFormUnderAFaceUpVtuberWithItsText()
    {
        var (fixture, nine, lower) = Evolved();
        foreach (var seat in new[] { fixture.Me, fixture.Opponent })
        {
            var view = fixture.Engine.ViewFor(seat);
            var pile = Assert.Single(view.Zones, zone => zone.Zone == Under(fixture.Me));
            var reference = Assert.Single(pile.Cards);
            Assert.Equal(lower, reference.Id); Assert.True(reference.Revealed); Assert.Equal("Monarch", reference.Name);
            var known = Assert.Single(view.AllKnownCards, card => card.Id == lower);
            Assert.False(string.IsNullOrEmpty(known.OracleText));
            Assert.Contains(view.AllKnownCards, card => card.Id == nine);
        }
    }

    [Fact]
    public void NothingUnderAFaceDownVtuberIsToldToTheOtherSeat()
    {
        var (fixture, nine, lower) = Evolved();
        fixture.Card(nine).IsFaceDown = true;
        var other = fixture.Engine.ViewFor(fixture.Opponent);
        var pile = Assert.Single(other.Zones, zone => zone.Zone == Under(fixture.Me));
        var reference = Assert.Single(pile.Cards);
        Assert.False(reference.Revealed); Assert.Null(reference.Name);
        Assert.DoesNotContain(other.AllKnownCards, card => card.Id == lower || card.Id == nine);
        Assert.DoesNotContain(other.AllKnownCards, card => card.Name == "Monarch");
        var own = fixture.Engine.ViewFor(fixture.Me);
        Assert.Contains(own.AllKnownCards, card => card.Id == lower);
    }

    [Fact]
    public void TheCardsUnderSurviveASavepointForBothSeats()
    {
        var (fixture, _, lower) = Evolved(2);
        var before = new[] { fixture.Me, fixture.Opponent }.Select(seat => fixture.Engine.ViewFor(seat)).ToArray();
        var snapshot = MatchSnapshotter.Capture(fixture.Engine);
        Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out var error), error);
        foreach (var (seat, was) in new[] { fixture.Me, fixture.Opponent }.Zip(before))
        {
            var now = fixture.Engine.ViewFor(seat);
            Assert.Equal(Under(fixture.Me, 2), Assert.Single(now.Zones, zone => zone.Zone.Kind == ZoneKind.OutsideTheGame && zone.Cards.Count > 0).Zone);
            Assert.Equal(was.Zones.Single(zone => zone.Zone == Under(fixture.Me, 2)).Cards.Select(card => card.Id),
                now.Zones.Single(zone => zone.Zone == Under(fixture.Me, 2)).Cards.Select(card => card.Id));
            Assert.Contains(now.AllKnownCards, card => card.Id == lower && card.Name == "Monarch");
        }
    }

    /// <summary>A match played by two bots: where cards ever lay under a VTuber both seats saw them, and a replay of the recording ends in the same place.</summary>
    [Fact]
    public void ARecordedMatchShowsTheCardsUnderToBothSeatsAndReplaysToTheSameEnd()
    {
        var catalogue = VCardCatalog.Load();
        var lists = VCardOffer.DeckLists();
        // The starter decks hold no Evolution: the Water list with its first two VTubers swapped for a PL8 and its PL9.
        var water = lists[VCardStarterDecks.WaterId].Select(id => id switch { "vcard:aw-001" => Monarch, "vcard:aw-005" => MonarchNine, _ => id }).ToList();
        var decks = new Dictionary<string, IReadOnlyList<string>> { ["a"] = water, ["b"] = water };
        var seenUnder = 0; var report = "";
        for (ulong seed = 1; seed <= 12 && seenUnder == 0; seed++)
        {
            var config = new MatchConfig
            {
                Players = [new PlayerConfig { DisplayName = "A", DeckListId = "a" }, new PlayerConfig { DisplayName = "B", DeckListId = "b" }],
            };
            var engine = new MatchEngine(config, new VCardRules(catalogue, decks), decks, seed: seed);
            var bots = new[] { new Bots.VCardBot(Bots.BotDifficulty.Hard, 1), new Bots.VCardBot(Bots.BotDifficulty.Hard, 2) };
            for (var step = 0; step < 1500 && engine.Outcome is null; step++)
            {
                if (engine.State.PendingDecisions.FirstOrDefault() is { } pending)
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
                foreach (var pile in engine.State.Zones.Where(zone => zone.Kind == ZoneKind.OutsideTheGame && zone.Order.Count > 0).ToList())
                {
                    seenUnder++;
                    foreach (var seat in new[] { new PlayerId(0), new PlayerId(1) })
                    {
                        var view = engine.ViewFor(seat);
                        var shown = view.Zones.Single(zone => zone.Zone == pile.Id);
                        Assert.All(shown.Cards, card => Assert.True(card.Revealed && card.Name is not null));
                        Assert.All(shown.Cards, card => Assert.Contains(view.AllKnownCards, known => known.Id == card.Id));
                    }
                }
            }

            report += $" seed {seed}: turn {engine.State.TurnNumber}, outcome {engine.Outcome}, nines {engine.State.Cards.All().Count(c => engine.State.Cards.GetDefinition(c.Id).Id == MonarchNine)};";
            if (seenUnder == 0) continue;
            var recording = ReplayJson.Deserialize(ReplayJson.Serialize(engine.ExportReplay()))!;
            var replay = new ReplayPlayer(recording, new VCardRules(catalogue, decks), recording.CardDataVersion);
            var result = replay.Run();
            Assert.True(result.Complete, result.Describe());
            Assert.Equal(engine.Outcome?.ToString(), result.Outcome?.ToString());
        }

        Assert.True(seenUnder > 0, "no bot match evolved a VTuber in twelve seeds:" + report);
    }
}
