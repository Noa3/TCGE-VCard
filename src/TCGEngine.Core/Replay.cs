// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace TCGEngine.Core;

/// <summary>
/// One recorded player action plus every decision that answered it. This is the atomic unit of
/// a replay: given the same initial state and seed, replaying the log reproduces the match exactly.
/// </summary>
public sealed class ReplayEntry
{
    public long Index { get; set; }

    public GameAction? Action { get; set; }

    public DecisionAnswer? Answer { get; set; }

    public int TurnNumber { get; set; }

    public long LogicalTime { get; set; }
}

/// <summary>
/// A replayable match: initial state, RNG seed, and the full action/decision log. Replaying it
/// through the same rules version must yield a byte-identical event stream — that invariant is
/// enforced by the test suite.
/// </summary>
public sealed class MatchReplay
{
    public required string GameId { get; set; }

    public required string RulesVersion { get; set; }

    /// <summary>Absent in older recordings and modules without a replay repair boundary.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ReplayRepairRevision { get; init; }

    /// <summary>Rules/card-data version of the card pool, so future data changes cannot break old replays.</summary>
    public required string CardDataVersion { get; set; }

    public required ulong Seed { get; set; }

    public required MatchConfig Config { get; set; }

    /// <summary>
    /// Deck contents per player, as card definition ids in deck order.
    ///
    /// Stored as a list of entries rather than a dictionary: <see cref="PlayerId"/> is a struct
    /// and therefore not a supported JSON dictionary key, which would break every replay
    /// serialization. An explicit list also leaves room for per-player deck metadata later.
    /// </summary>
    public List<ReplayDeckEntry> Decks { get; set; } = new();

    public List<ReplayEntry> Entries { get; set; } = new();
}

/// <summary>One player's deck inside a replay.</summary>
public sealed record ReplayDeckEntry
{
    public required PlayerId Player { get; init; }

    public required List<string> CardIds { get; init; }

    /// <summary>Card-data version this deck was built against, so a future pool change is detectable.</summary>
    public string CardDataVersion { get; init; } = "0";
}

/// <summary>
/// Serializes <see cref="PlayerId"/> dictionary keys as a compact "P0" string instead of an
/// object, and parses it back. Required because System.Text.Json rejects non-primitive struct
/// keys, and player-keyed maps are unavoidable in replays and match persistence.
/// </summary>
public sealed class PlayerIdDictionaryKeyConverter : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) => typeToConvert == typeof(PlayerId);

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        new Converter();

    /// <summary>
    /// Reads and writes a <see cref="PlayerId"/> as its "P0" form wherever it appears as a value.
    /// </summary>
    /// <remarks>
    /// <b>Made public because the dictionary-key half was not enough.</b> A struct with only
    /// get-only properties deserializes through a parameterized constructor that System.Text.Json
    /// will not pick on its own, and every attempt to read one throws
    /// "Operation is not valid due to the current state of the object" - which names neither the
    /// field nor the type. That is what a decision answer carrying its player did until this
    /// converter was registered for values as well as keys.
    /// </remarks>
    public sealed class Converter : JsonConverter<PlayerId>
    {
        public override PlayerId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var text = reader.GetString();
            if (text is null)
                return PlayerId.None;

            if (text.StartsWith('P') && int.TryParse(text.AsSpan(1), out var parsed))
                return new PlayerId(parsed);

            return int.TryParse(text, out var raw) ? new PlayerId(raw) : PlayerId.None;
        }

        public override void Write(Utf8JsonWriter writer, PlayerId value, JsonSerializerOptions options)
        {
            ArgumentNullException.ThrowIfNull(writer);
            writer.WriteStringValue(value.ToString());
        }
    }
}

