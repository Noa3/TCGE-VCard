// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>A participant: human, bot, or (later) a remote client. Identified by the match, not the client.</summary>
public sealed class PlayerState
{
    public PlayerState(PlayerId id, string displayName, int startingLife)
    {
        Id = id;
        DisplayName = displayName;
        Life = startingLife;
        Resources = new ResourcePool();
    }

    public PlayerId Id { get; }

    public string DisplayName { get; }

    public int Life { get; set; }

    public int StartingLife { get; set; }

    public ResourcePool Resources { get; set; }

    /// <summary>True while this player lost due to an empty library (a loss condition, not a draw).</summary>
    public bool LostByDeckOut { get; set; }

    public int FatigueDamage { get; set; }

    public bool HasLost { get; set; }

    public string? LossReason { get; set; }

    /// <summary>
    /// What this player will do at the beginning of one of their own later turns, because a card said
    /// so.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Not a card effect and not a trigger on the stack: "at the beginning of the next turn's upkeep"
    /// names a moment that has not arrived yet, and the player - not the card that said it - is the
    /// one who will draw that card. The card is gone from the battlefield by then, which is exactly
    /// why this cannot hang off the card the way <see cref="Cards.CardInstance.TurnBound"/> does.
    /// </para>
    /// <para>
    /// Part of match state and restored by a snapshot, because a rollback to a turn before a card
    /// resolved has to bring back the promise it made. A delayed effect kept in the rules module
    /// would be lost across a restore, and the rolled-back match would look right and behave
    /// differently from the one it replaced.
    /// </para>
    /// </remarks>
    public List<DelayedEffect> Delayed { get; } = new();
}

/// <summary>
/// Something a player was told will happen at the beginning of one of their own turns.
/// </summary>
/// <param name="Step">The step it waits for, by the phase's own name.</param>
/// <param name="OnTurnNumber">
/// The turn it fires on, or null for "the next one that belongs to this player".
/// </param>
/// <param name="Kind">What it does when it fires, for example "draw".</param>
/// <param name="Amount">How much of it, where the sentence has a number.</param>
public readonly record struct DelayedEffect(
    string Step,
    int? OnTurnNumber,
    string Kind,
    int Amount,
    string Detail);

/// <summary>Which turn a promise made now falls on, for the players at the table.</summary>
public static class DelayedTurns
{
    /// <summary>
    /// The number of this player's next turn, counted from the one in progress.
    /// </summary>
    /// <remarks>
    /// Read from the turn order rather than assumed to be "now plus one": in a four-player game the
    /// next turn of a player who is not the active one is two turns away, and a promise that landed
    /// on the turn in progress would pay a player for a card they had already used.
    /// </remarks>
    public static int NextTurnNumberOf(MatchState state, PlayerId player)
    {
        var order = state.TurnOrder;
        var start = state.ActivePlayer;

        for (var i = 0; i < order.Count; i++)
        {
            if (order[i] != start)
                continue;

            for (var step = 1; step <= order.Count; step++)
            {
                var candidate = order[(i + step) % order.Count];

                if (candidate == player)
                    return state.TurnNumber + step;
            }
        }

        return state.TurnNumber + 1;
    }
}

/// <summary>One entry on the effect stack.</summary>
/// <summary>What kind of thing is waiting on the stack.</summary>
public enum StackItemKind
{
    /// <summary>A spell, including a copy placed directly on the stack without a physical card.</summary>
    Spell = 0,

    /// <summary>An activated ability, which resolves independently of its source (CR 608.3).</summary>
    ActivatedAbility = 1,
    /// <summary>A triggered ability: a non-card stack object, distinct from a spell (CR 603.3).</summary>
    TriggeredAbility = 2,
}

public sealed class StackEntry
{
    public StackEntry(
        StackItemId id,
        CardInstanceId sourceCard,
        AbilityInstanceId ability,
        string description,
        PlayerId controller,
        AbilityResolution resolution,
        StackItemKind kind = StackItemKind.Spell)
    {
        Id = id;
        SourceCard = sourceCard;
        Ability = ability;
        Description = description;
        Controller = controller;
        Resolution = resolution;
        Kind = kind;
    }

    public StackItemId Id { get; }

    public CardInstanceId SourceCard { get; }

