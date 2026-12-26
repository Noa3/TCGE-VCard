// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Diagnostics;
using System.Text;
using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;
using Xunit.Abstractions;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round r1223 (choices5): every card this round admits is played in a finished bot-vs-bot match - three copies at the
/// front of a stacked deck of the cards whose effects run (<see cref="VCardEffectSoakTests.BuildDeck"/>), the VCard bot on
/// both seats answering every question - without a refused action or answer.
/// </summary>
/// <remarks><c>VCARD_SOAK_DIR</c> writes <c>vcard-choices5-soak.md</c>: per card the seeds tried, plays, Locks and the result.</remarks>
public sealed class VCardEffectChoices5SoakTests(ITestOutputHelper output)
{
    private static readonly VCardCatalog Catalogue = VCardCatalog.Load();
    private const int ActionCap = 5000;

    /// <summary><c>VCARD_SOAK_DIFFICULTY=Hard</c> plays both seats with the Hard bot.</summary>
    private static readonly BotDifficulty Difficulty =
        Enum.TryParse<BotDifficulty>(Environment.GetEnvironmentVariable("VCARD_SOAK_DIFFICULTY"), out var difficulty) ? difficulty : BotDifficulty.Normal;
    private const int SeedsPerCard = 12;
    private static readonly string[] Elements = ["Fire", "Water", "Grass", "Platinum", "Electric", "Divine", "Chaos"];

    /// <summary>The cards this round admits (VCardEffectReader.Choices5.cs).</summary>
    internal static readonly string[] Admitted =
    [
        "vcard:rs-061", "vcard:rs-124", "vcard:rs-132", "vcard:rs-156", "vcard:rs-158", "vcard:aw-053", "vcard:aw-057", "vcard:aw-060",
        "vcard:aw-072", "vcard:aw-076", "vcard:aw-089", "vcard:aw-124", "vcard:aw-128", "vcard:aw-168", "vcard:aw-172", "vcard:aw-180",
        "vcard:aw-181", "vcard:aw-205", "vcard:aw-209", "vcard:aw-212", "vcard:aw-242", "vcard:dc-009", "vcard:dc-053", "vcard:dc-064",
        "vcard:dc-164", "vcard:dc-196", "vcard:dc-213", "vcard:dc-262", "vcard:dc-263", "vcard:dc-270", "vcard:fp-025",
        "vcard:fp-074", "vcard:fp-102", "vcard:fp-114", "vcard:fp-117", "vcard:fp-162", "vcard:fp-197", "vcard:fp-202", "vcard:fp-255",
        "vcard:fp-256", "vcard:fp-258",
        // the second batch
        "vcard:rs-067", "vcard:aw-093", "vcard:aw-236", "vcard:aw-246", "vcard:dc-036", "vcard:dc-077", "vcard:dc-089", "vcard:dc-108",
        "vcard:dc-109", "vcard:dc-180", "vcard:fp-018", "vcard:fp-033", "vcard:fp-053",
        // the third batch
        "vcard:aw-044", "vcard:aw-156", "vcard:dc-037", "vcard:dc-068", "vcard:dc-145", "vcard:fp-251",
        // the lead's readings
        "vcard:dc-092", "vcard:dc-044", "vcard:dc-052", "vcard:fp-081", "vcard:aw-084", "vcard:aw-116", "vcard:aw-200", "vcard:dc-061",
        "vcard:fp-042", "vcard:fp-194", "vcard:aw-160", "vcard:aw-144", "vcard:fp-257", "vcard:fp-049", "vcard:dc-271",
        // round 4: List V2
        "vcard:rs-088", "vcard:rs-179", "vcard:aw-040", "vcard:aw-177", "vcard:fp-105", "vcard:fp-089", "vcard:fp-198", "vcard:dc-257",
        "vcard:fp-161", "vcard:dc-084", "vcard:dc-161", "vcard:dc-260", "vcard:dc-045", "vcard:aw-125", "vcard:aw-148", "vcard:dc-132", "vcard:aw-113",
        // round 5
        "vcard:rs-010", "vcard:rs-091", "vcard:rs-130", "vcard:aw-120", "vcard:dc-255", "vcard:rs-097", "vcard:aw-024", "vcard:aw-176",
        "vcard:dc-124", "vcard:dc-156", "vcard:aw-248", "vcard:fp-001", "vcard:dc-028", "vcard:dc-193",
        // round 6
        "vcard:fp-254", "vcard:aw-065", "vcard:aw-238", "vcard:dc-093", "vcard:dc-005",
        "vcard:rs-046", "vcard:aw-201", "vcard:dc-088", "vcard:dc-169", "vcard:dc-192", "vcard:dc-256", "vcard:fp-009", "vcard:fp-086", "vcard:fp-150",
        // round 7
        "vcard:fp-094", "vcard:dc-049", "vcard:dc-012", "vcard:rs-180", "vcard:aw-056",
        // round 8
        "vcard:dc-033", "vcard:rs-007", "vcard:dc-265", "vcard:fp-149", "vcard:dc-224", "vcard:dc-232", "vcard:dc-021", "vcard:fp-122", "vcard:aw-189", "vcard:fp-038", "vcard:dc-072", "vcard:dc-008", "vcard:aw-085",
        // round 9
        "vcard:fp-153", "vcard:rs-100", "vcard:dc-004", "vcard:fp-054",
        // the final cards
        "vcard:fp-090", "vcard:dc-016", "vcard:dc-236",
        "vcard:aw-219", "vcard:aw-234", "vcard:aw-237", "vcard:dc-101", "vcard:dc-165",
        // the final7 card
        "vcard:fp-244",
        // round r1226 (final8)
        "vcard:fp-158", "vcard:aw-188", "vcard:aw-226", "vcard:fp-157", "vcard:rs-031",
    ];

