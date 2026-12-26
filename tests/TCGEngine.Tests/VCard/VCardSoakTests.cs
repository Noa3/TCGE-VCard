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
/// Soak: the two starter decks over many seeds in every format, played by the VCard bot on both seats and by a
/// first-offer policy, counting how many matches end - an endless match is a release blocker.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why both policies.</b> The bot is what a room seats; the first-offer policy (play the first card offered,
/// else pass; answer every question with its first options) is the dumb player that finds deadlocks a clever
/// policy hides. Measured on the baseline engine without the After Combat Phase, the lead's probe ended only 22 of
/// 40 Standard and 33 of 40 Quick matches within 5000 actions.
/// </para>
/// <para>
/// Set <c>VCARD_SOAK_DIR</c> to write <c>vcard-soak.md</c>; <c>VCARD_SOAK_SEEDS</c> widens the seed range.
/// </para>
/// </remarks>
public sealed class VCardSoakTests(ITestOutputHelper output)
{
    private static readonly VCardCatalog Catalogue = VCardCatalog.Load();
    private const int ActionCap = 5000;

    private static int Seeds => int.TryParse(Environment.GetEnvironmentVariable("VCARD_SOAK_SEEDS"), out var seeds) ? seeds : PinnedSeeds;

    /// <summary>The seed range the floors below are measured on (rules version 9: 40; version 8 measured 20).</summary>
    private const int PinnedSeeds = 40;