    /// <summary>
    /// Whether this item is a spell, an activated ability, or a triggered ability.
    /// </summary>
    /// <remarks>
    /// The two are separate things on the stack (CR 608.2b, 608.3) and cards treat them differently:
    /// "Counter target noncreature spell" cannot counter an activated ability, and "Counter target
    /// activated ability" cannot counter a spell. Without this the distinction existed only in the
    /// text of the cards that needed it, which meant those cards could only be read correctly by
    /// hoping nobody aimed them at the wrong kind.
    /// </remarks>
    public StackItemKind Kind { get; }

    public AbilityInstanceId Ability { get; }

    public string Description { get; }

    public PlayerId Controller { get; }

    public AbilityResolution Resolution { get; }

    /// <summary>
    /// Whether something has countered this item (CR 608.2b).
    /// </summary>
    /// <remarks>
    /// A countered item still leaves the stack, but it resolves as nothing: a countered spell's
    /// effects never happen. The flag lives on the entry rather than in the resolution because the
    /// counter is resolved by a different item on the stack, and the item it acts on has to remember
    /// it - the counter's own resolution is finished by then.
    /// </remarks>
    public bool Countered { get; set; }
}

/// <summary>Everything about a match that both players and the server can see. Per-player secrets never live here.</summary>
public sealed class MatchState
{
    private readonly Dictionary<ZoneId, Zone> _zones = new();
    private readonly List<PlayerState> _players = new();
    private readonly List<StackEntry> _stack = new();

    public MatchState()
    {
        RegisterZone(ZoneId.Battlefield);
        RegisterZone(ZoneId.Stack);
        RandomOutcomes = new RandomOutcomeLog(this);
    }

    internal CardDamageHistory CardDamage { get; } = new();
    internal LifeGainHistory LifeGains { get; } = new();
    internal PlayerDamageHistory PlayerDamage { get; } = new();

    /// <summary>
    /// The recent coin flips and die rolls the rules made, as every seat's view shows them.
    /// </summary>
    /// <remarks>
    /// Public match information, written by <see cref="CoinTosser"/> for every toss and by a module for each die
    /// it rolls (<see cref="RandomOutcomeLog.Record"/>), and carried by snapshots. It records results the rules
    /// already drew; it never draws, so it cannot change a shuffle, a draw or the replay.
    /// </remarks>
    public RandomOutcomeLog RandomOutcomes { get; }

    public CardRegistry Cards { get; } = new();

    public IReadOnlyList<PlayerState> Players => _players;

    public IReadOnlyList<StackEntry> Stack => _stack;

    public int TurnNumber { get; set; } = 1;

    public PlayerId ActivePlayer { get; set; }

    public PlayerId PriorityPlayer { get; set; }

    /// <summary>Game-defined phase name. The core stores it as a string so each game defines its own steps.</summary>
    public string Phase { get; set; } = "Untap";

    public long LogicalTime { get; internal set; }

    public int NextTurnPlayerIndex { get; set; }

    /// <summary>True when the two priority passes needed to move the game forward have happened.</summary>
    public bool PriorityPassedTwice { get; set; }

    /// <summary>
    /// The player who held priority when the current pass chain began. The chain completes when
    /// priority comes back around to this player (CR 117.5), not merely when it reaches the
    /// active player — those differ as soon as a step or phase changed the holder.
    /// </summary>
    public PlayerId PriorityChainStart { get; set; }

    /// <summary>True while the first turn of the game skips the draw step (a duel's first-player rule).</summary>
    public bool SkipFirstDraw { get; set; }

    public PlayerId StartedWithPriority { get; set; }

    /// <summary>
    /// Game-defined phase sub-state (for example combat steps). The core holds it
    /// opaquely via <see cref="IPhaseContext"/> so no game type leaks into the core.
    /// </summary>
    public IPhaseContext? PhaseContext { get; set; }

    public bool PriorityHolder(PlayerId player) => PriorityPlayer == player;

