// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace TCGEngine.Core;

/// <summary>A presentation log entry with its original audience, separate from replay events.</summary>
public sealed record SnapshotViewLogLine(
    [property: JsonRequired, JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? Audience,
    [property: JsonRequired] string Message);

/// <summary>
/// A complete, restorable picture of a match at one point in time.
///
/// Rollback and reconnection are the same problem: something has to be able to put a match back
/// exactly as it was. Re-deriving that from the action log means re-running the rules, which is
/// sound but slow, needs the same card data and rules version, and fails outright if either has
/// changed. A snapshot has none of those dependencies: it is the state, not a recipe for it.
///
/// The cost is size. A snapshot of a game is a few kilobytes, which is nothing next to the
/// complexity of re-simulation, so the trade is obvious. It would not be if a game had thousands of
/// cards in play; the design notes say so where it matters rather than pretending otherwise.
/// </summary>
public sealed class MatchSnapshot
{
    /// <summary>Rules version the snapshot was taken under. Restoring under a different one is refused.</summary>
    public string RulesVersion { get; set; } = "0";

    /// <summary>Card-data version the snapshot was taken under.</summary>
    public string CardDataVersion { get; set; } = "0";

    public ulong Seed { get; set; }
    [JsonRequired, JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public RandomStreamState? RandomState { get; set; }
    [JsonRequired, JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public RandomStreamState? CoinRandomState { get; set; }

    public SnapshotState State { get; set; } = new();

    // ------------------------------------------------------------------ players

    public sealed class SnapshotState
    {
        public int TurnNumber { get; set; } = 1;
        public PlayerId ActivePlayer { get; set; }
        public PlayerId PriorityPlayer { get; set; }
        public string Phase { get; set; } = "Untap";
        public long LogicalTime { get; set; }
        public int NextTurnPlayerIndex { get; set; }
        public bool PriorityPassedTwice { get; set; }
        public PlayerId PriorityChainStart { get; set; }
        public bool SkipFirstDraw { get; set; }
        public PlayerId StartedWithPriority { get; set; }

        /// <summary>
        /// The turn order, as seat indices. Restored verbatim, because a game module owns rotation
        /// and a snapshot has to survive that module being absent.
        /// </summary>
        public List<int> TurnOrder { get; set; } = new();

        /// <summary>
        /// The teams that share turns (seat indices per team), or null when every player takes their
        /// own turns. Absent in every snapshot of a match without the option.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<List<int>>? TurnTeams { get; set; }

        public List<SnapshotPlayer> Players { get; set; } = new();
        public List<SnapshotCard> Cards { get; set; } = new();
        public List<SnapshotZone> Zones { get; set; } = new();
        public List<SnapshotStackEntry> Stack { get; set; } = new();

        /// <summary>
        /// The phase context, kept as JSON because it is a game module's own type.
        ///
        /// A core that could not restore it would produce a match that breaks in the middle of a
        /// combat step, so it is stored as data and handed back to the module verbatim. The module
        /// owns what it means; the core only carries it.
        /// </summary>
        public string? PhaseContextJson { get; set; }

        public List<SnapshotDecision> PendingDecisions { get; set; } = new();

        /// <summary>
        /// How many spells each player has cast this turn, by watcher, filter and turn.
        /// </summary>
        /// <remarks>
        /// In the snapshot because a rewind that lost it produces a game where a spell-count trigger
        /// triggers on the third spell of a turn - the count restarted, so the third spell looks like
        /// the first. 59 cards in the test collection listen for this number, and 19 of them are the
        /// same card.
        /// </remarks>
        public Dictionary<string, int> SpellCastCounts { get; set; } = new();

        /// <summary>
        /// The payments that were open when this snapshot was taken.
        /// </summary>
        /// <remarks>
        /// A snapshot that carried the stack but not the open questions would restore a match where a
        /// player is asked nothing and the card that asked waits forever. The stack is not the whole
        /// state of a spell that is resolving.
        /// </remarks>
        public List<SnapshotPayment> PendingPayments { get; set; } = new();

        /// <summary>Every payment answer given so far, by question id.</summary>
        /// <remarks>
        /// Carried because a question can be answered, rewound past, and answered again - and a
        /// restore that lost the first answer would have a card waiting on a question nobody is going
        /// to ask again.
        /// </remarks>
        public List<SnapshotPaymentAnswer> PaymentAnswers { get; set; } = new();

        /// <summary>Counter for the next card id, so a restored match never reuses an id.</summary>
        public long NextCardId { get; set; }

        /// <summary>Counter for the next event id, for the same reason.</summary>
        public long NextEventId { get; set; }

        /// <summary>
        /// The event log. Kept, not just counted, because a restored match has to produce a replay
        /// whose fingerprint matches the original - a client that reconnects mid-match expects the
        /// same history, not a fresh one.
        /// </summary>
        public List<string> EventLines { get; set; } = new();

        /// <summary>Audience-tagged presentation history; null on older snapshots or when empty.</summary>
        public List<SnapshotViewLogLine>? ViewLogLines { get; set; }

        /// <summary>
        /// The recent coin flips and die rolls every seat's view shows (<see cref="MatchState.RandomOutcomes"/>),
        /// oldest first; null when the match has not thrown, so a match without chance writes the snapshot it
        /// always wrote.
        /// </summary>
        /// <remarks>
        /// Presentation of draws the rules already made, so no rules-version marker guards it: a reader without the
        /// field restores the same game and only shows no recent throws.
        /// </remarks>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<SnapshotRandomOutcome?>? RandomOutcomes { get; set; }

        /// <summary>
        /// How many entries the replay log held when this snapshot was taken.
        ///
        /// Stored explicitly rather than derived from <see cref="EventLines"/>. Those are two
        /// different logs: the event log records what the rules did, the replay log records what
        /// players chose, and a single card can be both one event and three entries (a play, a
        /// decision, an answer). Deriving one from the other cuts the replay in the wrong place, and
        /// the symptom - a replay that is quietly missing its tail - is very hard to notice.
        /// </summary>
        public int ReplayEntryCount { get; set; }

        /// <summary>
        /// The id counters for abilities, stack items and decisions.
        ///
        /// Stored for the same reason as the card and event counters: a restored match that keeps
        /// counting up is not the match that was rolled back, it merely looks like it. A stack item is
        /// identified by its id, so a re-used number is not a cosmetic difference either.
        /// </summary>
        public long NextAbilityId { get; set; } = 1;

        public long NextStackId { get; set; } = 1;

        public long NextDecisionId { get; set; } = 1;

        /// <summary>
        /// Counters owned by the game module, by name.
        ///
        /// Opaque to the core on purpose: a snapshot has to carry whatever the module needs to
        /// continue its own numbering, and the core has no way to know which numbers that is.
        /// </summary>
        public Dictionary<string, long> ModuleCounters { get; set; } = new();
    }

    public sealed class SnapshotPlayer
    {
        public int Id { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public int Life { get; set; }
        public int StartingLife { get; set; }
        public Dictionary<string, int> Resources { get; set; } = new();
        public bool LostByDeckOut { get; set; }
        public int FatigueDamage { get; set; }
        public bool HasLost { get; set; }
        public string? LossReason { get; set; }

        /// <summary>
        /// The promises this player is holding, so a rollback restores them.
        /// </summary>
        /// <remarks>
        /// A rollback to a turn before a card resolved has to bring back the draw that card promised,
        /// or the restored match looks right and behaves differently from the one it replaced. That
        /// is the whole point of a rollback, and it is why this is state rather than something the
        /// rules module keeps to itself.
        /// </remarks>
        public List<DelayedEffect> Delayed { get; set; } = new();
    }

    public sealed class SnapshotCard
    {
        public long Id { get; set; }
        public string DefinitionId { get; set; } = string.Empty;
        public ZoneId Zone { get; set; }
        public PlayerId Owner { get; set; }
        public PlayerId Controller { get; set; }
        public bool IsFaceDown { get; set; }
        public bool IsTapped { get; set; }
        /// <summary>Phased out (CR 702.26); absent (false) in older files.</summary>
        public bool PhasedOut { get; set; }
        /// <summary>Text-changing substitutions on this card ("from&gt;to"); absent in older files.</summary>
        public List<string> TextReplacements { get; set; } = [];
        public bool IsToken { get; set; }

        /// <summary>The copy's finish (<see cref="CardInstance.Finish"/>); absent for an ordinary copy and in older files.</summary>
        public string? Finish { get; set; }
        public bool HasSummoningSickness { get; set; }
        public int TurnEnteredPlay { get; set; }
        public int Damage { get; set; }

        /// <summary>
        /// The card's own state flags (<see cref="CardInstance.Tags"/>), carried so a restored match
        /// holds the facts a module wrote onto the card itself.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>Why this row was missing and why it is added rather than worked around.</b> A module
        /// that has no state of its own for a fact has to write the fact onto the card, and the core
        /// already offers that place: <see cref="CardInstance.Tags"/>. A module can store a
        /// card's battle position there, because "face-down" answers
        /// "may you see it" and not "which way does it face" — and position is a fact that has to
        /// travel: a set monster is flipped by an attack, and a monster turned back to Attack
        /// Position may attack next turn. Before this field, a save/restore or a rollback restored
        /// the card face-down but standing in Attack Position, so the restored duel read the wrong
        /// number for a blocker and let a card attack that could not. Every writer of that tag was
        /// affected: the Normal Set, a Defense Position Special Summon, and a monster turning itself
        /// face-down.
        /// </para>
        /// <para>
        /// <b>Strictly additive, and old files keep their meaning.</b> The list defaults to empty,
        /// so a snapshot written before this field exists deserializes to no tags and behaves
        /// exactly as it did — never worse, and never guessed at. No version moved: the snapshot
        /// guard is <see cref="MatchSnapshot.RulesVersion"/> / <see cref="MatchSnapshot.CardDataVersion"/>
        /// string identity (a mismatch is refused outright), not a field-list schema, so an optional
        /// extra field cannot smuggle an unreadable file past it and a bump would only invalidate
        /// saved matches that still read correctly.
        /// </para>
        /// </remarks>
        public List<string> Tags { get; set; } = new();

        /// <summary>
        /// Damage prevented and not yet used (CR 615).
        /// </summary>
        /// <remarks>
        /// Part of the state, not module bookkeeping. A rollback that restored a match without it
        /// would restore a game in which a block that was lethal before the shield is lethal after
        /// it - the two matches look identical and one of them is wrong.
        /// </remarks>
        public int PreventedDamage { get; set; }

        public List<SnapshotCounter> Counters { get; set; } = new();
        public List<SnapshotStatModifier> StatModifiers { get; set; } = new();

        /// <summary>
        /// "Until end of turn" effects on this card, with the turn each expires on.
        /// </summary>
        /// <remarks>
        /// In the snapshot because it is part of the state, not part of the module. A rollback into
        /// the middle of a turn in which a player had cast a buff would otherwise restore a match
        /// that looks right and behaves differently from the one that was rolled back - the restored
        /// permanents would have lost an ability they still had.
        /// </remarks>
        public List<SnapshotTurnBound> TurnBound { get; set; } = new();
        public PlayerId AttackingPlayer { get; set; }
        public bool IsAttacking { get; set; }
        public bool HasBeenBlocked { get; set; }

        /// <summary>Ordered reciprocal combat relationships, for attackers and blockers alike.</summary>
        public List<long> BlockedBy { get; set; } = new();

        /// <summary>
        /// The permanent this card is attached to, for an aura or an equipment.
        /// </summary>
        /// <remarks>
        /// Part of the state, not module bookkeeping, and missing until a retargeting test rewound a
        /// match and found the auras floating. 123 aura cards in the test collection, and a rollback
        /// left every one of them unattached: the aura was on the battlefield, its host was on the
        /// battlefield, and the +1/+1 it printed was gone with nothing in the state to explain it.
        /// </remarks>
        public long? AttachedTo { get; set; }
    }

    public sealed record SnapshotCounter(string Type, int Amount);

    /// <summary>Mirrors <see cref="TurnBoundEffect"/>: a keyword granted for a bounded number of turns.</summary>
    /// <summary>
    /// Mirrors <see cref="TurnBoundEffect"/>. <c>ExpiresOnTurn</c> is nullable for the same reason
    /// it is there: null is "does not stop on a turn boundary", which is a different rule from any
    /// number, and a snapshot that could not hold it would have to invent one.
    /// </summary>
    /// <remarks>
    /// The JSON shape gains a field that may be null. That is additive: a replay written before
    /// this change has no such field, and a null field and a missing field deserialize to the same
    /// thing here, so old replays still load. It is the one direction of change that is safe, and
    /// it is why this is a nullable int rather than a second record.
    /// </remarks>
    public sealed record SnapshotTurnBound(string Kind, string? Keyword, int? ExpiresOnTurn)
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ObjectEffectBinding? Objects { get; init; }
        public TurnBoundEffect ToEffect() => new(Kind, Keyword, ExpiresOnTurn) { Objects = Objects };
    }

    /// <summary>Mirrors <see cref="StatModifier"/>, which is keyed by stat name rather than a power/toughness pair.</summary>
    public sealed record SnapshotStatModifier(string Stat, int Delta, string Source, int DurationTurns);

    public sealed class SnapshotZone
    {
        public ZoneKind Kind { get; set; }
        public PlayerId? Owner { get; set; }

        /// <summary>
        /// Which of several identical slots this is. Zero for every zone that is not a counted
        /// field slot, which is all of them in a game that has no field with a limit.
        /// </summary>
        /// <remarks>
        /// Added with a zero default on purpose: a replay written before slotted zones existed has no
        /// slot in its JSON, and it deserializes to 0, which is where its cards already were.
        /// Without this the restore would collapse every counted zone onto slot 0 on the first
        /// rollback - five slotted zones becoming one, with four of them emptied and no error
        /// anywhere, because the zone still existed and still accepted cards.
        /// </remarks>
        public int Slot { get; set; }

        public List<long> Order { get; set; } = new();
    }

    public sealed class SnapshotStackEntry
    {
        public long Id { get; set; }
        public long SourceCard { get; set; }
        public long Ability { get; set; }
        public string Description { get; set; } = string.Empty;
        public PlayerId Controller { get; set; }

        /// <summary>The resolution, as JSON. It is an effect graph, not a value.</summary>
        /// <remarks>
        /// <para>
        /// The ability is stored beside this and not inside it, because
        /// <c>AbilityResolution.Ability</c> is an <c>ICardAbility</c> and the serializer cannot
        /// construct an interface. Putting it in the same object made every stack entry unreadable,
        /// which is invisible until a restore is asked what the stack holds - and the answer was
        /// always "nothing", because the stack was never restored at all.
        /// </para>
        /// <para>
        /// Read back through <c>IGameRules.ParseCardAbility</c>, for the same reason the phase
        /// context is: the ability is the game module's own object.
        /// </para>
        /// </remarks>
        public string ResolutionJson { get; set; } = "null";

        /// <summary>The ability, as JSON, read back by the game module.</summary>
        public string AbilityJson { get; set; } = "null";

        /// <summary>
        /// Whether this item has been countered and is waiting to leave the stack (CR 608.2b).
        /// </summary>
        /// <remarks>
        /// A countered item is removed from the stack, and its card goes to the graveyard, when the
        /// next player receives priority - not at the moment it is countered. Until then it sits on
        /// the stack as countered, and a rollback that lost the flag left it sitting there as
        /// live: the spell resolved after a rewind that had already answered it. The flag is
        /// therefore part of the state, and its absence was a rule violation rather than a missing
        /// convenience.
        /// </remarks>
        public bool Countered { get; set; }
        /// <summary>Preserves actual stack-object kind; legacy snapshots default to Spell.</summary>
        public StackItemKind Kind { get; set; } = StackItemKind.Spell;
    }

    public sealed class SnapshotDecision
    {
        public long Id { get; set; }
        public PlayerId Player { get; set; }
        public string Kind { get; set; } = string.Empty;
        public string Prompt { get; set; } = string.Empty;
        public int MinSelections { get; set; }
        public int MaxSelections { get; set; }
        public string OptionsJson { get; set; } = "[]";
        public string? AbilityId { get; set; }
        public bool RequiresOrdering { get; set; }
        public ZoneId? MoveToZone { get; set; }
        public bool TapOnArrival { get; set; }
    }

}


/// <summary>
/// One open payment question, as a snapshot carries it.
/// </summary>
/// <remarks>
/// The id is a long and the players a <see cref="PlayerId"/> because the surrounding snapshot
/// already does that, and a snapshot type that renumbers its own fields is one whose old files
/// no longer load. PlayerId is a record struct over a long, so it serialises as a number here
/// without this class needing to know.
/// </remarks>
/// <summary>One given answer to a payment question.</summary>
public sealed class SnapshotPaymentAnswer
{
    public long DecisionId { get; set; }
    public bool Paid { get; set; }
}

/// <summary>One recent coin flip or die roll, as a snapshot carries it (see <see cref="RandomOutcomeView"/>).</summary>
/// <remarks>
/// Its own row rather than the view record, so the snapshot format does not move when the view contract does.
/// The player is a seat index like every other row; the restore refuses a row that names no seat.
/// </remarks>
public sealed class SnapshotRandomOutcome
{
    public long Sequence { get; set; }
    public int Who { get; set; }
    public RandomOutcomeKind Kind { get; set; }
    public int Sides { get; set; }
    public List<int>? Results { get; set; }
    public string? Why { get; set; }

    internal static SnapshotRandomOutcome From(RandomOutcomeView view) => new()
    {
        Sequence = view.Sequence,
        Who = view.Who.Value,
        Kind = view.Kind,
        Sides = view.Sides,
        Results = view.Results.ToList(),
        Why = view.Why,
    };

    /// <summary>The view record, or null for a null row; a missing list or reason stays missing for the check.</summary>
    internal static RandomOutcomeView? ToView(SnapshotRandomOutcome? row) => row is null
        ? null
        : new RandomOutcomeView(row.Sequence, new PlayerId(row.Who), row.Kind, row.Sides,
            row.Results is null ? null! : Array.AsReadOnly(row.Results.ToArray()), row.Why!);
}

public sealed class SnapshotPayment
{
    public long DecisionId { get; set; }
    public long Player { get; set; }
    public int Amount { get; set; }
    public string Description { get; set; } = string.Empty;

    /// <summary>Which resolution is waiting for this answer.</summary>
    public long ResolutionId { get; set; }
}

/// <summary>
/// Captures and restores a <see cref="MatchState"/>.
///
/// The state is captured by reading it, never by cloning a live object graph, because a live graph
/// carries locks, caches and back-references that a copy would either deadlock on or silently share.
/// Everything here is plain data that survives a process restart, which is what makes it usable for
/// reconnection as well as rollback.
/// </summary>
public static class MatchSnapshotter
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters =
        {
            new JsonStringEnumConverter(),
        },
    };

    /// <summary>Takes a snapshot of the current state.</summary>
    public static MatchSnapshot Capture(MatchEngine engine)
    {
        ArgumentNullException.ThrowIfNull(engine);

        var state = engine.State;
        var snapshot = new MatchSnapshot
        {
            CardDataVersion = engine.CardDataVersion,
            Seed = engine.Seed,
            RandomState = RandomStreamState.Capture(engine.Rng),
        };
        if (snapshot.RandomState is not null)
            snapshot.CoinRandomState = CoinTosser.CaptureRandomState(engine.Runtime);

        var target = snapshot.State;
        target.TurnNumber = state.TurnNumber;
        target.ActivePlayer = state.ActivePlayer;
        target.PriorityPlayer = state.PriorityPlayer;
        target.Phase = state.Phase;
        target.LogicalTime = state.LogicalTime;
        target.NextTurnPlayerIndex = state.NextTurnPlayerIndex;
        target.PriorityPassedTwice = state.PriorityPassedTwice;
        target.PriorityChainStart = state.PriorityChainStart;
        target.SkipFirstDraw = state.SkipFirstDraw;
        target.StartedWithPriority = state.StartedWithPriority;
        target.TurnOrder.AddRange(state.TurnOrder.Select(p => p.Value));
        target.TurnTeams = state.TurnTeams?.Select(team => team.Select(p => p.Value).ToList()).ToList();

        foreach (var player in state.Players)
        {
            var entry = new MatchSnapshot.SnapshotPlayer
            {
                Id = player.Id.Value,
                DisplayName = player.DisplayName,
                Life = player.Life,
                StartingLife = player.StartingLife,
                LostByDeckOut = player.LostByDeckOut,
                FatigueDamage = player.FatigueDamage,
                HasLost = player.HasLost,
                LossReason = player.LossReason,
            };

            foreach (var (key, amount) in player.Resources.Amounts)
                entry.Resources[key] = amount;

            entry.Delayed.AddRange(player.Delayed);

            target.Players.Add(entry);
        }

        foreach (var card in state.Cards.All().OrderBy(c => c.Id.Value))
        {
            var entry = new MatchSnapshot.SnapshotCard
            {
                Id = card.Id.Value,
                DefinitionId = card.DefinitionId,
                Zone = card.Zone,
                Owner = card.Owner,
                Controller = card.Controller,
                IsFaceDown = card.IsFaceDown,
                IsTapped = card.IsTapped,
                PhasedOut = card.PhasedOut,
                TextReplacements = card.TextReplacements.ToList(),
                IsToken = card.IsToken,
                Finish = card.Finish.Length > 0 ? card.Finish : null,
                HasSummoningSickness = card.HasSummoningSickness,
                TurnEnteredPlay = card.TurnEnteredPlay,
                Damage = card.Damage,
                PreventedDamage = card.PreventedDamage,
                AttackingPlayer = card.AttackingPlayer,
                IsAttacking = card.IsAttacking,
                HasBeenBlocked = card.HasBeenBlocked,
                BlockedBy = card.BlockedBy.Select(id => id.Value).ToList(),
                AttachedTo = card.AttachedTo?.Value,
            };

            entry.Counters.AddRange(card.Counters.Select(c => new MatchSnapshot.SnapshotCounter(c.Type, c.Amount)));

            // Sorted, because a HashSet's enumeration order is not part of the state: a snapshot
            // that stored it as it came out would write different bytes for the same match, and the
            // replay fingerprint that guards every rules change would move on a coin flip.
            entry.Tags.AddRange(card.Tags.Order(StringComparer.Ordinal));
            entry.StatModifiers.AddRange(card.StatModifiers.Select(
                s => new MatchSnapshot.SnapshotStatModifier(s.Stat, s.Delta, s.Source, s.DurationTurns)));
            entry.TurnBound.AddRange(card.TurnBound.Select(
                e => new MatchSnapshot.SnapshotTurnBound(e.Kind, e.Keyword, e.ExpiresOnTurn) { Objects = e.Objects }));

            target.Cards.Add(entry);
        }

        // Sorted for the same reason as the cards: a dictionary's enumeration order is not part of
        // the state, so a snapshot must not depend on it.
        //
        // The slot is deliberately NOT part of the sort key. Adding it here is deterministic and
        // looks like an improvement, and it changed the order in which zones are enumerated - which
        // is the order a rules module walks when it picks the next thing to do, so every bot's
        // choices shifted with it. A test with a fixed seed that counts land activations went from
        // 68 to 49 and failed against a threshold of 50: a number that was never about zones.
        //
        // Leaving it out costs that two counted zones with the same kind and owner come out in
        // dictionary order, which is stable within a process and stable across a replay because the
        // order is rebuilt from the same JSON. Ordering by slot buys tidiness in the file and costs
        // reproducibility of behaviour, and only one of those is a promise the engine made.
        foreach (var zone in state.Zones
            .OrderBy(z => (int)z.Kind)
            .ThenBy(z => z.Id.Owner?.Value ?? int.MaxValue))
        {
            var entry = new MatchSnapshot.SnapshotZone
            {
                Kind = zone.Id.Kind,
                Owner = zone.Id.Owner,
                Slot = zone.Id.Slot,
            };

            entry.Order.AddRange(zone.Order.Select(c => c.Value));
            target.Zones.Add(entry);
        }

        foreach (var item in state.Stack)
        {
            target.Stack.Add(new MatchSnapshot.SnapshotStackEntry
            {
                Id = item.Id.Value,
                SourceCard = item.SourceCard.Value,
                Ability = item.Ability.Value,
                Description = item.Description,
                Controller = item.Controller,
                ResolutionJson = ResolutionSerializer.SerializeResolution(item.Resolution, Options),
                AbilityJson = ResolutionSerializer.SerializeAbility(item.Resolution.Ability, Options),
                Countered = item.Countered,
                Kind = item.Kind,
            });
        }

        foreach (var (key, count) in state.SpellCastCounts)
            target.SpellCastCounts[key] = count;

        foreach (var (id, paid) in state.PaymentAnswers)
        {
            target.PaymentAnswers.Add(new SnapshotPaymentAnswer
            {
                DecisionId = id.Value,
                Paid = paid,
            });
        }

        foreach (var (id, payment) in state.PendingPayments)
        {
            target.PendingPayments.Add(new SnapshotPayment
            {
                DecisionId = id.Value,
                Player = payment.Player.Value,
                Amount = payment.Amount,
                Description = payment.Description,
                ResolutionId = payment.ResolutionId,
            });
        }

        foreach (var decision in state.PendingDecisions)
        {
            target.PendingDecisions.Add(new MatchSnapshot.SnapshotDecision
            {
                Id = decision.Id.Value,
                Player = decision.Player,
                Kind = decision.Kind.ToString(),
                Prompt = decision.Prompt,
                MinSelections = decision.MinSelections,
                MaxSelections = decision.MaxSelections,
                OptionsJson = JsonSerializer.Serialize(decision.Options, Options),
                AbilityId = decision.AbilityId,
                RequiresOrdering = decision.RequiresOrdering,
                MoveToZone = decision.MoveToZone,
                TapOnArrival = decision.TapOnArrival,
            });
        }

        target.PhaseContextJson = state.PhaseContext is null
            ? null
            : JsonSerializer.Serialize(state.PhaseContext, state.PhaseContext.GetType(), Options);

        target.ReplayEntryCount = engine.SubmittedActionCount;
        target.NextAbilityId = engine.PeekNextAbilityId;
        target.NextStackId = engine.PeekNextStackId;
        target.NextDecisionId = engine.PeekNextDecisionId;

        // Whatever the module counts, it counts in its own numbers. The core stores what it is given
        // and hands it back; it does not guess which numbers a game uses.
        foreach (var (name, value) in engine.Rules.CounterValues(state))
            target.ModuleCounters[name] = value;

        // The event log travels with the snapshot. A restored match that lost its history would
        // produce a replay with a different fingerprint, which is the one property a replay must have.
        target.EventLines.AddRange(engine.Fingerprint());
        // Empty presentation metadata must not change a legacy snapshot's otherwise identical state.
        var viewLog = state.ViewLogLines;
        target.ViewLogLines = viewLog.Count > 0 ? viewLog.ToList() : null;
        // The same rule for the throws every view shows: absent until the match has thrown.
        var outcomes = state.RandomOutcomes.Recent;
        target.RandomOutcomes = outcomes.Count > 0 ? outcomes.Select(SnapshotRandomOutcome.From).ToList<SnapshotRandomOutcome?>() : null;

        // A removed card can still be referenced by game-module state (e.g. a waiting trigger).
        // Preserve the allocator rather than recomputing it from the remaining registry and stack.
        var nextRegisteredCardId = target.Cards.Count == 0 ? 1 : target.Cards.Max(c => c.Id) + 1;
        target.NextCardId = NextCardIdAfterStackSources(Math.Max(state.NextCardId, nextRegisteredCardId), target.Stack);

        // The event counter cannot be derived from the log either. A restore
        // brings the log back as lines, not as typed events, so taking the maximum over Events would
        // return zero and the next event would reuse an id that already appears in the recorded
        // history - two different events sharing an id in a replay. The counter is therefore read
        // from the state itself.
        target.NextEventId = state.NextEventId;

        snapshot.RulesVersion = SnapshotRulesVersion(engine.Rules.RulesVersion, target);
        return snapshot;
    }

    // Old readers ignore the Objects field but already reject unknown RulesVersion values.
    // Require the marker only while the snapshot contains a binding those readers would lose.
    private static string SnapshotRulesVersion(string rulesVersion, MatchSnapshot.SnapshotState state) =>
        (state?.Cards?.Any(card => card?.TurnBound?.Any(effect => effect?.Objects is not null) == true) == true
            ? rulesVersion + "+object-bound-effects"
            : rulesVersion)
        // An old reader would drop the teams that share turns and restore a different game.
        + (state?.TurnTeams is not null ? "+shared-team-turns" : string.Empty);

    internal static long NextCardIdAfterStackSources(long nextId, IReadOnlyList<MatchSnapshot.SnapshotStackEntry> stack)
    {
        foreach (var entry in stack)
            if (entry.SourceCard >= nextId && entry.SourceCard < int.MaxValue)
                nextId = entry.SourceCard + 1;
        return nextId;
    }

    /// <summary>
    /// Restores a snapshot that <see cref="Capture"/> took in this process from an engine of the same rules and card
    /// data, without the rules module's validation of its contents.
    /// </summary>
    /// <remarks>
    /// For a sandbox that is put back on its own captures many times per decision (the lookahead bot). The module
    /// validation is for snapshots from outside - a file, a client, another build - and in a late-game position it cost
    /// up to a second per restore in a large rules module (<c>TryValidateSnapshotDecisions</c>); a capture of a live engine passed
    /// every rule the moment it was taken. Versions, random stream and phase context are still checked and read as
    /// <see cref="TryRestore"/> does. Never use it for a snapshot that came from anywhere else.
    /// </remarks>
    public static bool TryRestoreCaptured(MatchEngine engine, MatchSnapshot snapshot, out string? error)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(snapshot);
        error = null;
        if (!string.Equals(snapshot.RulesVersion, SnapshotRulesVersion(engine.Rules.RulesVersion, snapshot.State), StringComparison.Ordinal)
            || !string.Equals(snapshot.CardDataVersion, engine.CardDataVersion, StringComparison.Ordinal))
        {
            error = "The snapshot was taken under other rules or card data.";
            return false;
        }
        if (engine.Rng is not DeterministicRandom random || snapshot.RandomState is not { } randomState
            || !randomState.ValidFor(random.Label))
        {
            error = "The snapshot random state is missing, invalid or incompatible.";
            return false;
        }
        IPhaseContext? phaseContext = null;
        if (snapshot.State.PhaseContextJson is not null)
        {
            try
            {
                phaseContext = engine.Rules.ParsePhaseContext(snapshot.State.PhaseContextJson);
            }
            catch (Exception exception) when (exception is JsonException or InvalidOperationException
                or FormatException or ArgumentException or OverflowException)
            {
                error = "The snapshot phase context could not be read: " + exception.Message;
                return false;
            }
        }
        engine.RestoreState(snapshot, phaseContext);
        return true;
    }

    /// <summary>
    /// Puts a snapshot back into the engine.
    ///
    /// The engine's own configuration is left alone: a snapshot restores a *match*, not the rules
    /// that run it, and swapping the rules out from under a running match would be a different
    /// operation with a different name.
    /// </summary>
    public static bool TryRestore(MatchEngine engine, MatchSnapshot snapshot, out string? error)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(snapshot);

        error = null;

        var requiredRulesVersion = SnapshotRulesVersion(engine.Rules.RulesVersion, snapshot.State);
        if (!string.Equals(snapshot.RulesVersion, requiredRulesVersion, StringComparison.Ordinal))
        {
            error = $"The snapshot was taken under rules version {snapshot.RulesVersion}; "
                + (requiredRulesVersion == engine.Rules.RulesVersion
                    ? $"this engine is {requiredRulesVersion}."
                    : $"this engine requires {requiredRulesVersion} for these snapshot contents.");

            return false;
        }

        if (!string.Equals(snapshot.CardDataVersion, engine.CardDataVersion, StringComparison.Ordinal))
        {
            error = $"The snapshot was taken against card data {snapshot.CardDataVersion}; "
                + $"this engine is {engine.CardDataVersion}.";

            return false;
        }

        // A seed cannot reconstruct a consumed stream. Refuse legacy/unknown state before mutation.
        if (engine.Rng is not DeterministicRandom random || snapshot.RandomState is not { } randomState
            || !randomState.ValidFor(random.Label)
            || snapshot.CoinRandomState is { } coinState && !CoinTosser.ValidRandomState(coinState, random.Label))
        {
            error = "The snapshot random state is missing, invalid or incompatible.";
            return false;
        }

        // Explicit JSON null is not the empty relationship list used by an unblocked card.
        // Refuse it before RestoreState clears the destination rather than losing combat state.
        if (snapshot.State.Cards.Any(card => card.BlockedBy is null))
        {
            error = "The snapshot contains a null combat relationship list.";
            return false;
        }

        // The same rule for the same shape of mistake: an ABSENT card-tag list is an old file, and
        // means no tags. An explicit null is a corrupt row, and the restore would otherwise throw
        // its way through a match it was asked to refuse.
        if (snapshot.State.Cards.Any(card => card.Tags is null))
        {
            error = "The snapshot contains a null card tag list.";
            return false;
        }

        if (snapshot.State.ViewLogLines?.Any(line => line is null || line.Message is null) == true)
        {
            error = "The snapshot contains an invalid view log entry.";
            return false;
        }

        // Reconstruction consumes the original rows after clearing the destination.
        if (snapshot.State.PaymentAnswers is null || snapshot.State.PaymentAnswers.Any(answer => answer is null))
        {
            error = "The snapshot contains an invalid payment answer list.";
            return false;
        }

        // Owner/controller identities must resolve before RestoreState clears the live match.
        // Historical departed seats remain valid references; an unknown participant does not.
        var seats = snapshot.State.Players.Select(player => new PlayerId(player.Id)).ToHashSet();
        if (snapshot.State.Cards.Any(card => !seats.Contains(card.Owner) || !seats.Contains(card.Controller)))
        {
            error = "The snapshot contains an unknown card participant.";
            return false;
        }

        // Every seat's view would show these throws as the rules' own; a list this engine cannot have written
        // (an unknown seat, a face off the die, a sequence that goes back, more than the feed keeps) is refused
        // before the live match is cleared.
        if (snapshot.State.RandomOutcomes is { } outcomes
            && !RandomOutcomeLog.IsValidHistory(outcomes.Select(SnapshotRandomOutcome.ToView).ToArray(), seats))
        {
            error = "The snapshot contains an invalid coin flip or die roll.";
            return false;
        }

        if (!engine.Rules.TryValidateCounters(snapshot.State.ModuleCounters, out error))
            return false;

        // Everything above is about the shape of the snapshot. This is about its contents. The stack
        // goes first because it is the narrower claim: a damaged stack entry has its own diagnostic,
        // and reporting "a card outside the domain" for a snapshot whose stack cannot be read would
        // name the wrong thing. Both are refusals before any state is cleared.
        if (!engine.Rules.TryValidateSnapshotStack(snapshot.State.Stack, out error))
            return false;

        if (snapshot.State.Stack is null || snapshot.State.Stack.Any(entry => entry is null || !Enum.IsDefined(entry.Kind)))
        {
            error = "The snapshot contains an unknown stack-object kind.";
            return false;
        }

        if (!engine.Rules.TryValidateSnapshotDecisions(snapshot.State, out error))
            return false;

        try
        {
            foreach (var entry in snapshot.State.Stack)
            {
                var resolution = ResolutionSerializer.DeserializeResolution(entry.ResolutionJson, Options);
                if (resolution is not null && resolution.PlayerTargets.Any(player => !seats.Contains(player)))
                {
                    error = "The snapshot contains invalid resolution player targets.";
                    return false;
                }
                if (resolution?.SuspendedDecisionId is <= 0)
                {
                    error = "The snapshot contains an invalid suspended resolution decision.";
                    return false;
                }
            }
        }
        catch (JsonException)
        {
            // Never let unreadable target intent fall through to an empty placeholder resolution.
            error = "The snapshot contains invalid resolution player targets.";
            return false;
        }


        // The module owns the phase-context format, so only it can say whether this one is readable
        // - but it used to be asked *after* RestoreState had cleared the destination. A parser that
        // rejects malformed data then threw out of TryRestore while the target engine was already
        // half rebuilt: cards, zones, turn, counters and event ids belonged to the snapshot, the
        // replay was trimmed, and the caller got an exception instead of a refusal.
        //
        // So the context is parsed here, exactly once, while the destination is still untouched, and
        // handed to the restore. Parsing is a read of the snapshot JSON alone (every module parser is
        // a deserializer over that text), which is what makes moving it ahead of the mutation safe;
        // a parser that started consulting restored counters would have to be re-examined.
        IPhaseContext? phaseContext = null;
        if (snapshot.State.PhaseContextJson is not null)
        {
            try
            {
                phaseContext = engine.Rules.ParsePhaseContext(snapshot.State.PhaseContextJson);
            }
            catch (Exception exception) when (exception is JsonException or InvalidOperationException
                or FormatException or ArgumentException or OverflowException)
            {
                // Expected-data failures only: a module that throws one of these is refusing the
                // snapshot's contents, not reporting a defect in the engine.
                error = "The snapshot phase context could not be read: " + exception.Message;
                return false;
            }
        }

        // Keep the module's admitted-domain check before every destination mutation, but after the
        // narrower payload/phase diagnostics. Both modules' refusal guarantees must survive integration.
        if (!engine.Rules.TryValidateSnapshotCards(snapshot.State.Cards, out error))
            return false;

        engine.RestoreState(snapshot, phaseContext);
        return true;
    }
}


