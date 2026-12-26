// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

// Deck balance: one difficulty on both seats, every ordered pairing of two different starter decks, Standard format.
//
//   VCardBotStrength --balance Normal --seeds 1000 [--first-seed 50001] [--threads 6] [--cap 20000] [--decks a,b,c]
//       [--format vcard-standard] --out games.jsonl
//
// Games = seeds x (decks x (decks - 1)) ordered pairings; engine seed = the seed, bot seed = seed * 7919 + seat, so both
// seat orders of a pairing share the engine shuffle of that seed. Every action a bot submits comes from the offers of its
// own seat's PlayerView (the same loop a room runs); a refused action, a missing answer and an exception are recorded
// per game instead of ending the run, and a game that reaches the action cap is recorded as unfinished. One JSON line per
// game: winner, turns, actions, which seats evolved to Power Level 9 and 10, whether a World was in play, which seats ran
// out of deck, and the turns in which an evolution or a World was offered and taken - the "could have" of the report.
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

internal static class DeckBalance
{
    public static void Run(Dictionary<string, string> options)
    {
        var difficulty = Enum.Parse<BotDifficulty>(options["balance"], ignoreCase: true);
        var seeds = int.Parse(options.GetValueOrDefault("seeds", "10"), CultureInfo.InvariantCulture);
        var firstSeed = int.Parse(options.GetValueOrDefault("first-seed", "1"), CultureInfo.InvariantCulture);
        var threads = int.Parse(options.GetValueOrDefault("threads", "6"), CultureInfo.InvariantCulture);
        var cap = int.Parse(options.GetValueOrDefault("cap", "20000"), CultureInfo.InvariantCulture);
        var format = VCardFormat.ByName(options.GetValueOrDefault("format", VCardFormat.Standard.Name))
                     ?? throw new ArgumentException("Unknown format.");
        var outPath = options.GetValueOrDefault("out") ?? throw new ArgumentException("--out is required.");
        var deckIds = options.TryGetValue("decks", out var list) ? list.Split(',') : VCardStarterDecks.Starters.ToArray();

        var catalogue = VCardCatalog.Load();
        var deckLists = VCardOffer.DeckLists();
        var specs = new List<(int Seed, string Deck0, string Deck1)>();
        for (var seed = firstSeed; seed < firstSeed + seeds; seed++)
        foreach (var deck0 in deckIds)
        foreach (var deck1 in deckIds)
            if (deck0 != deck1) specs.Add((seed, deck0, deck1));

        var lines = new ConcurrentBag<string>();
        var wall = Stopwatch.StartNew();
        var done = 0;
        Parallel.ForEach(specs, new ParallelOptions { MaxDegreeOfParallelism = threads }, spec =>
        {
            lines.Add(Play(spec.Seed, spec.Deck0, spec.Deck1));
            if (Interlocked.Increment(ref done) % 500 == 0)
                Console.WriteLine($"{done}/{specs.Count} games, {wall.Elapsed.TotalSeconds:F0} s");
        });
        File.WriteAllLines(outPath, lines.OrderBy(line => line, StringComparer.Ordinal));
        Console.WriteLine($"BALANCE DONE {specs.Count} games {difficulty} on {threads} threads in {wall.Elapsed.TotalSeconds:F0} s -> {outPath}");

        string Play(int seed, string deck0, string deck1)
        {
            var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["seat0"] = deckLists[deck0],
                ["seat1"] = deckLists[deck1],
            };
            var config = new MatchConfig
            {
                Players =
                [
                    new PlayerConfig { DisplayName = "A", DeckListId = "seat0" },
                    new PlayerConfig { DisplayName = "B", DeckListId = "seat1" },
                ],
                Options = new Dictionary<string, string>(StringComparer.Ordinal) { ["format"] = format.Name },
                RulesVersion = VCardRules.Version,
            };
            var engine = new MatchEngine(config, new VCardRules(catalogue, decks), decks, seed: (ulong)seed);
            var seats = engine.State.Players.Select(p => p.Id).ToArray();
            var bots = seats.Select((s, i) => new VCardBot(difficulty, unchecked(seed * 7919 + i))).ToArray();
            int Index(PlayerId p) => Array.IndexOf(seats, p);

            var actions = 0;
            string? error = null;
            var pl9 = new bool[2];
            var pl10 = new bool[2];
            var world = false;
            var empties = new int[2];
            var libraries = seats.Select(s => engine.State.Zone(ZoneId.Of(ZoneKind.Library, s)).Count).ToArray();
            var evoOffered = new HashSet<(int, int)>[] { [], [] };
            var evoTaken = new HashSet<(int, int)>[] { [], [] };
            var worldOffered = new HashSet<(int, int)>[] { [], [] };
            var worldTaken = new HashSet<(int, int)>[] { [], [] };
            var sw = Stopwatch.StartNew();

            VCardCard Def(CardInstanceId id) => catalogue.Require(engine.State.Cards.GetDefinition(id).Id);
            bool IsEvolution(GameAction a) => a is PlayCardAction play && Def(play.Card) is { Kind: VCardCardKind.Vt, PowerLevel: > 8 };
            bool IsWorld(GameAction a) => a is PlayCardAction play && Def(play.Card).Kind == VCardCardKind.World;

            void Observe()
            {
                foreach (var zone in engine.State.Zones)
                {
                    if (zone.Id.Kind == ZoneKind.WorldZone && zone.Count > 0) world = true;
                    if (zone.Id.Kind is not (ZoneKind.ActiveSpot or ZoneKind.Backstage) || zone.Id.Owner is not { } owner) continue;
                    foreach (var id in zone.Order)
                    {
                        var card = Def(id);
                        if (card.Kind != VCardCardKind.Vt) continue;
                        if (card.PowerLevel >= 9) pl9[Index(owner)] = true;
                        if (card.PowerLevel >= 10) pl10[Index(owner)] = true;
                    }
                }

                for (var i = 0; i < 2; i++)
                {
                    var now = engine.State.Zone(ZoneId.Of(ZoneKind.Library, seats[i])).Count;
                    if (now > libraries[i]) empties[i]++;
                    libraries[i] = now;
                }
            }

            try
            {
                while (actions < cap && engine.Outcome is null)
                {
                    Observe();
                    if (engine.State.PendingDecisions.Count > 0)
                    {
                        var request = engine.State.PendingDecisions[0];
                        var view = engine.ViewFor(request.Player);
                        var answer = bots[Index(request.Player)].DecideDecision(view, request.Id)
                                     ?? throw new InvalidOperationException($"no answer to '{request.Prompt}'");
                        var answered = engine.SubmitAnswer(answer);
                        if (!answered.Accepted) throw new InvalidOperationException($"answer refused: {answered.Error}");
                        actions++;
                        continue;
                    }

                    var seat = engine.State.PriorityPlayer;
                    var i = Index(seat);
                    var seatView = engine.ViewFor(seat);
                    var turn = engine.State.TurnNumber;
                    var own = seatView.LegalActions.Where(o => o.Action.Player == seat).Select(o => o.Action).ToList();
                    if (own.Any(IsEvolution)) evoOffered[i].Add((turn, i));
                    if (own.Any(IsWorld)) worldOffered[i].Add((turn, i));
                    var chosen = bots[i].DecideAction(seatView);
                    if (chosen is not null && chosen is not ApplyDecisionAction
                        && !seatView.LegalActions.Any(offer => ReferenceEquals(offer.Action, chosen)))
                        throw new InvalidOperationException("the bot chose an action that was not offered");
                    chosen ??= seatView.LegalActions.First(offer => offer.Action is PassPriorityAction).Action;
                    if (IsEvolution(chosen)) evoTaken[i].Add((turn, i));
                    if (IsWorld(chosen)) worldTaken[i].Add((turn, i));
                    var result = engine.Submit(chosen);
                    if (!result.Accepted) throw new InvalidOperationException($"action refused: {result.Error}");
                    actions++;
                }

                Observe();
            }
            catch (Exception exception)
            {
                error = exception.GetType().Name + ": " + exception.Message;
            }

            int? winner = engine.Outcome switch
            {
                MatchOutcome.PlayerAWin => 0,
                MatchOutcome.PlayerBWin => 1,
                _ => null,
            };
            return JsonSerializer.Serialize(new
            {
                key = $"{deck0}|{deck1}|s{seed:D6}",
                seed, deck0, deck1, winner, outcome = engine.Outcome?.ToString(), turns = engine.State.TurnNumber, actions,
                unfinished = error is null && engine.Outcome is null, error,
                pl9, pl10, world, empties,
                evoOfferedTurns = evoOffered.Select(s => s.Count), evoTakenTurns = evoTaken.Select(s => s.Count),
                evoMissedTurns = evoOffered.Select((s, k) => s.Count(t => !evoTaken[k].Contains(t))),
                worldOfferedTurns = worldOffered.Select(s => s.Count), worldTakenTurns = worldTaken.Select(s => s.Count),
                ms = sw.ElapsedMilliseconds,
            });
        }
    }
}
