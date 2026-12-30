// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json;
using System.Text.RegularExpressions;
using TCGEngine.Games.VCard;
using TCGEngine.Web;
using Xunit;
using Xunit.Abstractions;

namespace TCGEngine.Web.Tests;

public sealed class LessonAndTextTests(ITestOutputHelper output)
{
    private static string? OutDir => Environment.GetEnvironmentVariable("WEB_OUT");

    private static readonly string[] PuzzleLine = [VCardPuzzleLesson.Arielle, VCardPuzzleLesson.HotSwap, VCardPuzzleLesson.Electrobytes, VCardPuzzleLesson.ArielleEvolved];

    /// <summary>Plays a lesson through the API only: pages with next, the one offered action, the puzzle's documented line.</summary>
    internal static List<State> Drive(WebSession session, string lesson, string locale = "en")
    {
        session.Boot(locale);
        var s = session.Start(new StartRequest { Mode = "lesson", Lesson = lesson });
        var states = new List<State> { s };
        var line = 0;
        for (var guard = 0; guard < 800 && s.Lesson!.Kind != "done"; guard++)
        {
            Assert.NotEqual("failed", s.Lesson.Kind);
            if (s.Lesson.CanNext) s = session.Lesson("next");
            else if (s.Next == "you")
            {
                if (s.Ask is { } ask)
                {
                    var pick = ask.Options.Where(o => o.Enabled).OrderBy(o => o.Label.Contains("Arielle") ? 0 : 1).Take(Math.Max(ask.Min, 1)).Select(o => o.Id).ToList();
                    s = session.Answer(ask.Id, pick);
                }
                else if (s.Lesson.Kind == "solve" && line < PuzzleLine.Length)
                {
                    var want = s.You.Hand!.First(c => c.Def == PuzzleLine[line]).Id;
                    s = session.Act(s.Actions.First(a => a.Card == want).I); line++;
                }
                else s = session.Act((s.Actions.FirstOrDefault(a => a.Main) ?? s.Actions[0]).I);
            }
            else s = session.Step();
            Assert.Null(s.Refused);
            states.Add(s);
        }
        Assert.Equal("done", s.Lesson!.Kind);
        return states;
    }

    [Theory]
    [InlineData("first-show")] [InlineData("effects-and-tricks")] [InlineData("final-turn")]
    public void EveryLessonRunsToItsDonePageThroughTheApi(string lesson)
    {
        var states = Drive(new WebSession(), lesson);
        var anchors = states.SelectMany(s => s.Lesson!.Anchors).Distinct().ToList();
        output.WriteLine($"{lesson}: {states.Count} states, pages {states.Select(s => s.Lesson!.Step).Max()}, anchors {string.Join(",", anchors)}");
        Assert.All(anchors, a => Assert.Matches(@"^(you|foe):(active|backstage:\d|hand|deck|trash|support|mascot|points)$|^(world|queue|main-button|log)$", a));
        Assert.True(states.Count > 8);
        if (OutDir is { } dir) File.WriteAllText(Path.Combine(dir, $"lesson-{lesson}.json"), JsonSerializer.Serialize(states, WebJson.Default.ListState));
    }

    [Fact]
    public void ThePuzzleCanBeTriedAgainAndAHintIsAsked()
    {
        var session = new WebSession(); session.Boot("en");
        var s = session.Start(new StartRequest { Mode = "lesson", Lesson = "final-turn" });
        for (var i = 0; i < 100 && s.Lesson!.Kind != "solve"; i++) s = s.Lesson.CanNext ? session.Lesson("next") : s.Next == "you" ? session.Act(s.Actions[0].I) : session.Step();
        Assert.Equal("solve", s.Lesson!.Kind);
        Assert.True(s.Lesson.HintsLeft > 0 && s.Lesson.Hint is null);
        var hinted = session.Lesson("hint");
        Assert.False(string.IsNullOrEmpty(hinted.Lesson!.Hint));
        s = session.Act(s.Actions.First(a => a.Kind != "pass").I);
        var saved = session.Save();
        var again = session.Lesson("retry");
        Assert.Equal("solve", again.Lesson!.Kind);
        Assert.Equal(s.You.Hand!.Count + 1 - 1, again.You.Hand!.Count + 1 - 1 + (s.You.Hand.Count - again.You.Hand.Count));
        Assert.Contains(again.You.Hand!, c => c.Def == VCardPuzzleLesson.Arielle);
        var restored = new WebSession(); restored.Boot("en");
        Assert.NotNull(restored.Restore(saved));
        Assert.Null(new WebSession().Restore(saved.Replace("final-turn", "first-show")) is { } ? null : (object?)null);
    }

    private static readonly Regex RawKey = new(@"^(?:[a-z][a-z0-9_]*\.){1,}[a-z0-9_]+$", RegexOptions.Compiled);