/// <summary>
/// Polymorphic JSON support for <see cref="GameAction"/>. Actions are an open hierarchy that
/// grows with every game, so a replay must round-trip a concrete action without the serializer
/// needing to know the type in advance. The wire format is an explicit type tag plus the
/// action's own properties — no reflection over the type hierarchy, so the format stays stable
/// when the code is refactored.
/// </summary>
public sealed class GameActionConverter : JsonConverter<GameAction>
{
    /// <summary>Wire tag per action type. Adding an action means adding a case here, on purpose.</summary>
    private static readonly Dictionary<Type, string> Tags = new()
    {
        [typeof(PassPriorityAction)] = "pass",
        [typeof(ConcedeAction)] = "concede",
        [typeof(PlayCardAction)] = "play_card",
        [typeof(ActivateAbilityAction)] = "activate",
        [typeof(TakeSpecialAction)] = "special_action",
        [typeof(DeclareAttackersAction)] = "attack",
        [typeof(DeclareBlockersAction)] = "block",
        [typeof(AssignCombatDamageAction)] = "damage",
        [typeof(AssignCombatDamageBatchAction)] = "damage_batch",
        [typeof(ApplyDecisionAction)] = "apply_decision",

        // <b>Die Sonderbeschwörung.</b>
        //
        // Die Aktion stand hier nicht, obwohl sie seit dem Fusion-Modul in Actions.cs liegt und
        // im Server als SonderbeschoerungAction ankommt. Der Effekt davon ist kein fehlendes
        // Replay-Feature, sondern ein Absturz: der Konverter wirft fuer jede Aktion ohne Tag,
        // und der Server beantwortet die erste Fusion in einem Live-Duell mit
        // "Server error: Action type SonderbeschoerungAction has no replay discriminator" -
        // der Partie, dem Turn und der Karte, die gerade beschworen wurde.
        //
        // Ein offener Schnitt an dieser Stelle ist kein Auslass in einer Liste. Er ist die
        // Antwort auf die Frage, warum die Fusion in vier Live-Laeufen nie zustande kam,
        // nachdem alle vorherigen Erklaerungen - Deckreihenfolge, Treiberfilter, Phasen -
        // sich als Treiberfehler erwiesen hatten.
        [typeof(SonderbeschoerungAction)] = "special_summon",

        // A battle declaration: one attacking card and what it attacks. Tagged like
        // every other action, because an untagged action crashes the replay converter the first
        // time a live match declares a battle - which is the first turn of every match.
        [typeof(DeclarePalAttackAction)] = "pal_attack",

        // The retreat and named-attack actions. Tagged here together with their readers below,
        // because a tag without a reader is the exact defect the special summon documented: the
        // writer learns the action the moment the tag lands, and a replay that cannot read it
        // dies at the first retreat or attack - a move every match of that game makes.
        [typeof(RetreatAction)] = "retreat",
        [typeof(DeclareAttackAction)] = "declare_attack",

        // Set a card face down. Tagged together with its reader below, for the reason the special
        // summon documented: an action the writer learns and the reader does not is a crash in a
        // live match the first time somebody defends - and defending is what a Duelist does every
        // single turn.
        [typeof(SetCardAction)] = "set_card",

        // Activating an ability of a card that is already in play. Tagged with its reader below,
        // for the reason the special summon documented above: the writer learns the action the
        // moment the tag lands, and a replay of a duel in which somebody activated an ability would
        // die at that entry with "has no reader".
        [typeof(AktiviereFahigkeitAction)] = "yugioh_activate_ability",
    };

    private static readonly Dictionary<string, Type> Types = Tags
        .ToDictionary(kv => kv.Value, kv => kv.Key, StringComparer.Ordinal);

    public override GameAction? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var root = document.RootElement;

        if (!root.TryGetProperty("$type", out var tagElement))
            throw new JsonException("Replay entry is missing the required '$type' discriminator.");

        var tag = tagElement.GetString();
        if (tag is null || !Types.TryGetValue(tag, out var concrete))
            throw new JsonException($"Unknown action type '{tag}'.");

