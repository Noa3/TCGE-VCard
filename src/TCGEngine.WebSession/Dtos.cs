// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json.Serialization;

namespace TCGEngine.Web;

// The contract between the worker and the page (see the web edition's notes). Names are camelCase on the wire.

public sealed record Info
{
    public string Version { get; init; } = "";
    public string Locale { get; init; } = "en";
    public string Rules { get; init; } = "";
    public List<DeckInfo> Decks { get; init; } = [];
    public List<NamedPoints> Formats { get; init; } = [];
    public List<NamedId> Levels { get; init; } = [];
    public List<LessonInfo> Lessons { get; init; } = [];
}

public sealed record DeckInfo { public string Id { get; init; } = ""; public string Name { get; init; } = ""; public List<string> Elements { get; init; } = []; public int Cards { get; init; } public string? Plays { get; init; } public Card Cover { get; init; } = new(); }
public sealed record NamedPoints { public string Id { get; init; } = ""; public string Name { get; init; } = ""; public int Points { get; init; } }
public sealed record NamedId { public string Id { get; init; } = ""; public string Name { get; init; } = ""; }
public sealed record LessonInfo { public string Id { get; init; } = ""; public string Title { get; init; } = ""; public string Text { get; init; } = ""; public int Minutes { get; init; } }

public sealed record StartRequest
{
    public string Mode { get; init; } = "match";
    public string? Deck { get; init; }
    public string? FoeDeck { get; init; }
    public string? Format { get; init; }
    public string? Level { get; init; }
    public double? Seed { get; init; }
    public string? Lesson { get; init; }
    public bool Assist { get; init; }
}

public sealed record State
{
    public int N { get; init; }
    public string Mode { get; init; } = "match";
    public string Next { get; init; } = "you";
    public int Turn { get; init; }
    public IdName Phase { get; init; } = new();
    public bool YourTurn { get; init; }
    public bool Window { get; init; }
    public int PointsToWin { get; init; }
    public Seat You { get; init; } = new();
    public Seat Foe { get; init; } = new();
    public Card? World { get; init; }
    public List<QueueItem> Queue { get; init; } = [];
    public List<ActionOffer> Actions { get; init; } = [];
    public Ask? Ask { get; init; }
    public List<Event> Events { get; init; } = [];
    public List<string> Log { get; init; } = [];
    public Over? Over { get; init; }
    public LessonState? Lesson { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Refused { get; init; }
}

public sealed record IdName { public string Id { get; init; } = ""; public string Name { get; init; } = ""; }
public sealed record QueueItem { public string Text { get; init; } = ""; public Card? Card { get; init; } public bool Yours { get; init; } }
public sealed record Over { public bool Won { get; init; } public string Title { get; init; } = ""; public string Reason { get; init; } = ""; }

public sealed record Seat
{
    public string Name { get; init; } = "";
    public int Points { get; init; }
    public List<Card>? Hand { get; init; }
    public int HandCount { get; init; }
    public int Deck { get; init; }
    public int DeckCount { get; init; }
    public List<Card> Trash { get; init; } = [];
    public Spot Active { get; init; } = new();
    public List<Spot> Backstage { get; init; } = [];
    public List<Card> Supports { get; init; } = [];
    public List<Card> Mascots { get; init; } = [];
    public List<Counter> Counters { get; init; } = [];
}

public sealed record Spot { public string Id { get; init; } = ""; public Card? Card { get; init; } public List<Counter> Status { get; init; } = []; }
public sealed record Counter { public string Id { get; init; } = ""; public string Name { get; init; } = ""; public int Amount { get; init; } }
public sealed record Token { public string Id { get; init; } = ""; public string Name { get; init; } = ""; public int Amount { get; init; } public bool? Good { get; init; } }

public sealed record Card
{
    public long? Id { get; init; }
    public string? Def { get; init; }
    public string Name { get; init; } = "";
    public string Kind { get; init; } = "hidden";
    public string? Element { get; init; }
    public int Pl { get; init; }
    public int PrintedPl { get; init; }
    public string? Strength { get; init; }
    public string? Weakness { get; init; }
    public string Text { get; init; } = "";
    public string? TextLocal { get; init; }
    public string? Explain { get; init; }
    public string Type { get; init; } = "";
    public List<Token> Tokens { get; init; } = [];
    public bool Locked { get; init; }
    public bool Supported { get; init; } = true;
    public string? Note { get; init; }
    public List<Card> Under { get; init; } = [];
    public List<Card> Attached { get; init; } = [];
    public string? Rarity { get; init; }
    public string? Set { get; init; }
    public string? Number { get; init; }
    public string? Art { get; init; }
}

public sealed record ActionOffer { public int I { get; init; } public string Label { get; init; } = ""; public string Kind { get; init; } = "other"; public long? Card { get; init; } public string? Spot { get; init; } public bool Main { get; init; } }
public sealed record AskOption { public string Id { get; init; } = ""; public string Label { get; init; } = ""; public bool Enabled { get; init; } = true; public Card? Card { get; init; } public string? Spot { get; init; } }
public sealed record Ask { public string Id { get; init; } = ""; public string Title { get; init; } = ""; public string Text { get; init; } = ""; public int Min { get; init; } public int Max { get; init; } public bool Ordered { get; init; } public List<AskOption> Options { get; init; } = []; }

public sealed record Event
{
    public string Kind { get; init; } = "";
    public bool Yours { get; init; }
    public Card? Card { get; init; }
    public string? From { get; init; }
    public string? To { get; init; }
    public int? Amount { get; init; }
    public string? Text { get; init; }
    public Combat? Combat { get; init; }
}
public sealed record Combat { public Card You { get; init; } = new(); public Card Foe { get; init; } = new(); public int YouPl { get; init; } public int FoePl { get; init; } public bool? Won { get; init; } }

public sealed record LessonState
{
    public string Id { get; init; } = "";
    public int Step { get; init; }
    public int Steps { get; init; }
    public string Kind { get; init; } = "read";
    public string Title { get; init; } = "";
    public string Text { get; init; } = "";
    public string? Hint { get; init; }
    public int HintsLeft { get; init; }
    public List<string> Anchors { get; init; } = [];
    public bool CanBack { get; init; }
    public bool CanNext { get; init; }
    public string? NextLesson { get; init; }
    public string? NextLabel { get; init; }
    public bool CanRetry { get; init; }
    public bool Free { get; init; }
}

public sealed record JsError { public string Error { get; init; } = ""; public string Code { get; init; } = "error"; }

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.Never, WriteIndented = false)]
[JsonSerializable(typeof(Info))]
[JsonSerializable(typeof(State))]
[JsonSerializable(typeof(Card))]
[JsonSerializable(typeof(StartRequest))]
[JsonSerializable(typeof(JsError))]
[JsonSerializable(typeof(string[]))]
[JsonSerializable(typeof(List<State>))]
public sealed partial class WebJson : JsonSerializerContext { }
