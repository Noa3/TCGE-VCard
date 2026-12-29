// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

// VCard bot-vs-bot strength measurement.
//
// Plays the two starter decks against each other (4 pairings incl. mirrors) in all three formats, with the
// candidate difficulty on seat 0 and on seat 1, for seeds 1..N, through the ordinary MatchEngine and each
// seat's own PlayerView (the same loop a room runs). Reports wins/losses/unfinished, the candidate's win rate
// with a 95% Wilson interval, breakdowns per format/pairing/seat, average actions per game, and the bots'
// decision times. Optionally writes every game's action log (one line per submitted action or answer), which
// is how Casual/Normal are proven unchanged byte for byte.
//
// Not part of the test suite or the solution: it is run by hand.
//
// Usage:
//   dotnet build -c Release tools/VCardBotStrength
//   tools/VCardBotStrength/bin/Release/net8.0/VCardBotStrength \
//       --candidate Hard --opponent Normal --seeds 100 [--first-seed 10001] [--threads 12] [--cap 20000] \
//       [--log actions.log] [--json games.json]
//   ... --trace "vcard-standard|3|water-rising-tide|fire-ember-court|0"   (one game, every offer/question/choice)
//
// Games per run = seeds x 3 formats x 4 deck pairings x 2 candidate seats = 24 x seeds. Engine seed = the seed; bot seed
// = seed * 7919 + seat, so a run is reproducible and the two seat orientations of a spec share the engine shuffle.
// --log writes every game's submitted actions (as replay JSON) and answers, sorted by game key: two runs of the same
// bots compare byte for byte.
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

var options = ParseArgs(args);
if (options.ContainsKey("balance"))
{
    // --balance <difficulty>: the starter decks' balance, one difficulty on both seats (Balance.cs).
    DeckBalance.Run(options);
    return;
}

if (options.ContainsKey("completer-check"))
{
    CompleterMeasure.Check(options);
    return;
}
if (options.ContainsKey("completer-summary"))
{
    CompleterMeasure.SummaryFile(options["completer-summary"]);
    return;
}
if (options.ContainsKey("completer"))
{
    // --completer <difficulty>: decks built from nothing against the four starter decks (Completer.cs).
    CompleterMeasure.Run(options);
    return;
}

var candidate = Enum.Parse<BotDifficulty>(options.GetValueOrDefault("candidate", "Hard"), ignoreCase: true);
var opponent = Enum.Parse<BotDifficulty>(options.GetValueOrDefault("opponent", "Normal"), ignoreCase: true);
var seeds = int.Parse(options.GetValueOrDefault("seeds", "15"), CultureInfo.InvariantCulture);
var firstSeed = int.Parse(options.GetValueOrDefault("first-seed", "1"), CultureInfo.InvariantCulture);
var threads = int.Parse(options.GetValueOrDefault("threads", "12"), CultureInfo.InvariantCulture);
var cap = int.Parse(options.GetValueOrDefault("cap", "20000"), CultureInfo.InvariantCulture);
var logPath = options.GetValueOrDefault("log");
var jsonPath = options.GetValueOrDefault("json");

var catalogue = VCardCatalog.Load();
var deckLists = VCardOffer.DeckLists();
string[] deckIds = [VCardStarterDecks.WaterId, VCardStarterDecks.FireId];

TextWriter? trace = null;
if (options.TryGetValue("trace", out var traceSpec))
{
    // --trace "<format>|<seed>|<deck0>|<deck1>|<candidateSeat>": play one game and print every offer, question and choice.
    var parts = traceSpec.Split('|');
    trace = Console.Out;
    var single = new GameSpec(int.Parse(parts[1], CultureInfo.InvariantCulture), VCardFormat.ByName(parts[0])!, parts[2], parts[3],
        int.Parse(parts[4], CultureInfo.InvariantCulture));
    var traced = Play(single);
    Console.WriteLine($"outcome {traced.Outcome} after {traced.Actions} actions");
    return;
}

var specs = new List<GameSpec>();
for (var seed = firstSeed; seed < firstSeed + seeds; seed++)
foreach (var format in VCardFormat.All)
foreach (var deck0 in deckIds)
foreach (var deck1 in deckIds)
for (var candidateSeat = 0; candidateSeat < 2; candidateSeat++)
    specs.Add(new GameSpec(seed, format, deck0, deck1, candidateSeat));