    /// <summary>
    /// The event log.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Guarded, and not only because a reader needs a snapshot.</b> <c>Emit</c> appends from
    /// inside a rules module's execution, and the engine builds the player views in the same call -
    /// so a read and a write do happen on different threads in a live match, and <c>List&lt;T&gt;</c>
    /// is not safe for either under that.
    /// </para>
    /// <para>
    /// Returning <c>_events.ToList()</c> without a lock fixed the enumeration error and created a
    /// worse one, which is what this comment exists to prevent: <c>List&lt;T&gt;.ToList()</c> copies
    /// through <c>CopyTo</c> using the list's own <c>_size</c>. A write that lands between the size
    /// read and the copy leaves the count larger than the array, and the next line throws
    /// <c>ArgumentException: Destination array was not long enough</c> - from inside a property, in
    /// a view build, with nothing in the stack trace pointing at the write that caused it.
    /// </para>
    /// <para>
    /// The lock is the whole fix and it costs nothing: a match appends a handful of events per
    /// action, and a view is built once per action per seat. A monitor enter is a few tens of
    /// nanoseconds; the copy it protects is a few hundred references.
    /// </para>
    /// </remarks>
    private readonly List<GameEvent> _events = new();

    // Presentation history is separate from events so restore never re-emits history.
    private readonly List<SnapshotViewLogLine> _viewLog = new();

    internal IReadOnlyList<SnapshotViewLogLine> ViewLogLines
    {
        get
        {
            lock (_eventsLock)
                return _viewLog.ToList();
        }
    }

    internal void RestoreViewLogLines(IReadOnlyList<SnapshotViewLogLine>? lines)
    {
        lock (_eventsLock)
        {
            _viewLog.Clear();
            if (lines is not null) _viewLog.AddRange(lines);
        }
    }

    private readonly object _eventsLock = new();

    /// <summary>
    /// The event log, as a snapshot of the list rather than the list itself.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Why this returns a copy.</b> <c>Emit</c> appends to <c>_events</c> from inside a rules
    /// module's execution, and a view built during that same execution walks the log to project the
    /// log lines a player may see. Handing out the live list means a reader can be halfway through
    /// it when a write lands, which throws
    /// <c>InvalidOperationException: Collection was modified; enumeration operation may not
    /// execute</c>.
    /// </para>
    /// <para>
    /// The exception's stack pointed at <c>PlayerView.BuildLog</c> and at one game's match, and that
    /// rules module was innocent: it emitted an event, the engine refreshed the views, and
    /// the view builder read a list the emit had just extended. Measured: it surfaced as a duel test
    /// failing roughly one run in five, and passed every time when run alone - which is the
    /// signature of a shared mutable collection rather than of a rule that computes something
    /// wrong.
    /// </para>
    /// <para>
    /// The copy costs one list allocation per view build, and a view is built once per submitted
    /// action per seat. A match's event log is a few hundred entries by the end of a duel, so the
    /// cost is a copy of a few hundred references - cheaper than the exception, and the exception
    /// only ever appeared under load, which is exactly when it is least welcome.
    /// </para>
    /// <para>
    /// <b>This is the fix the xunit.runner.json comment in this repository asks for</b> and says
    /// never arrived: "the fix for that is to enumerate a copy - which is what PlayerView already
    /// does, and what the stack trace points at when it appears". PlayerView did it for the cards in
    /// a zone; the event log was the other live list being walked.
    /// </para>
    /// </remarks>
    public IReadOnlyList<GameEvent> Events
    {
        get
        {
            lock (_eventsLock)
                return _events.ToList();
        }
    }

    internal void RestorePlayer(PlayerState player) => _players.Add(player);

    private readonly List<PlayerId> _turnOrder = new();

    public IReadOnlyList<PlayerId> TurnOrder => _turnOrder;

    /// <summary>Sets the turn order. A game module owns rotation, so this is a public extension point.</summary>
    public void SetTurnOrder(IEnumerable<PlayerId> order)
    {
        _turnOrder.Clear();
        _turnOrder.AddRange(order);
        NextTurnPlayerIndex = 0;
    }

    /// <summary>Advances to the next player in turn order and returns them.</summary>
    public PlayerId AdvanceTurnOrder()
    {
        if (_turnOrder.Count == 0)
            throw new InvalidOperationException("Turn order is empty.");

        NextTurnPlayerIndex = (NextTurnPlayerIndex + 1) % _turnOrder.Count;
        return _turnOrder[NextTurnPlayerIndex];
    }

    private List<IReadOnlyList<PlayerId>>? _turnTeams;

