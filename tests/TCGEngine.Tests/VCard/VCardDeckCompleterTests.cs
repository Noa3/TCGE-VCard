// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Diagnostics;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// The deck completer: a legal deck in every format, around every card the player put in, the same deck for the same
/// seed, a new deck that does not copy a starter, and a plain refusal where adding cannot repair the deck.
/// </summary>
public sealed class VCardDeckCompleterTests
{
    private static readonly Lazy<VCardCatalog> LazyCatalogue = new(VCardCatalog.Load);
    private static VCardCatalog Catalogue => LazyCatalogue.Value;

    private const int Seeds = 300;

    public static TheoryData<string> Formats() => [.. VCardFormat.All.Select(format => format.Name)];

    private static IReadOnlyList<VCardCard> Cards(IEnumerable<(string Id, int Count)> deck) =>
        deck.SelectMany(entry => Enumerable.Repeat(Catalogue.Require(entry.Id), entry.Count)).ToList();

    /// <summary>A partial deck of a seed: a few cards of one or two Elements, within every copy limit.</summary>
    private static List<(string Id, int Count)> Partial(int seed, VCardFormat format)
    {
        var random = new Random(seed * 31 + 7);
        var elements = new[] { "Water", "Fire", "Grass", "Electric", "Platinum", "Chaos", "Divine" };
        var chosen = elements.OrderBy(_ => random.Next()).Take(1 + seed % 2).ToArray();
        var pool = Catalogue.Cards.Where(card => card.Playable && (card.Kind == VCardCardKind.Support
            || (card.Element is { } element && (chosen.Contains(element) || element == "Neutral")))).ToList();
        var held = new Dictionary<string, int>(StringComparer.Ordinal);
        var wanted = 1 + random.Next(24);
        while (held.Values.Sum() < wanted)
        {
            var card = pool[random.Next(pool.Count)];
            var cap = format.MaxCopiesFor(card.Kind);
            held[card.Id] = Math.Min(cap, held.GetValueOrDefault(card.Id) + 1 + random.Next(cap));
        }
        return held.Select(entry => (entry.Key, entry.Value)).ToList();
    }

    [Theory]
    [MemberData(nameof(Formats))]
    public void ANewDeckIsLegalInEveryFormatOverManySeeds(string formatName)
    {
        var format = VCardFormat.ByName(formatName)!;
        var completer = new VCardDeckCompleter(Catalogue, format);
        for (var seed = 1; seed <= Seeds; seed++)
        {
            var result = completer.Complete([], seed);
            Assert.Equal(VCardCompletionOutcome.Completed, result.Outcome);
            Assert.True(result.FromNothing);
            Assert.Null(VCardDeckValidator.Validate(format, Cards(result.Deck)));
            Assert.Equal(format.DeckSize, result.Deck.Sum(entry => entry.Count));
            Assert.Equal(result.Deck.Sum(entry => entry.Count), result.AddedCopies);
        }
    }

    [Theory]
    [MemberData(nameof(Formats))]
    public void ACompletedDeckIsLegalAndKeepsEveryCardThePlayerPutIn(string formatName)
    {
        var format = VCardFormat.ByName(formatName)!;
        var completer = new VCardDeckCompleter(Catalogue, format);
        for (var seed = 1; seed <= Seeds; seed++)
        {
            var mine = Partial(seed, format);
            var result = completer.Complete(mine, seed);
            Assert.True(result.Outcome == VCardCompletionOutcome.Completed, $"seed {seed}: {result.Outcome} {result.Refusal}");
            Assert.Null(VCardDeckValidator.Validate(format, Cards(result.Deck)));
            var after = result.Deck.ToDictionary(entry => entry.Id, entry => entry.Count, StringComparer.Ordinal);
            // Never removes or replaces: every card and copy is still there, and what was added is exactly the difference.
            foreach (var (id, count) in mine) Assert.True(after.GetValueOrDefault(id) >= count, $"seed {seed}: {id} lost copies");
            var mineById = mine.ToDictionary(entry => entry.Id, entry => entry.Count, StringComparer.Ordinal);
            var added = result.Added.ToDictionary(entry => entry.Id, entry => entry.Count, StringComparer.Ordinal);
            foreach (var (id, count) in after) Assert.Equal(count, mineById.GetValueOrDefault(id) + added.GetValueOrDefault(id));
            Assert.False(result.FromNothing);
        }
    }

    [Fact]
    public void TheSameSeedGivesTheSameDeckAndAnotherSeedAnotherOne()
    {
        var a = new VCardDeckCompleter(Catalogue, VCardFormat.Standard);
        var b = new VCardDeckCompleter(Catalogue, VCardFormat.Standard);
        var decks = new HashSet<string>(StringComparer.Ordinal);
        for (var seed = 1; seed <= 100; seed++)
        {
            var one = string.Join(",", a.Complete([], seed).Deck.Select(e => $"{e.Id}x{e.Count}"));
            Assert.Equal(one, string.Join(",", b.Complete([], seed).Deck.Select(e => $"{e.Id}x{e.Count}")));
            Assert.Equal(one, string.Join(",", a.Complete([], seed).Deck.Select(e => $"{e.Id}x{e.Count}")));
            decks.Add(one);
            var mine = Partial(seed, VCardFormat.Standard);
            Assert.Equal(string.Join(",", a.Complete(mine, seed).Deck), string.Join(",", b.Complete(mine, seed).Deck));
        }
        Assert.True(decks.Count >= 95, $"only {decks.Count} different decks in 100 seeds");
    }