var results = new ConcurrentBag<GameResult>();
var wall = Stopwatch.StartNew();
Parallel.ForEach(specs, new ParallelOptions { MaxDegreeOfParallelism = threads }, spec => results.Add(Play(spec)));
wall.Stop();

var all = results.OrderBy(r => r.Spec.Key, StringComparer.Ordinal).ToList();
var report = Report(all);
Console.WriteLine(report);
Console.WriteLine($"wall: {wall.Elapsed.TotalSeconds:F1} s for {all.Count} games on {threads} threads");

if (logPath is not null)
{
    var log = new StringBuilder();
    foreach (var result in all)
    {
        log.Append("# ").AppendLine(result.Spec.Key);
        foreach (var line in result.Log)
            log.AppendLine(line);
        log.Append("= ").AppendLine(result.Outcome?.ToString() ?? "unfinished");
    }

    File.WriteAllText(logPath, log.ToString());
}

if (jsonPath is not null)
{
    File.WriteAllText(jsonPath, JsonSerializer.Serialize(all.Select(r => new
    {
        r.Spec.Key, r.Spec.Seed, Format = r.Spec.Format.Name, r.Spec.Deck0, r.Spec.Deck1, r.Spec.CandidateSeat,
        Winner = r.Winner, r.Actions,
    }), new JsonSerializerOptions { WriteIndented = true }));
}

return;

GameResult Play(GameSpec spec)
{
    var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
    {
        ["seat0"] = deckLists[spec.Deck0],
        ["seat1"] = deckLists[spec.Deck1],
    };
    var config = new MatchConfig
    {
        Players =
        [
            new PlayerConfig { DisplayName = "A", DeckListId = "seat0" },
            new PlayerConfig { DisplayName = "B", DeckListId = "seat1" },
        ],
        Options = new Dictionary<string, string>(StringComparer.Ordinal) { ["format"] = spec.Format.Name },
        RulesVersion = VCardRules.Version,
    };
    var engine = new MatchEngine(config, new VCardRules(catalogue, decks), decks, seed: (ulong)spec.Seed);
    var seats = engine.State.Players.Select(p => p.Id).ToArray();
    var bots = new Dictionary<PlayerId, VCardBot>();
    var difficultyOf = new Dictionary<PlayerId, BotDifficulty>();
    for (var i = 0; i < seats.Length; i++)
    {
        var difficulty = i == spec.CandidateSeat ? candidate : opponent;
        difficultyOf[seats[i]] = difficulty;
        bots[seats[i]] = new VCardBot(difficulty, unchecked(spec.Seed * 7919 + i));
    }

    var converter = new JsonSerializerOptions { Converters = { new GameActionConverter() } };
    var log = new List<string>();
    var times = new List<(BotDifficulty Difficulty, double Ms)>();
    var actions = 0;
    var empties = new int[seats.Length];
    var libraries = seats.Select(s => engine.State.Zone(ZoneId.Of(ZoneKind.Library, s)).Count).ToArray();
    void CountEmpties()
    {
        for (var i = 0; i < seats.Length; i++)
        {
            var now = engine.State.Zone(ZoneId.Of(ZoneKind.Library, seats[i])).Count;
            if (now > libraries[i]) empties[i]++;
            libraries[i] = now;
        }
    }

    while (actions < cap && engine.Outcome is null)
    {
        CountEmpties();
        if (engine.State.PendingDecisions.Count > 0)
        {
            var request = engine.State.PendingDecisions[0];
            var view = engine.ViewFor(request.Player);
            var t0 = Stopwatch.GetTimestamp();
            var answer = bots[request.Player].DecideDecision(view, request.Id)
                         ?? throw new InvalidOperationException($"{spec.Key}: no answer to '{request.Prompt}'.");
            times.Add((difficultyOf[request.Player], Stopwatch.GetElapsedTime(t0).TotalMilliseconds));
            var answered = engine.SubmitAnswer(answer);
            if (!answered.Accepted)
                throw new InvalidOperationException($"{spec.Key}: answer refused: {answered.Error}");
            if (trace is not null)
            {
                var question = view.PendingDecisions.First(d => d.Id == request.Id);
                trace.WriteLine($"  Q seat{request.Player.Value} ({difficultyOf[request.Player]}) '{question.Prompt}' {question.Kind} [{question.MinSelections}..{question.MaxSelections}]");
                foreach (var option in question.Options)
                    trace.WriteLine($"     {(answer.SelectedOptionIds.Contains(option.Id) ? "*" : " ")} {option.Id}: {option.Label} {(option.Card is { } c ? CardText(view, c) : "")}{(option.Enabled ? "" : " (disabled)")}");
            }
            log.Add($"A{request.Player.Value} {request.Id} [{string.Join(",", answer.SelectedOptionIds)}]");
            actions++;
            continue;
        }

        var seat = engine.State.PriorityPlayer;
        var seatView = engine.ViewFor(seat);
        var t1 = Stopwatch.GetTimestamp();
        var chosen = bots[seat].DecideAction(seatView);
        times.Add((difficultyOf[seat], Stopwatch.GetElapsedTime(t1).TotalMilliseconds));
        if (chosen is not null && chosen is not ApplyDecisionAction
            && !seatView.LegalActions.Any(offer => ReferenceEquals(offer.Action, chosen)))
            throw new InvalidOperationException($"{spec.Key}: the bot chose an action that was not offered.");
        chosen ??= seatView.LegalActions.First(offer => offer.Action is PassPriorityAction).Action;
        var result = engine.Submit(chosen);
        if (!result.Accepted)
            throw new InvalidOperationException($"{spec.Key}: action refused: {result.Error}");
        if (trace is not null && chosen is not PassPriorityAction)
        {
            trace.WriteLine($"T{seatView.TurnNumber} {seatView.Phase} seat{seat.Value} ({difficultyOf[seat]}) offers={seatView.LegalActions.Count(o => o.Action.Player == seat)} -> {Describe(seatView, chosen)}");
            foreach (var offer in seatView.LegalActions.Where(o => o.Action.Player == seat && o.Action is not PassPriorityAction and not ConcedeAction))
                trace.WriteLine($"      offer {Describe(seatView, offer.Action)}");
        }

        if (trace is not null && engine.Rules is VCardRules rules && seatView.Phase != engine.State.Phase)
        {
            var scores = string.Join(" / ", seats.Select(s => engine.Rules.ScoreSystem.ScoreOf(engine.State, s)));
            var levels = string.Join(" / ", seats.Select(s => rules.PowerLevelOf(engine.State, s).Total));
            trace.WriteLine($"   [phase {seatView.Phase}->{engine.State.Phase} turn {engine.State.TurnNumber}] score {scores} activePL {levels}");
        }
        log.Add($"P{seat.Value} {JsonSerializer.Serialize(chosen, converter)}");
        actions++;
    }

    int? winner = engine.Outcome switch
    {
        MatchOutcome.PlayerAWin => 0,
        MatchOutcome.PlayerBWin => 1,
        _ => null,
    };
    return new GameResult(spec, engine.Outcome, winner, actions, log, times) { Empties = empties };
}

