// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using System.Text;
using System.Text.Json;
using TCGEngine.Client.Presentation;
using TCGEngine.Games.VCard;

namespace TCGEngine.Web;

/// <summary>
/// The page's one object: what the worker holds. Pure C#; <c>WebExports</c> only moves JSON strings in and out.
/// A call that cannot be done returns the unchanged state with <c>refused</c>; a call that cannot even be understood throws
/// <see cref="ArgumentException"/>.
/// </summary>
public sealed class WebSession
{
    public const int SaveVersion = 1;
    public const string DefaultVersion = "2.2.0";
    private static readonly Lazy<VCardCatalog> Shared = new(VCardCatalog.Load);

    private readonly VCardCatalog _catalogue = Shared.Value;
    private Texts _t = new("en");
    private Game? _game;

    public string EditionVersion { get; init; } = DefaultVersion;
    public Texts Texts => _t;
    public Game? Game => _game;

    // ------------------------------------------------------------------ boot and info

    public Info Boot(string? locale)
    {
        _t = new Texts(locale ?? "en");
        return Info();
    }

    public Info SetLocale(string locale)
    {
        _t = new Texts(locale);
        if (_game is not null) _game.T = _t;
        return Info();
    }

    public State SetLocaleState(string locale) { SetLocale(locale); return _game?.Current() ?? throw new InvalidOperationException("no match"); }

    public Info Info()
    {
        var lists = VCardOffer.DeckLists();
        var decks = VCardStarterDecks.Starters.Select(id =>
        {
            var cards = lists[id].Select(c => _catalogue.Find(c)).OfType<VCardCard>().ToList();
            var cover = cards.Where(c => c.Kind == VCardCardKind.Vt).OrderByDescending(c => c.PowerLevel ?? 0).First();
            return new DeckInfo
            {
                Id = id, Name = _t.Text(VCardDeckLabels.Key(id)!), Cards = lists[id].Count, Plays = _t.Find(VCardDeckLabels.PlaysKey(id) ?? ""),
                Elements = cards.Select(c => c.Element?.ToLowerInvariant()).OfType<string>().Where(e => e != "neutral").Distinct().ToList(), Cover = CardOf(cover),
            };
        }).ToList();
        return new Info
        {
            Version = EditionVersion, Locale = _t.Locale, Rules = VCardRules.Version.ToString(CultureInfo.InvariantCulture), Decks = decks,
            Formats = new[] { VCardFormat.Quick, VCardFormat.Standard, VCardFormat.Marathon }
                .Select(f => new NamedPoints { Id = f.Name, Name = _t.Text("deck_vcard.format." + f.Name.Replace('-', '_')), Points = f.PointsToWin }).ToList(),
            Levels = [new() { Id = "casual", Name = _t.Text("bot_strength.relaxed") }, new() { Id = "normal", Name = _t.Text("bot_strength.normal") }, new() { Id = "hard", Name = _t.Text("bot_strength.hard") }],
            Lessons = VCardLessons.All.Select(l => new LessonInfo
            {
                Id = l.Id, Minutes = l.Minutes,
                Title = _t.Text(l.Number switch { 1 => "lesson.vcard.title", 2 => "lesson.vcard2.title", _ => "lesson.vcard3.title" }),
                Text = _t.Text(l.Number switch { 1 => "lesson.vcard.summary", 2 => "lesson.vcard2.summary", _ => "lesson.vcard3.summary" }),
            }).ToList(),
        };
    }

    /// <summary>A card by its catalogue id, for a reading panel outside a match (no table, so no tokens).</summary>
    public Card CardInfo(string definition) => _catalogue.Find(definition) is { } printed ? CardOf(printed) : throw new ArgumentException("unknown card", nameof(definition));

    private Card CardOf(VCardCard printed)
    {
        var kind = printed.Kind switch { VCardCardKind.Vt => "vt", VCardCardKind.Mascot => "mascot", VCardCardKind.Support => "support", _ => "world" };
        var element = printed.Element?.ToLowerInvariant();
        var text = printed.Text ?? "";
        var detail = kind == "support" ? null : element is null ? null : _t.Find("deck_vcard.element." + element);
        var name = _t.Find("deck_vcard.kind." + kind) ?? "";
        var explained = VCardCardText.Explain(text, _t.Func);
        return new Card
        {
            Def = printed.Id, Name = printed.Name, Kind = kind, Element = element, Pl = printed.PowerLevel ?? 0, PrintedPl = printed.PowerLevel ?? 0,
            Strength = printed.Strength, Weakness = printed.Weakness, Text = text,
            TextLocal = _t.Locale != "en" && VCardCardText.IsEffect(text) ? VCardCardText.Read(text, _t.Locale) : null,
            Explain = explained.Count > 0 ? string.Join("\n", explained) : null,
            Type = string.IsNullOrEmpty(detail) ? name : name + " · " + detail,
            Rarity = printed.CanonicalPrinting.Rarity, Set = printed.Set, Number = printed.CollectorNumber, Art = VCardArtwork.UrlFor(printed),
        };
    }

