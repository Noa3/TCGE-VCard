// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public enum MatchHistoryKind { Notice, Turn, Stack, Resource, Score, Zone, Combat, Decision, Damage, Server, Chance }
public sealed record MatchHistoryEntry(long Number, long Batch, int Turn, string Phase,
    MatchHistoryKind Kind, MatchHistoryText Title, MatchHistoryText Explanation, CardInstanceId? Card = null, long? Delta = null, CardView? SeenCard = null);

/// <summary>
/// History wording kept as a catalogue key and its arguments, put into words in the reader's language each time it is shown.
/// </summary>
/// <remarks>
/// <para>
/// <b>The ledger is kept in no language.</b> An entry recorded before the player switched the language reads in the new
/// one, so the drawer formats it on the scene side (<c>UiLocalization.Text</c>) and this class stays free of Godot.
/// </para>
/// <para>
/// <b>Supplied words are never looked up.</b> Player and card names, server prose and numbers are arguments; a nested
/// text is put into words first. A text without a key is supplied prose and is shown exactly as received, except
/// server prose (<see cref="ServerProse"/>): that is worded through the server-text catalogue each time it is shown,
/// in the language the reader has then, and stays as received when the catalogue does not know it.
/// </para>
/// </remarks>
public sealed class MatchHistoryText : IEquatable<MatchHistoryText>
{
    private readonly object[] _arguments;

    private MatchHistoryText(string? key, object[] arguments, bool serverProse = false)
    {
        Key = key;
        _arguments = arguments;
        IsServerProse = serverProse;
    }

    /// <summary>The catalogue key, or null for supplied prose shown as received.</summary>
    public string? Key { get; }

    /// <summary>Prose a server or rules module wrote (a log line, a prompt, a loss reason): translated by template when known.</summary>
    public bool IsServerProse { get; }

    /// <summary>Supplied values and nested texts, in placeholder order.</summary>
    public IReadOnlyList<object> Arguments => _arguments;

    public static MatchHistoryText Of(string key, params object[] arguments) => new(key, arguments);

    public static MatchHistoryText Supplied(string text) => new(null, [text]);

    /// <summary>Server or rules-module prose: shown in the reader's language when the server-text catalogue knows it.</summary>
    public static MatchHistoryText ServerProse(string text) => new(null, [text], serverProse: true);

    /// <summary>The wording in the language <paramref name="text"/> looks keys up in; supplied prose stays unchanged.</summary>
    public string Format(Func<string, object[], string> text) => Key is null
        ? IsServerProse ? TCGEngine.Client.Localization.ServerTextLocalization.Localize((string)_arguments[0]) : (string)_arguments[0]
        : text(Key, Array.ConvertAll(_arguments, argument => argument is MatchHistoryText nested ? nested.Format(text) : argument));

    public bool Equals(MatchHistoryText? other) =>
        other is not null && Key == other.Key && IsServerProse == other.IsServerProse && _arguments.SequenceEqual(other._arguments);

    public override bool Equals(object? obj) => Equals(obj as MatchHistoryText);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Key);
        hash.Add(IsServerProse);
        foreach (var argument in _arguments) hash.Add(argument);
        return hash.ToHashCode();
    }

    public override string ToString() => Key ?? (string)_arguments[0];
}

/// <summary>Viewer-scoped history of received states, not an inferred rules-event or causality feed.</summary>
public sealed class MatchHistory
{
    public const int Capacity = 200;
    private const int SuppliedLength = 2048;
    private readonly List<MatchHistoryEntry> _entries = new();
    private readonly CardDamageTracker _damage = new();
    // Coin flips and die rolls the rules made: each sequence once, the first view's recent ones included.
    private readonly RandomOutcomeTracker _outcomes = new();
    private PlayerView? _previous;
    private long _number, _batch;
    public IReadOnlyList<MatchHistoryEntry> Entries => _entries;
    public long DroppedEntries { get; private set; }
    public bool WasReset { get; private set; }