    /// <summary>
    /// The teams that take their turns together, or null when every player takes their own turns.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The shared team turns option of team variants: "Each team takes turns rather than each player",
    /// and every player on the team whose turn it is, is an active player (CR 805.4a). The core keeps
    /// one <see cref="ActivePlayer"/> - the seat the turn is announced for - and this list says who
    /// shares that turn, so a rule asking "is it this player's turn" has one place to ask.
    /// </para>
    /// <para>
    /// Match state rather than module configuration, because a snapshot is restored without the
    /// module that wrote it being asked, and a restored match whose second active player became a
    /// bystander would look right and play a different game.
    /// </para>
    /// </remarks>
    public IReadOnlyList<IReadOnlyList<PlayerId>>? TurnTeams => _turnTeams;

    /// <summary>Sets the teams that share turns; null returns to one active player per turn.</summary>
    /// <exception cref="InvalidOperationException">A team is empty or a player is on two teams.</exception>
    public void SetTurnTeams(IEnumerable<IEnumerable<PlayerId>>? teams)
    {
        if (teams is null)
        {
            _turnTeams = null;
            return;
        }

        var list = teams.Select(team => (IReadOnlyList<PlayerId>)team.ToArray()).ToList();
        if (list.Any(team => team.Count == 0))
            throw new InvalidOperationException("A team that shares turns needs at least one player.");
        var seen = new HashSet<PlayerId>();
        foreach (var player in list.SelectMany(team => team))
            if (!seen.Add(player))
                throw new InvalidOperationException($"Player {player} is on more than one team.");
        _turnTeams = list;
    }

    /// <summary>The team that shares turns with this player, or null when teams do not share turns.</summary>
    public IReadOnlyList<PlayerId>? TurnTeamOf(PlayerId player)
    {
        if (_turnTeams is null)
            return null;
        foreach (var team in _turnTeams)
            if (team.Contains(player))
                return team;
        return null;
    }

    /// <summary>
    /// Whether this player is an active player: the player whose turn it is, or - when teams share
    /// turns - any player on that player's team (CR 805.4a).
    /// </summary>
    public bool IsActivePlayer(PlayerId player) =>
        player == ActivePlayer || (_turnTeams is not null && TurnTeamOf(ActivePlayer)?.Contains(player) == true);

    /// <summary>Every active player, in seat order: one seat, or the whole active team (CR 805.4a).</summary>
    public IReadOnlyList<PlayerId> ActivePlayers => TurnTeamOf(ActivePlayer) ?? new[] { ActivePlayer };

    private readonly List<DecisionRequest> _pendingDecisions = new();

    public IReadOnlyList<DecisionRequest> PendingDecisions => _pendingDecisions;

    public PlayerState RegisterPlayer(PlayerId id, string displayName, int startingLife)
    {
        if (_players.Any(p => p.Id == id))
            throw new InvalidOperationException($"Player {id} is already registered.");
        var player = new PlayerState(id, displayName, startingLife);
        _players.Add(player);

        foreach (var kind in new[] { ZoneKind.Library, ZoneKind.Hand, ZoneKind.Graveyard, ZoneKind.Exile, ZoneKind.CommandZone })
            RegisterZone(ZoneId.Of(kind, id));

        return player;
    }

    public PlayerState Player(PlayerId id) =>
        _players.FirstOrDefault(p => p.Id == id)
        ?? throw new KeyNotFoundException($"Unknown player {id}.");

    public bool TryGetPlayer(PlayerId id, out PlayerState player)
    {
        player = _players.FirstOrDefault(p => p.Id == id)!;
        return player is not null;
    }

    public PlayerState ActivePlayerState => Player(ActivePlayer);

    /// <summary>
    /// The players a given player considers opponents.
    ///
    /// This is deliberately not a single "the other player": games have free-for-all tables
    /// and two-player formats (1v1, 2v2) as well as the classic duel, and the rules text for
    /// "another player" or "target player" needs to resolve differently in each. A game module
    /// owns the seating, so it owns this answer too - <see cref="OpponentOf"/> only remains as the
    /// two-player convenience.
    /// </summary>
    public IReadOnlyList<PlayerState> OpponentsOf(
        PlayerId id,
        IEnumerable<IReadOnlyList<PlayerId>>? teams = null)
    {
        if (teams is null)
            return _players.Where(p => p.Id != id).ToList();

        var materialised = teams.ToList();
        if (materialised.Count == 0)
            return _players.Where(p => p.Id != id).ToList();

        // Comparing the integer value avoids depending on an equality helper, and PlayerId is a
        // value-typed id anyway.
        var team = materialised
            .Select(t => t.ToList())
            .FirstOrDefault(t => t.Any(member => member.Value == id.Value));

        if (team is null)
            throw new InvalidOperationException($"Player {id} is not seated in any team.");

        return _players
            .Where(p => p.Id.Value != id.Value && !team.Any(member => member.Value == p.Id.Value))
            .ToList();
    }

