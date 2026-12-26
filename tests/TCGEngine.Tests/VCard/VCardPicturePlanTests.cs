// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;
using Xunit.Abstractions;

namespace TCGEngine.Tests;

public sealed class VCardPicturePlanTests(ITestOutputHelper output)
{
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
