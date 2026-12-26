// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// The four starter decks show the whole game: legal fifty-card lists with full evolution lines, a World, Mascots and
/// Supports, every card one the module plays exactly; the two first lists stay as they were.
/// </summary>
public sealed class VCardStarterDeckTests
{
    private static readonly Lazy<VCardCatalog> LazyCatalogue = new(VCardCatalog.Load);

    private static VCardCatalog Catalogue => LazyCatalogue.Value;

    public static TheoryData<string> Starters() => [.. VCardStarterDecks.Starters];

    private static IReadOnlyList<VCardCard> Cards(string deckId) =>
        VCardStarterDecks.Decks()[deckId].SelectMany(entry => Enumerable.Repeat(Catalogue.Require(entry.Id), entry.Count)).ToList();

    [Fact]
    public void FourStartersOfFourElementsAreOfferedWaterAndFireFirst()
    {
        Assert.Equal([VCardStarterDecks.WaterTideId, VCardStarterDecks.FireWildfireId, VCardStarterDecks.GrassOvergrowthId,
            VCardStarterDecks.DivineAscensionId], VCardStarterDecks.Starters);
        Assert.Equal(["Water", "Fire", "Grass", "Divine"],
            VCardStarterDecks.Starters.Select(id => Assert.Single(VCardDeckValidator.CountedElements(Cards(id)))));
        Assert.DoesNotContain(VCardStarterDecks.WaterId, VCardStarterDecks.Starters);
        Assert.DoesNotContain(VCardStarterDecks.FireId, VCardStarterDecks.Starters);
    }

    [Theory]
    [MemberData(nameof(Starters))]
    public void EachStarterIsLegalInStandardWithinItsCopyLimits(string deckId)
    {
        var cards = Cards(deckId);

        Assert.Equal(50, cards.Count);
        Assert.Null(VCardDeckValidator.Validate(VCardFormat.Standard, cards));
        foreach (var (id, count) in VCardStarterDecks.Decks()[deckId])
            Assert.InRange(count, 1, Catalogue.Require(id).Kind == VCardCardKind.Mascot ? 2 : 3);
        // One entry per card: a second line of the same id would hide a fourth copy from a reader of the list.
        Assert.Equal(VCardStarterDecks.Decks()[deckId].Count, VCardStarterDecks.Decks()[deckId].Select(entry => entry.Id).Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(Starters))]
    public void EachStarterHoldsFullEvolutionLinesAWorldAMascotAndSupports(string deckId)
    {
        var list = VCardStarterDecks.Decks()[deckId];
        var copies = list.ToDictionary(entry => entry.Id, entry => entry.Count, StringComparer.Ordinal);
        var tens = list.Select(entry => Catalogue.Require(entry.Id)).Where(card => card is { Kind: VCardCardKind.Vt, PowerLevel: 10 }).ToList();

        Assert.True(tens.Count >= 1, "no Power Level 10 VTuber");
        foreach (var ten in tens)
        {
            // 4.1.1.3c-d: PL10 evolves from its PL9, the PL9 from its PL8 - the catalogue's link, as the rules check it.
            var nine = Catalogue.Require(ten.EvolvesFrom!);
            var eight = Catalogue.Require(nine.EvolvesFrom!);
            Assert.Equal((9, 8), (nine.PowerLevel, eight.PowerLevel));
            Assert.Equal(copies[ten.Id], copies[nine.Id]);
            Assert.Equal(copies[ten.Id], copies[eight.Id]);
        }

        // Every evolution in the list has its lower form in the list too: no card that can never be played.
        foreach (var card in list.Select(entry => Catalogue.Require(entry.Id)).Where(card => card.EvolvesFrom is not null))
            Assert.Contains(card.EvolvesFrom!, copies.Keys);
        Assert.Contains(list, entry => Catalogue.Require(entry.Id).Kind == VCardCardKind.World);
        Assert.Contains(list, entry => Catalogue.Require(entry.Id).Kind == VCardCardKind.Mascot);
        Assert.Contains(list, entry => Catalogue.Require(entry.Id).Kind == VCardCardKind.Support);
    }

    [Theory]
    [MemberData(nameof(Starters))]
    public void EveryCardOfAStarterIsOneTheModulePlaysExactly(string deckId)
    {
        var reader = new VCardEffectReader(VCardEffectTypes.Load());
        foreach (var card in Cards(deckId).DistinctBy(card => card.Id))
        {
            if (card.TextKind is not (VCardTextKind.Rule or VCardTextKind.MaybeRule)) continue;
            var reading = reader.Read(card);
            Assert.True(reading.Supported, $"{card.Id} {card.Name}: {reading.Reason} '{reading.Sentence}'");
        }
    }

    [Theory]
    [MemberData(nameof(Starters))]
    public void EachStartersFinishesArePrintedVersionsWithALight(string deckId)
    {
        var finishes = VCardStarterDecks.Finishes(deckId);
        Assert.NotNull(finishes);
        var ids = VCardStarterDecks.Decks()[deckId].Select(entry => entry.Id).ToHashSet(StringComparer.Ordinal);
        Assert.Contains(finishes!, pair => Catalogue.Require(pair.Key) is { Kind: VCardCardKind.Vt, PowerLevel: 10 });
        foreach (var (id, finish) in finishes!)
        {
            Assert.Contains(id, ids);
            var version = VCardVersions.Find(Catalogue.Require(id), finish);
            Assert.NotNull(version);
            Assert.NotEqual(VCardHoloLook.None, version!.Look);
        }
    }

