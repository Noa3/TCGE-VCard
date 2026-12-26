// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TCGEngine.Core;

/// <summary>
/// A running match: authoritative state, rules module, RNG, replay log, and per-player views.
/// The server owns exactly one of these per match; the client owns none.
/// </summary>
public sealed class MatchEngine
{
    private readonly IGameRules _rules;
    private readonly IPlayerViewBuilder _viewBuilder;
    private readonly MatchReplay _replay;
    private readonly EffectRuntime _runtime;
    private readonly ConcurrentDictionary<PlayerId, PlayerView> _views = new();
    private long _nextAbilityId = 1;
    private long _nextStackId = 1;
    private long _nextDecisionId = 1;

    /// <summary>
    /// Brings the id counters back to the ones a snapshot was taken with.
    ///
    /// A rollback that restores the state but leaves the counters running produces a game that looks
    /// identical and behaves differently: the same card on the stack gets a different id the second
    /// time round, and anything that keys on it - a replay, a view, a targeted effect - sees a card it
    /// has already seen. So the counters are part of the state, not bookkeeping around it.
    /// </summary>
    private void RestoreIdCounters(long nextAbilityId, long nextStackId, long nextDecisionId)
    {
        _nextAbilityId = nextAbilityId;
        _nextStackId = nextStackId;
        _nextDecisionId = nextDecisionId;
    }
    private long _replayIndex;

    /// <summary>
    /// The decks that were registered with the rules module, by the id the seats asked for.
    /// </summary>
    /// <remarks>
    /// Kept because it is the only place a caller can see that a deck it passed was accepted, rather
    /// than silently replaced by whatever the pool already held under that name. Replay viewers and
    /// tests read this instead of re-deriving the deck list.
    /// </remarks>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> SuppliedDecks => _suppliedDecks;

    private readonly Dictionary<string, IReadOnlyList<string>> _suppliedDecks =
        new(StringComparer.Ordinal);

    /// <summary>
    /// Starts a match. The decks are recorded, not dealt: see <see cref="SuppliedDecks"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The two deck arguments are not redundant, and only one of them is played.</b> This
    /// constructor takes the actual card list per seat, and that list is what goes into the replay.
    /// The game itself is dealt from the rules module, which asks its own pool for the deck name in
    /// <see cref="PlayerConfig.DeckListId"/>.
    ///
    /// <b>Measured, not inferred.</b> A match built with 240-card lists under the keys "mono-green"
    /// and friends still dealt 53 cards - 60 minus the opening hand - because
    /// the rules module's setup resolves the seat's deck through <c>AssignDeck</c>. A deck list that
    /// exists only in this dictionary is not playable at all: it throws
    /// <c>Cannot assign unknown deck 'x' to seat P0.</c>
    ///
    /// <b>Why that is a hazard worth naming.</b> The replay says one thing and the table plays
    /// another, and nothing complains. A caller who hands over a deck and believes that is what gets
    /// played will replay the wrong game. <see cref="SuppliedDecks"/> exists so a caller can check
    /// the two against each other instead of trusting the argument.
    /// </para>
    /// <para>
    /// The fix is in the rules module, not here: it owns dealing, and the core must not know how a
    /// game finds its cards. Until then, the honest contract is "register the deck in the pool, and
    /// pass the same list here".
    /// </para>
    /// </remarks>
    public MatchEngine(
        MatchConfig config,
        IGameRules rules,
        IReadOnlyDictionary<string, IReadOnlyList<string>> decks,
        IRandomSource? rng = null,
        ulong? seed = null,
        IPlayerViewBuilder? viewBuilder = null,
        string cardDataVersion = "0")
    {
        Config = config;
        _rules = rules;
        _viewBuilder = viewBuilder ?? new DefaultPlayerViewBuilder();
        State = new MatchState();

        // The seats' own decks, resolved before anything is keyed by a deck id. Two seats may name
        // one deck id and mean different cards; collapsing that first is what dealt one seat the
        // other seat's cards while the replay recorded both.
        var suppliedDecks = ResolveSeatDecks(config, decks);

        // What each seat is actually holding. A module that keeps its own deck registry may already
        // hold a list under the id a seat asked for, and certifying the caller's list while the game
        // deals the module's is how an unsupported card reached play behind a clean audit. The list
        // this returns is the one that gets certified, dealt and recorded - or the disagreement is
        // refused here, still before the seed exists.
        var seatDecks = ResolveAuthoritativeSeatDecks(suppliedDecks);

        // A match in which one deck id means two decks cannot be dealt honestly, and picking one of
        // them would rewrite the recording. Refused here, before the seed exists, so the refusal has
        // no random outcome and nothing to roll back. Only a module that certifies its domain asks
        // for this: another game keeps the deck handling it always had.
        if (_rules.CertifiesClosedDomain)
            RefuseAmbiguousDeckIds(seatDecks);

        // Admission before the seed, the RNG, the replay header and the first dealt card: a refused
        // match must have produced no event, no shuffle and no payment to undo.
        var admission = _rules.AdmitMatch(config, seatDecks);
        if (!admission.Admitted)
        {
            throw new MatchAdmissionException(
                admission.PublicReason, admission.PublicReason, admission.Diagnostics);
        }

        Seed = seed ?? SeedGenerator.CreateSeed();
        Rng = rng ?? new DeterministicRandom(Seed);
        _runtime = new EffectRuntime(this, Rng);

        _replay = new MatchReplay
        {
            GameId = rules.GameId,
            RulesVersion = rules.RulesVersion,
            ReplayRepairRevision = rules.ReplayRepairRevision,
            CardDataVersion = cardDataVersion,
            Seed = Seed,
            Config = config,
        };

        for (var playerIndex = 0; playerIndex < config.Players.Count; playerIndex++)
        {
            var playerConfig = config.Players[playerIndex];
            var id = new PlayerId(playerIndex);
            var deck = seatDecks[playerIndex].Cards;

            // The deck the caller handed over must be the deck that gets dealt, and until this line
            // it was not: the rules module asked its own pool for the deck name and threw on anything
            // it had not seen. A caller passing a 240-card list got a 60-card game and a replay that
            // disagreed with the table. Registering here is the fix, and it lives on this side of
            // the boundary because the core holds the list the caller actually gave us - the rules
            // module has no way to know a deck exists that nobody registered.
            _suppliedDecks[playerConfig.DeckListId] = deck;
            _rules.RegisterDeck(playerConfig.DeckListId, deck);

            _replay.Decks.Add(new ReplayDeckEntry
            {
                Player = id,
                CardIds = deck.ToList(),
                CardDataVersion = cardDataVersion,
            });
        }

        for (var playerIndex = 0; playerIndex < config.Players.Count; playerIndex++)
        {
            var playerConfig = config.Players[playerIndex];
            var id = new PlayerId(playerIndex);
            var startingLife = playerConfig.StartingLife > 0 ? playerConfig.StartingLife : config.StartingLife;
            State.RegisterPlayer(id, playerConfig.DisplayName, startingLife);
        }

        // The game's own cards, before the decks are dealt. LoadCards had been added to the
        // rules interface and wired into one module's setup, and nothing called it - so a game whose
        // rules module loads its cards there had an empty card registry, dealt empty hands, and
        // offered a player nothing but "end turn". The match ran; it simply contained no cards.
        //
        // Before the decks, not after: dealing a card nobody has a definition for is a game state
        // that no rule can explain afterwards.
        _rules.LoadCards(State);

        _rules.Setup(State, config, Rng, _runtime);
        ApplyFinishes(config);
    }

    /// <summary>
    /// Marks each seat's own copies with the finish its deck gave their printing.
    /// </summary>
    /// <remarks>
    /// After dealing, because the rules module creates the copies; before any view exists, so no player ever sees a
    /// copy change. Only the seat's own cards that were dealt: a token or a copy created later is ordinary. A value
    /// that is not a finish the engine knows leaves the copy ordinary. No random number is drawn and no event is
    /// written, so a replay's fingerprint does not depend on it. Where a printing's copies differ
    /// (<see cref="PlayerConfig.MixedFinishes"/>), they take the listed finishes in the order of their instance ids,
    /// which the deal fixes from the seed: the same copies again in a replay.
    /// </remarks>
    private void ApplyFinishes(MatchConfig config)
    {
        for (var playerIndex = 0; playerIndex < config.Players.Count; playerIndex++)
        {
            var seat = new PlayerId(playerIndex);
            if (config.Players[playerIndex].Finishes is { Count: > 0 } finishes)
            {
                foreach (var card in State.Cards.All())
                {
                    if (card.Owner == seat && !card.IsToken && finishes.TryGetValue(card.DefinitionId, out var finish))
                        card.Finish = CardFinish.SanitizeCopy(finish);
                }
            }

            if (config.Players[playerIndex].MixedFinishes is not { Count: > 0 } mixed)
                continue;
            foreach (var copies in State.Cards.All()
                .Where(card => card.Owner == seat && !card.IsToken && mixed.ContainsKey(card.DefinitionId))
                .GroupBy(card => card.DefinitionId))
            {
                var listed = mixed[copies.Key];
                var index = 0;
                foreach (var card in copies.OrderBy(card => card.Id.Value))
                    card.Finish = index < listed.Count ? CardFinish.SanitizeCopy(listed[index++]) : CardFinish.None;
            }
        }
    }

    /// <summary>
    /// Each seat with the list the caller gave for it, in seat order.
    /// </summary>
    /// <remarks>
    /// A per-seat key wins over the deck id, because a caller that names both said something more
    /// specific with the first. The deck id stays the fallback so every existing caller - a room
    /// that keys by deck, a test that keys by name - keeps working.
    /// </remarks>
    private static IReadOnlyList<SeatDeck> ResolveSeatDecks(
        MatchConfig config, IReadOnlyDictionary<string, IReadOnlyList<string>> decks)
    {
        ArgumentNullException.ThrowIfNull(decks);

        var seats = new List<SeatDeck>(config.Players.Count);

        for (var playerIndex = 0; playerIndex < config.Players.Count; playerIndex++)
        {
            var playerConfig = config.Players[playerIndex];
            var id = new PlayerId(playerIndex);

            if (!decks.TryGetValue(id.ToString(), out var cards)
                && !decks.TryGetValue(playerConfig.DeckListId, out cards))
            {
                throw new ArgumentException(
                    $"No deck provided for player {id} ({playerConfig.DisplayName}).", nameof(decks));
            }

            seats.Add(new SeatDeck(id, playerConfig.DisplayName, playerConfig.DeckListId, cards));
        }

        return seats;
    }

    /// <summary>
    /// Asks the rules module which list each seat will actually be dealt, and refuses if the answer
    /// disagrees with what the caller supplied.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Measured, not inferred.</b> A pool that already held a deck under the seat's id dealt that
    /// deck while this constructor audited the caller's list: eight safe lands were supplied, a list
    /// containing an unread card with a trigger was played, and the replay recorded the safe one.
    /// The audit said clean and the table said otherwise, which is a refusal that never happened.
    /// </para>
    /// <para>
    /// The module returns the list it will deal - the supplied one when it holds no registry entry -
    /// and that returned list becomes the authoritative list for certification, dealing and
    /// recording. A disagreement is refused rather than resolved by preference: both lists claim to
    /// be the seat's deck, and choosing one silently would rewrite the recording.
    /// </para>
    /// </remarks>
    private IReadOnlyList<SeatDeck> ResolveAuthoritativeSeatDecks(IReadOnlyList<SeatDeck> supplied)
    {
        var seats = new List<SeatDeck>(supplied.Count);
        var refusals = new List<MatchAdmissionDiagnostic>();

        foreach (var seat in supplied)
        {
            var resolution = _rules.ResolveSeatDeck(seat);

            if (!resolution.Accepted)
            {
                refusals.Add(MatchAdmissionDiagnostic.ForDeck(
                    seat.Seat, seat.DeckId, resolution.Conflict ?? "the deck could not be resolved"));
                continue;
            }

            var cards = resolution.Cards ?? seat.Cards;
            seats.Add(ReferenceEquals(cards, seat.Cards) ? seat : seat with { Cards = cards });
        }

        if (refusals.Count == 0)
            return seats;

        // The public sentence is the same whatever the lists hold: it says a seat named a deck the
        // game already knows with different cards, and names neither the deck nor a card.
        const string publicReason =
            "The match was refused before it started: a seat named a deck that is registered with different cards.";

        throw new MatchAdmissionException(publicReason, publicReason, refusals);
    }