        // Bind the concrete action explicitly. The action records use positional constructors,
        // which System.Text.Json cannot bind reflectively, so each type is read by hand. This is
        // deliberate: the wire format then stays stable even if the C# records are refactored.
        return ReadAction(root, concrete);
    }

    private static GameAction? ReadAction(JsonElement root, Type concrete)
    {
        var playerTargets = concrete == typeof(PlayCardAction) || concrete == typeof(ActivateAbilityAction)
            ? PlayerTargetReader.Read(root) : Array.Empty<PlayerId>();
        var player = ReadPlayerId(root);

        if (concrete == typeof(TakeSpecialAction))
            return new TakeSpecialAction { Player = player, PermissionId = ReadString(root, "PermissionId") ?? string.Empty };

        if (concrete == typeof(PassPriorityAction))
            return new PassPriorityAction { Player = player };

        if (concrete == typeof(ConcedeAction))
            return new ConcedeAction { Player = player };

        if (concrete == typeof(PlayCardAction))
            return new PlayCardAction
            {
                Player = player,
                Card = new CardInstanceId(ReadLong(root, "Card")),
                Targets = ToCardIds(ReadIdList(root, "Targets")),
                StackTargets = ReadIdList(root, "StackTargets").Select(id => new StackItemId(id)).ToList(),
                PlayerTargets = playerTargets,
                ChosenModes = ReadStringList(root, "ChosenModes").ToList(),
                ChosenPayment = ReadPayment(root, "ChosenPayment"),
                ChosenCostCards = ToCardIds(ReadIdList(root, "ChosenCostCards")),
            };

        if (concrete == typeof(ActivateAbilityAction))
            return new ActivateAbilityAction
            {
                Player = player,
                Card = new CardInstanceId(ReadLong(root, "Card")),
                AbilityId = ReadString(root, "AbilityId") ?? string.Empty,
                Targets = ToCardIds(ReadIdList(root, "Targets")),
                StackTargets = ReadIdList(root, "StackTargets").Select(id => new StackItemId(id)).ToList(),
                PlayerTargets = playerTargets,
                ChosenModes = ReadStringList(root, "ChosenModes").ToList(),
                ChosenCostCards = ToCardIds(ReadIdList(root, "ChosenCostCards")),
            };

        if (concrete == typeof(DeclareAttackersAction))
        {
            // Defender is the seat the attack was aimed at, and reading it back is not optional:
            // without it a replayed attack in a free-for-all goes to whichever seat the rules
            // pick, which is a different game than the one that was recorded. A file written before
            // this field existed has no "Defender" key and reads as PlayerId.None - the sentinel the
            // action itself uses for "not stated", so an old replay stays playable instead of
            // being refused.
            return new DeclareAttackersAction
            {
                Player = player,
                Defender = ReadPlayerId(root, "Defender"),
                Attackers = ToCardIds(ReadIdList(root, "Attackers")),
                AttackBands = ReadAttackBands(root),
                AttackedPermanents = ReadAttackedPermanents(root),
                AttackedPlayers = ReadAttackedPlayers(root),
                ChosenPayment = ReadPayment(root, "ChosenPayment"),
            };
        }

        if (concrete == typeof(DeclareBlockersAction))
            return new DeclareBlockersAction
            {
                Player = player,
                Assignments = ReadBlockAssignments(root).ToList(),
            };

        if (concrete == typeof(AssignCombatDamageAction))
        {
            // Defender was added when combat gained an explicit target. A reader without it silently
            // dropped the target, so a recorded multi-player match replayed with the damage aimed at
            // whoever happened to be first - the exact bug class this file exists to prevent. Any new
            // field on an action has to be read here, or the replay format lies about being complete.
            var defender = ReadPlayerId(root, "Defender");

            var blockerRecipients = ReadBlockerRecipients(root);
            var defensiveBanding = ReadDefensiveBandingDamage(root);
            if (defensiveBanding is not null && blockerRecipients is not null)
                throw new JsonException("One combat damage action cannot assign both an attacker's and a blocker's damage.");
            return new AssignCombatDamageAction
            {
                Player = player,
                Attacker = new CardInstanceId(ReadLong(root, "Attacker")),
                Defender = defender,
                DamageToBlockers = ReadIntList(root, "DamageToBlockers").ToList(),
                DamageToPlayer = ReadInt(root, "DamageToPlayer"),
                BlockerRecipients = blockerRecipients,
                BlockerAssignmentTime = ReadBlockerAssignmentTime(root, blockerRecipients is not null),
                DefensiveBanding = defensiveBanding,
            };
        }

        if (concrete == typeof(AssignCombatDamageBatchAction))
            return ReadCombatDamageBatch(root, player);

        // <b>Die Sonderbeschwoerung, und zwar mit ihrem Ziel.</b>
        //
        // Ein Tag allein haette den Absturz nur verschoben: der Schreiber kannte die Aktion
        // danach, der Leser nicht, und ein eingelesenes Replay waere an derselben Stelle mit
        // "has no reader" gestorben - nur dann ohne Server und ohne Partie daneben.
        if (concrete == typeof(SonderbeschoerungAction))
            return new SonderbeschoerungAction
            {
                Player = player,
                Ziel = new CardInstanceId(ReadLong(root, "Ziel")),
            };

        // <b>Die Faehigkeit einer Karte im Spiel, mit der Karte selbst.</b>
        //
        // The one field the carrier has, read for the reason the special summon's reader was
        // written: a tag without a complete reader moves the crash rather than removing it, and the
        // duel that activates an ability is the duel that must replay.
        if (concrete == typeof(AktiviereFahigkeitAction))
            return new AktiviereFahigkeitAction
            {
                Player = player,
                Card = new CardInstanceId(ReadLong(root, "Card")),
            };

        // <b>The battle declaration, with attacker, target and defender.</b>
        //
        // All three are read here, and the reader is not optional: the writer knows the action
        // the moment the tag is added, and a replay that cannot read it dies at the first
        // declared battle - which is a normal move in every single match. An absent Target reads
        // as an invalid id, which is the action's own encoding of "the attack is aimed at the
        // player", so nothing has to special-case a missing field.
        if (concrete == typeof(DeclarePalAttackAction))
            return new DeclarePalAttackAction
            {
                Player = player,
                Attacker = new CardInstanceId(ReadLong(root, "Attacker")),
                Target = new CardInstanceId(ReadLong(root, "Target")),
                DefendingPlayer = ReadPlayerId(root, "DefendingPlayer"),
            };

        // <b>Retreat and Attack, with every field they carry.</b>
        //
        // Both are read completely, and the reason is the one written above them: a partial
        // reader is worse than no reader. A retreat that lost its incoming card would replay as
        // a Retreat that brought nothing up, and an Attack that lost its name would silently use
        // a different printed attack - same action type, same card, wrong game.
        if (concrete == typeof(RetreatAction))
            return new RetreatAction
            {
                Player = player,
                From = new CardInstanceId(ReadLong(root, "From")),
                To = new CardInstanceId(ReadLong(root, "To")),
            };

        // <b>Set a card, with the card it sets.</b>
        //
        // The reader carries the one field the action has, for the reason the three above it do: a
        // tag without a complete reader moves the crash rather than removing it. A replay that
        // dropped the card would set an invalid id, and the rules module would refuse it - a
        // recorded duel that stops being playable at the first defensive play.
        if (concrete == typeof(SetCardAction))
            return new SetCardAction
            {
                Player = player,
                Card = new CardInstanceId(ReadLong(root, "Card")),
            };

        if (concrete == typeof(DeclareAttackAction))
            return new DeclareAttackAction
            {
                Player = player,
                Attacker = new CardInstanceId(ReadLong(root, "Attacker")),
                Attack = ReadString(root, "Attack") ?? string.Empty,
            };

        // <b>The decision answer, complete.</b>
        //
        // The tag has been here since the action was added; the reader never was. Nothing on
        // the wire produces this action today - a client answers through SubmitDecisionMessage,
        // and the replay stores an answer in its own field rather than as an action - so the
        // gap cost nothing until the moment anything did serialize one. Then the converter threw
        // "ApplyDecisionAction has no reader" in the middle of a live duel, which is the same
        // defect the special summon documented one line below.
        //
        // Both halves are read. A partial reader would be worse than none: a replay that came
        // back with the right question and the wrong options, or with a question belonging to
        // the wrong seat, answers a different question than the one that was asked - and
        // a rules module refuses an answer from anyone but the player the question went to, so the
        // replay diverges at the first payment instead of at the point of the missing field.
        if (concrete == typeof(ApplyDecisionAction))
        {
            // An absent Request is an empty one, never an exception. JsonElement.TryGetProperty
            // throws on an undefined element, so a hand-written or truncated action would
            // otherwise fail with "Operation is not valid due to the current state of the
            // object" - which names neither the action nor the field, and looks like a broken
            // converter rather than a missing value. The rules module then refuses the answer,
            // which is the right complaint and can name the actual problem.
            var frage = root.TryGetProperty("Request", out var rq) && rq.ValueKind == JsonValueKind.Object
                ? rq
                : EmptyJson();

            var antwort = root.TryGetProperty("Answer", out var aw) && aw.ValueKind == JsonValueKind.Object
                ? aw
                : EmptyJson();

            var request = new DecisionRequest(
                new DecisionId(frage.TryGetProperty("Id", out var fid)
                    && fid.TryGetProperty("Value", out var fv)
                        ? fv.GetInt64()
                        : 0L),
                ReadPlayerId(frage, "Player"),
                Enum.TryParse<DecisionKind>(frage.TryGetProperty("Kind", out var fk)
                    && fk.ValueKind == JsonValueKind.String
                        ? fk.GetString()
                        : null, ignoreCase: true, out var kind)
                    ? kind
                    : DecisionKind.YesNo,
                ReadString(frage, "Prompt") ?? string.Empty,
                ReadOptions(frage),
                ReadInt(frage, "MinSelections"),
                ReadInt(frage, "MaxSelections"),
                ReadString(frage, "AbilityId"))
            {
                RequiresOrdering = frage.TryGetProperty("RequiresOrdering", out var fo)
                    && fo.ValueKind == JsonValueKind.True,
                TapOnArrival = frage.TryGetProperty("TapOnArrival", out var ta)
                    && ta.ValueKind == JsonValueKind.True,
                MoveToZone = ReadZone(frage, "MoveToZone"),
            };

            // The player travels with the action, not only inside the request. GameAction.Player
            // is init-only and defaults to seat zero, and a rules module's answer validation
            // refuses an answer that did not come from the player the question was asked of - so a
            // reader that leaves it at the default replays P1's payment in P0's name and the
            // replay diverges at the first spell. The same trap ReplayPlayer spells out when it
            // sets Player by hand.
            return new ApplyDecisionAction(request, ReadAnswer(antwort, request.Id))
            {
                Player = player,
            };
        }

        throw new JsonException($"Action type {concrete.Name} has no reader.");
    }

    /// <summary>
    /// Reads the option list of a decision.
    /// </summary>
    /// <remarks>
    /// A missing list reads as no options rather than as an error. The engine refuses an answer
    /// whose count falls outside MinSelections/MaxSelections, and a replay that answered a
    /// question with no options therefore fails validation in the rules module - which is the
    /// right place for that complaint, and it names the actual problem instead of the converter.
    /// </remarks>
    private static IReadOnlyList<DecisionOption> ReadOptions(JsonElement request)
    {
        if (!request.TryGetProperty("Options", out var liste) || liste.ValueKind != JsonValueKind.Array)
            return Array.Empty<DecisionOption>();

        var options = new List<DecisionOption>();

        foreach (var o in liste.EnumerateArray())
        {
            options.Add(new DecisionOption(
                ReadString(o, "Id") ?? string.Empty,
                ReadString(o, "Label") ?? string.Empty,
                // Absent, not CardInstanceId.None. None is the value 0, and IsValid says
                // "greater than 0" - so a reader that builds one where the JSON had nothing
                // turns "this option names no card" into "this option names card zero", and a
                // UI would offer the client to put card zero on the table.
                o.TryGetProperty("Card", out var card) && card.ValueKind == JsonValueKind.Object
                    && card.TryGetProperty("Value", out var cv)
                    && cv.TryGetInt64(out var cardValue)
                    && cardValue > 0
                        ? new CardInstanceId(cardValue)
                        : null,
                ReadInt(o, "Amount"),
                !o.TryGetProperty("Enabled", out var en) || en.ValueKind != JsonValueKind.False,
                ReadString(o, "Group")));
        }

        return options;
    }

    /// <summary>An empty JSON object, for a field that was not there at all.</summary>
    private static readonly JsonElement Leer = JsonDocument.Parse("{}").RootElement.Clone();

    private static JsonElement EmptyJson() => Leer;

    private static DecisionAnswer ReadAnswer(JsonElement answer, DecisionId id) =>
        new(id, ReadStringList(answer, "SelectedOptionIds"));

    /// <summary>
    /// Reads a zone reference, or null when the decision does not move cards.
    /// </summary>
    private static ZoneId? ReadZone(JsonElement request, string name)
    {
        if (!request.TryGetProperty(name, out var z) || z.ValueKind != JsonValueKind.Object)
            return null;

        var kindName = ReadString(z, "Id.Kind") ?? ReadString(z, "Kind");

        if (!Enum.TryParse<ZoneKind>(kindName, ignoreCase: true, out var kind))
            return null;

        return ZoneId.Of(kind, ReadPlayerId(z, "Owner"));
    }

    private static IReadOnlyList<CardInstanceId> ToCardIds(IReadOnlyList<long> values) =>
        values.Select(v => new CardInstanceId(v)).ToList();

    /// <summary>
    /// Reads a player id in any of the three shapes it legitimately appears in.
    ///
    /// This used to accept exactly one - <c>{"Value": n}</c>, under the PascalCase name - so a
    /// replay written by the current serializer could not be read back, and the server's own
    /// protocol, which sends <c>"P0"</c>, was rejected as a malformed action. A reader that only
    /// understands the writer it was written next to is a reader that breaks the moment the format is
    /// used by anybody else.
    /// </summary>
    private static PlayerId ReadPlayerId(JsonElement root) => ReadPlayerId(root, "Player");

    private static PlayerId ReadPlayerId(JsonElement root, string name)
    {
        return TryGet(root, name, out var player) ? ReadPlayerValue(player) : PlayerId.None;
    }

    /// <summary>The three encodings of a player id, in the order they are tried.</summary>
    private static PlayerId ReadPlayerValue(JsonElement value) => value.ValueKind switch
    {
        // {"value": 3} or {"Value": 3} - the record struct's own shape.
        JsonValueKind.Object when value.TryGetProperty("value", out var lower)
            || value.TryGetProperty("Value", out lower) => new PlayerId(lower.GetInt32()),

        // "P3" - the struct's ToString, which is what a camelCase policy emits for a string-converted
        // id and what the server protocol sends.
        JsonValueKind.String => ParseSeatName(value.GetString()),

        // 3 - a bare number, which a hand-written client is likely to produce.
        JsonValueKind.Number => new PlayerId(value.GetInt32()),

        _ => PlayerId.None,
    };

    /// <summary>Turns "P3" back into seat 3. Anything unrecognised is no player at all.</summary>
    private static PlayerId ParseSeatName(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return PlayerId.None;

        if (text[0] is 'P' or 'p')
            text = text[1..];

        return int.TryParse(text, out var value) ? new PlayerId(value) : PlayerId.None;
    }

    /// <summary>
    /// Finds a property regardless of casing.
    ///
    /// The replay files on disk are PascalCase; the server protocol is camelCase. A reader that
    /// demands one of them silently returns defaults for the other, which looks like a well-formed
    /// action that does nothing - the worst possible failure shape, because nothing complains.
    /// </summary>
    private static bool TryGet(JsonElement root, string name, out JsonElement value)
    {
        if (root.TryGetProperty(name, out value))
            return true;

        foreach (var property in root.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    /// <summary>
    /// Reads a numeric id in any of the shapes it actually travels in.
    ///
    /// A bare number is what a replay file holds. The wrapped object - {"value": 14} - is what a
    /// camelCase serializer produces for a record struct, and it is the form the server protocol emits.
    /// Only accepting the bare number turns a perfectly good play_card into "Unknown card C0": the
    /// action parses, the id is 0, and the server refuses a move the engine itself just offered. The
    /// same reasoning as <see cref="ReadPlayerValue"/>, for the id types.
    /// </summary>
    private static long ReadLong(JsonElement root, string name) =>
        TryGet(root, name, out var value) ? ReadIdValue(value) : 0;

    private static long ReadIdValue(JsonElement value)
    {
        switch (value.ValueKind)
        {
            // {"value": 14} or {"Value": 14} - the record struct's own shape, under either casing.
            case JsonValueKind.Object:
                var inner = value.TryGetProperty("value", out var lower) ? lower
                    : value.TryGetProperty("Value", out var upper) ? upper
                    : default;

                return inner.ValueKind == JsonValueKind.Number ? inner.GetInt64() : 0;

            // "C14" - the struct's ToString, which is what a string-converted id looks like on the wire.
            case JsonValueKind.String:
                return ParseCardName(value.GetString());

            case JsonValueKind.Number:
                return value.GetInt64();

            default:
                return 0;
        }
    }

    /// <summary>Turns "C14" back into card 14. Anything unrecognised is no card at all.</summary>
    private static long ParseCardName(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return 0;

        if (text[0] is 'C' or 'c')
            text = text[1..];

        return long.TryParse(text, out var value) ? value : 0;
    }

    private static int ReadInt(JsonElement root, string name) =>
        TryGet(root, name, out var value) && value.ValueKind == JsonValueKind.Number
            ? value.GetInt32()
            : 0;

    private static string? ReadString(JsonElement root, string name) =>
        TryGet(root, name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static IReadOnlyList<long> ReadIdList(JsonElement root, string name)
    {
        if (!TryGet(root, name, out var value) || value.ValueKind != JsonValueKind.Array)
            return Array.Empty<long>();

        var result = new List<long>(value.GetArrayLength());
        foreach (var element in value.EnumerateArray())
            result.Add(ReadIdValue(element));

        return result;
    }

    private static IReadOnlyList<AttackedPermanent>? ReadAttackedPermanents(JsonElement root)
    {
        if (!TryGet(root, nameof(DeclareAttackersAction.AttackedPermanents), out var value)) return null;
        if (value.ValueKind != JsonValueKind.Array) throw new JsonException("Attacked permanents must be an array.");
        var result = new List<AttackedPermanent>();
        foreach (var element in value.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object
                || !TryGet(element, nameof(AttackedPermanent.Attacker), out var attacker)
                || !TryGet(element, nameof(AttackedPermanent.Permanent), out var permanent))
                throw new JsonException("An attacked permanent needs an attacker and a permanent.");
            var entry = new AttackedPermanent(new CardInstanceId(ReadIdValue(attacker)), new CardInstanceId(ReadIdValue(permanent)));
            if (!entry.Attacker.IsValid || !entry.Permanent.IsValid) throw new JsonException("An attacked permanent contains an invalid card ID.");
            result.Add(entry);
        }
        return result.Count == 0 ? null : result;
    }

    /// <summary>The per-attacker defending players of a shared team attack (absent in every older file).</summary>
    private static IReadOnlyList<AttackedPlayer>? ReadAttackedPlayers(JsonElement root)
    {
        if (!TryGet(root, nameof(DeclareAttackersAction.AttackedPlayers), out var value)) return null;
        if (value.ValueKind != JsonValueKind.Array) throw new JsonException("Attacked players must be an array.");
        var result = new List<AttackedPlayer>();
        foreach (var element in value.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object
                || !TryGet(element, nameof(AttackedPlayer.Attacker), out var attacker)
                || !TryGet(element, nameof(AttackedPlayer.Player), out var player))
                throw new JsonException("An attacked player needs an attacker and a player.");
            var entry = new AttackedPlayer(new CardInstanceId(ReadIdValue(attacker)), ReadPlayerValue(player));
            if (!entry.Attacker.IsValid || !entry.Player.IsValid) throw new JsonException("An attacked player contains an invalid id.");
            result.Add(entry);
        }
        return result.Count == 0 ? null : result;
    }

    private static IReadOnlyList<IReadOnlyList<CardInstanceId>>? ReadAttackBands(JsonElement root)
    {
        if (!TryGet(root, nameof(DeclareAttackersAction.AttackBands), out var bands)) return null;
        if (bands.ValueKind != JsonValueKind.Array) throw new JsonException("Attack bands must be an array.");
        var result = new List<IReadOnlyList<CardInstanceId>>();
        foreach (var band in bands.EnumerateArray())
        {
            if (band.ValueKind != JsonValueKind.Array) throw new JsonException("An attack band must be an array of card IDs.");
            var members = new List<CardInstanceId>();
            foreach (var element in band.EnumerateArray())
            {
                var member = new CardInstanceId(ReadIdValue(element));
                if (!member.IsValid) throw new JsonException("An attack band contains an invalid card ID.");
                members.Add(member);
            }
            result.Add(members);
        }
        return result.Count == 0 ? null : result;
    }

    private static IReadOnlyList<CardInstanceId>? ReadBlockerRecipients(JsonElement root)
    {
        if (!TryGet(root, nameof(AssignCombatDamageAction.BlockerRecipients), out var value)) return null;
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() < 2)
            throw new JsonException("Blocking damage needs at least two attacking recipients.");
        var recipients = value.EnumerateArray().Select(element => new CardInstanceId(ReadIdValue(element))).ToArray();
        if (recipients.Any(id => !id.IsValid)) throw new JsonException("Blocking damage contains an invalid recipient ID.");
        return recipients;
    }

    private static long? ReadBlockerAssignmentTime(JsonElement root, bool isBlocker)
    {
        var hasTime = TryGet(root, nameof(AssignCombatDamageAction.BlockerAssignmentTime), out var value);
        if (!hasTime && !isBlocker) return null;
        if (!isBlocker || !hasTime || value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var time) || time < 0)
            throw new JsonException("Blocking damage requires a valid assignment time.");
        return time;
    }

    private static DefensiveBandingDamage? ReadDefensiveBandingDamage(JsonElement root)
    {
        if (!TryGet(root, nameof(AssignCombatDamageAction.DefensiveBanding), out var binding)) return null;
        if (binding.ValueKind != JsonValueKind.Object
            || !TryGet(binding, nameof(DefensiveBandingDamage.Blockers), out var blockers)
            || blockers.ValueKind != JsonValueKind.Array || blockers.GetArrayLength() == 0
            || !TryGet(binding, nameof(DefensiveBandingDamage.AssignmentTime), out var time)
            || time.ValueKind != JsonValueKind.Number || !time.TryGetInt64(out var assignmentTime) || assignmentTime < 0)
            throw new JsonException("Defensive banding damage requires ordered blocker IDs and an assignment time.");
        var ids = blockers.EnumerateArray().Select(element => new CardInstanceId(ReadIdValue(element))).ToArray();
        if (ids.Any(id => !id.IsValid) || ids.Distinct().Count() != ids.Length)
            throw new JsonException("Defensive banding damage contains invalid or duplicate blocker IDs.");
        return new(ids, assignmentTime);
    }

    private static AssignCombatDamageBatchAction ReadCombatDamageBatch(JsonElement root, PlayerId player)
    {
        if (!TryGet(root, nameof(AssignCombatDamageBatchAction.AssignmentTime), out var time)
            || time.ValueKind != JsonValueKind.Number || !time.TryGetInt64(out var stamp) || stamp < 0
            || !TryGet(root, nameof(AssignCombatDamageBatchAction.Allocations), out var allocations)
            || allocations.ValueKind != JsonValueKind.Array || allocations.GetArrayLength() < 2)
            throw new JsonException("Combat damage batches require at least two allocations and an assignment time.");

        var result = new List<CombatDamageAllocation>();
        foreach (var item in allocations.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object
                || !TryGet(item, nameof(CombatDamageAllocation.Attacker), out var source)
                || !TryGet(item, nameof(CombatDamageAllocation.Blockers), out var blockers) || blockers.ValueKind != JsonValueKind.Array
                || !TryGet(item, nameof(CombatDamageAllocation.DamageToBlockers), out var damage) || damage.ValueKind != JsonValueKind.Array
                || !TryGet(item, nameof(CombatDamageAllocation.DamageToPlayer), out var spill)
                || spill.ValueKind != JsonValueKind.Number || !spill.TryGetInt32(out var excess)
                || !TryGet(item, nameof(CombatDamageAllocation.Defender), out var defender))
                throw new JsonException("Combat damage batches require explicit source, recipients and damage amounts.");

            var id = new CardInstanceId(ReadIdValue(source));
            var recipients = blockers.EnumerateArray().Select(value => new CardInstanceId(ReadIdValue(value))).ToArray();
            if (!id.IsValid || recipients.Any(recipient => !recipient.IsValid) || recipients.Length != damage.GetArrayLength())
                throw new JsonException("A combat damage allocation contains invalid recipients or amounts.");
            var amounts = new List<int>(recipients.Length);
            foreach (var amount in damage.EnumerateArray())
            {
                if (amount.ValueKind != JsonValueKind.Number || !amount.TryGetInt32(out var value))
                    throw new JsonException("A combat damage amount must be an integer.");
                amounts.Add(value);
            }
            result.Add(new(id, recipients, amounts, excess, ReadPlayerValue(defender)));
        }
        return new() { Player = player, AssignmentTime = stamp, Allocations = result };
    }

    private static IReadOnlyList<int> ReadIntList(JsonElement root, string name)
    {
        if (!TryGet(root, name, out var value) || value.ValueKind != JsonValueKind.Array)
            return Array.Empty<int>();

        return value.EnumerateArray().Select(e => e.GetInt32()).ToList();
    }

    private static IReadOnlyList<string> ReadStringList(JsonElement root, string name)
    {
        // Casing-tolerant for the same reason TryGet exists: a camelCase client sending chosenModes
        // would otherwise get an empty list and cast a card with no mode chosen.
        if (!TryGet(root, name, out var value) || value.ValueKind != JsonValueKind.Array)
            return Array.Empty<string>();

        return value.EnumerateArray().Select(e => e.GetString() ?? string.Empty).ToList();
    }

    /// <summary>
    /// Reads a mana payment: which resource, how much.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>A missing entry is an empty payment, not an error.</b> Every replay written before
    /// payments were recorded has none, and refusing to read those would throw away every archive
    /// on the machine. They replay through the fallback the field documents, which is exactly the
    /// behaviour they were played with.
    /// </para>
    /// <para>
    /// <b>Keyed by resource string, not by colour index.</b> A colour ordinal would make an old
    /// replay read the wrong pool if the enum were ever reordered; the key is the same string the
    /// pool is indexed by.
    /// </para>
    /// </remarks>
    private static IReadOnlyList<(string ResourceKey, int Amount)> ReadPayment(
        JsonElement root,
        string name)
    {
        if (!TryGet(root, name, out var value))
            return Array.Empty<(string, int)>();
        if (value.ValueKind != JsonValueKind.Array)
            throw new JsonException("Explicit payment must be an array.");

        var payments = new List<(string, int)>();

        foreach (var entry in value.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object)
                throw new JsonException("Explicit payment entries must be objects.");

            string? resourceKey = null;
            var amount = 0;
            var hasKey = false;
            var hasAmount = false;
            foreach (var property in entry.EnumerateObject())
            {
                if (property.Name.Equals("ResourceKey", StringComparison.OrdinalIgnoreCase)
                    || property.Name.Equals("Key", StringComparison.OrdinalIgnoreCase)
                    || property.Name.Equals("Item1", StringComparison.OrdinalIgnoreCase))
                {
                    if (hasKey || property.Value.ValueKind != JsonValueKind.String)
                        throw new JsonException("Explicit payment resource key is invalid or repeated.");
                    hasKey = true;
                    resourceKey = property.Value.GetString();
                }
                else if (property.Name.Equals("Amount", StringComparison.OrdinalIgnoreCase)
                    || property.Name.Equals("Item2", StringComparison.OrdinalIgnoreCase))
                {
                    if (hasAmount || property.Value.ValueKind != JsonValueKind.Number || !property.Value.TryGetInt32(out amount))
                        throw new JsonException("Explicit payment amount is invalid or repeated.");
                    hasAmount = true;
                }
            }
            if (!hasKey || !hasAmount || string.IsNullOrEmpty(resourceKey))
                throw new JsonException("Explicit payment entry is incomplete.");
            payments.Add((resourceKey, amount));
        }

        return payments;
    }

    /// <summary>
    /// The blocker/attacker pairs of a declaration, read case-insensitively like every other list.
    /// </summary>
    /// <remarks>
    /// <b>Raw TryGetProperty is a defect here, and it was one for the life of the feature.</b> The
    /// replay format writes PascalCase and the WIRE writes camelCase - <c>WireProtocol.Build</c> sets a
    /// camelCase naming policy - so a reader that asks for <c>"Assignments"</c> by exact name finds
    /// nothing on a wire message. Every other reader in this file goes through
    /// <see cref="TryGet"/>, which is deliberately <c>OrdinalIgnoreCase</c>; this one did not.
    ///
    /// <b>Measured.</b> A round trip through <c>WireProtocol.Options</c> returned an empty list while
    /// the same action through <c>ReplayJson.Options</c> kept it - so replays were right and every
    /// client-server block was not. In a real windowed match the defending seat was offered four
    /// blocker actions and <c>mitZuweisung=0</c> across all of them: the engine built the pairs,
    /// wrote them, and the reader dropped them on the way in.
    ///
    /// <b>Why attacks looked fine.</b> <c>DeclareAttackersAction.Attackers</c> is read through
    /// <c>ReadIdList</c>, which uses the case-insensitive helper. Two actions of the same shape, one
    /// of them losing its list, is what pointed here.
    /// </remarks>
    private static IReadOnlyList<BlockAssignment> ReadBlockAssignments(JsonElement root)
    {
        if (!TryGet(root, "Assignments", out var value) || value.ValueKind != JsonValueKind.Array)
            return Array.Empty<BlockAssignment>();

        var result = new List<BlockAssignment>(value.GetArrayLength());
        foreach (var element in value.EnumerateArray())
        {
            var blocker = TryGet(element, "Blocker", out var b) && TryGet(b, "Value", out var bv)
                && bv.TryGetInt64(out var bval)
                ? new CardInstanceId(bval)
                : CardInstanceId.None;

            var attacker = TryGet(element, "Attacker", out var a) && TryGet(a, "Value", out var av)
                && av.TryGetInt64(out var aval)
                ? new CardInstanceId(aval)
                : CardInstanceId.None;

            result.Add(new BlockAssignment(blocker, attacker));
        }

        return result;
    }

    public override void Write(Utf8JsonWriter writer, GameAction value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(value);

        if (!Tags.TryGetValue(value.GetType(), out var tag))
            throw new JsonException($"Action type {value.GetType().Name} has no replay discriminator.");

        var payload = JsonSerializer.SerializeToElement(value, value.GetType(), options);

        writer.WriteStartObject();
        writer.WriteString("$type", tag);

        var payment = value switch
        {
            PlayCardAction cast => cast.ChosenPayment,
            DeclareAttackersAction attack => attack.ChosenPayment,
            _ => null,
        };
        foreach (var property in payload.EnumerateObject())
        {
            if (property.Name.Equals(nameof(PlayCardAction.ChosenPayment), StringComparison.OrdinalIgnoreCase) && payment is not null)
            {
                // Tuples have fields, not properties. Encode this action contract explicitly in both wire/replay options.
                writer.WritePropertyName(property.Name);
                JsonSerializer.Serialize(writer, payment.Select(pair => new { ResourceKey = pair.ResourceKey, Amount = pair.Amount }).ToArray(), options);
            }
            else property.WriteTo(writer);
        }

        writer.WriteEndObject();
    }
}

