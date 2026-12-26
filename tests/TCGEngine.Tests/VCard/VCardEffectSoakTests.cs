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
/// A soak over decks built from the cards whose effects run: the starter decks of <see cref="VCardSoakTests"/> hold
/// only a few of them, so a family the reader admits would otherwise reach a full match only in a single fixture.
/// Two random legal decks per seed (two Elements each, the supported VTubers with their evolutions, Mascots, Supports
/// and Worlds of those Elements), played by the VCard bot on both seats and by the first-offer policy, under the same
/// action cap; every match must end, and no action or answer may be refused.
/// </summary>
/// <remarks>
/// <c>VCARD_EFFECT_SOAK_SEEDS</c> widens the seed range (default 8 per format and policy); <c>VCARD_SOAK_DIR</c> writes
/// <c>vcard-effect-soak.md</c>.
/// </remarks>
public sealed class VCardEffectSoakTests(ITestOutputHelper output)
{
    private static readonly VCardCatalog Catalogue = VCardCatalog.Load();
    private const int ActionCap = 5000;
    private static readonly string[] Elements = ["Fire", "Water", "Grass", "Platinum", "Electric", "Divine", "Chaos"];

    private static int Seeds => int.TryParse(Environment.GetEnvironmentVariable("VCARD_EFFECT_SOAK_SEEDS"), out var seeds) ? seeds : 8;

    /// <summary>A legal deck of the given Elements, built from the cards whose printed effect runs where it can.</summary>
    internal static List<string> BuildDeck(VCardRules rules, Random random, string[] elements, VCardFormat format)
    {
        bool Ours(VCardCard card) => card.Element is null || string.Equals(card.Element, VCardDeckValidator.NeutralElement, StringComparison.Ordinal)
                                     || elements.Contains(card.Element, StringComparer.Ordinal);
        bool Runs(VCardCard card) => rules.ReadingOf(card.Id).Supported;
        List<VCardCard> Shuffled(IEnumerable<VCardCard> cards) => cards.OrderBy(card => card.Id, StringComparer.Ordinal).OrderBy(_ => random.Next()).ToList();

        var playable = Catalogue.Cards.Where(card => card.Playable && Ours(card)).ToList();
        var deck = new List<string>();
        void Add(VCardCard card, int copies)
        {
            for (var copy = 0; copy < copies && deck.Count < format.DeckSize; copy++)
                deck.Add(card.Id);
        }

        // VTuber lines: supported PL8s (two copies) with one PL9 and one PL10 of their line.
        var lines = Shuffled(playable.Where(card => card is { Kind: VCardCardKind.Vt, PowerLevel: 8 } && Runs(card))).Take(9).ToList();
        foreach (var pl8 in lines)
        {
            Add(pl8, 2);
            var pl9 = playable.FirstOrDefault(card => card.EvolvesFrom == pl8.Id);
            if (pl9 is not null)
            {
                Add(pl9, 1);
                var pl10 = playable.FirstOrDefault(card => card.EvolvesFrom == pl9.Id);
                if (pl10 is not null)
                    Add(pl10, 1);
            }
        }

        foreach (var mascot in Shuffled(playable.Where(card => card.Kind == VCardCardKind.Mascot && Runs(card))).Take(4))
            Add(mascot, 2);
        foreach (var support in Shuffled(playable.Where(card => card.Kind == VCardCardKind.Support && Runs(card))).Take(5))
            Add(support, 2);
        foreach (var world in Shuffled(playable.Where(card => card.Kind == VCardCardKind.World && Runs(card))).Take(2))
            Add(world, 1);

        // Fill with more PL8 bodies of the lines (three copies at most, 5.1.1.3), then any PL8 of the Elements.
        foreach (var pl8 in lines.Concat(Shuffled(playable.Where(card => card is { Kind: VCardCardKind.Vt, PowerLevel: 8 }))))
        {
            if (deck.Count >= format.DeckSize)
                break;
            Add(pl8, Math.Max(0, format.MaxCopiesFor(VCardCardKind.Vt) - deck.Count(id => id == pl8.Id)));
        }

        return deck;
    }

    private sealed record Run(int Actions, int Questions, MatchOutcome? Outcome, int Supported, string Decks, int Responses = 0);

    /// <summary>[cards3] Reinforcements played in response (4.6.4.4) and cards cancelled (8.3.4) in one match, from its log.</summary>
    private static int ResponsesIn(MatchEngine engine) =>
        engine.State.EventLines.Count(line => line.EndsWith(" in response.", StringComparison.Ordinal) || line.EndsWith(" is cancelled.", StringComparison.Ordinal));

    private static (MatchEngine Engine, int Supported, string Decks) Create(VCardFormat format, ulong seed)
    {
        var random = new Random((int)seed * 7919);
        var rules = new VCardRules(Catalogue);
        var pairs = Enumerable.Range(0, 2).Select(_ => Elements.OrderBy(_ => random.Next()).Take(2).ToArray()).ToList();
        var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["a"] = BuildDeck(rules, random, pairs[0], format),
            ["b"] = BuildDeck(rules, random, pairs[1], format),
        };
        foreach (var (id, deck) in decks)
        {
            var refusal = VCardDeckValidator.Validate(format, deck.Select(Catalogue.Require).ToList());
            Assert.True(refusal is null, $"seed {seed} deck {id} ({string.Join("/", pairs[id == "a" ? 0 : 1])}): {refusal}");
        }