    /// <summary>
    /// Refuses two seats that name one deck id and supplied different card lists.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The two lists already disagreed before this check, and nothing said so.</b> The rules
    /// module keeps the first registration under a name, so seat one's Forests were dealt to seat
    /// two while both lists went into the recording - a replay then reads one deck id and cannot
    /// reproduce the table. Identical lists under one id are untouched: that is one deck that two
    /// seats happened to name the same way, which is legal and already works.
    /// </para>
    /// <para>
    /// The public reason names no card and no deck. The diagnostics do, because an operator who
    /// cannot see which pair disagreed cannot fix the lobby.
    /// </para>
    /// </remarks>
    private static void RefuseAmbiguousDeckIds(IReadOnlyList<SeatDeck> seats)
    {
        var byDeckId = new Dictionary<string, SeatDeck>(StringComparer.Ordinal);

        foreach (var seat in seats)
        {
            if (string.IsNullOrWhiteSpace(seat.DeckId))
                continue;

            if (byDeckId.TryGetValue(seat.DeckId, out var already) && !SameCards(already.Cards, seat.Cards))
            {
                throw new MatchAdmissionException(
                    "The match was refused before it started: two seats supplied different card lists for the same deck.",
                    "The match was refused before it started: the same deck id was used for two different decks.",
                    new[]
                    {
                        MatchAdmissionDiagnostic.ForMatch(
                            $"deck id '{seat.DeckId}' is named by {already.Seat} ({already.DisplayName}) and "
                            + $"{seat.Seat} ({seat.DisplayName}) with different card lists "
                            + $"({already.Cards.Count} vs {seat.Cards.Count} cards)"),
                    });
            }

            byDeckId[seat.DeckId] = seat;
        }
    }

    /// <summary>Two card lists holding the same cards, in any order.</summary>
    private static bool SameCards(IReadOnlyList<string> left, IReadOnlyList<string> right)
    {
        if (ReferenceEquals(left, right))
            return true;

        if (left.Count != right.Count)
            return false;

        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var card in left)
            counts[card] = counts.GetValueOrDefault(card) + 1;

        foreach (var card in right)
        {
            if (!counts.TryGetValue(card, out var remaining) || remaining == 0)
                return false;

            counts[card] = remaining - 1;
        }