    /// <summary>
    /// The player who follows the given one in turn order. This is the correct "next player" for
    /// CR 500.4 and for priority passing in a game with any number of players.
    /// </summary>
    public PlayerState NextInTurnOrder(PlayerId id)
    {
        if (_turnOrder.Count == 0)
            return OpponentOf(id);

        var index = _turnOrder.ToList().IndexOf(id);
        var next = index < 0 ? _turnOrder[0] : _turnOrder[(index + 1) % _turnOrder.Count];
        return Player(next);
    }

    /// <summary>The player who follows the given one in turn order.</summary>
    public PlayerId NextPlayerId(PlayerId id)
    {
        if (_turnOrder.Count == 0)
            return OpponentOf(id).Id;

        var index = _turnOrder.ToList().IndexOf(id);
        return index < 0 ? _turnOrder[0] : _turnOrder[(index + 1) % _turnOrder.Count];
    }

    /// <summary>
    /// The single opposing player in a two-player game. Throws for a free-for-all, where there is
    /// no such seat, so a caller that assumes a duel fails loudly instead of silently targeting
    /// the first player in the list.
    /// </summary>
    public PlayerState OpponentOf(PlayerId id)
    {
        var others = _players.Where(p => p.Id != id).ToList();
        return others.Count == 1
            ? others[0]
            : throw new InvalidOperationException(
                $"'OpponentOf' needs exactly two players, but this match has {_players.Count}. " +
                "Use OpponentsOf or NextInTurnOrder instead.");
    }

    public Zone RegisterZone(ZoneId id)
    {
        if (_zones.TryGetValue(id, out var existing))
            return existing;
        var zone = new Zone(id);
        _zones[id] = zone;
        return zone;
    }

    public Zone Zone(ZoneId id) =>
        _zones.TryGetValue(id, out var z) ? z : throw new KeyNotFoundException($"Unknown zone {id}.");

    public bool TryGetZone(ZoneId id, out Zone zone) => _zones.TryGetValue(id, out zone!);

    public IReadOnlyCollection<Zone> Zones => _zones.Values;

    /// <summary>Pushes onto the effect stack. Public because every game module resolves effects.</summary>
    public void PushStack(StackEntry entry) => _stack.Add(entry);

    /// <summary>
    /// Takes one item off the stack by id, and reports whether it was there.
    /// </summary>
    /// <remarks>
    /// By id and not by position, because "the top" is exactly the thing a caller in the middle of
    /// deciding something else cannot rely on. A spell that is waiting for an answer is not on top -
    /// other things were cast after it - and taking the top would remove somebody else's spell.
    /// </remarks>
    public bool RemoveFromStack(StackItemId id)
    {
        var index = _stack.FindIndex(e => e.Id == id);

        if (index < 0)
            return false;

        _stack.RemoveAt(index);
        return true;
    }

    /// <summary>
    /// Marks a stack item as countered and takes it off the stack (CR 608.2b).
    /// </summary>
    /// <remarks>
    /// Removes it now rather than leaving it to be popped and skipped, so that a player who counters
    /// a spell cannot have it resolve because something else on the stack resolved first. The
    /// countered item's effects are never run.
    /// </remarks>
    /// <returns>True when the item was on the stack and is now countered.</returns>
    /// <summary>
    /// Marks a stack item as countered, leaving it on the stack (CR 608.2b).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Marks and does not remove. CR 608.2b: "Any spell or ability that counters a spell or ability
    /// is also removed from the stack when it resolves" - and the countered item itself leaves only
    /// when the next player receives priority. Until then it is still on the stack, countered, and
    /// anything that looks at the stack in that window has to see it.
    /// </para>
    /// <para>
    /// This removed it immediately, and the difference is not cosmetic. A player who counters a
    /// spell and then, before priority passes, plays a second effect that looks at the stack would
    /// not see the countered spell at all - and a rollback that saved the stack in that window
    /// would restore a stack without it, which is the same game with one card missing.
    /// </para>
    /// </remarks>
    public bool Counter(StackItemId id)
    {
        var entry = _stack.FirstOrDefault(e => e.Id == id);

        if (entry is null)
            return false;

        entry.Countered = true;
        return true;
    }