/// <summary>Result of replaying a <see cref="MatchReplay"/>.</summary>
public sealed record ReplayResult(
    bool Success,
    IReadOnlyList<GameEvent> Events,
    MatchOutcome? Outcome,
    string? Error)
{
    /// <summary>Event stream of a live match, in the same shape a replay produces.</summary>
    public IReadOnlyList<string> EventFingerprint { get; init; } = Array.Empty<string>();
}

/// <summary>
/// Deterministic serializer for actions and replays. Uses source-free polymorphism via
/// explicit type tags so the format stays stable across engine refactors.
/// </summary>
public static class ReplayJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters =
        {
            new JsonStringEnumConverter(),
            // Struct ids are not valid dictionary keys by default, but they are the natural key
            // for deck and per-player maps. This converter keeps the JSON readable ("P0") instead
            // of forcing every caller to flatten its dictionaries into lists.
            new PlayerIdDictionaryKeyConverter(),
            // The same encoding for PlayerId as a VALUE, not only as a dictionary key. A
            // decision answer carries its player there, and without this the read throws before
            // any of the reader's own cases run - so the missing reader looked like a broken
            // converter rather than a missing one.
            new PlayerIdDictionaryKeyConverter.Converter(),
            // Actions form an open polymorphic hierarchy; the replay format needs an explicit
            // discriminator so a recorded match can be replayed after the code changes.
            new GameActionConverter(),
        },
    };

    public static string Serialize(MatchReplay replay) => JsonSerializer.Serialize(replay, Options);

    /// <summary>
    /// Reads a single action.
    ///
    /// Exposed because the wire format is a contract with clients, not an internal detail: a client
    /// that wants to check a move before sending it, and a test that wants to assert on the encoding,
    /// both need this without building a whole replay around it.
    /// </summary>
    public static GameAction? DeserializeAction(string json) =>
        JsonSerializer.Deserialize<GameAction>(json, Options);

    public static MatchReplay? Deserialize(string json) => JsonSerializer.Deserialize<MatchReplay>(json, Options);

    /// <summary>
    /// Stable text fingerprint of an event stream. Two replays of the same match must produce
    /// identical fingerprints; this is the cheapest strong determinism check available.
    /// </summary>
    public static IReadOnlyList<string> Fingerprint(IEnumerable<GameEvent> events) =>
        events.Select(e => $"{e.Id}:{e.GetType().Name}:{FingerprintPayload(e)}").ToList();

    private static string FingerprintPayload(GameEvent e)
    {
        var parts = new List<string>();
        foreach (var p in e.GetType()
                     .GetProperties()
                     .Where(p => !EngineEventFields.Contains(p.Name))
                     .OrderBy(p => p.Name, StringComparer.Ordinal))
        {
            parts.Add($"{p.Name}={p.GetValue(e)}");
        }

        return string.Join("|", parts);
    }

    /// <summary>Envelope fields that differ between two otherwise identical runs (ids, clocks).</summary>
    private static readonly HashSet<string> EngineEventFields =
        new(StringComparer.Ordinal) { "Id", "TurnNumber", "LogicalTime" };
}