    [Fact]
    public void TheTwoFirstListsStayAsTheyWereAndLoadableById()
    {
        // Pinned byte for byte: replays, tests and wire fixtures name these lists.
        Assert.Equal(
            "aw-001:3 aw-005:3 aw-009:3 aw-013:3 aw-017:3 aw-021:3 aw-025:3 aw-029:3 aw-033:3 aw-037:3 aw-041:3 dc-001:3 "
            + "aw-228:3 aw-229:3 aw-230:3 aw-231:3 aw-004:2",
            Pinned(VCardStarterDecks.Water()));
        Assert.Equal(
            "aw-129:3 aw-133:3 aw-137:3 aw-141:3 aw-145:3 aw-149:3 aw-153:3 aw-157:3 aw-161:3 aw-165:3 aw-169:3 dc-041:3 "
            + "aw-228:3 aw-229:3 aw-230:3 aw-231:3 aw-132:2",
            Pinned(VCardStarterDecks.Fire()));
        Assert.Equal("water-rising-tide", VCardStarterDecks.WaterId);
        Assert.Equal("fire-ember-court", VCardStarterDecks.FireId);
        Assert.Equal(50, VCardOffer.DeckLists()[VCardStarterDecks.WaterId].Count);
        Assert.Equal(50, VCardOffer.DeckLists()[VCardStarterDecks.FireId].Count);
        Assert.Equal(4, VCardStarterDecks.Finishes(VCardStarterDecks.WaterId)!.Count);
        Assert.All(VCardStarterDecks.Finishes(VCardStarterDecks.FireId)!.Values, finish => Assert.Equal("version:secret-rare", finish));

        static string Pinned(IReadOnlyList<(string Id, int Count)> list) =>
            string.Join(' ', list.Select(entry => $"{entry.Id["vcard:".Length..]}:{entry.Count}"));
    }

    [Theory]
    [MemberData(nameof(Starters))]
    public void AWholeBotMatchWithEachStarterEndsAndEvolvesToPowerLevelTen(string deckId)
    {
        // The next starter on the other seat; both bots take every action from their own seat's offers.
        var other = VCardStarterDecks.Starters[(VCardStarterDecks.Starters.ToList().IndexOf(deckId) + 1) % VCardStarterDecks.Starters.Count];
        var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["mine"] = VCardOffer.DeckLists()[deckId],
            ["theirs"] = VCardOffer.DeckLists()[other],
        };
        var config = new MatchConfig
        {
            Players = [new PlayerConfig { DisplayName = "A", DeckListId = "mine" }, new PlayerConfig { DisplayName = "B", DeckListId = "theirs" }],
            Options = new Dictionary<string, string>(StringComparer.Ordinal) { ["format"] = VCardFormat.Standard.Name },
            RulesVersion = VCardRules.Version,
        };
        var engine = new MatchEngine(config, new VCardRules(Catalogue, decks), decks, seed: 4242);
        var seats = engine.State.Players.Select(p => p.Id).ToArray();
        var bots = seats.ToDictionary(seat => seat, seat => new VCardBot(BotDifficulty.Normal, 77 + seat.Value));
        var highest = 8;
        var world = false;
        for (var step = 0; step < 20_000 && engine.Outcome is null; step++)
        {
            foreach (var zone in engine.State.Zones)
            {
                if (zone.Id.Kind == ZoneKind.WorldZone && zone.Count > 0) world = true;
                if (zone.Id.Kind is ZoneKind.ActiveSpot or ZoneKind.Backstage && zone.Id.Owner == seats[0])
                    foreach (var id in zone.Order)
                        if (Catalogue.Require(engine.State.Cards.GetDefinition(id).Id) is { Kind: VCardCardKind.Vt, PowerLevel: { } level })
                            highest = Math.Max(highest, level);
            }

            if (engine.State.PendingDecisions.Count > 0)
            {
                var request = engine.State.PendingDecisions[0];
                var answer = bots[request.Player].DecideDecision(engine.ViewFor(request.Player), request.Id);
                Assert.NotNull(answer);
                Assert.True(engine.SubmitAnswer(answer!).Accepted);
                continue;
            }

            var seat = engine.State.PriorityPlayer;
            var view = engine.ViewFor(seat);
            var chosen = bots[seat].DecideAction(view) ?? view.LegalActions.First(offer => offer.Action is PassPriorityAction).Action;
            Assert.Contains(view.LegalActions, offer => ReferenceEquals(offer.Action, chosen));
            var result = engine.Submit(chosen);
            Assert.True(result.Accepted, result.Error);
        }

        Assert.NotNull(engine.Outcome);
        Assert.Equal(10, highest);
        Assert.True(world, "no World was ever in play");
    }
}