    public void Clear()
    {
        _entries.Clear(); _previous = null; _number = _batch = DroppedEntries = 0; _outcomes.Reset();
    }

    public void CopyFrom(MatchHistory source)
    {
        if (ReferenceEquals(this, source)) return;
        Clear(); _entries.AddRange(source._entries); _previous = source._previous;
        _number = source._number; _batch = source._batch; DroppedEntries = source.DroppedEntries; WasReset = false;
        if (_previous is not null) { _damage.Observe(_previous, true); _outcomes.Observe(_previous); }
    }

    public bool Observe(PlayerView now)
    {
        var before = _previous;
        WasReset = before is null || before.Viewer != now.Viewer || now.TurnNumber < before.TurnNumber
            || before.Outcome is not null && now.Outcome is null
            || before.CardDamage is { } oldFeed && now.CardDamage is { } feed
                && (oldFeed.Epoch != feed.Epoch || feed.Sequence < oldFeed.Sequence)
            || LogEnd(before) > LogEnd(now)
            || !before.Players.Select(p => p.Id).OrderBy(p => p.Value).SequenceEqual(now.Players.Select(p => p.Id).OrderBy(p => p.Value));
        if (WasReset) { Clear(); before = null; }
        _previous = now;
        _batch++;
        var number = _number;
        var impacts = _damage.Observe(now, WasReset);
        var currentCards = DisclosedCards(now);
        void Add(MatchHistoryKind kind, MatchHistoryText title, MatchHistoryText explanation, CardInstanceId? card = null, long? delta = null)
        {
            _entries.Add(new(++_number, _batch, now.TurnNumber, Phase(now.Phase), kind, title, explanation, card, delta, card is { } id && (currentCards.GetValueOrDefault(id) ?? (before is null ? null : DisclosedCards(before).GetValueOrDefault(id))) is { } seen ? Freeze(seen) : null));
            if (_entries.Count > Capacity) { _entries.RemoveAt(0); DroppedEntries++; }
        }
        string Player(PlayerId id) => now.Players.FirstOrDefault(p => p.Id == id)?.DisplayName ?? id.ToString();
        if (before is null)
        {
            Add(MatchHistoryKind.Notice, Of("match.history.entry.started.title"), Of("match.history.entry.started.detail"));
        }
        else
        {
            if (before.TurnNumber != now.TurnNumber || before.Phase != now.Phase || before.ActivePlayer != now.ActivePlayer)
                Add(MatchHistoryKind.Turn, Of("match.history.entry.turn.title", now.TurnNumber, Bounded(Player(now.ActivePlayer)), PhaseArgument(now.Phase)),
                    Of("match.history.entry.turn.detail"));
            if (before.PriorityPlayer != now.PriorityPlayer)
                Add(MatchHistoryKind.Turn, Of("match.history.entry.priority.title", Bounded(Player(now.PriorityPlayer))), Of("match.history.entry.priority.detail"));
            var ownPoolInvalid = now.Players.FirstOrDefault(p => p.Id == now.Viewer)?.PrivatePools?.Any(p => string.IsNullOrEmpty(p.Key)) == true;
            var oldPoolInvalid = before.Players.FirstOrDefault(p => p.Id == before.Viewer)?.PrivatePools?.Any(p => string.IsNullOrEmpty(p.Key)) == true;
            if (ownPoolInvalid && !oldPoolInvalid)
                Add(MatchHistoryKind.Notice, Of("match.history.entry.pool_incomplete.title"), Of("match.history.entry.pool_incomplete.detail"));
            foreach (var player in now.Players)
            {
                var old = before.Players.FirstOrDefault(p => p.Id == player.Id);
                if (old is null) continue;
                if ((player.ScoreIsPublic || player.Id == now.Viewer) && (old.ScoreIsPublic || old.Id == before.Viewer) && player.Score != old.Score)
                {
                    var delta = (long)player.Score - old.Score;
                    Add(MatchHistoryKind.Score, Of("match.history.entry.score.title", Bounded(player.DisplayName), ScoreName(now.Score), old.Score, player.Score,
                        delta.ToString("+0;-0;0", CultureInfo.InvariantCulture)), Of("match.history.entry.score.detail"), delta: delta);
                }
                if (player.HandSize != old.HandSize)
                    Add(MatchHistoryKind.Zone, Of("match.history.entry.hand_size.title", Bounded(player.DisplayName), old.HandSize, player.HandSize),
                        Of("match.history.entry.hand_size.detail"));
                if (!old.HasLost && player.HasLost)
                    Add(MatchHistoryKind.Server, Of("match.history.entry.eliminated.title", Bounded(player.DisplayName)),
                        player.LossReason is { } reason ? ServerText(reason) : Of("match.history.entry.eliminated.no_reason"));
                var resources = player.Resources.Concat(player.Id == now.Viewer && !ownPoolInvalid && !oldPoolInvalid ? (player.PrivatePools ?? Array.Empty<(string Key, int Amount)>()).Select(p => new KeyValuePair<string, int>(p.Key, p.Amount)) : Array.Empty<KeyValuePair<string, int>>()).Where(p => !string.IsNullOrEmpty(p.Key)).GroupBy(p => p.Key).ToDictionary(g => g.Key, g => g.First().Value);
                var oldResources = old.Resources.Concat(old.Id == before.Viewer && !ownPoolInvalid && !oldPoolInvalid ? (old.PrivatePools ?? Array.Empty<(string Key, int Amount)>()).Select(p => new KeyValuePair<string, int>(p.Key, p.Amount)) : Array.Empty<KeyValuePair<string, int>>()).Where(p => !string.IsNullOrEmpty(p.Key)).GroupBy(p => p.Key).ToDictionary(g => g.Key, g => g.First().Value);
                foreach (var key in resources.Keys.Union(oldResources.Keys).OrderBy(k => k, StringComparer.Ordinal))
                {
                    if (IsBookkeeping(key)) continue;
                    var previous = oldResources.GetValueOrDefault(key); var amount = resources.GetValueOrDefault(key);
                    if (previous != amount)
                        Add(MatchHistoryKind.Resource, ResourceTitle(player.DisplayName, key, previous, amount), Of("match.history.entry.resource.detail"));
                }
            }
            var oldCards = DisclosedCards(before);
            var oldZones = DisclosedZones(before); var zones = DisclosedZones(now);
            foreach (var (id, card) in currentCards.Where(p => !oldCards.ContainsKey(p.Key)))
                if (zones.TryGetValue(id, out var revealedZone) && !TableLayout.IsBoard(revealedZone.Kind))
                    Add(MatchHistoryKind.Zone, Of("match.history.entry.revealed.title", Bounded(card.Name)), Of("match.history.entry.revealed.detail"), id);
            foreach (var (id, zone) in zones)
            {
                if (!currentCards.TryGetValue(id, out var card)) continue;
                if (oldZones.TryGetValue(id, out var oldZone) && oldZone != zone)
                    Add(MatchHistoryKind.Zone, Of("match.history.entry.zone_move.title", Bounded(card.Name), ZoneLabel(oldZone.Kind), ZoneLabel(zone.Kind)),
                        Of("match.history.entry.zone_move.detail"), id);
                else if (!oldZones.ContainsKey(id) && TableLayout.IsBoard(zone.Kind))
                    Add(MatchHistoryKind.Zone, Of("match.history.entry.board_visible.title", Bounded(card.Name)), Of("match.history.entry.board_visible.detail"), id);
            }
            foreach (var (id, zone) in oldZones.Where(p => TableLayout.IsBoard(p.Value.Kind) && !zones.ContainsKey(p.Key)))
                if (oldCards.TryGetValue(id, out var card))
                    Add(MatchHistoryKind.Zone, Of("match.history.entry.board_hidden.title", Bounded(card.Name)), Of("match.history.entry.board_hidden.detail"), id);
            var oldStack = before.Stack.Select(s => s.Id).ToHashSet(); var stack = now.Stack.Select(s => s.Id).ToHashSet();
            foreach (var item in now.Stack.Where(s => !oldStack.Contains(s.Id)))
            {
                var targets = item.Targets.Where(t => t.Revealed && currentCards.ContainsKey(t.Id)).Select(t => currentCards[t.Id].Name).ToArray();
                Add(MatchHistoryKind.Stack, Of("match.history.entry.stack_added.title", item.Id.Value, Bounded(item.Description)), targets.Length > 0
                    ? Of("match.history.entry.stack_added.detail_targets", Bounded(Player(item.Controller)), Bounded(string.Join(", ", targets)))
                    : Of("match.history.entry.stack_added.detail", Bounded(Player(item.Controller))));
            }
            foreach (var item in before.Stack.Where(s => !stack.Contains(s.Id)))
                Add(MatchHistoryKind.Stack, Of("match.history.entry.stack_removed.title", item.Id.Value, Bounded(item.Description)), Of("match.history.entry.stack_removed.detail"));
            foreach (var link in PublicPresentationChanges.Between(before, now).StartedCombat)
            {
                object Endpoint(TableEndpoint endpoint) => endpoint.Player is { } player ? Bounded(Player(player))
                    : endpoint.Card is { } id && currentCards.TryGetValue(id, out var card) ? Bounded(card.Name) : Of("match.history.entry.public_target");
                Add(MatchHistoryKind.Combat, Of(link.Kind == TableLinkKind.Attack ? "match.history.entry.attack.title" : "match.history.entry.block.title",
                    Endpoint(link.From), Endpoint(link.To)), Of("match.history.entry.combat.detail"), link.From.Card);
            }
            foreach (var decision in now.PendingDecisions.Where(d => !before.PendingDecisions.Any(old => old.Id == d.Id)))
                Add(MatchHistoryKind.Decision, Of("match.history.entry.decision.title", DecisionLabel(decision.Kind)), Of("match.history.entry.decision.detail", ServerText(decision.Prompt)));
        }
        foreach (var outcome in _outcomes.Observe(now).Fresh)
            Add(MatchHistoryKind.Chance, RandomOutcomePresentation.Caption(outcome, Bounded(Player(outcome.Who))), Of("match.history.entry.random.detail"));
        foreach (var impact in impacts)
            if (currentCards.TryGetValue(impact.Target, out var target))
                Add(MatchHistoryKind.Damage, Of("match.history.entry.damage.title", Bounded(target.Name), impact.Amount), Of("match.history.entry.damage.detail"), impact.Target);
        var logStart = 0;
        if (before is not null)
        {
            var overlap = Math.Max(LogStart(before), LogStart(now));
            var end = Math.Min(LogEnd(before), LogEnd(now));
            var count = (int)Math.Max(0, end - overlap);
            if (count == 0 || before.Log.Skip((int)(overlap - LogStart(before))).Take(count)
                .SequenceEqual(now.Log.Skip((int)(overlap - LogStart(now))).Take(count)))
                logStart = (int)Math.Clamp(LogEnd(before) - LogStart(now), 0, now.Log.Count);
            if (LogStart(now) > LogEnd(before))
                Add(MatchHistoryKind.Notice, Of("match.history.entry.log_gap.title"), Of("match.history.entry.log_gap.detail", LogStart(now) - LogEnd(before)));
        }
        else if (LogStart(now) > 0)
            Add(MatchHistoryKind.Notice, Of("match.history.entry.log_limited.title"), Of("match.history.entry.log_limited.detail", LogStart(now)));
        foreach (var message in now.Log.Skip(logStart).TakeLast(Capacity))
            Add(MatchHistoryKind.Server, Of("match.history.entry.server.title"), ServerText(LogLines.Readable(now, message)));
        return number != _number || WasReset;
    }