    [Fact]
    public void ADeckBuiltFromNothingSharesAtMostAThirdWithAnyStarterDeck()
    {
        var completer = new VCardDeckCompleter(Catalogue, VCardFormat.Standard);
        var starters = VCardStarterDecks.Starters.Select(id => VCardStarterDecks.Decks()[id]).ToList();
        var worst = 0;
        for (var seed = 1; seed <= Seeds; seed++)
        {
            var deck = completer.Complete([], seed).Deck.ToDictionary(e => e.Id, e => e.Count, StringComparer.Ordinal);
            foreach (var starter in starters)
                worst = Math.Max(worst, starter.Sum(e => Math.Min(e.Count, deck.GetValueOrDefault(e.Id))));
        }
        // "About a third" of fifty cards: sixteen.
        Assert.True(worst <= 16, $"a deck shares {worst} cards with a starter");
    }

    [Fact]
    public void ANewDeckStaysInOneElementAndCarriesEvolutionLinesMascotsAndAWorld()
    {
        var completer = new VCardDeckCompleter(Catalogue, VCardFormat.Standard);
        for (var seed = 1; seed <= 100; seed++)
        {
            var result = completer.Complete([], seed);
            var cards = Cards(result.Deck);
            Assert.Single(VCardDeckValidator.CountedElements(cards));
            Assert.Contains(cards, c => c.Kind == VCardCardKind.World);
            Assert.Contains(cards, c => c.Kind == VCardCardKind.Mascot);
            Assert.Contains(cards, c => c.Kind == VCardCardKind.Support);
            // Every evolved form has the form below it in the deck, in at least as many copies: nothing that can never be played.
            var copies = result.Deck.ToDictionary(e => e.Id, e => e.Count, StringComparer.Ordinal);
            foreach (var card in cards.DistinctBy(c => c.Id).Where(c => c.EvolvesFrom is not null))
                Assert.True(copies.GetValueOrDefault(card.EvolvesFrom!) >= copies[card.Id], $"seed {seed}: {card.Id} has no base");
            Assert.True(cards.Count(c => c is { Kind: VCardCardKind.Vt, PowerLevel: 10 }) >= 6, $"seed {seed}: too few Power Level 10 cards");
        }
    }

    [Fact]
    public void AnEvolvedCardComesWithTheFormsBelowItAndAMascotWithItsVTuber()
    {
        var completer = new VCardDeckCompleter(Catalogue, VCardFormat.Standard);
        // Fream at Power Level 10 (two copies) and Fream's own Mascot Spike.
        var result = completer.Complete([("vcard:aw-011", 2), ("vcard:aw-012", 1)], 5);
        var copies = result.Deck.ToDictionary(e => e.Id, e => e.Count, StringComparer.Ordinal);
        Assert.True(copies["vcard:aw-010"] >= 2 && copies["vcard:aw-009"] >= 2);

        // A Mascot alone brings a VTuber it is paired with.
        var spike = Catalogue.Require("vcard:aw-012");
        var alone = completer.Complete([(spike.Id, 2)], 9);
        Assert.Contains(Cards(alone.Deck), card => VCardPairing.IsPaired(spike, card));
        Assert.Equal("Water", Assert.Single(alone.Elements!));
    }

    [Fact]
    public void SupportsThatNameAnElementTheDeckDoesNotUseAreNotTaken()
    {
        var completer = new VCardDeckCompleter(Catalogue, VCardFormat.Standard);
        var names = new[] { "Water", "Fire", "Grass", "Electric", "Platinum", "Chaos", "Divine" };
        for (var seed = 1; seed <= 100; seed++)
        {
            var result = completer.Complete([], seed);
            var element = Assert.Single(result.Elements!);
            foreach (var support in Cards(result.Deck).Where(c => c.Kind == VCardCardKind.Support).DistinctBy(c => c.Id))
                foreach (var other in names.Where(n => n != element))
                    Assert.DoesNotMatch(@"\b" + other + @"\b", support.Text ?? "");
        }
    }

    [Fact]
    public void ADeckThatIsAlreadyCompleteIsLeftAlone()
    {
        var completer = new VCardDeckCompleter(Catalogue, VCardFormat.Standard);
        foreach (var id in VCardStarterDecks.Starters)
        {
            var result = completer.Complete(VCardStarterDecks.Decks()[id], 1);
            Assert.Equal(VCardCompletionOutcome.AlreadyComplete, result.Outcome);
            Assert.Empty(result.Added);
        }
    }