    /// <summary>Removes every countered item, at the moment priority next passes (CR 608.2b).</summary>
    /// <remarks>
    /// Separate from <see cref="Counter"/> because the two happen at different times, and a caller
    /// that did both at once would remove a spell the moment it was countered rather than when
    /// priority passed - which is the bug this split fixes.
    /// </remarks>
    /// <returns>How many items left the stack.</returns>
    public int RemoveCounteredFromStack()
    {
        var before = _stack.Count;
        _stack.RemoveAll(e => e.Countered);
        return before - _stack.Count;
    }

    /// <summary>Removes and returns the topmost stack entry. Null when the stack is empty.</summary>
    public StackEntry? PopStack()
    {
        if (_stack.Count == 0)
            return null;

        var top = _stack[^1];
        _stack.RemoveAt(_stack.Count - 1);
        return top;
    }

    public StackEntry? PeekStack() => _stack.Count > 0 ? _stack[^1] : null;

    public void AddPendingDecision(DecisionRequest request) => _pendingDecisions.Add(request);

    private readonly Dictionary<string, int> _spellCastCounts = new(StringComparer.Ordinal);

    private readonly Dictionary<DecisionId, PendingPayment> _pendingPayments = new();

    /// <summary>
    /// The payments a player has been asked for and has not yet answered.
    /// </summary>
    /// <remarks>
    /// <para>
    /// In the state and not on the card. CR 117.12 makes a payment a decision, and a decision that
    /// lives on an effect object is a decision that disappears when a rollback rebuilds the stack -
    /// leaving a player asked a question by a card that no longer exists, and an answer that applies
    /// to nothing. Here it is a fact about the match, so it is captured, restored and replayed with
    /// everything else.
    /// </para>
    /// <para>
    /// A rollback has to deal with an answer that arrives after the question was undone: applying it
    /// would pay for a card that is not on the stack any more. An id that is not in the dictionary is
    /// refused rather than quietly dropped, because "your answer was for a different game" is a
    /// message a player can act on and a silent drop is not.
    /// </para>
    /// </remarks>
    public IReadOnlyDictionary<DecisionId, PendingPayment> PendingPayments => _pendingPayments;

    /// <summary>Opens a payment question. The id is the decision the player will answer.</summary>
    public void OpenPayment(DecisionId id, PendingPayment payment) => _pendingPayments[id] = payment;

    private readonly Dictionary<DecisionId, bool> _paymentAnswers = new();

    /// <summary>
    /// Records the answer to a payment question (CR 117.12).
    /// </summary>
    /// <remarks>
    /// <para>
    /// In the state and not on the card that asked, for the same reason the open question is: a
    /// rollback rebuilds the stack, so an answer living on a card object is lost while the effect
    /// that needed it comes back.
    /// </para>
    /// <para>
    /// <b>Kept, never cleared.</b> A second spell on the stack asks a second question, and it is the
    /// same question with a new id - so the answers accumulate for the length of the game. That is
    /// bounded by the number of decisions the game made, which is what makes keeping them safe: the
    /// alternative is asking "did he pay last time" and getting a wrong answer.
    /// </para>
    /// </remarks>
    public void RecordPaymentAnswer(DecisionId id, bool paid) => _paymentAnswers[id] = paid;

    /// <summary>The answer to a payment question, or null when it has not been answered.</summary>
    public bool? PaymentAnswer(DecisionId id) =>
        _paymentAnswers.TryGetValue(id, out var paid) ? paid : null;

    /// <summary>Every payment answer, for a snapshot to carry.</summary>
    public IReadOnlyDictionary<DecisionId, bool> PaymentAnswers => _paymentAnswers;

    /// <summary>
    /// Answers an open payment, or returns null when the id names no question.
    /// </summary>
    /// <remarks>
    /// Takes it off the list before returning it, so a second answer to the same question is a
    /// second refusal rather than a second payment.
    /// </remarks>
    public PendingPayment? TakePayment(DecisionId id)
    {
        if (!_pendingPayments.TryGetValue(id, out var payment))
            return null;

        _pendingPayments.Remove(id);
        return payment;
    }