    internal sealed record Result(string Card, int Seeds, int Played, int Locked, bool Ended, string? Failure);

    private static List<string> DeckWith(VCardRules rules, Random random, VCardCard card, VCardFormat format)
    {
        var first = card.Element is { } element && Elements.Contains(element, StringComparer.Ordinal)
            ? element
            : Elements[random.Next(Elements.Length)];
        var elements = new[] { first, Elements.Where(other => other != first).OrderBy(_ => random.Next()).First() };
        var deck = VCardEffectSoakTests.BuildDeck(rules, random, elements, format);
        var copies = Math.Min(3, format.MaxCopiesFor(card.Kind));
        deck.RemoveAll(id => id == card.Id);

        // Room for the copies: the last PL8 bodies go (the deck keeps its size, 5.1.1).
        for (var index = deck.Count - 1; index >= 0 && deck.Count + copies > format.DeckSize; index--)
        {
            if (Catalogue.Require(deck[index]) is { Kind: VCardCardKind.Vt, PowerLevel: 8 } && deck.Count(id => id == deck[index]) > 1)
                deck.RemoveAt(index);
        }

        return Enumerable.Repeat(card.Id, copies).Concat(deck).ToList();
    }

    internal static Result Play(string cardId, ulong seed, BotDifficulty? difficulty = null)
    {
        var format = VCardFormat.Standard;
        var card = Catalogue.Require(cardId);
        var random = new Random((int)seed * 104729 + cardId.Sum(character => character)); // stable across processes
        var rules = new VCardRules(Catalogue);
        var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["a"] = DeckWith(rules, random, card, format),
            ["b"] = DeckWith(rules, random, card, format),
        };
        foreach (var (id, deck) in decks)
        {
            if (VCardDeckValidator.Validate(format, deck.Select(Catalogue.Require).ToList()) is { } refusal)
                return new Result(cardId, 1, 0, 0, false, $"deck {id}: {refusal}");
        }

