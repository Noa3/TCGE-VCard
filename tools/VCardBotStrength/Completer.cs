// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

// Deck completer measurement: decks built from nothing (VCardDeckCompleter) play the four starter decks.
//
//   VCardBotStrength --completer Normal --decks 200 [--first-deck 1] [--first-seed 900001] [--threads 4] [--cap 20000]
//       [--format vcard-standard] [--vs a,b] --out games.jsonl
//   VCardBotStrength --completer-check --decks 300     (no matches: legality, overlap, timing, elements)
//
// Per generated deck (seed = deck number) and per starter deck, one game in each seat; the engine seed is unique per
// game (first-seed + running number), the bot seed is seed * 7919 + seat as in the other modes. The winner is the
// generated deck's seat; an error or an unfinished game counts as no win for either side and is listed. The summary
// gives the generated decks' win rate with a 95% Wilson interval over games, per starter, per seat and per Element.
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

internal static class CompleterMeasure
{
    public static void Check(Dictionary<string, string> options)
    {
        var decks = int.Parse(options.GetValueOrDefault("decks", "300"), CultureInfo.InvariantCulture);
        var first = int.Parse(options.GetValueOrDefault("first-deck", "1"), CultureInfo.InvariantCulture);
        var catalogue = VCardCatalog.Load();
        var sw = Stopwatch.StartNew();
        var completer = new VCardDeckCompleter(catalogue, VCardFormat.Standard, TuningOf(options), Weights(options));
        Console.WriteLine($"completer built in {sw.ElapsedMilliseconds} ms");
        var all = new List<Dictionary<string, int>>(); var used = new Dictionary<string, int>();
        var shares = new List<int>(); var times = new List<double>(); var elements = new Dictionary<string, int>();
        var illegal = 0; var distinct = new HashSet<string>();
        for (var seed = first; seed < first + decks; seed++)
        {
            var t = Stopwatch.GetTimestamp();
            var result = completer.Complete([], seed);
            times.Add(Stopwatch.GetElapsedTime(t).TotalMilliseconds);
            var cards = result.Deck.SelectMany(e => Enumerable.Repeat(catalogue.Require(e.Id), e.Count)).ToList();
            if (result.Outcome != VCardCompletionOutcome.Completed || VCardDeckValidator.Validate(VCardFormat.Standard, cards) is not null) illegal++;
            shares.Add(completer.MostSharedWithAStarter(result.Deck));
            var el = string.Join("+", result.Elements ?? []);
            elements[el] = elements.GetValueOrDefault(el) + 1;
            distinct.Add(string.Join(",", result.Deck.Select(e => $"{e.Id}x{e.Count}")));
            all.Add(result.Deck.ToDictionary(e => e.Id, e => e.Count));
            foreach (var e in result.Deck) used[e.Id] = used.GetValueOrDefault(e.Id) + 1;
        }
        times.Sort();
        Console.WriteLine($"{decks} decks: illegal {illegal}, distinct {distinct.Count}, max share with a starter {shares.Max()}/50, mean {shares.Average():F1}, over 16: {shares.Count(s => s > 16)}");
        Console.WriteLine($"time per deck: mean {times.Average():F2} ms, p95 {times[(int)(times.Count * 0.95)]:F2} ms, max {times[^1]:F2} ms");
        // How alike two decks of different seeds are: shared copies of 50, over every pair of the first 100 decks.
        var pairs = new List<int>();
        for (var i = 0; i < Math.Min(100, all.Count); i++)
        for (var j = i + 1; j < Math.Min(100, all.Count); j++)
            pairs.Add(all[i].Sum(e => Math.Min(e.Value, all[j].GetValueOrDefault(e.Key))));
        Console.WriteLine($"two decks of different seeds share {pairs.Average():F1} of 50 cards on average (max {pairs.Max()}); {used.Count} different cards appear over {decks} decks; the most common card is in {100.0 * used.Values.Max() / decks:F0}% of them");
        Console.WriteLine("elements: " + string.Join(", ", elements.OrderBy(e => e.Key).Select(e => $"{e.Key} {e.Value}")));
    }