string Report(IReadOnlyList<GameResult> games)
{
    var sb = new StringBuilder();
    sb.AppendLine($"## {candidate} (candidate) vs {opponent}: {games.Count} games, seeds {firstSeed}..{firstSeed + seeds - 1}");
    sb.AppendLine();
    sb.AppendLine("| Slice | Games | Cand. wins | Cand. losses | Draw/unfinished | Win rate | 95% Wilson | Avg actions |");
    sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |");
    void Row(string name, IEnumerable<GameResult> slice)
    {
        var list = slice.ToList();
        var wins = list.Count(g => g.Winner == g.Spec.CandidateSeat);
        var losses = list.Count(g => g.Winner is { } w && w != g.Spec.CandidateSeat);
        var other = list.Count - wins - losses;
        var (lo, hi) = Wilson(wins, list.Count);
        sb.AppendLine(CultureInfo.InvariantCulture, $"| {name} | {list.Count} | {wins} | {losses} | {other} | {100.0 * wins / Math.Max(1, list.Count):F1}% | {100 * lo:F1}–{100 * hi:F1}% | {list.Select(g => g.Actions).DefaultIfEmpty(0).Average():F0} |");
    }

    Row("**overall**", games);
    foreach (var format in VCardFormat.All)
        Row(format.Name, games.Where(g => g.Spec.Format == format));
    foreach (var d0 in deckIds)
    foreach (var d1 in deckIds)
    {
        Row($"cand {Short(d0)} vs opp {Short(d1)}", games.Where(g => g.CandidateDeck == d0 && g.OpponentDeck == d1));
    }

    Row("candidate seat 0", games.Where(g => g.Spec.CandidateSeat == 0));
    Row("candidate seat 1", games.Where(g => g.Spec.CandidateSeat == 1));
    foreach (var format in VCardFormat.All)
    foreach (var seat in new[] { 0, 1 })
        Row($"{format.Name}, cand seat {seat}", games.Where(g => g.Spec.Format == format && g.Spec.CandidateSeat == seat));

    sb.AppendLine();
    var cand = games.Select(g => g.Empties.Length == 2 ? g.Empties[g.Spec.CandidateSeat] : 0).DefaultIfEmpty(0).Average();
    var opp = games.Select(g => g.Empties.Length == 2 ? g.Empties[1 - g.Spec.CandidateSeat] : 0).DefaultIfEmpty(0).Average();
    var fewer = games.Where(g => g.Empties.Length == 2 && g.Empties[0] != g.Empties[1]).ToList();
    var fewerWins = fewer.Count(g => g.Winner is { } w && g.Empties[w] < g.Empties[1 - w]);
    sb.AppendLine(CultureInfo.InvariantCulture, $"Empty-deck reshuffles per game: candidate {cand:F2}, opponent {opp:F2}; in {fewer.Count} games with unequal counts the seat with fewer won {fewerWins}.");
    sb.AppendLine();
    sb.AppendLine("| Bot | Decisions | Avg ms | p95 ms | Max ms |");
    sb.AppendLine("| --- | ---: | ---: | ---: | ---: |");
    foreach (var difficulty in new[] { candidate, opponent }.Distinct())
    {
        var t = games.SelectMany(g => g.Times).Where(x => x.Difficulty == difficulty).Select(x => x.Ms).OrderBy(x => x).ToArray();
        if (t.Length == 0) continue;
        sb.AppendLine(CultureInfo.InvariantCulture, $"| {difficulty} | {t.Length} | {t.Average():F4} | {t[(int)Math.Min(t.Length - 1, Math.Ceiling(.95 * t.Length) - 1)]:F4} | {t[^1]:F3} |");
    }

    return sb.ToString();
}