        return true;
    }

    public MatchState State { get; }

    public MatchConfig Config { get; }

    public ulong Seed { get; }

    public IRandomSource Rng { get; }

    public IGameRules Rules => _rules;

    internal IPlayerViewBuilder? CreateSnapshotViewBuilder()
    {
        var builder = _viewBuilder.CreateSnapshotBuilder();
        return ReferenceEquals(builder, _viewBuilder) ? null : builder;
    }

    /// <summary>
    /// How this game scores a player - a public life total, prizes, whatever the format uses.
    /// </summary>
    /// <remarks>
    /// The engine never assumes "life" is life. It asks, because a game with prizes is lost when the
    /// prizes are gone and a format with a life floor is not lost at zero, and both of those
    /// are answers only the game module has.
    /// </remarks>
    public IScoreSystem ScoreSystem => _rules.ScoreSystem;

    /// <summary>True when this player has lost, as this game defines losing.</summary>
    public bool IsDefeated(PlayerId player) => _rules.ScoreSystem.IsDefeated(State, player);

    /// <summary>The reason to show in the log, or null while the player is still playing.</summary>
    public string? DefeatReason(PlayerId player) => _rules.ScoreSystem.DefeatReason(State, player);

    /// <summary>Card-data version this engine was built against. A snapshot refuses a different one.</summary>
    public string CardDataVersion => _replay.CardDataVersion;

    public MatchOutcome? Outcome => _rules.GetOutcome(State);

    public IEffectRuntime Runtime => _runtime;

    /// Destroys a permanent the way a card effect does, for a caller that holds the engine and not
    /// the runtime.
    /// </summary>
    /// <remarks>
    /// The runtime is internal to this assembly, and the runtime is what emits the destruction event a
    /// rules module listens for. A test that moved the card by hand would kill a card without
    /// anything watching, which is the bug this path exists to close.
    /// </remarks>
    public void DestroyPermanentThroughRuntime(CardInstanceId id, string source) =>
        _runtime.DestroyPermanent(id, source);

    internal long NextAbilityId() => _nextAbilityId++;

    internal long NextStackId() => _nextStackId++;

    internal long NextDecisionId() => _nextDecisionId++;

    // Peek, not take. The existing accessors hand out the next id and advance, so a snapshot that
    // read through them would consume ids and shift everything after it.
    internal long PeekNextAbilityId => _nextAbilityId;

    internal long PeekNextStackId => _nextStackId;

    internal long PeekNextDecisionId => _nextDecisionId;

    /// <summary>
    /// The single entry point for anything a player wants to do. Validates on the server side
    /// and rejects anything illegal, which is why a tampered client cannot cheat.
    /// </summary>
    public ActionResult Submit(GameAction action)
    {
        // One authoritative writer at a time. See _engineGate: a live match is driven by a
        // human seat and a background bot pump at the same time, and Submit is not atomic - it
        // executes, applies state-based actions and rebuilds views, and Execute moves cards.
        lock (_engineGate)
        {
            ArgumentNullException.ThrowIfNull(action);

            if (_rules.IsMatchConcluded(State))
                return ActionResult.Rejected("Match already finished.");

            if (!State.TryGetPlayer(action.Player, out _))
                return ActionResult.Rejected($"Unknown player {action.Player}.");

            // A pending decision blocks moves except its answer and explicitly permitted module actions.
            //
            // <b>The answer has to be exempt, and it was not.</b> The check sat above the dispatch and
            // rejected everything while a question was open — including ApplyDecisionAction. The first
            // card that asked a question therefore froze the match permanently: the engine said
            // "waiting for P1", no action could arrive that P1 might have sent, and the game was over
            // without a winner. Real multiplayer decks hit this on the first search: a six-seat
            // 100-card deck reached a ChooseCard search at action 11 and stayed there for the 200,000
            // actions the measurement allowed. BotMatchRunner submitted the answer correctly and was
            // refused; the same code still stands there, because nothing in the suite asked.
            //
            // <b>And the refusal was anonymous.</b> The message named the player who owed an answer
            // but not the reason, so a driver that answered the first pending question rather than
            // the right one looked exactly like a driver that answered it correctly.
            if (State.PendingDecisions.Count > 0
                && action is not ApplyDecisionAction
                && !_rules.AllowsActionDuringDecision(State, action))
            {
                var blocking = State.PendingDecisions[0];
                return ActionResult.Rejected(
                    $"Waiting for {blocking.Player} to answer decision {blocking.Id} ({blocking.Kind}).");
            }

            var playerTargets = _rules.ValidatePlayerTargets(State, action);
            if (!playerTargets.Accepted)
                return playerTargets;

            var result = _rules.Validate(State, action);
            if (!result.Accepted)
                return result;

            _replay.Entries.Add(new ReplayEntry
            {
                Index = _replayIndex++,
                Action = action,
                TurnNumber = State.TurnNumber,
                LogicalTime = State.LogicalTime,
            });

            _rules.Execute(State, action, _runtime);
            // An answer submitted through Submit closes its own question. SubmitAnswer has always
            // done this (it owns the close, because it owns the answer); Submit did not, so a
            // driver that submits ApplyDecisionAction directly - which BotMatchRunner and every
            // test fixture do - answered a question and left it open. The answer ran, the effect
            // applied, the mana was paid: and the question was still on the table, blocking
            // priority forever.
            //
            // Measured: a two-cost creature cast with four of the colour in the pool. Submit the
            // payment, the pool drops from four to two and PendingPayments is empty - the
            // payment happened. PendingDecisions still holds "id=1 PayMana" with the same two
            // options, and ResolveStack throws "The stack did not empty after 40 passes".
            //
            // Only on acceptance. A refused answer leaves its question open on purpose, so the
            // player can answer again - taking it off first would leave a match blocked on a
            // question nobody is being asked any more.
            if (action is ApplyDecisionAction apply
                && _rules.LastDecisionResult.Success)
            {
                State.RemovePendingDecision(apply.Request.Id);
            }

            // CR 704.3: state-based actions are checked before a player would receive priority, and a
            // player receives priority after every action. Without this a player whose life total fell
            // to zero keeps playing - the rules module has RunStateBasedActions, the core has the
            // runtime, and nothing ever called the one from the other.
            //
            // Measured on a real server: two players at 16 and -25 life, 2,111 actions, and a match
            // that would not end. The engine had all the pieces; the two halves of the rule were never
            // joined. It runs AFTER the action, because that is when priority moves, and it runs before
            // the outcome is reported, because a player at zero is out before anyone is told whose turn
            // it is.
            RunStateBasedActions();

            // <b>And the views are built from the finished position, not from the middle of it.</b>
            //
            // This used to run before the state-based actions. A rules module's Execute can move a
            // card, draw, switch the active player - and it can raise a question. When it raised one,
            // the view was built from a half-finished position: the seat that had just drew was handed
            // the legal actions of a turn the match had already left.
            //
            // Measured in a duel: a match failed roughly one run in twenty with "no legal action,
            // though nobody has lost", in the Draw phase, with an untouched library. Asking the rules
            // module directly for the same position returned the full offer, and so did dropping the
            // view cache and asking again - so the rules were right and the CACHED VIEW WAS STALE. A
            // view is a promise about a position, and the engine broke that promise inside the very
            // call that changed the position.
            //
            // RunStateBasedActions refreshes on its own when it applies something, so the common case
            // still builds the views once. The difference is that they are built from a position the
            // engine has finished with.
            RefreshViews();

            if (Outcome is not null)
            {
                RefreshViews();
            }

            return ActionResult.AcceptedResult;
        }
        }

    // The boundary is active only while applying a legacy replay entry, never in live play
    // or snapshot restore. Scope it under the same writer lock as Submit.
    internal ActionResult SubmitLegacyReplayStep(GameAction action)
    {
        lock (_engineGate)
        {
            _runtime.LegacyReplayStep = true;
            try { return Submit(action); }
            finally { _runtime.LegacyReplayStep = false; }
        }
    }

    /// <summary>Applies a decision answer. Also fully validated server-side.</summary>
    public ActionResult SubmitAnswer(DecisionAnswer answer)
    {
        // Same reason and same lock as Submit: an answer resolves a question, and resolving one
        // runs a rules module's Execute, which moves cards. The monitor is reentrant, so the
        // RunStateBasedActions and RefreshViews below do not need to know about this.
        lock (_engineGate)
        {
            ArgumentNullException.ThrowIfNull(answer);

            if (_rules.IsMatchConcluded(State))
                return ActionResult.Rejected("Match already finished.");

            var request = State.FindPendingDecision(answer.Id);
            if (request is null)
                return ActionResult.Rejected($"No pending decision {answer.Id}.");

            // Apply the same module validation as Submit, using the authoritative request owner.
            var action = new ApplyDecisionAction(request, answer) { Player = request.Player };
            var actionValidation = _rules.Validate(State, action);
            if (!actionValidation.Accepted)
                return actionValidation;

            var validation = DecisionValidator.Validate(request, answer);
            if (!validation.Success)
                return ActionResult.Rejected(validation.Error ?? "Invalid decision answer.");

            _replay.Entries.Add(new ReplayEntry
            {
                Index = _replayIndex++,
                Answer = answer,
                TurnNumber = State.TurnNumber,
                LogicalTime = State.LogicalTime,
            });

            _rules.Execute(State, action, _runtime);

            // The decision stays pending if the application refused the answer. Taking it off first and
            // then failing leaves a match blocked on a question no one can answer any more.
            var applied = _rules.LastDecisionResult;

            if (!applied.Success)
            {
                RefreshViews();
                return ActionResult.Rejected(applied.Error ?? "The answer was refused.");
            }

            State.RemovePendingDecision(answer.Id);
            RunStateBasedActions();

            RefreshViews();
            return ActionResult.AcceptedResult;
        }
        }

    /// <summary>Recomputes state-based actions, as the rules require between any two game actions.</summary>
    /// <summary>
    /// Asks the rules module what an empty library means in this format.
    ///
    /// The core holds no format knowledge: it reports the condition and lets the format decide. A
    /// duel loses on the spot; a multiplayer format may keep the player in the game and let the life
    /// rule eliminate them, which is the difference between the two and nothing the core can know.
    /// </summary>
    internal bool HandleEmptyLibrary(IEffectRuntime runtime, PlayerId player) =>
        _rules.HandleEmptyLibrary(State, runtime, player);

    public IReadOnlyList<string> RunStateBasedActions()
    {
        var applied = _rules.ApplyStateBasedActions(State, _runtime);
        var triggersPlaced = _rules.PlacePendingTriggers(State, _runtime);
        if (applied.Count > 0 || triggersPlaced)
            RefreshViews();
        return applied;
    }

    /// <summary>
    /// The view for one seat: the cached one, or a fresh build if there is none yet.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The read takes the same lock the refresh publishes under.</b> A
    /// <c>ConcurrentDictionary</c> makes each individual read and write safe, and that is not what
    /// this needs: a caller reads the view together with the state, and the two have to describe the
    /// same position. Publishing the seats one at a time meant a reader could catch the first seat's
    /// new view next to the second seat's old one.
    /// </para>
    /// <para>
    /// Measured: a duel test failed about one run in thirty with an empty offer in the
    /// Draw phase while the state said one player was on turn and the view said the other. A probe
    /// that drove the engine without the server's background bot pump ran sixty full duels and never
    /// saw it, which is what identified the second thread as the cause.
    /// </para>
    /// <para>
    /// <b>A miss builds outside the lock and then publishes, for the same reason
    /// <see cref="RefreshViews"/> does.</b> The build is the expensive part; holding the lock across it
    /// would make every reader wait for every build.
    /// </para>
    /// </remarks>
    public PlayerView ViewFor(PlayerId viewer)
    {
        lock (_viewGate)
        {
            if (_views.TryGetValue(viewer, out var v))
                return v;
        }

        // A miss builds under the engine gate, the lock Submit and SubmitAnswer hold while they change the state: a view is
        // never built from a position that another thread is in the middle of changing (RefreshViews only marks the views
        // stale). The same thread inside Submit re-enters the gate.
        PlayerView gebaut;
        lock (_engineGate)
        {
            lock (_viewGate)
            {
                if (_views.TryGetValue(viewer, out var vorhanden))
                    return vorhanden;
            }

            gebaut = _viewBuilder.Build(State, viewer, _rules);

            lock (_viewGate)
            {
                // Another thread may have published one while this was being built. A cached view is
                // newer than a view built from a state that has moved on, so the cached one wins.
                if (_views.TryGetValue(viewer, out var vorhanden))
                    return vorhanden;

                _views[viewer] = gebaut;
            }
        }

        return gebaut;
    }

    /// <summary>
    /// Forgets the cached views, so the next read rebuilds them from the current state.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The cache is a promise about how a match changes: a view is rebuilt after every submitted
    /// action, because a submitted action is the only thing that may change the state. Code that
    /// writes to the state directly - a rules module resolving something while it computes the
    /// offer, or a test setting up a position - breaks that promise, and the symptom is a view
    /// that describes an earlier turn.
    /// </para>
    /// <para>
    /// <b>This is the escape hatch, not the fix.</b> Calling it after every state write in the
    /// engine would rebuild views twice per action and hide the class of bug where a rule
    /// mutates the state while it is being asked what is legal. It exists for the caller that
    /// knows it has changed the state behind the engine's back - a test fixture, a replay tool -
    /// and it is deliberately awkward to reach.
    /// </para>
    /// </remarks>
    public void LeereViewCache() => _views.Clear();

    /// <summary>
    /// Rebuilds every seat's view, and publishes them together rather than one at a time.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Why the builds happen into a scratch dictionary first.</b>
    /// A live match has more than one thread calling into the engine: the server runs a bot pump on
    /// a background task ("One pump for all rooms", LobbyRegistry), and a human seat submits from its
    /// own. Both go through <see cref="Submit"/>, so the state is safe - but the view cache was not,
    /// and it showed.
    /// </para>
    /// <para>
    /// <b>Measured in a duel test that used the server fixture.</b> The test failed
    /// roughly one run in thirty with "no legal action, though nobody has lost", in the Draw phase,
    /// with an untouched library. The two values disagreed: <c>state.ActivePlayer</c> said P0 and the
    /// cached view said P1. The rules module answered correctly when asked directly, and a probe
    /// driving <c>MatchEngine</c> without the server's bot pump ran sixty full duels and never saw it
    /// - the bot thread is what made it visible, by existing.
    /// </para>
    /// <para>
    /// The cause is not the dictionary - it is a <c>ConcurrentDictionary</c> - it is that the
    /// entries were published one at a time. A reader between the two writes saw a view built before
    /// the turn change next to a state that had already made it, and the two answers to "whose turn
    /// is it" disagreed. Each individual read was well-formed; the pair was not.
    /// </para>
    /// <para>
    /// Building first and publishing under the lock closes that window: a reader either sees the old
    /// pair or the new one, never half of each. The lock is not there to make the dictionary safe -
    /// it is there to make <b>the set of views</b> atomic, and the set is the thing callers read.
    /// </para>
    /// <para>
    /// The cost is one dictionary allocation per submitted action, holding at most two entries. A
    /// view build walks every zone and every known card, so this is noise next to what it already
    /// does twice.
    /// </para>
    /// </remarks>
    private void RefreshViews()
    {
        // The views of the new position are built when a seat asks for one (ViewFor), not here for every seat: a submitted
        // action called this up to three times and built every seat's view each time, and in a four-seat match one of the
        // twelve was read. Forgetting them all at once keeps the set atomic: a reader sees the old pair or builds from the
        // new position under the engine gate, never half of each.
        lock (_viewGate)
            _views.Clear();
    }

    private readonly object _viewGate = new();

    /// <summary>
    /// Serialises everything that writes the match, and everything that reads a consistent position.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>This lock is the fix for a real corruption, and it is not about the view cache.</b>
    /// </para>
    /// <para>
    /// A live match has more than one caller. The server starts a background pump that drives bot
    /// seats ("One pump for all rooms", <c>LobbyRegistry</c>), and a human seat submits from its own
    /// request - both into the same <see cref="MatchEngine"/>. <c>Submit</c> is not atomic: it
    /// validates, executes, applies state-based actions and rebuilds views, and a rules module's
    /// <c>Execute</c> moves cards between zones, draws, switches the active player and raises
    /// questions.
    /// </para>
    /// <para>
    /// Two callers interleaving those steps corrupt the match. Reproduced with a probe running a
    /// duel with a second thread submitting at the same time: a card moving to the
    /// graveyard threw <c>ArgumentOutOfRangeException</c> from <c>Zone.Remove</c> -
    /// <c>List&lt;T&gt;.Remove</c> on a list another thread was mutating. The card was in the zone and
    /// the zone said it was not, which is the state every later rule then reads.
    /// </para>
    /// <para>
    /// <b>Why a lock and not a concurrent collection.</b> The damage is never one list. It is a
    /// position: cards, zones, the turn, the phase, the open questions, and the two views of that
    /// position, all of which have to agree with each other. Making each collection individually safe
    /// does not make the position safe, and it is the position a rules module reads.
    /// </para>
    /// <para>
    /// <b>Why it is a plain monitor and not something clever.</b> One authoritative thread calling
    /// into the engine is already what the server documents and what its own room lock assumes; this
    /// makes the engine keep that promise when a caller forgets to. The lock is uncontended in the
    /// common case - one human and no bot - and held for the length of one action, which is the same
    /// work the caller was going to do anyway.
    /// </para>
    /// <para>
    /// Re-entrancy is deliberate and required: <c>Submit</c> calls <c>RunStateBasedActions</c> and
    /// <c>RefreshViews</c>, which are also entry points a caller may reach directly, and a
    /// non-reentrant lock would deadlock on the very first action.
    /// </para>
    /// </remarks>
    private readonly object _engineGate = new();

    public MatchReplay ExportReplay() => _replay;

    public IReadOnlyList<string> Fingerprint() => State.EventLines;

    /// <summary>
    /// How many actions have been submitted to this engine.
    ///
    /// Exposed because rollback needs a position in the log to cut at, and because a caller has to
    /// be able to tell "nothing happened yet" from "the history was trimmed". It counts submissions,
    /// not accepted actions, so it also answers "how much did this client try to do" - which is the
    /// number a rate limit or an abuse check wants.
    /// </summary>
    public int SubmittedActionCount => (int)_replayIndex;


    /// <summary>
    /// Cuts the replay log back to a known length.
    ///
    /// A rollback has to shorten the log, not just restore the state: the entries after the rollback
    /// point describe a branch the game left, and a replay that still contains them claims moves the
    /// game no longer made. Anything reading the log afterwards - the fingerprint, an export, a
    /// reconnect - would otherwise report a history that never happened.
    ///
    /// The counter moves with the log, so the next entry continues the numbering of the branch being
    /// kept rather than jumping forward over the discarded one.
    /// </summary>
    internal void TrimReplayTo(int entryCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(entryCount);

        // Clamped, not rejected. A restore can legitimately be asked for more entries than the log
        // still holds: a snapshot records *where* the log was, not a copy of it, so restoring an older
        // point and then a newer one asks for entries the first restore already discarded. Throwing
        // there makes a snapshot unrestorable, which turns a recoverable situation - the log is
        // shorter than it was - into a failed rollback with no way forward.
        //
        // The counter follows the list, because the two must not be able to disagree: the counter is
        // what a later snapshot records, and a counter the list cannot justify is a snapshot that
        // cannot be restored.
        var keep = Math.Min(entryCount, _replay.Entries.Count);

        if (keep < _replay.Entries.Count)
            _replay.Entries.RemoveRange(keep, _replay.Entries.Count - keep);

        _replayIndex = (long)keep;
    }

    /// <summary>
    /// Puts a stored state back into this engine.
    ///
    /// The configuration and the rules are left alone. A snapshot restores a match, not the game it
    /// is being played under, and swapping the rules out underneath a live match would be a different
    /// operation and needs a different name.
    ///
    /// The replay log is trimmed to the entries the restored state actually reflects. A rollback
    /// followed by different moves must produce a replay of what happened, not of the branch that was
    /// taken back - otherwise the replay is a fiction and the fingerprint check that guards every
    /// rules change becomes worthless.
    /// </summary>
    internal void RestoreState(MatchSnapshot snapshot, IPhaseContext? phaseContext)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var target = snapshot.State;

        State.ClearForRestore();

        foreach (var player in target.Players)
        {
            var restored = State.RegisterPlayer(new PlayerId(player.Id), player.DisplayName, player.StartingLife);
            restored.Life = player.Life;
            // The constructor takes the starting life as the first life total only; a rules module that records the
            // starting life itself gets it back here, or a restored match snapshots differently.
            restored.StartingLife = player.StartingLife;
            restored.LostByDeckOut = player.LostByDeckOut;
            restored.FatigueDamage = player.FatigueDamage;
            restored.HasLost = player.HasLost;
            restored.LossReason = player.LossReason;

            foreach (var (type, amount) in player.Resources)
                restored.Resources.Set(type, amount);

            // A promise a card made before the savepoint has to be made again after the restore, or
            // the rolled-back match would quietly forget a draw it had already granted.
            restored.Delayed.AddRange(player.Delayed);
        }

        foreach (var card in target.Cards)
        {
            var instance = new CardInstance(
                new CardInstanceId(card.Id),
                card.DefinitionId,
                card.Zone,
                card.Owner,
                card.Controller);

            instance.IsFaceDown = card.IsFaceDown;
            instance.IsTapped = card.IsTapped;
            instance.PhasedOut = card.PhasedOut;
            instance.TextReplacements = card.TextReplacements.ToList();
            instance.IsToken = card.IsToken;
            instance.Finish = CardFinish.SanitizeCopy(card.Finish);
            instance.HasSummoningSickness = card.HasSummoningSickness;
            instance.TurnEnteredPlay = card.TurnEnteredPlay;
            instance.Damage = card.Damage;
            instance.PreventedDamage = card.PreventedDamage;
            instance.AttackingPlayer = card.AttackingPlayer;
            instance.IsAttacking = card.IsAttacking;
            instance.HasBeenBlocked = card.HasBeenBlocked;
            instance.BlockedBy.AddRange(card.BlockedBy.Select(id => new CardInstanceId(id)));

            // Wohin eine Aura gehaengt, ist Teil des Zustands und nicht Buchhaltung des Moduls. Ohne
            // das stellte eine Ruecknahme alle Auren frei: die Aura war auf dem Battlefield, ihr
            // Wirt auch, und der gedruckte Bonus war weg, ohne dass etwas im Zustand das erklaerte.
            instance.AttachedTo = card.AttachedTo is { } host ? new CardInstanceId(host) : null;

            instance.Counters.AddRange(card.Counters.Select(c => new Counter(c.Type, c.Amount)));

            // The card's own flags travel with it. A module that stores a fact on the card — the
            // a module may keep a card's battle position there, which IsFaceDown does not
            // answer — had it restored as absent, so a saved match came back with its set cards
            // standing in the other position: same card, same zone, wrong game.
            //
            // A snapshot written before the field exists carries an empty list, which restores
            // exactly what those files used to restore; nothing is invented for them. A null list is
            // refused upstream with the other malformed rows rather than cleared into here.
            foreach (var tag in card.Tags)
                instance.Tags.Add(tag);
            instance.StatModifiers.AddRange(card.StatModifiers
                .Select(s => new StatModifier(s.Stat, s.Delta, s.Source, s.DurationTurns)));
            instance.TurnBound.AddRange(card.TurnBound
                .Select(e => e.ToEffect()));

            State.AddRestoredCard(instance);
        }

        // Zones before their contents, because a card is put into a zone that has to exist first.
        foreach (var zone in target.Zones)
        {
            // The slot goes with it. Dropping it here would rebuild five counted zones as one on
            // every rollback: the zone would still exist, still accept cards, and four of the five
            // would come back empty with nothing in the state to say why.
            var id = new ZoneId(zone.Kind, zone.Owner, zone.Slot);
            State.AddRestoredZone(id);

            // Ueber eine Kopie. "target" soll ein Snapshot sein, und das Lesen seiner internen
            // Liste waere eine Annahme ueber eine Klasse, die es nicht gibt: Zone.Order ist die
            // echte Liste, kein Standbild. Sobald Restore und die Zone dieselbe Zone sind, waere
            // jedes Einfuegen eine Aenderung waehrend der Iteration.
            foreach (var cardId in zone.Order.ToList())
                State.Zone(id).InsertAtBottom(new CardInstanceId(cardId));
        }

        State.TurnNumber = target.TurnNumber;
        State.ActivePlayer = target.ActivePlayer;
        State.PriorityPlayer = target.PriorityPlayer;
        State.Phase = target.Phase;
        State.LogicalTime = target.LogicalTime;
        State.PriorityPassedTwice = target.PriorityPassedTwice;
        State.PriorityChainStart = target.PriorityChainStart;
        State.SkipFirstDraw = target.SkipFirstDraw;
        State.StartedWithPriority = target.StartedWithPriority;

        if (target.TurnOrder.Count > 0)
            State.SetTurnOrder(target.TurnOrder.Select(i => new PlayerId(i)));
        // After the order: setting an order starts it at its first player.
        State.NextTurnPlayerIndex = target.NextTurnPlayerIndex;
        State.SetTurnTeams(target.TurnTeams?.Select(team => team.Select(i => new PlayerId(i))));

        // Older snapshots could derive the next id from surviving cards alone.
        State.RestoreIdCounters(MatchSnapshotter.NextCardIdAfterStackSources(target.NextCardId, target.Stack), target.NextEventId);
        RestoreIdCounters(target.NextAbilityId, target.NextStackId, target.NextDecisionId);
        _rules.RestoreCounters(target.ModuleCounters);
        State.RestoreEventLines(target.EventLines);
        State.RestoreViewLogLines(target.ViewLogLines);
        // The recent throws every view shows; validated by the snapshotter before anything was cleared.
        State.RandomOutcomes.Restore(target.RandomOutcomes?.Select(row => SnapshotRandomOutcome.ToView(row)!).ToArray()
            ?? Array.Empty<RandomOutcomeView>());

        // The phase context goes back through the rules module, which is the only thing that knows
        // what it means. A core that tried to interpret one game's combat step would be a second,
        // divergent implementation of the format.
        //
        // It arrives already parsed, and that is deliberate: the caller parses it before the first
        // line above clears the destination, because a rejected context has to refuse the whole
        // restore instead of leaving a half-restored match behind. Parsing here as well would repeat
        // a module side effect for nothing.
        State.PhaseContext = phaseContext;

        // The stack goes back in the order it was captured. The order is the rules - the top resolves
        // first - and a restore that kept the entries but not the order would produce a match where
        // two spells resolve the other way round, each individually correct.
        //
        // It was not restored at all before this. A rewind in the middle of a spell sequence lost
        // everything that was waiting to resolve: the cards came back, the phase came back, the turn
        // came back, and the stack silently did not. Found by a retargeting test that rewound and
        // then asked what the stack held.
        State.ReplaceStack(target.Stack.Select(entry =>
        {
            // Die Faehigkeit kommt vom Regelmodul und die Aufloesung aus dem Core. Getrennt, weil
            // ICardAbility ein Interface ist und der Core eine Faehigkeit nicht bauen kann - und
            // weil die Aufloesung ohne die Faehigkeit vollstaendig ist: Ziele, Stack-Ziele, Modi
            // und Protokoll stehen drin.
            var plain = ParsePlainResolution(entry.ResolutionJson);
            var ability = _rules.ParseCardAbility(entry.AbilityJson);

            var restored = new StackEntry(
                new StackItemId(entry.Id),
                new CardInstanceId(entry.SourceCard),
                new AbilityInstanceId(entry.Ability),
                entry.Description,
                entry.Controller,
                RebuildResolution(ability, plain, entry),
                entry.Kind);

            // Ein gecounterter Eintrag ist noch auf dem Stack: CR 608.2b entfernt ihn erst, wenn der
            // naechste Spieler Prioritaet bekommt. Ohne dieses Flag loest er nach einer Ruecknahme
            // wieder auf, obwohl die Ruecknahme in einen Stand zurueckgeht, in dem er schon
            // gecountert war.
            restored.Countered = entry.Countered;

            return restored;
        }));

        // And the open decisions, for the same reason and with the same consequence: a rewind that
        // dropped them left the game waiting for an answer to a question it no longer remembered
        // asking, and told the player who had to answer it that nothing was waiting.
        // Und die Zauber-Zaehler, aus demselben Grund: ein Rewind, der sie verliert, laesst den
        // dritten Zauber eines Zuges wie den ersten aussehen.
        foreach (var (key, count) in target.SpellCastCounts)
            State.SetSpellCastCount(key, count);

        foreach (var answer in target.PaymentAnswers)
            State.RecordPaymentAnswer(new DecisionId(answer.DecisionId), answer.Paid);

        foreach (var payment in target.PendingPayments)
        {
            State.OpenPayment(
                new DecisionId(payment.DecisionId),
                new PendingPayment(new PlayerId((int)payment.Player), payment.Amount, payment.Description, payment.ResolutionId));
        }

        State.ReplacePendingDecisions(target.PendingDecisions.Select(decision => new DecisionRequest(
            new DecisionId(decision.Id),
            decision.Player,
            // Der Default ist ChooseCard und nicht etwas, das es nicht gibt: eine Entscheidung, die
            // keinen lesbaren Namen traegt, ist am ehesten eine Kartenauswahl, und ein Default, der
            // nicht existiert, wuerde die ganze Wiederherstellung ablehnen.
            Enum.TryParse<DecisionKind>(decision.Kind, out var kind) ? kind : DecisionKind.ChooseCard,
            decision.Prompt,
            ParseDecisionOptions(decision.OptionsJson),
            decision.MinSelections,
            decision.MaxSelections,
            decision.AbilityId)
            {
                RequiresOrdering=decision.RequiresOrdering,
                MoveToZone=decision.MoveToZone,
                TapOnArrival=decision.TapOnArrival,
            }));


        // The replay log is cut to the position the snapshot was taken at. Anything after that
        // happened in a branch that no longer exists.
        TrimReplayTo(target.ReplayEntryCount);

        // Snapshot preflight validates the concrete generator and all continuation words.
        var random = snapshot.RandomState!;
        ((DeterministicRandom)Rng).RestoreState(random.S0, random.S1, random.S2, random.S3);
        CoinTosser.RestoreRandomState(_runtime, snapshot.CoinRandomState);

        // The cached views are dropped and rebuilt. Without this they keep describing the board as it
        // was *before* the rewind, and every caller that reads a view straight after a restore - the
        // room handing one back as its answer, being the case that matters - is told the rewind did
        // nothing. The state was restored correctly; the description of it was not.
        _views.Clear();
        RefreshViews();
    }

    /// <summary>
    /// Reads back a resolution that was serialised into the snapshot.
    /// </summary>
    /// <remarks>
    /// Returns null rather than throwing when the JSON is not a resolution. A snapshot whose
    /// resolution cannot be read is a snapshot from a different engine, and the version check above
    /// is what should have caught it - a stack entry with no resolution is still a stack entry, and
    /// losing the whole match to one unread entry is worse than resolving it into nothing.
    /// </remarks>
    private static ResolutionSerializer.PlainResolution? ParsePlainResolution(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            return ResolutionSerializer.DeserializeResolution(json, SnapshotJsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Puts a module-read ability and a core-read resolution back into one object.</summary>
    /// <remarks>
    /// The two halves come from different places on purpose and are joined here rather than in the
    /// module: the module knows how to build an ability, the core knows what a resolution is, and
    /// neither of them alone can build the whole thing.
    /// </remarks>
    /// <remarks>
    /// Never returns null, and that is the point. A stack entry always has a resolution, because a
    /// resolution that cannot be read is still a resolution - the best one available is the one with
    /// a placeholder ability, which resolves into a log line saying it could not be read. A stack
    /// entry with a null resolution would throw the moment something asked what it targets, which is
    /// the first thing the rules module does with it.
    /// </remarks>
    private static AbilityResolution RebuildResolution(
        ICardAbility? ability,
        ResolutionSerializer.PlainResolution? plain,
        MatchSnapshot.SnapshotStackEntry entry)
    {
        if (plain is null)
        {
            // Kein lesbarer Teil des Snapshots: die Minimalform, die ein Stack-Eintrag braucht, um
            // zu existieren. Die Ziele sind leer, und das ist ehrlicher als welche zu erfinden.
            return new AbilityResolution(
                new AbilityInstanceId(entry.Ability),
                ability ?? PlaceholderAbility.Instance,
                new CardInstanceId(entry.SourceCard),
                entry.Controller,
                Array.Empty<CardInstanceId>());
        }

        var resolution = new AbilityResolution(
            plain.Id,
            ability ?? PlaceholderAbility.Instance,
            plain.Source,
            plain.Controller,
            plain.Targets,
            plain.ChosenModes,
            plain.StackTargets,
            plain.PlayerTargets) { EventController = plain.EventController, TriggerObject = plain.TriggerObject };
        if (plain.SuspendedDecisionId is { } decision) resolution.SuspendForDecision(new DecisionId(decision));
        resolution.Log.AddRange(plain.Log ?? Array.Empty<string>());
        return resolution;
    }

    private static IReadOnlyList<DecisionOption> ParseDecisionOptions(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return Array.Empty<DecisionOption>();

        try
        {
            return JsonSerializer.Deserialize<List<DecisionOption>>(json, SnapshotJsonOptions)
                   ?? new List<DecisionOption>();
        }
        catch (JsonException)
        {
            // Leere Optionen statt einer Ausnahme: eine Entscheidung ohne Optionen kann nicht
            // beantwortet werden, aber sie blockiert das Spiel nicht fuer immer, und der Spieler
            // sieht eine leere Liste statt eines Absturzes.
            return Array.Empty<DecisionOption>();
        }
    }

    /// <summary>
    /// The serializer settings the snapshot used, so what is read back matches what was written.
    /// </summary>
    /// <remarks>
    /// Shared with <c>SnapshotJson</c> rather than a second set of options. Two option sets that
    /// look the same are not the same: a difference in a converter turns every enum into a number
    /// on one side and a name on the other, and the restore silently produces a stack of zeroes.
    /// </remarks>
    private static JsonSerializerOptions SnapshotJsonOptions { get; } = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };
}

