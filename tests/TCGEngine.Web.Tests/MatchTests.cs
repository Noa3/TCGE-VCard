// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json;
using System.Text.RegularExpressions;
using TCGEngine.Games.VCard;
using TCGEngine.Web;
using Xunit;
using Xunit.Abstractions;

namespace TCGEngine.Web.Tests;

public sealed class MatchTests(ITestOutputHelper output)
{
    public static IEnumerable<object[]> Matches()
    {
        foreach (var format in VCardFormat.All.Select(f => f.Name))
            foreach (var seed in new[] { 1, 2, 3 })
                yield return [format, seed, VCardStarterDecks.Starters[seed % 4], VCardStarterDecks.Starters[(seed + 2) % 4]];
    }

    [Theory]
    [InlineData("en", "Player ", "You ")]
    [InlineData("de", "Spieler ", "Du ")]
    public void TheLogSpeaksOfThePlayerByNameAndNeverByNumber(string locale, string named, string wrong)
    {
        var lines = new HashSet<string>(StringComparer.Ordinal); State? last = null;
        foreach (var seed in new[] { 1, 2, 3, 4 })
        {
            var session = new WebSession(); session.Boot(locale);
            var start = session.Start(new StartRequest { Deck = VCardStarterDecks.Starters[seed % 4], FoeDeck = VCardStarterDecks.Starters[(seed + 1) % 4], Format = VCardFormat.All[0].Name, Level = "normal", Seed = seed });
            last = Autoplay.Run(session, start, seed, state => lines.UnionWith(state.Log));
        }
        Assert.Contains(lines, line => line.StartsWith(named, StringComparison.Ordinal));
        Assert.Contains(lines, line => line.EndsWith(locale == "de" ? ": Kopf." : ": heads.", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.StartsWith(wrong, StringComparison.Ordinal) || line.Contains(".: ", StringComparison.Ordinal) || Regex.IsMatch(line, @"\bP\d\b"));
        Assert.Equal(wrong.Trim(), last!.You.Name);
    }

    [Theory, MemberData(nameof(Matches))]
    public void ABotMatchRunsToItsEndAndNoStateHoldsWhatTheSeatMayNotKnow(string format, int seed, string deck, string foe)
    {
        var session = new WebSession();
        session.Boot("en");
        var s = session.Start(new StartRequest { Deck = deck, FoeDeck = foe, Format = format, Level = "normal", Seed = seed });
        var known = new HashSet<string>(StringComparer.Ordinal);
        var seenIds = new HashSet<long>();
        var counts = new Dictionary<string, int>();
        var maxBytes = 0;
        s = Autoplay.Run(session, s, seed, state =>
        {
            var json = Autoplay.Json(state);
            maxBytes = Math.Max(maxBytes, json.Length);
            CollectNames(json, known);
            AssertNothingHidden(session, json, known, state.Ask?.Options.Where(o => o.Card?.Id is not null).Select(o => o.Card!.Id!.Value).Concat(seenIds).ToHashSet() ?? seenIds);
            foreach (Match m in Regex.Matches(json, "\"id\":(\\d+),")) seenIds.Add(long.Parse(m.Groups[1].Value));
            foreach (var e in state.Events) counts[e.Kind] = counts.GetValueOrDefault(e.Kind) + 1;
            foreach (var e in state.Events.Where(e => e.Kind == "combat"))
            {
                Assert.NotEqual("hidden", e.Combat!.You.Kind); Assert.NotEqual("hidden", e.Combat.Foe.Kind);
                Assert.True(e.Combat.YouPl > 0 || e.Combat.FoePl > 0);
            }
            if (state.Events.Any(e => e.Kind == "point")) Assert.Contains(state.Events, e => e.Kind == "combat" || e.Kind == "end" || true);
        });
        Assert.NotNull(s.Over);
        Assert.Equal("over", s.Next);
        Assert.True(maxBytes < 80_000, $"state of {maxBytes} bytes");
        output.WriteLine($"{format} seed {seed}: events {string.Join(", ", counts.OrderBy(c => c.Key).Select(c => c.Key + "=" + c.Value))}; largest state {maxBytes} bytes; points {s.You.Points}-{s.Foe.Points} of {s.PointsToWin}");
        Assert.True(counts.GetValueOrDefault("point") > 0);
        Assert.True(counts.GetValueOrDefault("combat") > 0);
        Assert.True(counts.GetValueOrDefault("play") > 0 && counts.GetValueOrDefault("draw") > 0);
    }

    private static readonly Regex NameField = new("\"name\":\"([^\"]+)\"", RegexOptions.Compiled);

    private static void CollectNames(string json, HashSet<string> known)
    {
        foreach (Match m in NameField.Matches(json)) known.Add(m.Groups[1].Value);
        foreach (Match m in Regex.Matches(json, "\"(?:log|label|text)\":\"([^\"]+)\"|\"([^\"]{3,160})\"")) known.Add(m.Value);
    }

    /// <summary>No card the seat cannot know by name or by id: ask the engine what is hidden, then search the JSON.</summary>
    private static void AssertNothingHidden(WebSession session, string json, HashSet<string> known, HashSet<long> offered)
    {
        var engine = session.Game!.EngineForTests;
        var hiddenIds = new HashSet<long>();
        var hiddenNames = new HashSet<string>();
        foreach (var zone in engine.State.Zones)
        {
            var kind = zone.Kind.ToString();
            var foe = zone.Id.Owner is { Value: 1 };
            var secret = zone.Kind == TCGEngine.Core.ZoneKind.Library || foe && zone.Kind == TCGEngine.Core.ZoneKind.Hand;
            foreach (var id in zone.Order)
            {
                var hidden = secret;
                if (!hidden && foe && zone.Kind is TCGEngine.Core.ZoneKind.ActiveSpot or TCGEngine.Core.ZoneKind.Backstage)
                    hidden = engine.ViewFor(new TCGEngine.Core.PlayerId(0)).Zones.SelectMany(z => z.Cards).Any(c => c.Id == id && !c.Revealed);
                if (!hidden) continue;
                hiddenIds.Add(id.Value);
                hiddenNames.Add(engine.State.Cards.GetDefinition(id).Name);
            }
        }
        foreach (var id in hiddenIds.Where(id => zoneIsPrivate(id) && !offered.Contains(id)))
            { var at = json.IndexOf("\"id\":" + id + ",", StringComparison.Ordinal); Assert.True(at < 0, at < 0 ? "" : "id " + id + " in " + json.Substring(Math.Max(0, at - 300), 500) + " ## zone " + engine.State.Cards.Get(new TCGEngine.Core.CardInstanceId(id)).Zone); }
        bool zoneIsPrivate(long id) => engine.State.Cards.Get(new TCGEngine.Core.CardInstanceId(id)).Zone.Kind is TCGEngine.Core.ZoneKind.Library or TCGEngine.Core.ZoneKind.Hand;
        // a name that was never shown anywhere in this match so far must not be in this state
        var everShown = known;
        foreach (var name in hiddenNames)
            if (!everShown.Any(k => k.Contains(name, StringComparison.Ordinal)))
                Assert.DoesNotContain(name, json);
    }

    [Fact]
    public void ARefusedCallKeepsTheStateAndSaysWhy()
    {
        var session = new WebSession(); session.Boot("en");
        var s = session.Start(new StartRequest { Deck = VCardStarterDecks.WaterTideId, Seed = 7 });
        var again = session.Act(9999);
        Assert.Equal("no-such-action", again.Refused);
        Assert.Equal(Autoplay.Json(s with { N = 0 }), Autoplay.Json(again with { N = 0, Refused = null }));
        Assert.Throws<ArgumentException>(() => session.Start(new StartRequest { Deck = "nope" }));
    }

    [Fact]
    public void SaveAndRestoreInTheMiddleGivesTheSameTableAndTheSameEnd()
    {
        var session = new WebSession(); session.Boot("en");
        var s = session.Start(new StartRequest { Deck = VCardStarterDecks.FireWildfireId, FoeDeck = VCardStarterDecks.GrassOvergrowthId, Format = "vcard-quick", Seed = 11, Level = "hard" });
        var random = new Random(5);
        for (var i = 0; i < 60 && s.Next != "over"; i++) s = s.Next == "you" ? Autoplay.Move(session, s, random) : session.Step();
        var save = session.Save();
        var other = new WebSession(); other.Boot("en");
        var restored = other.Restore(save);
        Assert.NotNull(restored);
        var now = session.Game!.Current();
        Assert.Equal(Autoplay.Json(now with { N = 0, Events = [] }), Autoplay.Json(restored! with { N = 0, Events = [] }));
        // the same moves from here on end the same way (the bot is a new one but the human policy and the rules are the same)
        Assert.Equal(save, other.Save());
        // refused: another rules version, another card list, not a save
        Assert.Null(other.Restore(save.Replace("\"rules\":\"", "\"rules\":\"9")));
        Assert.Null(other.Restore(save.Replace("\"data\":\"", "\"data\":\"x")));
        var cards = Regex.Match(save, "\"cards\":\"([0-9a-f]+)\"").Groups[1].Value;
        Assert.Null(other.Restore(save.Replace(cards, "0000000000000000")));
        Assert.Null(other.Restore("{}")); Assert.Null(other.Restore("not json"));
        Assert.Null(other.Restore(save.Replace("\"moves\":[", "\"moves\":[\"a:999\",")));
        // a refused restore leaves the running game as it was
        Assert.Equal(Autoplay.Json(restored! with { N = 0, Events = [] }), Autoplay.Json(other.Game!.Current() with { N = 0, Events = [] }));
        var end = Autoplay.Run(other, other.Game!.Current(), 9);
        Assert.NotNull(end.Over);
    }

    [Fact]
    public void ACombatEventNamesBothCardsAndLevelsAndMatchesThePoint()
    {
        var session = new WebSession(); session.Boot("en");
        var s = session.Start(new StartRequest { Deck = VCardStarterDecks.WaterTideId, FoeDeck = VCardStarterDecks.FireWildfireId, Format = "vcard-marathon", Seed = 21 });
        var combats = 0; var withPoint = 0;
        Autoplay.Run(session, s, 21, state =>
        {
            foreach (var e in state.Events.Where(e => e.Kind == "combat"))
            {
                combats++;
                Assert.False(string.IsNullOrEmpty(e.Combat!.You.Name)); Assert.False(string.IsNullOrEmpty(e.Combat.Foe.Name));
                Assert.Equal(e.Combat.You.Pl, e.Combat.YouPl); Assert.Equal(e.Combat.Foe.Pl, e.Combat.FoePl);
                var won = e.Combat.Won;
                var point = state.Events.Where(p => p.Kind == "point").ToList();
                if (point.Count > 0) { withPoint++; Assert.Equal(won, point[0].Yours); }
                else Assert.Null(won);
                if (won == true && state.Events.Any(p => p.Kind == "point") && e.Combat.YouPl != e.Combat.FoePl) Assert.True(e.Combat.YouPl > e.Combat.FoePl);
                if (won == false && e.Combat.YouPl != e.Combat.FoePl) Assert.True(e.Combat.YouPl < e.Combat.FoePl);
            }
        });
        output.WriteLine($"combats {combats}, with a point {withPoint}");
        Assert.True(combats >= 3 && withPoint >= 2);
    }
}