static string CardText(PlayerView view, CardInstanceId id)
{
    var card = view.AllKnownCards.FirstOrDefault(c => c.Id == id);
    var zone = view.Zones.FirstOrDefault(z => z.Cards.Any(c => c.Id == id))?.Zone;
    return card is null ? $"#{id.Value}(hidden)" : $"#{id.Value} {card.Name} [{string.Join(",", card.Types)}] PL{card.Power} @{zone?.Kind}{zone?.Slot}/{zone?.Owner?.Value}";
}

static string Describe(PlayerView view, GameAction action) => action switch
{
    PlayCardAction play => $"play {CardText(view, play.Card)} targets[{string.Join(",", play.Targets.Select(t => CardText(view, t)))}] modes[{string.Join(",", play.ChosenModes)}]",
    ActivateAbilityAction ability => $"ability {ability.AbilityId} of {CardText(view, ability.Card)}",
    TakeSpecialAction special => $"special {special.PermissionId}",
    _ => action.GetType().Name,
};

static string Short(string deck) => deck == VCardStarterDecks.WaterId ? "Water" : "Fire";

static (double Lo, double Hi) Wilson(int wins, int n)
{
    if (n == 0) return (0, 0);
    const double z = 1.959963984540054;
    var p = (double)wins / n;
    var denominator = 1 + z * z / n;
    var centre = (p + z * z / (2 * n)) / denominator;
    var half = z * Math.Sqrt(p * (1 - p) / n + z * z / (4.0 * n * n)) / denominator;
    return (centre - half, centre + half);
}

static Dictionary<string, string> ParseArgs(string[] args)
{
    var map = new Dictionary<string, string>(StringComparer.Ordinal);
    for (var i = 0; i + 1 < args.Length; i += 2)
        map[args[i].TrimStart('-')] = args[i + 1];
    return map;
}

internal sealed record GameSpec(int Seed, VCardFormat Format, string Deck0, string Deck1, int CandidateSeat)
{
    public string Key => $"{Format.Name}|s{Seed:D5}|{Deck0}|{Deck1}|cand{CandidateSeat}";
}

internal sealed record GameResult(GameSpec Spec, MatchOutcome? Outcome, int? Winner, int Actions, List<string> Log,
    List<(BotDifficulty Difficulty, double Ms)> Times)
{
    public int[] Empties { get; init; } = [];
    public string CandidateDeck => Spec.CandidateSeat == 0 ? Spec.Deck0 : Spec.Deck1;
    public string OpponentDeck => Spec.CandidateSeat == 0 ? Spec.Deck1 : Spec.Deck0;
}