/// <summary>Internal action wrapper that carries a decision request plus the answer into the rules.</summary>
public sealed record ApplyDecisionAction(DecisionRequest Request, DecisionAnswer Answer) : GameAction
{
    public override string Describe() => $"Answer {Request.Kind} decision {Request.Id}";
}

/// <summary>Server-side validator for decision answers. Never trusts the client's selection.</summary>
public static class DecisionValidator
{
    // A payment question may offer thousands of options, and each of them is validated when they are offered.
    private const int IndexedFrom = 64;
    private static readonly ConditionalWeakTable<IReadOnlyList<DecisionOption>, Dictionary<string, int>> Positions = new();

    /// <summary>The first option with this id. Long lists are indexed once; an index that no longer fits its list is not trusted.</summary>
    private static DecisionOption? Find(IReadOnlyList<DecisionOption> options, string id)
    {
        if (id is not null && options.Count >= IndexedFrom)
        {
            var positions = Positions.GetValue(options, static list =>
            {
                var index = new Dictionary<string, int>(list.Count, StringComparer.Ordinal);
                for (var i = 0; i < list.Count; i++) index.TryAdd(list[i].Id, i);
                return index;
            });
            if (positions.TryGetValue(id, out var position) && position < options.Count
                && string.Equals(options[position].Id, id, StringComparison.Ordinal)) return options[position];
        }

        return options.FirstOrDefault(option => string.Equals(option.Id, id, StringComparison.Ordinal));
    }

