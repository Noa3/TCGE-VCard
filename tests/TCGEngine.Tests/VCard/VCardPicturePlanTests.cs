// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;
using Xunit.Abstractions;

namespace TCGEngine.Tests;

public sealed class VCardPicturePlanTests(ITestOutputHelper output)
{
    [Fact]
    public void A_match_asks_for_the_own_hand_then_the_table_and_never_names_a_card_the_viewer_does_not_know()
    {
        var decks = VCardOffer.DeckLists();
        var engine = new MatchEngine(new MatchConfig
        {
            Players = [new PlayerConfig { DisplayName = "A", DeckListId = VCardStarterDecks.WaterId }, new PlayerConfig { DisplayName = "B", DeckListId = VCardStarterDecks.FireId }],
            Options = new Dictionary<string, string> { ["format"] = VCardFormat.Standard.Name },
        }, new VCardRules(VCardCatalog.Load(), decks), decks, seed: 70_707UL);
        var me = engine.State.Players[0].Id; var foe = engine.State.Players[1].Id;
        var compared = 0;
        for (var step = 0; step < 400 && engine.Outcome is null; step++)
        {
            var view = engine.ViewFor(me);
            var shown = VCardPicturePlan.Shown(view).Select(key => key.Key).ToList();
            string[] In(Func<ZoneId, bool> zone) => view.Zones.Where(entry => zone(entry.Zone)).SelectMany(entry => entry.Cards)
                .Select(card => view.AllKnownCards.FirstOrDefault(known => known.Id == card.Id)).OfType<CardView>()
                .Select(card => new CardImageKey(card.Name, card.SetCode ?? "", card.CollectorNumber ?? "").Key).Distinct().ToArray();
            var hand = In(zone => zone.Kind == ZoneKind.Hand && zone.Owner == me);
            Assert.Equal(hand.Order(), shown.Take(hand.Length).Order());
            var table = In(zone => zone.Kind is ZoneKind.ActiveSpot or ZoneKind.Backstage or ZoneKind.MascotSlot or ZoneKind.AttachedSupport or ZoneKind.WorldZone).Except(hand).ToArray();
            Assert.Equal(table.Order(), shown.Skip(hand.Length).Take(table.Length).Order());
            if (table.Length > 0) compared++;

            // The other player's hand and face-down cards, as the engine holds them: only what the view names may be asked for.
            var known = view.AllKnownCards.Select(card => new CardImageKey(card.Name, card.SetCode ?? "", card.CollectorNumber ?? "").Key).ToHashSet();
            Assert.All(shown, key => Assert.Contains(key, known));
            Assert.All(view.Zones.Where(zone => zone.Zone.Kind == ZoneKind.Hand && zone.Zone.Owner == foe).SelectMany(zone => zone.Cards).Where(card => !card.Revealed),
                card => Assert.DoesNotContain(view.AllKnownCards, entry => entry.Id == card.Id));

            if (engine.State.PendingDecisions.Count > 0)
            {
                var asked = engine.State.PendingDecisions[0];
                var count = Math.Max(asked.MinSelections, Math.Min(1, asked.MaxSelections));
                Assert.True(engine.SubmitAnswer(new DecisionAnswer(asked.Id, asked.Options.Where(option => option.Enabled).Take(count).Select(option => option.Id).ToArray())).Accepted);
                continue;
            }
            var offers = engine.Rules.GetLegalActions(engine.State, engine.State.PriorityPlayer);
            Assert.True(engine.Submit((offers.FirstOrDefault(offer => offer.Action is not PassPriorityAction and not ConcedeAction) ?? offers.First(offer => offer.Action is PassPriorityAction)).Action).Accepted);
        }
        Assert.True(compared > 50, $"only {compared} views had cards on the table");
    }

    [Fact]
    public void Starter_decks_come_first_then_own_decks_then_the_rest_then_the_versions_in_those_decks()
    {
        var catalogue = VCardCatalog.Load();
        var starterIds = VCardStarterDecks.Decks().Values.SelectMany(deck => deck.Select(entry => entry.Id)).ToHashSet(StringComparer.Ordinal);
        var own = catalogue.Cards.Where(card => !starterIds.Contains(card.Id) && VCardArtwork.UrlFor(card) is not null).Skip(100).Take(3).ToArray();
        var special = catalogue.Cards.SelectMany(card => VCardVersions.Of(card).Select(version => VCardVersions.OwnPicture(card, version.Finish))).OfType<CardImageKey>().Last();
        var plan = VCardPicturePlan.Build(catalogue, [own.Select(card => card.Id)], [special]);

        var firstOwn = plan.ToList().IndexOf(VCardPicturePlan.KeyOf(own[0]));
        var starterKeys = catalogue.Cards.Where(card => starterIds.Contains(card.Id) && VCardArtwork.UrlFor(card) is not null).Select(VCardPicturePlan.KeyOf).ToHashSet();
        Assert.True(plan.Take(starterKeys.Count).All(starterKeys.Contains), "the starter decks' cards open the plan");
        Assert.Equal(starterKeys.Count, firstOwn);
        Assert.Equal(plan.Count, plan.Select(key => key.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        var versions = plan.Where(key => key.CollectorNumber.Contains('.')).ToArray();
        Assert.NotEmpty(versions);
        var firstVersion = plan.ToList().IndexOf(versions[0]);
        Assert.True(plan.Take(firstVersion).All(key => !key.CollectorNumber.Contains('.')), "versions come last");
        Assert.Equal(special, plan[^1]);
        // Every card once, and only the few versions a deck holds: a phone does not fetch the hundreds nobody looks at.
        Assert.Equal(catalogue.Cards.Count(card => VCardArtwork.UrlFor(card) is not null), firstVersion);
        Assert.InRange(versions.Length, 1, 60);
        output.WriteLine($"plan: {plan.Count} pictures, {starterKeys.Count} starter-deck cards, {versions.Length} version pictures");
    }
}