/// <summary>
/// A resolution, with its ability written separately so that the read-back can ask the game module
/// for it.
/// </summary>
public static class ResolutionSerializer
{
    /// <summary>Reads all player-target aliases before reconstructing the positional payload.</summary>
    public static PlainResolution? DeserializeResolution(string json, JsonSerializerOptions options)
    {
        if (string.IsNullOrWhiteSpace(json)) throw new JsonException("Invalid resolution payload.");
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind == JsonValueKind.Null) return null;
        if (document.RootElement.ValueKind != JsonValueKind.Object)
            throw new JsonException("Invalid resolution payload.");
        var targets = PlayerTargetReader.Read(document.RootElement);
        var plain = JsonSerializer.Deserialize<PlainResolution>(json, options);
        return plain is null ? null : plain with { PlayerTargets = targets };
    }

    /// <summary>Writes the resolution, or "null" when there is none.</summary>
    public static string SerializeResolution(AbilityResolution? resolution, JsonSerializerOptions options) =>
        resolution is null
            ? "null"
            : JsonSerializer.Serialize(new PlainResolution(
                resolution.Id,
                resolution.Source,
                resolution.Controller,
                resolution.Targets,
                resolution.ChosenModes,
                resolution.StackTargets,
                resolution.Log) { EventController = resolution.EventController, TriggerObject = resolution.TriggerObject, PlayerTargets = resolution.PlayerTargets, SuspendedDecisionId = resolution.SuspendedDecision?.Value }, options);

    /// <summary>Writes the ability, or "null" when there is none.</summary>
    public static string SerializeAbility(ICardAbility? ability, JsonSerializerOptions options) =>
        ability is null
            ? "null"
            : JsonSerializer.Serialize(ability, ability.GetType(), options);

    /// <summary>
    /// The resolution without its ability, which is the part a core can hold on its own.
    /// </summary>
    /// <remarks>
    /// A separate shape and not a subclass, because the ability is the only thing that needs a
    /// module to rebuild it - the ids, the controller, the targets and the stack targets are all
    /// values the core already understands.
    /// </remarks>
    public sealed record PlainResolution(
        AbilityInstanceId Id,
        CardInstanceId Source,
        PlayerId Controller,
        IReadOnlyList<CardInstanceId> Targets,
        IReadOnlyList<string> ChosenModes,
        IReadOnlyList<StackItemId> StackTargets,
        IReadOnlyList<string> Log)
    {
        /// <summary>Absent in historical snapshots; does not change the positional constructor.</summary>
        [JsonConverter(typeof(PlayerTargetListJsonConverter))]
        public IReadOnlyList<PlayerId> PlayerTargets { get; init; } = Array.Empty<PlayerId>();

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public EventController? EventController { get; init; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ObjectIncarnation? TriggerObject { get; init; }

        /// <summary>Absent when no effect has explicitly suspended this resolution.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public long? SuspendedDecisionId { get; init; }
    }
}