    public static DecisionValidation Validate(DecisionRequest request, DecisionAnswer answer)
    {
        if (request.Id != answer.Id)
            return DecisionValidation.Fail("Decision id mismatch.");

        // Null is malformed input, not an allowed empty choice in an optional question.
        if (answer.SelectedOptionIds is null)
            return DecisionValidation.Fail("A selection list is required.");

        if (request.Kind == DecisionKind.ChooseBlockerPiles)
            return BlockerPileChoice.TryRead(request, answer, out _) ? DecisionValidation.Ok
                : DecisionValidation.Fail("Submit every blocker pile, including empty piles, using the offered creatures.");

        if (answer.SelectedOptionIds.Count < request.MinSelections)
            return DecisionValidation.Fail($"Select at least {request.MinSelections} option(s).");

        if (answer.SelectedOptionIds.Count > request.MaxSelections)
            return DecisionValidation.Fail($"Select at most {request.MaxSelections} option(s).");

        if (request.RequiresOrdering)
        {
            var all = request.Options.Select(o => o.Id).ToList();
            if (!answer.SelectedOptionIds.OrderBy(x => x, StringComparer.Ordinal)
                    .SequenceEqual(all.OrderBy(x => x, StringComparer.Ordinal)))
                return DecisionValidation.Fail("All options must be included exactly once when ordering.");
        }
        else if (answer.SelectedOptionIds.Distinct(StringComparer.Ordinal).Count() != answer.SelectedOptionIds.Count)
        {
            return DecisionValidation.Fail("Duplicate selections are not allowed.");
        }

        foreach (var id in answer.SelectedOptionIds)
        {
            var option = Find(request.Options, id);
            if (option is null)
                return DecisionValidation.Fail($"Unknown option '{id}'.");
            if (!option.Enabled)
                return DecisionValidation.Fail($"Option '{id}' is not available.");
        }

        return DecisionValidation.Ok;
    }
}

/// <summary>
/// Concrete <see cref="IEffectRuntime"/>: the single place where state actually changes.
/// Rules modules and effect components never mutate the state directly; they go through here,
/// so every change is event-emitting and replay-loggable.
/// </summary>
internal sealed class EffectRuntime : IEffectRuntime
{
    private readonly MatchEngine _engine;

    public EffectRuntime(MatchEngine engine, IRandomSource rng)
    {
        _engine = engine;
        Rng = rng;
    }

    public MatchState State => _engine.State;

    public IRandomSource Rng { get; }

    internal bool LegacyReplayStep { get; set; }

    public void RequireReplayRepairRevision()
    {
        if (LegacyReplayStep)
            throw new ReplayRepairBoundaryException();
    }

    public void MoveCard(CardInstanceId id, ZoneId to) => MoveCard(id, to, false);

    public void MoveCardToBattlefieldTapped(CardInstanceId id) => MoveCard(id, ZoneId.Battlefield, false, forceTapped: true);

    public void MoveCardToBattlefieldWithCounters(CardInstanceId id, IReadOnlyList<(string Type, int Amount)> counters) =>
        MoveCard(id, ZoneId.Battlefield, false, entryCounters: counters);

    public void MoveCardsToBattlefieldTappedTogether(IReadOnlyList<CardInstanceId> cards) => MoveCardsToBattlefieldTogether(cards, tapped: true);

    public void MoveCardsToBattlefieldTogether(IReadOnlyList<CardInstanceId> cards) => MoveCardsToBattlefieldTogether(cards, tapped: false);

    private void MoveCardsToBattlefieldTogether(IReadOnlyList<CardInstanceId> cards, bool tapped)
    {
        ArgumentNullException.ThrowIfNull(cards);
        var destination = ZoneId.Battlefield;
        var seen = new HashSet<CardInstanceId>();
        var moves = cards.Select(id =>
        {
            var card = State.Cards.Get(id);
            var from = card.Zone;
            if (!seen.Add(id) || from == destination || !State.TryGetZone(from, out var source)
                || !source.Order.Contains(id))
                throw new InvalidOperationException("The battlefield entry group contains an invalid source card.");
            return (Card: card, From: from, Source: source);
        }).ToArray();
        PlaceBattlefieldGroup(moves, tapped);
    }

    private void PlaceBattlefieldGroup((CardInstance Card, ZoneId From, Zone Source)[] moves, bool forceTapped = false)
    {
        if (moves.Length == 0) return;
        var destination = ZoneId.Battlefield;

        // No member is on the battlefield yet when any as-entry predicate reads the state.
        var tapped = moves.Select(move => _engine.Rules.ShouldEnterTapped(State, move.Card.Id, move.From, destination) || forceTapped).ToArray();
        var counters = moves.Select(move => _engine.Rules.BattlefieldEntryCounters(State, move.Card.Id, move.From)).ToArray();
        for (var i = 0; i < moves.Length; i++)
        {
            var move = moves[i];
            PlaceMovedCard(move.Card, move.From, move.Source, destination, libraryTop: false, entersTapped: tapped[i], counters[i]);
        }
        // Ordinary per-card events still identify the members in input order; triggers see the entire group.
        for (var i = 0; i < moves.Length; i++)
            PublishZoneChange(moves[i].Card.Id, moves[i].From, destination, counters[i]);
    }

    public void ExileGraveyardTogether(PlayerId player) => ExileGraveyardGroup([player]);

    public void ExileGraveyardsTogether(IReadOnlyList<PlayerId> players) => ExileGraveyardGroup(players);

    public int ExileFromGraveyardTogether(PlayerId player, Func<CardDefinition, bool> matches)
    {
        ArgumentNullException.ThrowIfNull(matches);
        return ExileGraveyardGroup([player], matches);
    }

    public void ExileAllGraveyardsTogether() => ExileGraveyardGroup(State.Players.Select(player => player.Id));

    public int ExileFromAllGraveyardsTogether(Func<CardDefinition, bool> matches)
    {
        ArgumentNullException.ThrowIfNull(matches);
        return ExileGraveyardGroup(State.Players.Select(player => player.Id), matches);
    }

    private int ExileGraveyardGroup(IEnumerable<PlayerId> players, Func<CardDefinition, bool>? matches = null)
    {
        var seen = new HashSet<CardInstanceId>();
        var moves = new List<(CardInstance Card, ZoneId From, Zone Source, ZoneId To)>();
        foreach (var player in players)
        {
            var from = ZoneId.Of(ZoneKind.Graveyard, player);
            if (!State.TryGetZone(from, out var source)) continue;
            foreach (var id in source.Order)
            {
                var card = State.Cards.Get(id);
                if (card.Zone != from || !seen.Add(id))
                    throw new InvalidOperationException("The graveyard exile group contains an invalid source card.");
                if (!card.IsToken && (matches is null || matches(State.Cards.GetDefinition(id))))
                    moves.Add((card, from, source, _engine.Rules.ReplaceGroupDestination(State, id, from, ZoneId.Of(ZoneKind.Exile, card.Owner))));
            }
        }
        PlaceExileGroup(moves);
        return moves.Count;
    }

    public void ExileCardsTogether(IReadOnlyList<CardInstanceId> cards)
    {
        ArgumentNullException.ThrowIfNull(cards);
        var seen = new HashSet<CardInstanceId>();
        var moves = cards.Select(id =>
        {
            var card = State.Cards.Get(id);
            var from = card.Zone;
            var to = ZoneId.Of(ZoneKind.Exile, card.Owner);
            if (!seen.Add(id) || from.Kind is not (ZoneKind.Battlefield or ZoneKind.Hand or ZoneKind.Graveyard or ZoneKind.Library)
                || (card.IsToken && from.Kind != ZoneKind.Battlefield)
                || (from.Kind == ZoneKind.Library && (from != ZoneId.Of(ZoneKind.Library, card.Owner) || !State.TryGetZone(to, out _)))
                || !State.TryGetZone(from, out var source) || !source.Order.Contains(id))
                throw new InvalidOperationException("The exile group contains an invalid source card.");
            return (Card: card, From: from, Source: source, To: _engine.Rules.ReplaceGroupDestination(State, id, from, to));
        }).ToArray();
        PlaceExileGroup(moves);
    }

    public void SacrificePermanentsTogether(IReadOnlyList<CardInstanceId> cards)
    {
        ArgumentNullException.ThrowIfNull(cards);
        var seen = new HashSet<CardInstanceId>();
        var moves = cards.Select(id =>
        {
            var card = State.Cards.Get(id);
            var from = card.Zone;
            if (!seen.Add(id) || from.Kind != ZoneKind.Battlefield || !State.TryGetZone(from, out var source) || !source.Order.Contains(id))
                throw new InvalidOperationException("The sacrifice group contains a card that is not on the battlefield.");
            return (Card: card, From: from, Source: source,
                To: _engine.Rules.ReplaceGroupDestination(State, id, from, ZoneId.Of(ZoneKind.Graveyard, card.Owner)));
        }).ToArray();
        // CR 701.21a: sacrifice moves permanents to their owners' graveyards, not through destruction; all together.
        // Every departure hook sees the whole board before the first card moves (leaves-the-battlefield look-back).
        foreach (var (card, _, _, to) in moves)
            _engine.Rules.OnBattlefieldDeparture(State, card.Id, to);
        foreach (var (card, from, source, to) in moves)
            PlaceMovedCard(card, from, source, to, libraryTop: false, entersTapped: false, entryCounters: null, departureAlreadyAnnounced: true);
        foreach (var (card, from, _, to) in moves)
            PublishZoneChange(card.Id, from, to, entryCounters: null);
    }

    private void PlaceExileGroup(IReadOnlyList<(CardInstance Card, ZoneId From, Zone Source, ZoneId To)> moves)
    {
        foreach (var (card, from, source, to) in moves)
        {
            // An instruction that just says to exile a card puts it into exile face up.
            card.IsFaceDown = false;
            PlaceMovedCard(card, from, source, to, libraryTop: false, entersTapped: false, entryCounters: null);
        }
        foreach (var (card, from, _, to) in moves)
            PublishZoneChange(card.Id, from, to, entryCounters: null);
    }

    public void MillCardsTogether(PlayerId player, IReadOnlyList<CardInstanceId> cards)
    {
        if (cards.Count == 0) return;
        var from = ZoneId.Of(ZoneKind.Library, player);
        var source = State.Zone(from);
        var prefix = source.Order.Where(id => !State.Cards.Get(id).IsToken).Take(cards.Count);
        if (!prefix.SequenceEqual(cards))
            throw new InvalidOperationException("The mill group is not the current library prefix.");
        var moves = cards.Select(id =>
        {
            var card = State.Cards.Get(id);
            if (card.Zone != from || card.Owner != player)
                throw new InvalidOperationException("The mill group contains an invalid source card.");
            return (Card: card, To: _engine.Rules.ReplaceGroupDestination(State, id, from, ZoneId.Of(ZoneKind.Graveyard, card.Owner)));
        }).ToArray();
        foreach (var (card, to) in moves)
        {
            card.IsFaceDown = false;
            PlaceMovedCard(card, from, source, to, libraryTop: false, entersTapped: false, entryCounters: null);
        }
        foreach (var (card, to) in moves)
            PublishZoneChange(card.Id, from, to, entryCounters: null);
    }