    /// <summary>How many spells each player has cast this turn, by watcher, filter and turn.</summary>
    /// <remarks>
    /// <para>
    /// Part of the match state and not of a trigger, because a trigger is rebuilt from the board and
    /// this is not: a count that lived in the trigger would be reset on a rollback in some paths and
    /// not in others, and the game that shows it is a game where a first-spell trigger fires on the third
    /// spell of a turn and a second-spell trigger never fires at all.
    /// </para>
    /// <para>
    /// Keyed by turn as well as by player, so a turn boundary needs no cleanup - the old turn's
    /// entries are simply never read again. That is one fewer thing to get wrong at the start of
    /// every turn, and the place where an off-by-one would be invisible until someone played a
    /// second spell.
    /// </para>
    /// </remarks>
    public int SpellCastCount(string key) => _spellCastCounts.GetValueOrDefault(key);

    /// <summary>Adds one to a spell-cast count, for a watcher and filter the caller supplies.</summary>
    public void BumpSpellCastCount(string key) =>
        _spellCastCounts[key] = _spellCastCounts.GetValueOrDefault(key) + 1;

    /// <summary>Every spell-cast count, for a snapshot to carry.</summary>
    public IReadOnlyDictionary<string, int> SpellCastCounts => _spellCastCounts;

    /// <summary>Sets a count outright, which is what a snapshot restore does.</summary>
    /// <remarks>
    /// A method and not a public dictionary, because a restore needs to set a count and a caller
    /// needs to add one, and exposing the dictionary gives both plus the ability to remove one -
    /// which is a count that goes down, and a count that goes down is a count nobody can reason about.
    /// </remarks>
    public void SetSpellCastCount(string key, int value)
    {
        if (value <= 0)
            _spellCastCounts.Remove(key);
        else
            _spellCastCounts[key] = value;
    }

    /// <summary>
    /// Rebuilds the stack from a snapshot, in the order the snapshot held it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The stack is a list, not a set, and the order is the rules: the top resolves first. A restore
    /// that put the entries back in the wrong order would produce a match where two spells on the
    /// stack resolve the other way round, with every card involved individually correct.
    /// </para>
    /// <para>
    /// Public and on the state because a snapshot is the only thing that needs it, and putting the
    /// loop in the state means the caller cannot forget the order or clear the list without replacing
    /// it. <c>ClearForRestore</c> has already emptied it; this fills it, and does not append.
    /// </para>
    /// </remarks>
    public void ReplaceStack(IEnumerable<StackEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        _stack.Clear();
        _stack.AddRange(entries);
    }

    /// <summary>Rebuilds the open decisions from a snapshot.</summary>
    /// <remarks>
    /// Same reason as <see cref="ReplaceStack"/>. A restore that dropped the open decisions left a
    /// game waiting for an answer to a question it no longer remembers asking, and the player who
    /// had to answer it was told the game was waiting for nothing.
    /// </remarks>
    public void ReplacePendingDecisions(IEnumerable<DecisionRequest> requests)
    {
        ArgumentNullException.ThrowIfNull(requests);

        _pendingDecisions.Clear();
        _pendingDecisions.AddRange(requests);
    }

    public DecisionRequest? RemovePendingDecision(DecisionId id)
    {
        var req = _pendingDecisions.FirstOrDefault(d => d.Id == id);
        if (req is not null)
            _pendingDecisions.Remove(req);
        return req;
    }

    public DecisionRequest? FindPendingDecision(DecisionId id) => _pendingDecisions.FirstOrDefault(d => d.Id == id);

    /// <summary>All cards controlled by a player, regardless of zone.</summary>
    public IEnumerable<CardInstance> CardsControlledBy(PlayerId id) => Cards.All().Where(c => c.Controller == id);

    public IEnumerable<CardInstance> Battlefields => Cards.OnBattlefield();

    public int NextCardInstanceId() => (int)_nextCardId++;
    internal long NextCardId => _nextCardId;

    private long _nextCardId = 1;

    internal void Emit(GameEvent evt)
    {
        evt.Id = new GameEventId(_nextEventId++);
        evt.TurnNumber = TurnNumber;
        evt.LogicalTime = LogicalTime++;
        lock (_eventsLock)
        {
            _events.Add(evt);
            if (evt is LogLineEvent line)
                _viewLog.Add(new SnapshotViewLogLine(line.Audience?.Value, line.Message ?? string.Empty));
        }
    }