    public static void Run(Dictionary<string, string> options)
    {
        var difficulty = Enum.Parse<BotDifficulty>(options["completer"], ignoreCase: true);
        var decks = int.Parse(options.GetValueOrDefault("decks", "100"), CultureInfo.InvariantCulture);
        var firstDeck = int.Parse(options.GetValueOrDefault("first-deck", "1"), CultureInfo.InvariantCulture);
        var firstSeed = int.Parse(options.GetValueOrDefault("first-seed", "900001"), CultureInfo.InvariantCulture);
        var threads = int.Parse(options.GetValueOrDefault("threads", "4"), CultureInfo.InvariantCulture);
        var cap = int.Parse(options.GetValueOrDefault("cap", "20000"), CultureInfo.InvariantCulture);
        var format = VCardFormat.ByName(options.GetValueOrDefault("format", VCardFormat.Standard.Name)) ?? throw new ArgumentException("Unknown format.");
        var outPath = options.GetValueOrDefault("out") ?? throw new ArgumentException("--out is required.");
        var versus = options.TryGetValue("vs", out var list) ? list.Split(',') : VCardStarterDecks.Starters.ToArray();

        var catalogue = VCardCatalog.Load();
        var starterLists = VCardOffer.DeckLists();
        // --sample 1: pure chance inside the fitting cards, to learn what the cards are worth (no heuristic, no weights).
        var tuning = TuningOf(options);
        var completer = new VCardDeckCompleter(catalogue, format, tuning, Weights(options));
        var generated = new Dictionary<int, (IReadOnlyList<string> Ids, string Element)>();
        for (var d = firstDeck; d < firstDeck + decks; d++)
        {
            var result = completer.Complete([], d, options.GetValueOrDefault("element"));
            if (result.Outcome != VCardCompletionOutcome.Completed) throw new InvalidOperationException($"deck {d}: {result.Outcome}");
            generated[d] = (result.Deck.SelectMany(e => Enumerable.Repeat(e.Id, e.Count)).ToList(), string.Join("+", result.Elements ?? []));
        }

        var specs = new List<(int Deck, string Starter, int Seat, int Seed)>();
        var n = 0;
        for (var d = firstDeck; d < firstDeck + decks; d++)
        foreach (var starter in versus)
        for (var seat = 0; seat < 2; seat++)
            specs.Add((d, starter, seat, firstSeed + n++));

        var lines = new ConcurrentBag<string>();
        var wall = Stopwatch.StartNew();
        var done = 0;
        Parallel.ForEach(specs, new ParallelOptions { MaxDegreeOfParallelism = threads }, spec =>
        {
            lines.Add(Play(spec));
            if (Interlocked.Increment(ref done) % 500 == 0) Console.WriteLine($"{done}/{specs.Count} games, {wall.Elapsed.TotalSeconds:F0} s");
        });
        File.WriteAllLines(outPath, lines.OrderBy(line => line, StringComparer.Ordinal));
        Console.WriteLine($"COMPLETER DONE {specs.Count} games {difficulty} on {threads} threads in {wall.Elapsed.TotalSeconds:F0} s -> {outPath}");
        Summary(lines);

        string Play((int Deck, string Starter, int Seat, int Seed) spec)
        {
            var decksById = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["seat0"] = spec.Seat == 0 ? generated[spec.Deck].Ids : starterLists[spec.Starter],
                ["seat1"] = spec.Seat == 1 ? generated[spec.Deck].Ids : starterLists[spec.Starter],
            };
            var config = new MatchConfig
            {
                Players = [new PlayerConfig { DisplayName = "A", DeckListId = "seat0" }, new PlayerConfig { DisplayName = "B", DeckListId = "seat1" }],
                Options = new Dictionary<string, string>(StringComparer.Ordinal) { ["format"] = format.Name },
                RulesVersion = VCardRules.Version,
            };
            var engine = new MatchEngine(config, new VCardRules(catalogue, decksById), decksById, seed: (ulong)spec.Seed);
            var seats = engine.State.Players.Select(p => p.Id).ToArray();
            var bots = seats.Select((s, i) => new VCardBot(difficulty, unchecked(spec.Seed * 7919 + i))).ToArray();
            var actions = 0;
            string? error = null;
            try
            {
                while (actions < cap && engine.Outcome is null)
                {
                    if (engine.State.PendingDecisions.Count > 0)
                    {
                        var request = engine.State.PendingDecisions[0];
                        var view = engine.ViewFor(request.Player);
                        var answer = bots[Array.IndexOf(seats, request.Player)].DecideDecision(view, request.Id)
                                     ?? throw new InvalidOperationException($"no answer to '{request.Prompt}'");
                        var answered = engine.SubmitAnswer(answer);
                        if (!answered.Accepted) throw new InvalidOperationException($"answer refused: {answered.Error}");
                        actions++;
                        continue;
                    }
                    var seat = engine.State.PriorityPlayer;
                    var seatView = engine.ViewFor(seat);
                    var chosen = bots[Array.IndexOf(seats, seat)].DecideAction(seatView);
                    chosen ??= seatView.LegalActions.First(offer => offer.Action is PassPriorityAction).Action;
                    var result = engine.Submit(chosen);
                    if (!result.Accepted) throw new InvalidOperationException($"action refused: {result.Error}");
                    actions++;
                }
            }
            catch (Exception exception) { error = exception.GetType().Name + ": " + exception.Message; }

            int? winner = engine.Outcome switch { MatchOutcome.PlayerAWin => 0, MatchOutcome.PlayerBWin => 1, _ => null };
            return JsonSerializer.Serialize(new
            {
                key = $"d{spec.Deck:D5}|{spec.Starter}|seat{spec.Seat}", deck = spec.Deck, starter = spec.Starter, seat = spec.Seat, seed = spec.Seed,
                element = generated[spec.Deck].Element, cards = generated[spec.Deck].Ids.Distinct().ToArray(), won = winner == spec.Seat, lost = winner is { } w && w != spec.Seat, actions, error,
            });
        }
    }

    private static VCardDeckCompletionTuning TuningOf(Dictionary<string, string> options)
    {
        double Num(string key, double fallback) => options.TryGetValue(key, out var v) ? double.Parse(v, CultureInfo.InvariantCulture) : fallback;
        return options.ContainsKey("sample")
            ? new VCardDeckCompletionTuning(Noise: 1, Heuristic: 0, Learned: 0, RandomCopies: true)
            : new VCardDeckCompletionTuning(Num("noise", 6), Num("heuristic", 1), Num("learned", 5));
    }

    private static IReadOnlyDictionary<string, double>? Weights(Dictionary<string, string> options) =>
        options.TryGetValue("weights", out var path)
            ? JsonSerializer.Deserialize<Dictionary<string, double>>(File.ReadAllText(path))
            : null;

    public static void Summary(IEnumerable<string> lines)
    {
        var rows = lines.Select(l => JsonSerializer.Deserialize<JsonElement>(l)).Select(j => (
            Starter: j.GetProperty("starter").GetString()!, Seat: j.GetProperty("seat").GetInt32(), Element: j.GetProperty("element").GetString()!,
            Won: j.GetProperty("won").GetBoolean(), Lost: j.GetProperty("lost").GetBoolean(),
            Error: j.GetProperty("error").ValueKind != JsonValueKind.Null)).ToList();
        void Row(string name, IEnumerable<(string Starter, int Seat, string Element, bool Won, bool Lost, bool Error)> slice)
        {
            var s = slice.ToList();
            var wins = s.Count(r => r.Won);
            var (lo, hi) = Wilson(wins, s.Count);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{name,-24} games {s.Count,5}  wins {wins,5}  losses {s.Count(r => r.Lost),5}  other {s.Count(r => !r.Won && !r.Lost),3}  rate {100.0 * wins / Math.Max(1, s.Count):F1}%  95% {100 * lo:F1}-{100 * hi:F1}%"));
        }
        Row("ALL", rows);
        foreach (var g in rows.GroupBy(r => r.Starter).OrderBy(g => g.Key)) Row("vs " + g.Key, g);
        foreach (var g in rows.GroupBy(r => r.Seat).OrderBy(g => g.Key)) Row("generated seat " + g.Key, g);
        foreach (var g in rows.GroupBy(r => r.Element).OrderBy(g => g.Key)) Row("element " + g.Key, g);
        Console.WriteLine($"errors: {rows.Count(r => r.Error)}");
    }

    public static void SummaryFile(string path) => Summary(File.ReadAllLines(path));

    private static (double Lo, double Hi) Wilson(int wins, int n)
    {
        if (n == 0) return (0, 0);
        const double z = 1.959963984540054;
        var p = (double)wins / n;
        var d = 1 + z * z / n;
        var c = (p + z * z / (2 * n)) / d;
        var h = z * Math.Sqrt(p * (1 - p) / n + z * z / (4.0 * n * n)) / d;
        return (c - h, c + h);
    }
}