    // ------------------------------------------------------------------ playing

    public State Start(StartRequest request)
    {
        _game = new Game(_catalogue, _t, request);
        return _game.Current() with { N = 1 };
    }

    private Game Need() => _game ?? throw new InvalidOperationException("no match is running");

    public State Act(int index) => Need().Act(index);
    public State Answer(string askId, IReadOnlyList<string> options) => Need().Answer(askId, options);
    public State Step() => Need().Step();
    public State Concede() => Need().Concede();

    public State Lesson(string what)
    {
        var game = Need();
        if (what is "retry" or "restart")
        {
            var retry = what == "retry" && game.WantsRetry;
            _game = new Game(_catalogue, _t, game.Request, retry);
            return _game.Current() with { N = 1 };
        }
        return game.Lesson(what);
    }

    // ------------------------------------------------------------------ save and restore

    /// <summary>Seed plus the moves; the header says which rules and cards it was made with.</summary>
    public string Save()
    {
        var game = Need();
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream))
        {
            w.WriteStartObject();
            w.WriteNumber("v", SaveVersion);
            w.WriteString("rules", VCardRules.Version.ToString(CultureInfo.InvariantCulture));
            w.WriteString("data", _catalogue.DataVersion);
            w.WriteString("cards", Fingerprint(game.Request with { FoeDeck = game.FoeDeckId ?? game.Request.FoeDeck }));
            w.WriteString("mode", game.Request.Mode);
            w.WriteString("deck", game.Request.Deck); w.WriteString("foeDeck", game.FoeDeckId ?? game.Request.FoeDeck); w.WriteString("format", game.Request.Format);
            w.WriteString("level", game.Request.Level); w.WriteString("lesson", game.Request.Lesson); w.WriteBoolean("assist", game.Request.Assist);
            w.WriteString("seed", game.Seed.ToString(CultureInfo.InvariantCulture));
            w.WriteBoolean("retry", game.RetryFlag);
            w.WriteStartArray("moves"); foreach (var op in game.Ops) w.WriteStringValue(op); w.WriteEndArray();
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>Replays a saved match. Null (and nothing changed) when the text is not a save, was made with other rules or cards, or does not replay.</summary>
    public State? Restore(string text)
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (root.GetProperty("v").GetInt32() != SaveVersion) return null;
            if (root.GetProperty("rules").GetString() != VCardRules.Version.ToString(CultureInfo.InvariantCulture) || root.GetProperty("data").GetString() != _catalogue.DataVersion) return null;
            string? S(string name) => root.TryGetProperty(name, out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;
            var seed = ulong.Parse(S("seed")!, CultureInfo.InvariantCulture);
            var request = new StartRequest { Mode = S("mode") ?? "match", Deck = S("deck"), FoeDeck = S("foeDeck"), Format = S("format"), Level = S("level"), Lesson = S("lesson"), Assist = root.GetProperty("assist").GetBoolean(), Seed = (double)seed };
            if (Fingerprint(request) != S("cards")) return null;
            var game = new Game(_catalogue, _t, request, root.GetProperty("retry").GetBoolean());
            foreach (var move in root.GetProperty("moves").EnumerateArray())
                if (!game.Replay(move.GetString()!)) return null;
            _game = game;
            return game.Current() with { N = 1 };
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or FormatException or ArgumentException or InvalidOperationException or OverflowException or InvalidCastException)
        {
            return null;
        }
    }

    /// <summary>A hash of the card lists a game uses, so a save made before a deck changed is refused.</summary>
    private static string Fingerprint(StartRequest request)
    {
        var lists = VCardOffer.DeckLists();
        var all = new List<string>();
        if (request.Mode == "lesson" && VCardLessons.ById(request.Lesson) is { } lesson) { all.AddRange(lesson.LearnerDeck); all.AddRange(lesson.SparringDeck); }
        else
        {
            foreach (var id in new[] { request.Deck, request.FoeDeck }) if (id is not null && lists.TryGetValue(id, out var list)) all.AddRange(list);
        }
        ulong hash = 14695981039346656037UL;
        foreach (var c in string.Join("|", all)) hash = (hash ^ c) * 1099511628211UL;
        return hash.ToString("x16", CultureInfo.InvariantCulture);
    }
}