    /// <summary>
    /// Records a pass the client sent for the player in an empty combat step (<see cref="CombatAutoPass"/>): the
    /// client's own act, written where the player reads what happened, never a rules event or inferred from a view. Only for
    /// the view this ledger observed last; <paramref name="stepKey"/> is the turn guide's caption key of the step.
    /// </summary>
    public bool NoteAutomaticPass(PlayerView view, string stepKey)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentException.ThrowIfNullOrEmpty(stepKey);
        if (!ReferenceEquals(_previous, view)) return false;
        _entries.Add(new(++_number, _batch, view.TurnNumber, Phase(view.Phase), MatchHistoryKind.Notice,
            Of("match.history.entry.auto_pass.title", Of(stepKey)), Of("match.history.entry.auto_pass.detail")));
        if (_entries.Count > Capacity) { _entries.RemoveAt(0); DroppedEntries++; }
        return true;
    }

    /// <summary>Historical data is copied only at an authorized disclosure, never from hidden metadata.</summary>
    private static CardView Freeze(CardView card) => card with {
        Types = card.Types.ToArray(), Keywords = card.Keywords.ToArray(), Counters = card.Counters.ToArray(),
        BlockedBy = card.BlockedBy.ToArray(), ManaColors = card.ManaColors?.ToArray()
    };

    public static Dictionary<CardInstanceId, CardView> DisclosedCards(PlayerView view)
    {
        var refs = view.Zones.SelectMany(z => z.Cards).GroupBy(c => c.Id).Where(g => g.All(c => c.Revealed)).Select(g => g.Key).ToHashSet();
        return view.AllKnownCards.GroupBy(c => c.Id).Where(g => g.Count() == 1 && refs.Contains(g.Key)).ToDictionary(g => g.Key, g => g.Single());
    }
    private static Dictionary<CardInstanceId, ZoneId> DisclosedZones(PlayerView view) => view.Zones.SelectMany(z => z.Cards.Select(c => (Card: c, z.Zone)))
        .GroupBy(p => p.Card.Id).Where(g => g.Count() == 1 && g.All(p => p.Card.Revealed)).ToDictionary(g => g.Key, g => g.Single().Zone);
    private static MatchHistoryText Of(string key, params object[] arguments) => MatchHistoryText.Of(key, arguments);
    /// <summary>Supplied words as an argument, bounded so one oversized server string cannot grow the ledger without limit.</summary>
    private static object Bounded(string value) => value.Length <= SuppliedLength ? value : Of("match.history.truncated", value[..SuppliedLength]);

    /// <summary>The phase as a catalogue text when a key names it, else the name as the rules sent it.</summary>
    private static object PhaseArgument(string phase) => PhaseLabels.Key(phase) is { } key ? Of(key) : Bounded(phase);
    /// <summary>Server or rules prose, bounded like supplied words; worded by the server-text catalogue when shown.</summary>
    private static MatchHistoryText ServerText(string value) => value.Length <= SuppliedLength ? MatchHistoryText.ServerProse(value) : Of("match.history.truncated", value[..SuppliedLength]);
    /// <summary>A score the client knows by its id reads in the reader's language; any other keeps the module's name.</summary>
    private static object ScoreName(ScoreView score) => ResultPresentation.ScoreCaptionKey(score.Id) is { } key ? Of(key) : Bounded(score.DisplayName);
    private static string Phase(string value) => value.Length <= SuppliedLength ? value : value[..SuppliedLength] + " …";
    /// <summary>
    /// Public duration markers and round bookkeeping are not gained or spent resources; the HUD leaves them out as well
    /// (a game's turn counter is one).
    /// </summary>
    private static bool IsBookkeeping(string key) =>
        key == "vcard:turns-taken"
        // Every other vcard: key without words (VCardEffectPresentation) is the module's bookkeeping, not a raw line.
        || key != "vcard:supports-played" && VCardEffectPresentation.IsVCardKey(key) && VCardEffectPresentation.ResourceCaption(key, 0, 0) is null;
    /// <summary>A resource line; a resource the HUD names in words gets the same caption here instead of its raw key.</summary>
    private static MatchHistoryText ResourceTitle(string player, string key, int previous, int amount) =>
        key == "vcard:supports-played"
        ? Of("match.history.entry.resource_caption.title", Bounded(player), Of("match.hud.vcard_supports", Of("match.history.entry.change", previous, amount)))
        : VCardEffectPresentation.ResourceCaption(key, previous, amount) is { } vcard
            ? Of("match.history.entry.resource_caption.title", Bounded(player), vcard) :
        Of("match.history.entry.resource.title", Bounded(player), Bounded(key), previous, amount);
    private static long LogStart(PlayerView view) => view.LogOffset is >= 0
        && view.LogOffset <= long.MaxValue - view.Log.Count ? view.LogOffset : 0;
    private static long LogEnd(PlayerView view) => LogStart(view) + view.Log.Count;
    private static object ZoneLabel(ZoneKind kind) => kind switch {
        ZoneKind.Hand => Of("match.history.zone.hand"), ZoneKind.Library => Of("match.history.zone.library"), ZoneKind.Battlefield => Of("match.history.zone.battlefield"),
        ZoneKind.Graveyard => Of("match.history.zone.graveyard"), ZoneKind.Exile => Of("match.history.zone.exile"), ZoneKind.CommandZone => Of("match.history.zone.command"),
        ZoneKind.Stack => Of("match.history.zone.stack"), ZoneKind.OutsideTheGame => Of("match.history.zone.outside"),
        ZoneKind.Banished => Of("pile.banished"), ZoneKind.SideDeck => Of("match.history.zone.side_deck"),
        ZoneKind.XyzMaterials => Of("match.history.zone.xyz_materials"),
        // VCard's own places, named as its table names them.
        ZoneKind.ActiveSpot => Of("match.vcard.spot.active"), ZoneKind.Backstage => Of("match.history.zone.backstage"),
        ZoneKind.MascotSlot => Of("vcard.zone.mascot"), ZoneKind.AttachedSupport => Of("match.history.zone.attached"),
        ZoneKind.WorldZone => Of("match.history.zone.world"),
        ZoneKind.PlanarDeck => Of("match.history.zone.planar_deck"), ZoneKind.SchemeDeck => Of("match.history.zone.scheme_deck"),
        _ => kind.ToString()
    };

    /// <summary>What a decision asks for, in the player's language instead of the engine's enum name.</summary>
    private static object DecisionLabel(DecisionKind kind) => kind switch {
        DecisionKind.ChooseTarget => Of("match.history.decision.choose_target"),
        DecisionKind.ChooseCard => Of("match.history.decision.choose_card"),
        DecisionKind.ChooseOne => Of("match.history.decision.choose_one"),
        DecisionKind.ChooseAmount => Of("match.history.decision.choose_amount"),
        DecisionKind.YesNo => Of("match.history.decision.yes_no"),
        DecisionKind.OrderCards => Of("match.history.decision.order_cards"),
        DecisionKind.SelectAttackers => Of("match.history.decision.select_attackers"),
        DecisionKind.SelectBlockers => Of("match.history.decision.select_blockers"),
        DecisionKind.ChooseReplacementEffect => Of("match.history.decision.choose_replacement"),
        DecisionKind.ChooseMode => Of("match.history.decision.choose_mode"),
        DecisionKind.AssignDamage => Of("match.history.decision.assign_damage"),
        DecisionKind.ChooseColor => Of("match.history.decision.choose_color"),
        DecisionKind.PayMana => Of("match.history.decision.pay_cost"),
        DecisionKind.ChooseBlockerPiles => Of("match.history.decision.blocker_piles"),
        _ => kind.ToString()
    };
}