    public void PutLibraryPrefixIntoHandAndGraveyard(PlayerId player, CardInstanceId chosen, IReadOnlyList<CardInstanceId> graveyardOrder)
    {
        var from = ZoneId.Of(ZoneKind.Library, player);
        var source = State.Zone(from);
        var rest = graveyardOrder.Select(State.Cards.Get).ToArray();
        var handCard = State.Cards.Get(chosen);
        var group = rest.Prepend(handCard).ToArray();
        var ids = group.Select(card => card.Id).ToHashSet();
        if (ids.Count != group.Length || !ids.SetEquals(source.Order.Take(group.Length))
            || group.Any(card => card.Zone != from || card.Owner != player || card.IsToken))
            throw new InvalidOperationException("The selected cards and order do not match the current library prefix.");

        var hand = ZoneId.Of(ZoneKind.Hand, player);
        var graveyard = ZoneId.Of(ZoneKind.Graveyard, player);
        if (!State.TryGetZone(hand, out _) || !State.TryGetZone(graveyard, out _))
            throw new InvalidOperationException("The library choice destinations are missing.");
        PlaceMovedCard(handCard, from, source, hand, libraryTop: false, entersTapped: false, entryCounters: null);
        // Insertion is at the top; place bottom first so CR 404.3's selected order is visible at the first callback.
        foreach (var card in rest.Reverse())
        {
            card.IsFaceDown = false;
            PlaceMovedCard(card, from, source, graveyard, libraryTop: false, entersTapped: false, entryCounters: null);
        }
        PublishZoneChange(chosen, from, hand, entryCounters: null);
        foreach (var card in rest)
            PublishZoneChange(card.Id, from, graveyard, entryCounters: null);
    }

    public void MoveLibraryCardsToGraveyardTogether(PlayerId player, IReadOnlyList<CardInstanceId> cards)
    {
        if (cards.Count == 0) return;
        var from = ZoneId.Of(ZoneKind.Library, player);
        var to = ZoneId.Of(ZoneKind.Graveyard, player);
        var library = State.Zone(from);
        State.Zone(to);
        var seen = new HashSet<CardInstanceId>();
        var selected = cards.Select(id =>
        {
            var card = State.Cards.Get(id);
            if (!seen.Add(id) || card.IsToken || card.Zone != from || card.Owner != player || !library.Order.Contains(id))
                throw new InvalidOperationException("The graveyard group contains an invalid library card.");
            return card;
        }).ToArray();
        // Placement inserts at the top, so place the bottommost selected card first.
        for (var index = selected.Length - 1; index >= 0; index--)
        {
            var card = selected[index];
            card.IsFaceDown = false;
            PlaceMovedCard(card, from, library, to, libraryTop: false, entersTapped: false, entryCounters: null);
        }
        foreach (var card in selected)
            PublishZoneChange(card.Id, from, to, entryCounters: null);
    }

    public void DiscardCardsTogether(IReadOnlyList<CardInstanceId> cards)
    {
        var seen = new HashSet<CardInstanceId>();
        var moves = cards.Select(id =>
        {
            var card = State.Cards.Get(id);
            var from = card.Zone;
            if (!seen.Add(id) || from.Kind != ZoneKind.Hand || card.IsToken
                || !State.TryGetZone(from, out var hand) || !hand.Order.Contains(id))
                throw new InvalidOperationException("The discard group contains an invalid hand card.");
            return (Card: card, From: from, Hand: hand,
                To: _engine.Rules.ReplaceDestination(State, id, from, ZoneId.Of(ZoneKind.Graveyard, card.Owner)));
        }).ToArray();
        foreach (var (card, from, hand, to) in moves)
        {
            card.IsFaceDown = false;
            PlaceMovedCard(card, from, hand, to, libraryTop: false, entersTapped: false, entryCounters: null);
        }
        foreach (var (card, from, _, to) in moves)
            PublishZoneChange(card.Id, from, to, entryCounters: null);
    }

    public void ReturnGraveyardCardsTogether(PlayerId player, IReadOnlyList<CardInstanceId> cards, CardInstanceId? toCommandZone = null)
    {
        if (toCommandZone is { } replacement && !cards.Contains(replacement))
            throw new InvalidOperationException("The replacement card is not part of the graveyard return group.");
        if (cards.Count == 0) return;
        var from = ZoneId.Of(ZoneKind.Graveyard, player);
        var source = State.Zone(from);
        var seen = new HashSet<CardInstanceId>();
        var moves = cards.Select(id =>
        {
            var card = State.Cards.Get(id);
            if (!seen.Add(id) || card.IsToken || card.Zone != from || card.Owner != player || !source.Order.Contains(id))
                throw new InvalidOperationException("The graveyard return group contains an invalid source card.");
            return (Card: card, To: ZoneId.Of(id == toCommandZone ? ZoneKind.CommandZone : ZoneKind.Hand, player));
        }).ToArray();
        foreach (var (card, to) in moves)
            PlaceMovedCard(card, from, source, to, libraryTop: false, entersTapped: false, entryCounters: null);
        foreach (var (card, to) in moves)
            PublishZoneChange(card.Id, from, to, entryCounters: null);
    }

    public IReadOnlyList<PlayerId> OpponentsOf(PlayerId player) => _engine.Rules.OpponentsOf(State, player);

    public void MoveCardToLibraryTop(CardInstanceId id, PlayerId libraryOwner)
    {
        var destination = ZoneId.Of(ZoneKind.Library, libraryOwner);
        if (State.Cards.Get(id) is { Zone: var current } && current != destination
            && _engine.Rules.ReplaceDestination(State, id, current, destination) is var replaced && replaced != destination)
        {
            MoveCard(id, replaced, false);
            return;
        }
        var library = State.Zone(destination);
        if (State.Cards.Get(id).Zone == destination)
        {
            if (!library.Order.Contains(id)) throw new InvalidOperationException("The card is not in its library.");
            library.Remove(id); library.InsertAtTop(id);
            Log($"{libraryOwner} puts a card on top of their library.");
            return;
        }
        MoveCard(id, destination, true);
    }

    private void MoveCard(CardInstanceId id, ZoneId to, bool libraryTop, bool forceTapped = false,
        IReadOnlyList<(string Type, int Amount)>? entryCounters = null)
    {
        var card = State.Cards.Get(id);
        var from = card.Zone;

        if (!State.TryGetZone(from, out var fromZone))
            throw new InvalidOperationException($"Unknown source zone {from}.");
        if (_engine.Rules.ReplaceDestination(State, id, from, to) is var replaced && replaced != to)
        {
            to = replaced;
            libraryTop = false;
        }
        var entersTapped = _engine.Rules.ShouldEnterTapped(State, id, from, to) || forceTapped;
        var counters = from.Kind != ZoneKind.Battlefield && to.Kind == ZoneKind.Battlefield
            ? entryCounters ?? _engine.Rules.BattlefieldEntryCounters(State, id, from) : null;
        // CR 614.1c: entering with counters is putting counters on it; their replacements apply.
        if (counters is { Count: > 0 })
            counters = counters.Select(counter => (counter.Type, counter.Amount > 0
                ? _engine.Rules.ReplaceCountersPut(State, id, counter.Type, counter.Amount) : counter.Amount)).ToList();
        PlaceMovedCard(card, from, fromZone, to, libraryTop, entersTapped, counters);
        PublishZoneChange(id, from, to, counters);
    }

    private void PlaceMovedCard(CardInstance card, ZoneId from, Zone fromZone, ZoneId to, bool libraryTop, bool entersTapped,
        IReadOnlyList<(string Type, int Amount)>? entryCounters, bool departureAlreadyAnnounced = false)
    {
        var id = card.Id;
        if (!departureAlreadyAnnounced && from.Kind == ZoneKind.Battlefield && to.Kind != ZoneKind.Battlefield)
            _engine.Rules.OnBattlefieldDeparture(State, id, to);
        // Phased out only exists on the battlefield (CR 702.26): leaving or entering resets it.
        if (to.Kind != ZoneKind.Battlefield || from.Kind != ZoneKind.Battlefield) card.PhasedOut = false;
        fromZone.Remove(id);

        if (to.Kind == ZoneKind.Library && !libraryTop)
        {
            // Existing generic moves retain bottom placement; explicit top entry is atomic with the move.
            if (to.Owner is null)
                throw new InvalidOperationException("Library zone requires an owner.");
            State.Zone(to).InsertAtBottom(id);
        }
        else
        {
            State.Zone(to).InsertAtTop(id);
        }

        card.Zone = to;
        if (entersTapped) card.IsTapped = true;
        // A permanent entering the battlefield is a new object: untapped unless it enters tapped.
        else if (to.Kind == ZoneKind.Battlefield && from.Kind != ZoneKind.Battlefield) card.IsTapped = false;
        if (entryCounters is not null)
        {
            card.Counters.Clear();
            foreach (var (type, amount) in entryCounters) card.Counters.Add(new Counter(type, amount));
        }
        State.CardDamage.RevokeConcealedTarget(State, _engine.Rules, id);

        if (from.Kind == ZoneKind.Battlefield)
        {
            card.IsAttacking = false;
            card.BlockedBy.Clear();
            card.HasBeenBlocked = false;
        }

        // A card that lands on a field cannot attack this turn yet, in every game that has the rule.
        //
        // The old test named exactly one zone. A card put into another game's field zone was never
        // "in play" by that test - TurnEnteredPlay stayed 0, every card that had just arrived counted
        // as having been there forever, and an attack was offered and then refused.
        //
        // The zone is no longer recognised by its name: everything that can be a field counts.
        if (IstSpielfeld(to.Kind))
        {
            card.HasSummoningSickness = true;
            card.TurnEnteredPlay = State.TurnNumber;
        }
    }

    private void PublishZoneChange(CardInstanceId id, ZoneId from, ZoneId to, IReadOnlyList<(string Type, int Amount)>? entryCounters)
    {
        var name = SafeName(id);
        Emit(new ZoneChangedEvent(id, name, from, to));
        if (entryCounters is not null)
            foreach (var (type, amount) in entryCounters) Emit(new CounterAddedEvent(id, type, amount));
        _engine.Rules.OnCardZoneChanged(State,id,from,to,this);
        // CR 122.6: a permanent that enters with counters has them put on it as it enters.
        if (entryCounters is not null)
            foreach (var (type, amount) in entryCounters.Where(counter => counter.Amount > 0))
                _engine.Rules.OnCountersAdded(State, id, type, amount, this);
    }

    /// <summary>
    /// Whether a zone is a field a permanent sits on, in any game.
    /// </summary>
    /// <remarks>
    /// <b>Not the zone's name.</b> Games call their field by different names, and
    /// both mean the same thing to the one rule that reads it: a card there may attack from the
    /// next turn. Asking "is it Battlefield" was a question about one game's vocabulary inside the
    /// core, and it answered yes for exactly one game - silently, and only in a place
    /// where the failure looks like a rules decision rather than a missing case.
    /// </remarks>
    private static bool IstSpielfeld(ZoneKind kind) => kind switch
    {
        ZoneKind.Battlefield => true,
        ZoneKind.MonsterZone => true,
        ZoneKind.FieldZone => true,
        // A base zone. TurnEnteredPlay is what tells a card that was just deployed from one
        // that has stood there for turns, and an overload rule reads exactly that
        // difference: the cards placed most recently are the ones that go to the graveyard first.
        ZoneKind.Base => true,
        _ => false,
    };

    public void DrawCard(PlayerId player, int count = 1)
    {
        var library = State.Zone(ZoneId.Of(ZoneKind.Library, player));
        var hand = State.Zone(ZoneId.Of(ZoneKind.Hand, player));

        // Draw-doubling replacements (CR 121.2) expand each logical draw before any card
        // moves, exactly like token creation; the single-card body runs per physical draw.
        for (var i = 0; i < count; i++)
        {
            var multiplier = Math.Max(1, _engine.Rules.DrawCardMultiplier(State, player));
            for (var copy = 0; copy < multiplier; copy++)
                DrawOne();
        }
        return;

        void DrawOne()
        {
            if (library.IsEmpty)
            {
                // Deck-out is handled here rather than in each calling card.
                var p = State.Player(player);
                p.LostByDeckOut = true;

                // The core does not decide what an empty library means, and it must not apply the
                // fatigue damage either. Fatigue is a duel concept; in a multiplayer format a
                // player with an empty library just cannot draw, and the accumulating fatigue
                // damage would drive their life total arbitrarily negative over a long game.
                // So the whole situation goes to the format, which knows what it means.
                if (_engine.HandleEmptyLibrary(this, player))
                    return;

                p.FatigueDamage++;
                LoseLife(player, p.FatigueDamage);
                {
                    p.HasLost = true;
                    p.LossReason = "Drew from an empty library.";
                    // The winner is not known yet - the rules module decides that once every player
                    // has been checked. Reporting "the other player" would be a lie in a
                    // free-for-all, so the event carries the loser alone.
                    Emit(new PlayerLostEvent(player, PlayerId.None, "Deck out"));
                }

                return;
            }

            if (_engine.Rules.ReplaceDrawnCard(State, player, library.Order[0]) is { } instead)
            {
                MoveCard(library.Order[0], instead);
                return;
            }

            var id = library.RemoveTop();
            State.Cards.Get(id).Zone = ZoneId.Of(ZoneKind.Hand, player);
            hand.InsertAtTop(id);
            Emit(new CardDrawnEvent(player, id, IsKnown: true));
            Emit(new HandSizeChangedEvent(player, hand.Count));
            _engine.Rules.OnCardDrawn(State, player, id, this);
        }
    }