    [Fact]
    public void ADeckThatAddingCannotRepairIsLeftAsItIsAndSaysWhy()
    {
        var completer = new VCardDeckCompleter(Catalogue, VCardFormat.Standard);
        var water = Catalogue.Cards.Where(c => c is { Playable: true, Kind: VCardCardKind.Vt, PowerLevel: 8, Element: "Water" }).Take(20).ToList();

        VCardCompletion Refused(IEnumerable<(string Id, int Count)> deck, VCardCompletionRefusal why)
        {
            var list = deck.ToList();
            var result = completer.Complete(list, 3);
            Assert.Equal(VCardCompletionOutcome.Refused, result.Outcome);
            Assert.Equal(why, result.Refusal);
            Assert.Empty(result.Added);
            Assert.Equal(list.OrderBy(e => e.Id, StringComparer.Ordinal), result.Deck.OrderBy(e => e.Id, StringComparer.Ordinal));
            return result;
        }

        // Too many cards: sixteen VTuber lines of three is forty-eight, plus four more.
        Refused(water.Take(17).Select(c => (c.Id, 3)), VCardCompletionRefusal.TooManyCards);
        // Four copies of a VTuber.
        var copies = Refused([(water[0].Id, 4)], VCardCompletionRefusal.TooManyCopies);
        Assert.Equal(water[0].Name, copies.CardName); Assert.Equal((4, 3), (copies.Number, copies.Limit));
        // Three copies of a Mascot.
        Refused([("vcard:aw-004", 3)], VCardCompletionRefusal.TooManyCopies);
        // Three Elements.
        var elements = Refused([("vcard:aw-009", 1), ("vcard:aw-129", 1), ("vcard:rs-040", 1)], VCardCompletionRefusal.TooManyElements);
        Assert.Equal(3, elements.Number); Assert.Equal(3, elements.Elements!.Count);
        // A card nobody knows.
        Refused([("vcard:nope-1", 1)], VCardCompletionRefusal.UnknownCard);
        // A full deck without a Power Level 8 VTuber: only a swap would help, and that is not done.
        var supports = Catalogue.Cards.Where(c => c.Playable && c.Kind == VCardCardKind.Support).Take(17).Select(c => (c.Id, 3)).ToList();
        Refused(supports.Take(16).Concat([(supports[16].Id, 2)]), VCardCompletionRefusal.FullButIllegal);
    }

    [Fact]
    public void TheShippedWeightsNameCataloguePlayableCardsAndBelongToThisCatalogue()
    {
        var weights = VCardDeckWeights.Default;
        Assert.NotEmpty(weights);
        foreach (var (id, weight) in weights)
        {
            Assert.True(Catalogue.Find(id) is { Playable: true }, $"the weights name {id}, which is not a playable card");
            Assert.InRange(weight, -3, 3);
        }
        using var file = System.Text.Json.JsonDocument.Parse(new StreamReader(typeof(VCardDeckWeights).Assembly
            .GetManifestResourceStream("TCGEngine.Games.VCard.Data.vcard-deck-weights.json")!).ReadToEnd());
        Assert.Equal(Catalogue.DataVersion, file.RootElement.GetProperty("catalogueDataVersion").GetString());
    }

    [Fact]
    public void WithoutTheMeasuredWeightsTheDeckIsStillLegalAndSharesLittleWithAStarter()
    {
        var plain = new VCardDeckCompleter(Catalogue, VCardFormat.Standard, new VCardDeckCompletionTuning(Noise: 2.2, Learned: 0), new Dictionary<string, double>());
        for (var seed = 1; seed <= 100; seed++)
        {
            var result = plain.Complete([], seed);
            Assert.Null(VCardDeckValidator.Validate(VCardFormat.Standard, Cards(result.Deck)));
            Assert.True(plain.MostSharedWithAStarter(result.Deck) <= 16);
        }
    }

    [Fact]
    public void AnyUnplayableCardIsRefused()
    {
        var unplayable = Catalogue.Cards.FirstOrDefault(c => !c.Playable);
        if (unplayable is null) return;
        var result = new VCardDeckCompleter(Catalogue, VCardFormat.Standard).Complete([(unplayable.Id, 1)], 1);
        Assert.Equal(VCardCompletionRefusal.NotPlayable, result.Refusal);
    }

    [Fact]
    public void ADeckIsBuiltWellUnderASecondAndTheCompleterIsReadyQuickly()
    {
        var clock = Stopwatch.StartNew();
        var completer = new VCardDeckCompleter(Catalogue, VCardFormat.Standard);
        var ready = clock.ElapsedMilliseconds;
        clock.Restart();
        for (var seed = 1; seed <= 50; seed++) completer.Complete([], seed);
        var each = clock.ElapsedMilliseconds / 50.0;
        Assert.True(ready < 1000, $"the completer took {ready} ms to prepare");
        Assert.True(each < 200, $"a deck took {each} ms");
    }
}