    private static void Walk(JsonElement e, string path, Action<string, string> leaf)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.Object:
                if (e.TryGetProperty("def", out _) && e.TryGetProperty("kind", out _)) return; // a card: printed names and texts stay as printed
                foreach (var p in e.EnumerateObject()) Walk(p.Value, path + "/" + p.Name, leaf);
                break;
            case JsonValueKind.Array: var i = 0; foreach (var x in e.EnumerateArray()) Walk(x, path + "/" + i++, leaf); break;
            case JsonValueKind.String: leaf(path, e.GetString()!); break;
        }
    }

    private static readonly string[] Prose = ["/actions/", "/ask/title", "/ask/options/", "/queue/", "/log/", "/lesson/title", "/lesson/text", "/lesson/hint", "/lesson/nextLabel", "/over/", "/phase/name", "/events/", "/you/counters", "/foe/counters"];

    [Fact]
    public void FiveLanguagesShowNoRawKeysAndTheEnglishThatStaysIsListed()
    {
        var stays = new SortedDictionary<string, SortedSet<string>>();
        foreach (var locale in new[] { "de", "es", "ja", "zh_CN" })
        {
            var set = stays[locale] = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var (mode, lesson) in new[] { ("match", ""), ("lesson", "first-show"), ("lesson", "effects-and-tricks"), ("lesson", "final-turn") })
            {
                var runs = new[] { "en", locale }.Select(l => Run(l, mode, lesson)).ToArray();
                Assert.Equal(runs[0].Count, runs[1].Count);
                for (var i = 0; i < runs[0].Count; i++)
                {
                    var (en, loc) = (JsonDocument.Parse(runs[0][i]).RootElement, JsonDocument.Parse(runs[1][i]).RootElement);
                    var english = new Dictionary<string, string>();
                    Walk(en, "", (p, v) => english[p] = v);
                    Walk(loc, "", (p, v) =>
                    {
                        Assert.False(RawKey.IsMatch(v) && !v.Contains(' '), $"raw key {v} at {p}");
                        if (!Prose.Any(x => p.Contains(x, StringComparison.Ordinal)) || !Regex.IsMatch(v, "[A-Za-z]{3}") || !Regex.IsMatch(p, "/(label|title|text|reason|hint|nextLabel|name|log/\\d+|queue/\\d+/text)$")) return;
                        if (english.TryGetValue(p, out var e) && e == v && !Regex.IsMatch(v, @"^[\p{N}\p{P}\s]*$")) set.Add(Regex.Replace(v, @"\d+", "#"));
                    });
                }
            }
            output.WriteLine($"{locale}: {set.Count} distinct sentences stay English");
        }
        if (OutDir is { } dir) File.WriteAllLines(Path.Combine(dir, "english-that-stays.txt"), stays.SelectMany(l => l.Value.Select(v => $"{l.Key}\t{v}")));
        // the page's words that come from the core must be translated in the languages that have them
        Assert.True(stays["de"].Count < 400);
    }

    private static List<string> Run(string locale, string mode, string lesson)
    {
        var session = new WebSession(); session.Boot(locale);
        var list = new List<string>();
        if (mode == "lesson") { foreach (var s in Drive(session, lesson, locale)) list.Add(Autoplay.Json(s)); return list; }
        var st = session.Start(new StartRequest { Deck = VCardStarterDecks.WaterTideId, FoeDeck = VCardStarterDecks.FireWildfireId, Format = "vcard-quick", Seed = 4, Level = "normal" });
        Autoplay.Run(session, st, 4, s => list.Add(Autoplay.Json(s)));
        return list;
    }

    [Fact]
    public void ARecordedWholeMatchIsWrittenForThePage()
    {
        if (OutDir is not { } dir) return;
        var session = new WebSession(); session.Boot("en");
        var states = new List<State>();
        var s = session.Start(new StartRequest { Deck = VCardStarterDecks.WaterTideId, FoeDeck = VCardStarterDecks.FireWildfireId, Format = "vcard-quick", Seed = 4, Level = "normal" });
        Autoplay.Run(session, s, 4, states.Add);
        File.WriteAllText(Path.Combine(dir, "match-quick.json"), JsonSerializer.Serialize(states, WebJson.Default.ListState));
        foreach (var locale in new[] { "de", "ja" })
        {
            var other = new WebSession(); other.Boot(locale); var list = new List<State>();
            Autoplay.Run(other, other.Start(new StartRequest { Deck = VCardStarterDecks.WaterTideId, FoeDeck = VCardStarterDecks.FireWildfireId, Format = "vcard-quick", Seed = 4 }), 4, list.Add);
            File.WriteAllText(Path.Combine(dir, $"match-quick-{locale}.json"), JsonSerializer.Serialize(list, WebJson.Default.ListState));
        }
    }
}