    public void DealDamage(CardInstanceId id, int amount, string source) =>
        DealDamageWithResult(id, amount, source);

    public int DealDamageWithResult(CardInstanceId id, int amount, string source) =>
        ApplyPermanentDamage(id, amount, source, preventable: true);

    public int DealUnpreventableDamageToPermanent(CardInstanceId id, int amount, string source) =>
        ApplyPermanentDamage(id, amount, source, preventable: false);

    private int ApplyPermanentDamage(CardInstanceId id, int amount, string source, bool preventable)
    {
        if (amount <= 0)
            return 0;

        var card = State.Cards.Get(id);

        // Pure prevention shields do not prevent or spend any budget on unpreventable damage (CR 615.12).
        if (preventable && _engine.Rules.PreventsAllPermanentDamage(State, card))
        {
            // This automatic order preserves finite shields when a live rule stops the whole packet.
            Emit(new DamagePreventedEvent(id, amount, source));
            _engine.Rules.OnPermanentDamagePrevented(State, this, id, amount);
            return 0;
        }
        if (preventable && card.PreventsDamage)
        {
            var prevented = Math.Min(card.PreventedDamage, amount);

            // The established all-damage sentinel is duration-bound, not a finite shield budget.
            if (card.PreventedDamage != int.MaxValue)
                card.PreventedDamage -= prevented;
            amount -= prevented;

            Emit(new DamagePreventedEvent(id, prevented, source));

            if (amount <= 0)
                return 0;
        }

        if (!_engine.Rules.TryApplyPermanentDamage(State, this, id, amount))
            card.Damage += amount;
        State.CardDamage.Record(State, _engine.Rules, id, amount);
        Emit(new DamageDealtEvent(id, amount, source));
        return amount;
    }

    public int DealDamageToPlayer(PlayerDamage damage)
    {
        // CR 120.8: nonpositive amounts produce no damage event or damage-trigger opportunity.
        if (damage.Amount <= 0 || !State.TryGetPlayer(damage.Target, out var target) || target.HasLost)
            return 0;

        var dealt = _engine.Rules.ApplyPlayerDamage(State, this, damage);
        if (dealt < 0)
            throw new InvalidOperationException("Player damage rules returned a negative amount.");
        if (dealt > 0)
        {
            State.PlayerDamage.Record(State, _engine.Rules, _engine.ScoreSystem, damage.Target, dealt);
            Emit(new PlayerDamageDealtEvent(damage with { Amount = dealt }));
        }
        return dealt;
    }

    public void DestroyPermanent(CardInstanceId id, string source) => DestroyPermanent(id, source, true);

    public void DestroyPermanent(CardInstanceId id, string source, bool allowRegeneration)
    {
        var card = State.Cards.Get(id);
        // One spell may destroy the same permanent twice ("destroy target artifact, target creature": an artifact creature is
        // both). The second time there is nothing left to destroy, and an impossible instruction is ignored (CR 101.3).
        if (card.Zone.Kind != ZoneKind.Battlefield) return;

        if (!_engine.Rules.CanDestroyPermanent(State, card)
            || _engine.Rules.TryReplaceDestruction(State, this, card, allowRegeneration))
            return;

        // Two token contracts exist in this engine and the rules module chooses one per game.
        //
        // One takes the printed rule: a destroyed token goes to its owner's
        // graveyard like any other permanent, so "whenever a creature dies" and every death counter
        // see it, and it only ceases to exist at the next state-based-action check - which is where
        // the rules module removes it from the zone and the registry together. Retirement is
        // therefore a two-step path rather than a disposal here: a token that was only moved is
        // still on the graveyard's list, and a list naming an object the registry no longer holds is
        // a dangling reference that every view, snapshot and privacy projection downstream has to
        // dereference.
        //
        // A module that leaves TokensUseNormalDestruction at its default retires the token on the
        // spot, because nothing in that game will ever come back for it. Whichever path runs, zone
        // membership and the registry entry have to go together.
        State.Cards.TryGetDefinition(card.DefinitionId, out var def);

        if (card.IsToken && !_engine.Rules.TokensUseNormalDestruction)
        {
            // Registry and zone membership must be removed together, or view/SBA enumeration
            // will try to dereference an object that no longer exists.
            State.Zone(card.Zone).Remove(id);
            State.Cards.Remove(id);
            Emit(new LogLineEvent(null, $"{def?.Name ?? "A token"} was destroyed ({source})."));
            return;
        }

        var controller = card.Controller;
        var name = def?.Name ?? "A permanent";
        var graveyard = ZoneId.Of(ZoneKind.Graveyard, card.Owner);
        MoveCard(id, graveyard);

        // Emitted after the move, so a trigger that reads the graveyard sees the card in it - which
        // is what "whenever a creature dies" means, and what a card that counts deaths needs in order
        // to count this one.
        Emit(new PermanentDestroyedEvent(id, name, controller, source));

        if (def is null)
            return;

        Emit(new LogLineEvent(null, $"{def.Name} was destroyed ({source})."));
    }

    public IReadOnlyList<CardInstanceId> DestroyPermanentsTogether(IReadOnlyList<CardInstanceId> cards, string source)
    {
        ArgumentNullException.ThrowIfNull(cards);
        var seen = new HashSet<CardInstanceId>();
        foreach (var id in cards)
            if (!seen.Add(id) || State.Cards.Get(id).Zone.Kind != ZoneKind.Battlefield)
                throw new InvalidOperationException("The destruction group contains a card that is not on the battlefield.");

        // Prohibitions and replacements first, member by member, before anything moves. A replacement may move
        // another member out of the way (an Aura destroyed instead of its host), which is checked again below.
        var survivors = new List<CardInstance>();
        foreach (var id in cards)
        {
            var card = State.Cards.Get(id);
            if (card.Zone.Kind != ZoneKind.Battlefield) continue;
            if (!_engine.Rules.CanDestroyPermanent(State, card) || _engine.Rules.TryReplaceDestruction(State, this, card, true))
                continue;
            survivors.Add(card);
        }

        var moves = new List<(CardInstance Card, ZoneId From, Zone Source, ZoneId To, PlayerId Controller, string Name)>();
        foreach (var card in survivors)
        {
            if (card.Zone.Kind != ZoneKind.Battlefield) continue;
            State.Cards.TryGetDefinition(card.DefinitionId, out var definition);
            var name = definition?.Name ?? "A permanent";
            if (card.IsToken && !_engine.Rules.TokensUseNormalDestruction)
            {
                // The same retirement DestroyPermanent uses for a game whose tokens never reach a graveyard.
                State.Zone(card.Zone).Remove(card.Id);
                State.Cards.Remove(card.Id);
                Emit(new LogLineEvent(null, $"{name} was destroyed ({source})."));
                continue;
            }
            var from = card.Zone;
            var to = _engine.Rules.ReplaceDestination(State, card.Id, from, ZoneId.Of(ZoneKind.Graveyard, card.Owner));
            moves.Add((card, from, State.Zone(from), to, card.Controller, name));
        }

        // Every departure hook sees the whole group on the battlefield (leaves-the-battlefield look-back).
        foreach (var move in moves)
            _engine.Rules.OnBattlefieldDeparture(State, move.Card.Id, move.To);
        foreach (var move in moves)
            PlaceMovedCard(move.Card, move.From, move.Source, move.To, libraryTop: false, entersTapped: false, entryCounters: null,
                departureAlreadyAnnounced: true);
        foreach (var move in moves)
            PublishZoneChange(move.Card.Id, move.From, move.To, entryCounters: null);
        foreach (var move in moves)
        {
            Emit(new PermanentDestroyedEvent(move.Card.Id, move.Name, move.Controller, source));
            Emit(new LogLineEvent(null, $"{move.Name} was destroyed ({source})."));
        }
        return moves.Select(move => move.Card.Id).ToArray();
    }

    /// <summary>
    /// Records that a player has left the match, and lets the rules module settle what their
    /// departure does to the game state.
    /// </summary>
    /// <remarks>
    /// A departure is not a result: <see cref="IGameRules.GetOutcome"/> decides the game once every
    /// loss has been checked, so this only marks the seat and runs the module's own cleanup.
    /// </remarks>
    public void PlayerLost(PlayerId player, string reason)
    {
        if (!State.TryGetPlayer(player, out var p))
            return;
        if (p.HasLost)
            return;

        p.HasLost = true;
        p.LossReason = reason;
        _engine.Rules.OnPlayerLost(State, player, this);

        // A departure is not a match result; the rules settle winners after all losses are checked.
        Emit(new PlayerLostEvent(player, PlayerId.None, reason));
    }

    public void ReportPlayerAction(PlayerId player, string action) => _engine.Rules.OnPlayerAction(State, player, action, this);

    public void ReportDiceRoll(PlayerId player, int count) => _engine.Rules.OnDiceRolled(State, player, count, this);

    public void GainLife(PlayerId player, int amount)
    {
        if (amount > 0) amount = _engine.Rules.ReplaceLifeGain(State, player, amount);
        if (amount == 0)
            return;
        var old = _engine.ScoreSystem.ScoreOf(State, player);
        var now = _engine.ScoreSystem.ChangeScore(State, player, amount);
        if (amount > 0 && now > old) State.LifeGains.Record(State, _engine.ScoreSystem, player, (long)now - old);
        Emit(new LifeChangedEvent(player, old, now));
        if (amount > 0 && now > old) _engine.Rules.OnLifeGained(State, player, (int)Math.Min(int.MaxValue, (long)now - old), this);
        else if (now < old) _engine.Rules.OnLifeLost(State, player, (int)Math.Min(int.MaxValue, (long)old - now), this);
    }

    public void LoseLife(PlayerId player, int amount)
    {
        if (amount == 0)
            return;
        var old = _engine.ScoreSystem.ScoreOf(State, player);
        var now = _engine.ScoreSystem.ChangeScore(State, player, -amount);
        Emit(new LifeChangedEvent(player, old, now));
        if (now < old) _engine.Rules.OnLifeLost(State, player, (int)Math.Min(int.MaxValue, (long)old - now), this);
    }

    /// <summary>
        /// Puts counters of one type on a card, adding to whatever is already there.
        /// </summary>
        /// <param name="id">Which card.</param>
        /// <param name="counterType">The counter's name, e.g. a stun counter (CR 702.19a).</param>
        /// <param name="amount">How many to add.</param>
        public void AddCounter(CardInstanceId id, string counterType, int amount) =>
            AddCounter(id, counterType, amount, expiresOnTurn: int.MaxValue);

        /// <summary>
        /// Puts counters on a card that stop applying at the start of a given turn.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>The lifetime is set here, on creation.</b> Without this overload a counter carrying a
        /// printed lifetime could never be created at all: the three-argument call leaves
        /// <see cref="Counter.ExpiresOnTurn"/> at its default, so a card printing "enters the
        /// battlefield with a stun counter" would either put one that never wears off or not put one on
        /// the card at all. Reading the lifetime in the rules is only half of the feature.
        /// </para>
        /// <para>
        /// <b>The existing counter keeps the lifetime it was created with.</b> Adding to a counter does
        /// not extend its life, which is why this is a creation-time value rather than something the
        /// caller computes each time - a second stun counter from another card must not keep the
        /// creature asleep longer than the first one does.
        /// </para>
        /// </remarks>
        /// <param name="id">Which card.</param>
        /// <param name="counterType">The counter's name.</param>
        /// <param name="amount">How many to add.</param>
        /// <param name="expiresOnTurn">
        /// The turn number at whose start these counters stop applying, or int.MaxValue for a counter
        /// that only leaves the way a card says it does.
        /// </param>
        public void AddCounter(CardInstanceId id, string counterType, int amount, int expiresOnTurn)
        {
            if (amount > 0) amount = _engine.Rules.ReplaceCountersPut(State, id, counterType, amount);
            var card = State.Cards.Get(id);
            var existing = card.Counters.FirstOrDefault(c => string.Equals(c.Type, counterType, StringComparison.Ordinal));
            if (existing is null)
            {
                card.Counters.Add(new Counter(counterType, amount, expiresOnTurn));
            }
            else
            {
                existing.Add(amount);
            }

            Emit(new CounterAddedEvent(id, counterType, amount));
            if (amount > 0) _engine.Rules.OnCountersAdded(State, id, counterType, amount, this);
        }