        var config = new MatchConfig
        {
            Players =
            [
                new PlayerConfig { DisplayName = "A", DeckListId = "a" },
                new PlayerConfig { DisplayName = "B", DeckListId = "b" },
            ],
            Options = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["format"] = format.Name,
                [VCardRules.StackedLibraryKey] = "true", // the copies at the front reach the opening hands
            },
            RulesVersion = VCardRules.Version,
        };
        var engine = new MatchEngine(config, new VCardRules(Catalogue, decks), decks, seed: seed);
        var bots = engine.State.Players.ToDictionary(player => player.Id, player => new VCardBot(difficulty ?? Difficulty, seed: (int)seed + player.Id.Value));
        var (actions, played, locked) = (0, 0, 0);
        var onBoard = new HashSet<CardInstanceId>();

        // A play is the card arriving on the board from a hand: played, or placed in the Board Setup and revealed (6.1.1.6c).
        void Watch()
        {
            foreach (var instance in engine.State.Cards.All().Where(instance => instance.DefinitionId == cardId))
            {
                var there = instance.Zone.Kind is ZoneKind.ActiveSpot or ZoneKind.Backstage or ZoneKind.MascotSlot
                    or ZoneKind.AttachedSupport or ZoneKind.WorldZone;
                if (there && onBoard.Add(instance.Id))
                    played++;
                else if (!there)
                    onBoard.Remove(instance.Id);
            }
        }

        while (actions < ActionCap && engine.Outcome is null)
        {
            Watch();
            if (engine.State.PendingDecisions.Count > 0)
            {
                var request = engine.State.PendingDecisions[0];
                var answer = bots[request.Player].DecideDecision(engine.ViewFor(request.Player), request.Id);
                if (answer is null)
                    return new Result(cardId, 1, played, locked, false, $"seed {seed}: the bot did not answer '{request.Prompt}'");
                var answered = engine.SubmitAnswer(answer);
                if (!answered.Accepted)
                    return new Result(cardId, 1, played, locked, false, $"seed {seed}: '{request.Prompt}': {answered.Error}");
                actions++;
                continue;
            }

            var seat = engine.State.PriorityPlayer;
            var view = engine.ViewFor(seat);
            if (VCardQuestions.OneSidedLogLine(view) is { } oneSided)
                return new Result(cardId, 1, played, locked, false, $"seed {seed}: one-sided log line '{oneSided}'");
            var chosen = bots[seat].DecideAction(view) ?? view.LegalActions.FirstOrDefault(offer => offer.Action is PassPriorityAction)?.Action;
            if (chosen is null)
                return new Result(cardId, 1, played, locked, false, $"seed {seed}: {seat} holds priority with no action and no question, phase {engine.State.Phase}, after: {string.Join(" / ", engine.State.EventLines.TakeLast(8))}");
            var target = chosen switch
            {
                PlayCardAction play => play.Card,
                ActivateAbilityAction lockAction => lockAction.Card,
                _ => (CardInstanceId?)null,
            };
            var isCard = target is { } card1 && engine.State.Cards.TryGet(card1) is { } known && known.DefinitionId == cardId;
            var result = engine.Submit(chosen);
            if (!result.Accepted)
                return new Result(cardId, 1, played, locked, false, $"seed {seed}: {result.Error}");
            // A Boost goes from the hand through its effect to the discard pile: never on the board, so counted as played.
            if (isCard && chosen is PlayCardAction played1 && !onBoard.Contains(played1.Card)
                && engine.State.Cards.TryGet(played1.Card)?.Zone.Kind is not (ZoneKind.ActiveSpot or ZoneKind.Backstage
                    or ZoneKind.MascotSlot or ZoneKind.AttachedSupport or ZoneKind.WorldZone))
                played++;
            if (isCard && chosen is ActivateAbilityAction)
                locked++;
            actions++;
        }

        Watch();
        return new Result(cardId, 1, played, locked, engine.Outcome is not null, null);
    }

    [Fact]
    public void EveryAdmittedCardIsPlayedInAFinishedBotMatch()
    {
        var watch = Stopwatch.StartNew();
        var results = new List<Result>();
        foreach (var cardId in Admitted)
        {
            Assert.True(new VCardRules(Catalogue).ReadingOf(cardId).Supported, cardId);
            var (seeds, played, locks, ended) = (0, 0, 0, false);
            string? failure = null;
            for (var seed = 1UL; seed <= SeedsPerCard && failure is null; seed++)
            {
                var run = Play(cardId, seed);
                seeds++;
                failure = run.Failure;
                played += run.Played;
                locks += run.Locked;
                if (run.Ended && run.Played > 0)
                {
                    ended = true;
                    break;
                }
            }

            results.Add(new Result(cardId, seeds, played, locks, ended, failure));
        }

        watch.Stop();
        var report = new StringBuilder();
        report.AppendLine("| Card | Name | Seeds | Onto the board | Locks | Played in a finished match | Failure |");
        report.AppendLine("| --- | --- | ---: | ---: | ---: | --- | --- |");
        foreach (var result in results)
            report.AppendLine($"| {result.Card} | {Catalogue.Require(result.Card).Name} | {result.Seeds} | {result.Played} | {result.Locked} | {(result.Ended ? "yes" : "no")} | {result.Failure} |");
        report.AppendLine();
        report.AppendLine($"{results.Count(result => result.Ended)} of {results.Count} cards; {watch.ElapsedMilliseconds} ms.");
        output.WriteLine(report.ToString());

        var directory = Environment.GetEnvironmentVariable("VCARD_SOAK_DIR");
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, $"vcard-choices5-soak{(Difficulty == BotDifficulty.Normal ? "" : "-" + Difficulty.ToString().ToLowerInvariant())}.md"), report.ToString());
        }

        Assert.True(results.All(result => result.Ended && result.Failure is null), report.ToString());
    }
}