        var config = new MatchConfig
        {
            Players =
            [
                new PlayerConfig { DisplayName = "A", DeckListId = "a" },
                new PlayerConfig { DisplayName = "B", DeckListId = "b" },
            ],
            Options = new Dictionary<string, string>(StringComparer.Ordinal) { ["format"] = format.Name },
            RulesVersion = VCardRules.Version,
        };
        var supported = decks.Values.SelectMany(deck => deck).Distinct(StringComparer.Ordinal).Count(id => rules.ReadingOf(id).Supported);
        return (new MatchEngine(config, new VCardRules(Catalogue, decks), decks, seed: seed), supported,
            $"{string.Join("/", pairs[0])} vs {string.Join("/", pairs[1])}");
    }

    private static Run PlayBots(VCardFormat format, ulong seed)
    {
        var (engine, supported, decks) = Create(format, seed);
        var bots = engine.State.Players.ToDictionary(player => player.Id, player => new VCardBot(seed: (int)seed + player.Id.Value));
        var (actions, questions) = (0, 0);
        while (actions < ActionCap && engine.Outcome is null)
        {
            if (engine.State.PendingDecisions.Count > 0)
            {
                var request = engine.State.PendingDecisions[0];
                var answer = bots[request.Player].DecideDecision(engine.ViewFor(request.Player), request.Id)
                             ?? throw new InvalidOperationException($"seed {seed}: the bot did not answer '{request.Prompt}'.");
                var answered = engine.SubmitAnswer(answer);
                Assert.True(answered.Accepted, $"seed {seed}: '{request.Prompt}': {answered.Error}");
                (questions, actions) = (questions + 1, actions + 1);
                continue;
            }

            var seat = engine.State.PriorityPlayer;
            var view = engine.ViewFor(seat);
            var chosen = bots[seat].DecideAction(view) ?? view.LegalActions.First(offer => offer.Action is PassPriorityAction).Action;
            var result = engine.Submit(chosen);
            Assert.True(result.Accepted, $"seed {seed}: {result.Error}");
            actions++;
        }

        return new Run(actions, questions, engine.Outcome, supported, decks, ResponsesIn(engine));
    }

    private static Run PlayFirstOffer(VCardFormat format, ulong seed)
    {
        var (engine, supported, decks) = Create(format, seed);
        var (actions, questions) = (0, 0);
        while (actions < ActionCap && engine.Outcome is null)
        {
            questions += VCardQuestions.AnswerAll(engine);
            if (engine.Outcome is not null)
                break;
            // The seat with priority acts: the active player, or the opponent while the Queue waits for a response (4.6.5).
            // The match runs the real setup (rules 10: Board Setup and the Reveal Phase ask questions, answered above).
            var legal = engine.Rules.GetLegalActions(engine.State, engine.State.PriorityPlayer);
            var chosen = legal.FirstOrDefault(offer => offer.Action is PlayCardAction)?.Action
                         ?? legal.FirstOrDefault(offer => offer.Action is ActivateAbilityAction)?.Action
                         ?? legal.First(offer => offer.Action is PassPriorityAction).Action;
            var result = engine.Submit(chosen);
            Assert.True(result.Accepted, $"seed {seed}: {result.Error}");
            actions++;
        }

        return new Run(actions, questions, engine.Outcome, supported, decks, ResponsesIn(engine));
    }

    [Fact]
    public void DecksOfSupportedCardsEndEveryMatchWithoutARefusedActionOrAnswer()
    {
        var report = new StringBuilder();
        report.AppendLine("| Policy | Format | Seeds | Ended | Avg actions (ended) | Questions | Supported cards in the decks (avg) | Responses + cancels | ms |");
        report.AppendLine("| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        var stuck = new List<string>();
        foreach (var format in VCardFormat.All)
        {
            foreach (var (policy, play) in new (string, Func<VCardFormat, ulong, Run>)[] { ("bot-vs-bot", PlayBots), ("first-offer", PlayFirstOffer) })
            {
                var watch = Stopwatch.StartNew();
                var runs = Enumerable.Range(1, Seeds).Select(seed => (Seed: seed, Run: play(format, (ulong)seed))).ToList();
                watch.Stop();
                var ended = runs.Count(run => run.Run.Outcome is not null);
                stuck.AddRange(runs.Where(run => run.Run.Outcome is null)
                    .Select(run => $"{policy} {format.Name} seed {run.Seed} ({run.Run.Decks}): no result after {run.Run.Actions} actions"));
                var line = $"| {policy} | {format.Name} | {Seeds} | {ended} | "
                           + $"{runs.Where(run => run.Run.Outcome is not null).Select(run => run.Run.Actions).DefaultIfEmpty(0).Average():F0} | "
                           + $"{runs.Sum(run => run.Run.Questions)} | {runs.Average(run => run.Run.Supported):F0} | {runs.Sum(run => run.Run.Responses)} | {watch.ElapsedMilliseconds} |";
                report.AppendLine(line);
                output.WriteLine(line);
            }
        }

        var directory = Environment.GetEnvironmentVariable("VCARD_SOAK_DIR");
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "vcard-effect-soak.md"), report.ToString() + string.Join("\n", stuck) + "\n");
        }

        Assert.True(stuck.Count == 0, string.Join("\n", stuck) + "\n" + report);
    }
}