    private static MatchEngine Create(VCardFormat format, ulong seed)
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
            Options = new Dictionary<string, string>(StringComparer.Ordinal) { ["format"] = format.Name },
            RulesVersion = VCardRules.Version,
        };
        return new MatchEngine(config, new VCardRules(Catalogue, decks), decks, seed: seed);
    }

    private sealed record Run(int Actions, int Questions, MatchOutcome? Outcome);

    private static Run PlayBots(VCardFormat format, ulong seed)
    {
        var engine = Create(format, seed);
        var bots = engine.State.Players.ToDictionary(player => player.Id, player => new VCardBot(seed: (int)seed + player.Id.Value));
        var actions = 0;
        var questions = 0;
        while (actions < ActionCap && engine.Outcome is null)
        {
            if (engine.State.PendingDecisions.Count > 0)
            {
                var request = engine.State.PendingDecisions[0];
                var answer = bots[request.Player].DecideDecision(engine.ViewFor(request.Player), request.Id)
                             ?? throw new InvalidOperationException($"The bot did not answer '{request.Prompt}'.");
                var answered = engine.SubmitAnswer(answer);
                Assert.True(answered.Accepted, answered.Error);
                questions++;
                actions++;
                continue;
            }

            var seat = engine.State.PriorityPlayer;
            var view = engine.ViewFor(seat);
            var chosen = bots[seat].DecideAction(view) ?? view.LegalActions.First(offer => offer.Action is PassPriorityAction).Action;
            var result = engine.Submit(chosen);
            Assert.True(result.Accepted, result.Error);
            actions++;
        }

        return new Run(actions, questions, engine.Outcome);
    }

    private static Run PlayFirstOffer(VCardFormat format, ulong seed)
    {
        var engine = Create(format, seed);
        var actions = 0;
        var questions = 0;
        while (actions < ActionCap && engine.Outcome is null)
        {
            questions += VCardQuestions.AnswerAll(engine);
            if (engine.Outcome is not null)
                break;
            // The seat with priority acts: the active player, or the opponent while the Queue waits for a response (4.6.5).
            var legal = engine.Rules.GetLegalActions(engine.State, engine.State.PriorityPlayer);
            var chosen = legal.FirstOrDefault(offer => offer.Action is PlayCardAction)?.Action
                         ?? legal.First(offer => offer.Action is PassPriorityAction).Action;
            var result = engine.Submit(chosen);
            Assert.True(result.Accepted, result.Error);
            actions++;
        }

        return new Run(actions, questions, engine.Outcome);
    }

    private (int Ended, double AverageActions, int Questions, long Milliseconds) Measure(string policy, VCardFormat format,
        Func<VCardFormat, ulong, Run> play, StringBuilder report)
    {
        var watch = Stopwatch.StartNew();
        var runs = Enumerable.Range(1, Seeds).Select(seed => play(format, (ulong)seed)).ToList();
        watch.Stop();
        var ended = runs.Count(run => run.Outcome is not null);
        var average = runs.Where(run => run.Outcome is not null).Select(run => run.Actions).DefaultIfEmpty(0).Average();
        var line = $"| {policy} | {format.Name} | {Seeds} | {ended} | {average:F0} | {runs.Sum(run => run.Questions)} | "
                   + $"{runs.Count(run => run.Outcome == MatchOutcome.PlayerAWin)}/{runs.Count(run => run.Outcome == MatchOutcome.PlayerBWin)}/"
                   + $"{runs.Count(run => run.Outcome == MatchOutcome.Draw)} | {watch.ElapsedMilliseconds} |";
        report.AppendLine(line);
        output.WriteLine(line);
        return (ended, average, runs.Sum(run => run.Questions), watch.ElapsedMilliseconds);
    }

    /// <summary>
    /// Matches out of the first 40 seeds that end within the action cap, measured at rules version 9: every one, in
    /// every format and with both policies (and 200 of 200 seeds each when measured wider). Pinned as the measured
    /// floor; rules version 8 measured 18/17 (Standard), 20/20 (Quick) and 15/16 (Marathon) of 20.
    /// </summary>
    /// <remarks>
    /// <b>The position that did not end, and what ended it.</b> Up to rules version 8 the matches that did not end sat
    /// in one position: both boards full (one Active, four Backstage), every VTuber drained by the empty-deck rule
    /// (8.2.10.1) to the same level, and a complete tie every round (7.3.1.8) - which by 7.3.1.8b keeps both Active
    /// VTubers, so nothing ever changed. Version 9 removed the floor at zero the rules do not have (4.2.0.3), lets a
    /// second Mascot replace the first (4.1.2.3), and runs twice as many printed effects (Passive statics and
    /// triggers, "for each" counts, Coins, Mana, revealing): the boards keep moving and every measured match ends.
    /// </remarks>
    private static readonly Dictionary<(string Policy, string Format), int> MeasuredEnded = new()
    {
        [("bot-vs-bot", "vcard-standard")] = 40,
        [("bot-vs-bot", "vcard-quick")] = 40,
        [("bot-vs-bot", "vcard-marathon")] = 40,
        [("first-offer", "vcard-standard")] = 40,
        [("first-offer", "vcard-quick")] = 40,
        [("first-offer", "vcard-marathon")] = 40,
    };

    [Fact]
    public void StarterDecksEndAtLeastTheMeasuredShareOfMatchesInEveryFormat()
    {
        var report = new StringBuilder();
        report.AppendLine($"| Policy | Format | Seeds | Ended | Avg actions (ended) | Questions | A/B/Draw | ms |");
        report.AppendLine("| --- | --- | ---: | ---: | ---: | ---: | --- | ---: |");

        var results = new List<(string Policy, VCardFormat Format, int Ended)>();
        foreach (var format in VCardFormat.All)
        {
            results.Add(("bot-vs-bot", format, Measure("bot-vs-bot", format, PlayBots, report).Ended));
            results.Add(("first-offer", format, Measure("first-offer", format, PlayFirstOffer, report).Ended));
        }

        var directory = Environment.GetEnvironmentVariable("VCARD_SOAK_DIR");
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "vcard-soak.md"), report.ToString());
        }

        if (Seeds != PinnedSeeds)
            return; // a wider measurement for the report; the floors below are pinned for the first 40 seeds

        Assert.All(results, result => Assert.True(result.Ended >= MeasuredEnded[(result.Policy, result.Format.Name)],
            $"{result.Policy} {result.Format.Name}: only {result.Ended} of {Seeds} matches ended within {ActionCap} actions.\n{report}"));
    }

    [Fact]
    public void TheSameSeedAndTheSameBotsProduceTheSameFingerprint()
    {
        string Fingerprint()
        {
            var engine = Create(VCardFormat.Standard, 4242);
            var bots = engine.State.Players.ToDictionary(player => player.Id, player => new VCardBot(seed: 9 + player.Id.Value));
            for (var actions = 0; actions < 1500 && engine.Outcome is null; actions++)
            {
                if (engine.State.PendingDecisions.Count > 0)
                {
                    var request = engine.State.PendingDecisions[0];
                    Assert.True(engine.SubmitAnswer(bots[request.Player].DecideDecision(engine.ViewFor(request.Player), request.Id)!).Accepted);
                    continue;
                }

                var seat = engine.State.PriorityPlayer;
                var view = engine.ViewFor(seat);
                Assert.True(engine.Submit(bots[seat].DecideAction(view) ?? view.LegalActions.First(offer => offer.Action is PassPriorityAction).Action).Accepted);
            }

            return string.Join("\n", engine.Fingerprint());
        }

        var first = Fingerprint();
        Assert.Equal(first, Fingerprint());
        Assert.NotEmpty(first);
    }
}