    public void Tap(CardInstanceId id)
    {
        var card = State.Cards.Get(id);
        if (card.IsTapped)
            return;
        card.IsTapped = true;
        Emit(new CardTappedEvent(id));
        _engine.Rules.OnCardTapped(State, id, this);
    }

    public void TapTogether(IReadOnlyList<CardInstanceId> cards)
    {
        var tapping = cards.Distinct().Select(State.Cards.Get).Where(card => !card.IsTapped).ToArray();
        foreach (var card in tapping) card.IsTapped = true;
        foreach (var card in tapping)
        {
            Emit(new CardTappedEvent(card.Id));
            _engine.Rules.OnCardTapped(State, card.Id, this);
        }
    }

    public void Untap(CardInstanceId id)
    {
        var card = State.Cards.Get(id);
        if (!card.IsTapped || _engine.Rules.TryReplaceUntap(State, this, id))
            return;
        card.IsTapped = false;
        Emit(new CardUntappedEvent(id));
        _engine.Rules.OnCardUntapped(State, id, this);
    }

    public void UntapTogether(IReadOnlyList<CardInstanceId> cards)
    {
        var untapping = cards.Distinct().Select(State.Cards.Get).Where(card => card.IsTapped).ToArray();
        var unreplaced = untapping.Where(card => !_engine.Rules.TryReplaceUntap(State, this, card.Id)).ToArray();
        foreach (var card in unreplaced) card.IsTapped = false;
        foreach (var card in unreplaced)
        {
            Emit(new CardUntappedEvent(card.Id));
            _engine.Rules.OnCardUntapped(State, card.Id, this);
        }
    }

    public CardInstance CreateToken(string definitionId, PlayerId controller, ZoneId to)
    {
        if (!State.Cards.TryGetDefinition(definitionId, out var def))
            throw new InvalidOperationException($"Unknown token definition '{definitionId}'.");

        // The other door into a match. A deck was certified before it was dealt; this is an effect
        // putting a card into play that no deck named, and it may only do so from the domain the
        // module certified. Asked before the instance exists, so a refusal leaves the state as it was.
        if (!_engine.Rules.AdmitsCardDefinition(definitionId))
        {
            throw new InvalidOperationException(
                "That card is outside the match's admitted card domain and cannot enter the game.");
        }

        var owner = to.Kind is ZoneKind.Library or ZoneKind.Hand or ZoneKind.Graveyard or ZoneKind.Exile
            ? to.RequireOwner()
            : controller;

        // A battlefield token arrives from outside the game, like the group path: publishing the move
        // from the battlefield itself would hide the entry from every entry trigger and watcher.
        if (to.Kind == ZoneKind.Battlefield)
            return CreateBattlefieldTokenGroup(1, _ => controller, false, _ => def)[0];

        // Token-doubling replacements (CR 111.1) apply here too.
        var multiplier = Math.Max(1, _engine.Rules.TokenCreationMultiplier(State, controller));
        CardInstance? first = null;
        for (var copy = 0; copy < multiplier; copy++)
        {
            var card = new CardInstance(new CardInstanceId(State.NextCardInstanceId()), definitionId, to, owner, controller)
            {
                IsToken = true,
            };
            first ??= card;
            State.Cards.Add(card);
            MoveCard(card.Id, to);
            Emit(new TokenCreatedEvent(card.Id, def.Name, controller));
            _engine.Rules.OnTokenCreated(State, controller, this);
        }
        return first!;
    }

    public IReadOnlyList<CardInstance> CreateBattlefieldTokensTogether(string definitionId, PlayerId controller, int count) =>
        CreateBattlefieldTokensTogether(definitionId, controller, count, entersTapped: false);

    public IReadOnlyList<CardInstance> CreateBattlefieldTokensTogether(string definitionId, PlayerId controller, int count, bool entersTapped)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (count == 0) return Array.Empty<CardInstance>();
        var definition = RequireGroupTokenDefinition(definitionId);
        return CreateBattlefieldTokenGroup(count, _ => controller, entersTapped, _ => definition);
    }

    public IReadOnlyList<CardInstance> CreateBattlefieldTokensTogether(IReadOnlyList<string> definitionIds, PlayerId controller)
    {
        ArgumentNullException.ThrowIfNull(definitionIds);
        if (definitionIds.Count == 0) return Array.Empty<CardInstance>();
        // Validate every dependency before allocating IDs or inserting even the first member.
        var definitions = definitionIds.Select(RequireGroupTokenDefinition).ToArray();
        return CreateBattlefieldTokenGroup(definitions.Length, _ => controller, false, index => definitions[index]);
    }

    public IReadOnlyList<CardInstance> CreateBattlefieldTokensTogether(IReadOnlyList<(string DefinitionId, PlayerId Controller)> tokens, bool entersTapped)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        if (tokens.Count == 0) return Array.Empty<CardInstance>();
        // Validate every dependency before allocating IDs or inserting even the first member.
        var definitions = tokens.Select(token => RequireGroupTokenDefinition(token.DefinitionId)).ToArray();
        return CreateBattlefieldTokenGroup(definitions.Length, index => tokens[index].Controller, entersTapped, index => definitions[index]);
    }

    private CardDefinition RequireGroupTokenDefinition(string definitionId)
    {
        if (!State.Cards.TryGetDefinition(definitionId, out var definition))
            throw new InvalidOperationException($"Unknown token definition '{definitionId}'.");
        if (!_engine.Rules.AdmitsCardDefinition(definitionId))
            throw new InvalidOperationException("That card is outside the match's admitted card domain and cannot enter the game.");
        return definition;
    }

    private IReadOnlyList<CardInstance> CreateBattlefieldTokenGroup(int count, Func<int, PlayerId> controllerAt, bool entersTapped,
        Func<int, CardDefinition> definitionAt)
    {
        // Token-doubling replacements (CR 111.1): each would-be token is created once per
        // time its controller's multiplier dictates, before any instance exists.
        var doubled = false;
        var expandedControllers = new List<PlayerId>();
        var expandedDefinitions = new List<CardDefinition>();
        for (var i = 0; i < count; i++)
        {
            var controller = controllerAt(i);
            var definition = definitionAt(i);
            var multiplier = Math.Max(1, _engine.Rules.TokenCreationMultiplier(State, controller));
            if (multiplier != 1) doubled = true;
            for (var copy = 0; copy < multiplier; copy++)
            {
                expandedControllers.Add(controller);
                expandedDefinitions.Add(definition);
            }
        }
        if (doubled)
        {
            controllerAt = index => expandedControllers[index];
            definitionAt = index => expandedDefinitions[index];
            count = expandedControllers.Count;
        }
        // A creation origin is not a playable zone or a published staging move.
        var origin = new ZoneId(ZoneKind.OutsideTheGame, null);
        var staging = new Zone(origin);
        var tokens = new CardInstance[count];
        var moves = new (CardInstance Card, ZoneId From, Zone Source)[count];
        for (var i = 0; i < count; i++)
        {
            var token = new CardInstance(new CardInstanceId(State.NextCardInstanceId()), definitionAt(i).Id, origin, controllerAt(i), controllerAt(i))
                { IsToken = true };
            State.Cards.Add(token);
            staging.InsertAtTop(token.Id);
            tokens[i] = token;
            moves[i] = (token, origin, staging);
        }
        PlaceBattlefieldGroup(moves, entersTapped);
        for (var i = 0; i < tokens.Length; i++) { Emit(new TokenCreatedEvent(tokens[i].Id, definitionAt(i).Name, controllerAt(i))); _engine.Rules.OnTokenCreated(State, controllerAt(i), this); }
        return tokens;
    }

    public void AddCounterModifier(CardInstanceId id, StatModifier modifier)
    {
        var card = State.Cards.Get(id);
        card.StatModifiers.Add(modifier);
    }

    public void Shuffle(ZoneId zone)
    {
        var z = State.Zone(zone);
        z.Shuffle(Rng);
        // The resulting order is server-private: only the viewer who owns the library may see it.
        var owner = zone.RequireOwner();
        var topCardId = z.Order.Count > 0 ? z.Order[0].Value : 0L;
        Emit(new ShuffleEvent(owner, topCardId, z.Order.ToList()));
    }

    public void ShuffleLibraryExcept(PlayerId libraryOwner, IReadOnlyList<CardInstanceId> excluded) =>
        ShuffleLibraryExcept(libraryOwner, excluded, insertAt: null);

    public void ShuffleLibraryWithCardOnTop(PlayerId libraryOwner, CardInstanceId card) =>
        ShuffleLibraryPuttingAtIndex(libraryOwner, card, 0);

    public void ShuffleLibraryPuttingOnTop(PlayerId libraryOwner, CardInstanceId card) =>
        ShuffleLibraryPuttingAtIndex(libraryOwner, card, 0);

    public void ShuffleLibraryPuttingAtIndex(PlayerId libraryOwner, CardInstanceId card, int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ShuffleLibraryExcept(libraryOwner, [card], insertAt: index);
    }

    private void ShuffleLibraryExcept(PlayerId libraryOwner, IReadOnlyList<CardInstanceId> excluded, int? insertAt)
    {
        ArgumentNullException.ThrowIfNull(excluded);
        if (!State.TryGetPlayer(libraryOwner, out _))
            throw new InvalidOperationException("The library owner is not in the match.");
        var zone = ZoneId.Of(ZoneKind.Library, libraryOwner);
        var library = State.Zone(zone);
        var held = excluded.ToHashSet();
        if (held.Count != excluded.Count || held.Any(id => !library.Order.Contains(id)
            || State.Cards.TryGet(id) is not { } card || card.Zone != zone || card.Owner != libraryOwner))
            throw new InvalidOperationException("Excluded cards must be distinct cards in their owner's library.");
        if (held.Count == 0)
        {
            Shuffle(zone);
            return;
        }
        var original = library.Order.ToArray();
        var randomized = new Zone(zone);
        foreach (var id in original.Where(id => !held.Contains(id))) randomized.InsertAtBottom(id);
        randomized.Shuffle(Rng);
        // A combined shuffle-and-place publishes only the final pile; an ordinary excluded shuffle
        // keeps every held card in its original slot.
        IReadOnlyList<CardInstanceId> order;
        if (insertAt is { } index)
        {
            var placed = randomized.Order.ToList();
            placed.Insert(Math.Min(index, placed.Count), excluded.Single());
            order = placed;
        }
        else
        {
            var cursor = 0;
            order = original.Select(id => held.Contains(id) ? id : randomized.Order[cursor++]).ToArray();
        }
        library.Reorder(order);
        Emit(new ShuffleEvent(libraryOwner, order.Count == 0 ? 0L : order[0].Value, order));
    }

    public void ShuffleZoneInto(ZoneId from, PlayerId owner)
    {
        var source = State.Zone(from);

        // Copied first: the zone is mutated as it is emptied, and iterating the live list would skip
        // every other card - which would shuffle half a graveyard and leave the rest where it was.
        var cards = source.Order.ToList();

        if (cards.Count == 0)
            return;

        foreach (var id in cards)
            MoveCard(id, ZoneId.Of(ZoneKind.Library, owner));

        Shuffle(ZoneId.Of(ZoneKind.Library, owner));

        Log($"{cards.Count} card(s) shuffled into {owner}'s library.");
    }

    public void CreateDecision(DecisionRequest request) => State.AddPendingDecision(request);

    public DecisionId NewDecisionId() => new(_engine.NextDecisionId());

    public void Emit(GameEvent evt) => State.Emit(evt);

    public void Log(string message, PlayerId? audience = null) => Emit(new LogLineEvent(audience, message));

    private string SafeName(CardInstanceId id) =>
        State.Cards.TryGetDefinition(State.Cards.TryGet(id)?.DefinitionId ?? string.Empty, out var def)
            ? def.Name
            : "Unknown card";
}