    private long _nextEventId = 1;

    public IEnumerable<GameEvent> EventsSince(long logicalTime) => _events.Where(e => e.LogicalTime > logicalTime);

    // ------------------------------------------------------------------ snapshot restore
    //
    // These four methods exist for MatchSnapshotter and nowhere else. They are internal because
    // rebuilding a live state from stored data is a restoration concern, not something game code
    // should be able to do halfway through a turn: a partially emptied state is far worse than a
    // wrong one, because it fails later and somewhere else.

    /// <summary>Empties everything a snapshot rebuilds. The id counters are reset with it.</summary>
    internal void ClearForRestore()
    {
        CardDamage.Reset();
        LifeGains.Reset();
        PlayerDamage.Reset();
        // The entries go (RestoreState puts the snapshot's back); the sequence counter stays, see RandomOutcomeLog.
        RandomOutcomes.Restore(Array.Empty<RandomOutcomeView>());
        Cards.ClearInstances();

        _players.Clear();
        _zones.Clear();
        _stack.Clear();
        _pendingDecisions.Clear();
        _turnOrder.Clear();
        _turnTeams = null;
        lock (_eventsLock)
        {
            _events.Clear();
            _viewLog.Clear();
        }

        _spellCastCounts.Clear();
        _pendingPayments.Clear();
        _paymentAnswers.Clear();

        _nextCardId = 1;
        _nextEventId = 1;

        PhaseContext = null;
        TurnNumber = 1;
        LogicalTime = 0;
        PriorityPassedTwice = false;
        SkipFirstDraw = false;
    }

    /// <summary>Rebuilds the card registry from stored instances.</summary>
    internal void AddRestoredCard(CardInstance card) => Cards.AddRestored(card);

    /// <summary>Rebuilds the zone registry. Zones carry no order of their own.</summary>
    internal void AddRestoredZone(ZoneId id) => RegisterZone(id);

    /// <summary>Restores the id counters so a new card or event never reuses an id.</summary>
    /// <summary>The id the next event will get. Read by a snapshot, which cannot derive it from the log.</summary>
    internal long NextEventId => _nextEventId;

    internal void RestoreIdCounters(long nextCardId, long nextEventId)
    {
        _nextCardId = nextCardId;
        _nextEventId = nextEventId;
    }

    /// <summary>
    /// Restores the event log as opaque lines.
    ///
    /// The log is preserved for the replay fingerprint but the typed events are not reconstructed:
    /// presentation history is restored separately without fabricating or re-emitting events.
    /// </summary>
    internal void RestoreEventLines(IReadOnlyList<string> lines)
    {
        lock (_eventsLock)
        {
            _events.Clear();
        }
        _restoredEventLines.Clear();
        _restoredEventLines.AddRange(lines);
    }
    /// <summary>
    /// The same snapshot as <see cref="Events"/>, under the name the replay fingerprint uses.
    /// </summary>
    /// <remarks>
    /// <b>A copy for the same reason, and it is not the same property twice.</b> A reader that took
    /// the live list through this one would reintroduce exactly the exception the snapshot in
    /// <see cref="Events"/> exists to prevent - and it would reintroduce it only on the replay path,
    /// which is where nobody is watching.
    /// </remarks>
    public IReadOnlyList<GameEvent> EventLog
    {
        get
        {
            lock (_eventsLock)
                return _events.ToList();
        }
    }

    private readonly List<string> _restoredEventLines = new();

    /// <summary>
    /// The whole event history as lines: the part that was restored, followed by the part that has
    /// happened since.
    ///
    /// Concatenated, not chosen between. Returning only the live events once any exist looks correct
    /// - there are events, so the log is not empty - and silently discards everything before the
    /// restore point. A rolled-back match then reports a history that starts mid-game, and its
    /// fingerprint no longer matches the match it came from, which breaks the one property a replay
    /// has to have.
    /// </summary>
    public IReadOnlyList<string> EventLines =>
        _restoredEventLines.Count == 0
            ? ReplayJson.Fingerprint(_events)
            : _restoredEventLines.Concat(ReplayJson.Fingerprint(_events)).ToList();
}