/// <summary>
/// The on-disk form of a snapshot.
///
/// Separate from <c>ReplayJson</c> on purpose. A replay is a log of decisions - small, appendable,
/// meant to be shared. A snapshot is a whole state, tied to one rules version and one engine, and is
/// only ever read back by the thing that wrote it. Mixing them would mean one file format with two
/// incompatible lifecycles, and a replay reader that could load a state - the same mistake in the other
/// direction, the one the action reader already made once.
/// </summary>
public static class SnapshotJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string Serialize(MatchSnapshot snapshot) =>
        JsonSerializer.Serialize(snapshot, Options);

    public static MatchSnapshot? Deserialize(string json) =>
        JsonSerializer.Deserialize<MatchSnapshot>(json, Options);

    /// <summary>
    /// Reads a snapshot, or says why it could not be read.
    ///
    /// Truncated and hand-edited files are the normal case for a file a human can reach, and a
    /// deserializer that returns null for both "empty" and "corrupt" forces the caller to guess. A
    /// failed read is reported, not guessed at.
    /// </summary>
    public static bool TryDeserialize(string json, out MatchSnapshot? snapshot, out string? error)
    {
        snapshot = null;
        error = null;

        if (string.IsNullOrWhiteSpace(json))
        {
            error = "The snapshot file is empty.";
            return false;
        }

        try
        {
            snapshot = JsonSerializer.Deserialize<MatchSnapshot>(json, Options);
        }
        catch (JsonException e)
        {
            error = $"The snapshot is not valid JSON: {e.Message}";
            return false;
        }

        if (snapshot is null || snapshot.State is null)
        {
            error = "The snapshot is missing its state.";
            return false;
        }

        return true;
    }

    /// <summary>Writes a snapshot, creating the directory if it does not exist.</summary>
    public static void Save(MatchSnapshot snapshot, string path)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        File.WriteAllText(path, Serialize(snapshot));
    }

    /// <summary>Reads a snapshot from disk, or says why it could not be read.</summary>
    public static bool TryLoad(string path, out MatchSnapshot? snapshot, out string? error)
    {
        snapshot = null;

        if (string.IsNullOrWhiteSpace(path))
        {
            error = "No snapshot path was given.";
            return false;
        }

        if (!File.Exists(path))
        {
            error = $"There is no snapshot at {path}.";
            return false;
        }

        try
        {
            return TryDeserialize(File.ReadAllText(path), out snapshot, out error);
        }
        catch (IOException e)
        {
            error = $"The snapshot could not be read: {e.Message}";
            return false;
        }
    }
}
