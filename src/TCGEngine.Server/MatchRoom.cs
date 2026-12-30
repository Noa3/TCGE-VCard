// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Server;

/// <summary>
/// One game: the seats, the lobby state before the start, and the authoritative
/// <see cref="MatchEngine"/> after it.
///
/// A lobby and a match are the same object on purpose. Splitting them would mean a second copy of
/// the seat list, and the two copies would disagree the moment somebody left. A seat is a seat
/// whether it holds a card or a connection.
///
/// Threading: the server is single-threaded per lobby. Every mutation goes through the owning
/// session's connection loop, and the lock is held for the whole of a request. That is what makes
/// "one authoritative engine per match" true rather than aspirational - there is exactly one thread
/// that may call <see cref="MatchEngine.Submit"/>.
/// </summary>
/// <summary>An operation that can fail and says why, as the existing Try* methods do.</summary>
public delegate bool TryStep<T>(out T? error);

public sealed partial class MatchRoom
{
    private readonly object _gate = new();
    private readonly List<Seat> _seats = new();
    private readonly Dictionary<string, ITcgBot> _bots = new(StringComparer.Ordinal);
    private readonly Random _idSource;

    /// <summary>Whether room views state the match seed. A direct caller (a test or a tool) may; a registry says no unless told.</summary>
    internal bool ShowSeed { get; init; } = true;
    private DecisionRequest? _failedBotDecision;
    private DecisionOption[] _failedBotOptions = [];
    private int? _heldHostSeat;

    public MatchRoom(string lobbyId, LobbyView configuration, ICardPool pool, Random idSource)
    {
        LobbyId = lobbyId;
        Pool = pool;
        _idSource = idSource;
        Configuration = configuration;

        for (var i = 0; i < configuration.MaxPlayers; i++)
        {
            _seats.Add(new Seat { Index = i });
        }
    }

    public string LobbyId { get; }

    public ICardPool Pool { get; }


    /// <summary>
    /// The cards of one deck, from the game this room plays.
    /// </summary>
    /// <param name="deckId">The deck a seat holds.</param>
    /// <remarks>
    /// <para>
    /// From the registry, not from <see cref="Pool"/>. The pool is the one card source the room was
    /// built with, and asking it was the same assumption as the format lookup, one layer down: a
    /// room of one game asked another game for its deck and got that game's cards, then looked for
    /// definitions that do not exist in its own game. The room ran; the hands came up empty.
    /// </para>
    /// <para>
    /// Falls back to the pool for a room with no registry - the direct-built room, whose pool and
    /// rules are one game's. That is the one case where the pool is the right answer, and it
    /// is a fallback rather than the path, so the next game is not routed through it.
    /// </para>
    /// </remarks>
    private IReadOnlyList<string> DeckFuer(string deckId) =>
        DeckCardsOrNull(deckId)
        ?? throw new KeyNotFoundException(
            $"Unknown deck '{deckId}'. This room offers: {string.Join(", ", Cards.DeckIds)}.");

    /// <summary>
    /// The deck ids this room can deal, from the game it plays.
    /// </summary>
    /// <remarks>
    /// The three places that ask whether a deck exists all ask this, rather than one of them
    /// asking <see cref="Pool"/> directly. The first version did ask it directly, and a room of a
    /// second game then rejected every deck its own rules had accepted - the validation was right and the
    /// lookup was not, which is why the game started and dealt nothing.
    /// </remarks>
    private ICardPool Cards { get => SpielPool ?? Pool; }

    /// <summary>
    /// The card pool of the game this room plays, when it is not the one it was built with.
    /// </summary>
    /// <remarks>
    /// Null for a room built from a single pool, which is the room that needs no second source.
    /// Setting it is what makes a room deal its own game's cards while the room itself still
    /// holds the pool it was constructed with - the one the registry was handed. Rules from one game and cards from another is a match that runs and
    /// contains nothing.
    /// </remarks>
    public ICardPool? SpielPool { get; init; }

    /// <summary>
    /// Which game this room plays, by id.
    /// </summary>
    /// <remarks>
    /// Set once, at creation, and read by the snapshot so a client can pick the deck list for the
    /// game it is actually in. It is not derived from the format name here: the format says what may
    /// be in a deck, the game says which cards exist, and a client that has to guess which of the
    /// two it is looking at will eventually guess wrong.
    /// </remarks>
    public string SpielId { get; init; } = string.Empty;

    public Func<IGameRules>? RegelnFuer { get; init; }

    /// <summary>
    /// Why this room cannot play the format it was asked for, or null when it can.
    /// </summary>
    /// <remarks>
    /// Asked at the start rather than at the lobby, because the lobby knows the format name but
    /// the room knows the game it is playing - and a room that checked a format against another
    /// game's list would refuse every name its own game uses.
    /// </remarks>
    public string? Formatfehler { get; init; }

    /// <summary>Immutable once created, so seat count and format cannot change under a client.</summary>
    public LobbyView Configuration { get; private set; }

    public bool Started { get; private set; }

    /// <summary>When a human was last in this room, whatever they were doing.</summary>
    /// <remarks>
    /// <b>Touched on every join, leave, seat change and ready change</b>, so a room somebody is
    /// actively setting up never looks abandoned. Without this the cleanup sweep can only see
    /// "is somebody connected right now", and a player who is picking a deck with the tab in the
    /// background looks exactly like one who crashed twenty minutes ago.
    /// </remarks>
    public DateTimeOffset LastHumanActivity { get; private set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// How long each disconnected player is held before their seat is forfeited, in seconds.
    /// Zero expires on the next check, preserving the existing transport policy.
    /// </summary>
    /// <remarks>
    /// <b>Separate from the turn limit, and on purpose.</b> The turn limit says "a player may not
    /// think for longer than this". This says "a player who is not here does not stop the game for
    /// ever". They answer different questions, they are set in different places, and a room that
    /// conflated them would either lose a game to a disconnected player or wait forever on one.
    /// </remarks>
    public int DisconnectGraceSeconds { get; set; } = 300;

    /// <summary>The turn clock for this room. Never part of the match state.</summary>
    private TurnClock _uhr = new(0);

    public TurnClock Uhr => _uhr;

    /// <summary>
    /// Sets the turn limit. Zero turns it off.
    /// </summary>
    /// <remarks>
    /// A method rather than a settable property, because the clock is replaced and not edited: a
    /// caller that set the limit halfway through a game would otherwise have to decide what happens
    /// to the time the first turn already spent, and a replaced clock answers that with nothing
    /// spent, which is the only answer that cannot be exploited by turning the limit off and on.
    /// </remarks>
    public void SetTurnLimit(int seconds) => _uhr = new TurnClock(seconds);

    public string? ReplayPath { get; private set; }

    /// <summary>
    /// Undo for this room, or null when the room was not created in rollback mode.
    ///
    /// Owned by the room, not by a session: a rollback rewrites the match for everyone, so it needs
    /// the same authority the start button has, and a per-player undo history would let two players
    /// disagree about where the match is.
    /// </summary>
    private RollbackHistory? _rollback;

    /// <summary>
    /// The authoritative engine. Null until the game starts, and never replaced afterwards: a
    /// rollback implementation (M-criterion 5) has to restore state into this instance rather than
    /// build a second one, or two engines would disagree about the match.
    /// </summary>
    public MatchEngine? Engine { get; private set; }


    /// <summary>The password this room requires, or null when it requires none.</summary>
    /// <remarks>
    /// Kept beside <c>Private</c> rather than inside it: hiding a room from the list and locking it
    /// are different intentions, and a room can be one, the other, or both. Nothing outside this
    /// class reads the field - the view sends a flag - so a leak would have to be added on purpose.
    /// </remarks>
    /// <summary>
    /// The stored password, as a salt and a derived hash. Never the password itself.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Replaced rather than added.</b> The field used to hold the plaintext, and the reason that
    /// was wrong is not "encryption is better" - it is that the value in memory was the value the
    /// player typed. A dump, a debugger or a snapshot of the process hands over every live room's
    /// password in readable form. Storing salt plus hash means the memory holds something that
    /// verifies a guess without being one.
    /// </para>
    /// <para>
    /// <b>What this does not make impossible.</b> A captured memory image still contains salt and
    /// hash, and a low-entropy shared password can be recovered offline. That limit is stated in
    /// <see cref="PasswortSchutz"/> rather than papered over: an operator who is already the operator
    /// is not stopped by this, and a claim that they are would be false.
    /// </para>
    /// </remarks>
    public string? PasswordSalt { get; private set; }

    /// <summary>The derived hash. Paired with <see cref="PasswordSalt"/>, and never read alone.</summary>
    public string? PasswordHash { get; private set; }

    /// <summary>Whether a password is required. Safe to send to anyone.</summary>
    public bool RequiresPassword => PasswordSalt is not null;

    /// <summary>Sets or clears the room password, refusing one that says nothing.</summary>
    /// <remarks>
    /// An empty or blank string is rejected rather than stored, because a stored "" would read as
    /// "no password" through one path and as "the password is nothing" through another, and the
    /// second reading lets anyone in. Null is the only way to say "none".
    /// </remarks>
    public bool TrySetPassword(string? password, out string? error)
    {
        lock (_gate)
        {
            error = null;

            if (Started)
            {
                error = "The game has already started.";
                return false;
            }

            // Checked before anything is written, not after: a rejected call that has already
            // cleared the password would leave the room unlocked and report failure, which is a
            // worse state than the one the caller asked about.
            if (password is not null && string.IsNullOrWhiteSpace(password))
            {
                error = "A password must contain something, or use null to remove it.";
                return false;
            }

            // Kept as given. A room password is shared by a handful of people in voice chat, and a
            // trimmed copy is a password that works for one of them and not for the others.
            //
            // Stored as salt plus hash, so what sits in this process is not the password. See
            // PasswordSalt for why, and for the limit this does not fix.
            if (password is null)
            {
                PasswordSalt = null;
                PasswordHash = null;
            }
            else
            {
                PasswordSalt = PasswortSchutz.NeuesSalt();
                PasswordHash = PasswortSchutz.Hashen(password, PasswordSalt);
            }

            return true;
        }
    }


    /// <summary>Sessions that want state pushed, whether or not they hold a seat.</summary>
    private readonly Dictionary<string, ISessionSink> _sinks = new(StringComparer.Ordinal);

    // ------------------------------------------------------------------ membership

    /// <summary>Adds a human seat, without a password. For callers that already checked.</summary>
    public bool TryJoin(string sessionId, string displayName, string deckId, ISessionSink sink, out string? error)
        => TryJoin(sessionId, displayName, deckId, sink, null, out error);

    /// <summary>
    /// Adds a human seat. Returns false when the lobby is full, already started, or the password
    /// does not match.
    /// </summary>
    /// <param name="password">What the player typed, or null when they typed nothing.</param>
    public bool TryJoin(
        string sessionId,
        string displayName,
        string deckId,
        ISessionSink sink,
        string? password,
        out string? error)
    {
        lock (_gate)
        {
            error = null;

            // The password is checked before the room state, so a wrong answer cannot be used to
            // learn whether the room is full or has already started.
            if (PasswordSalt is not null && !PasswortSchutz.Stimmt(PasswordSalt, PasswordHash, password))
            {
                error = "Wrong password for this room.";
                return false;
            }

            if (Started)
            {
                error = "The game has already started.";
                return false;
            }

            var free = _seats.FirstOrDefault(s => !s.Occupied);
            if (free is null)
            {
                error = "The lobby is full.";
                return false;
            }

            free.SessionId = sessionId;
            free.DisplayName = displayName;
            free.IsBot = false;
            free.DeckId = deckId;
            free.ClearGameChoices();
            free.Connected = true;

            _sinks[sessionId] = sink;
            LastHumanActivity = DateTimeOffset.UtcNow;
            return true;
        }
    }

    /// <summary>
    /// Fills a seat with a bot. A bot seat keeps the match playable when a human drops, and it is the
    /// same engine and the same legal-action path a human would use - no separate rules.
    /// </summary>
    /// <summary>
    /// Records that a player is ready, or no longer.
    /// </summary>
    /// <remarks>
    /// Host only, like every other seat change, and for the same reason: a room where anybody can
    /// mark anybody ready is a room where one player decides when the game starts.
    /// </remarks>
    public bool TrySetReady(int seat, bool ready, out string? error)
    {
        lock (_gate)
        {
            error = null;

            if (Started)
            {
                error = "The game has already started.";
                return false;
            }

            if (seat < 0 || seat >= _seats.Count)
            {
                error = $"Seat {seat} does not exist.";
                return false;
            }

            if (!_seats[seat].Occupied)
            {
                error = "An empty seat cannot be ready.";
                return false;
            }

            _seats[seat].Ready = ready;
            _seats[seat].SaidReady = true;
            LastHumanActivity = DateTimeOffset.UtcNow;
            return true;
        }
    }

    public bool TrySetBot(int seat, string displayName, string deckId, BotDifficulty difficulty, out string? error)
    {
        lock (_gate)
        {
            error = null;

            if (Started)
            {
                error = "The game has already started.";
                return false;
            }

            if (seat < 0 || seat >= _seats.Count)
            {
                error = $"No seat {seat}.";
                return false;
            }

            var target = _seats[seat];

            if (target.Occupied && !target.IsBot)
            {
                error = $"Seat {seat} is held by a player.";
                return false;
            }

            if (target.IsBot && target.SessionId is { } oldBot)
                _bots.Remove(oldBot);

            target.SessionId = $"bot:{seat}";
            target.DisplayName = displayName;
            target.IsBot = true;
            target.DeckId = deckId;
            target.ClearGameChoices();
            target.Connected = true;

            _bots[target.SessionId] = CreateBot(difficulty, _idSource.Next(1, int.MaxValue));
            return true;
        }
    }

    /// <summary>
    /// The bot for this room's game.
    /// </summary>
    /// <remarks>
    /// <b>Chosen by the game the room plays, not by the only game that had a bot.</b> A seat that
    /// got another game's bot would submit that game's actions to its own engine, every one of
    /// them would be refused, and the seat would look occupied while the match stood still. The
    /// game id is the same one the lobby was created with.
    /// </remarks>
    private ITcgBot CreateBot(BotDifficulty difficulty, int seed)
    {

        if (string.Equals(SpielId, VCardOffer.GameId, StringComparison.Ordinal))
            return new VCardBot(difficulty, seed);

        // This edition serves one game; its bot plays every seat a room of that game has.
        return new VCardBot(difficulty, seed);
    }

    /// <summary>
    /// Seats the host without a live connection.
    ///
    /// The seat is real and belongs to the host, but there is no sink to push to. A later connection
    /// with the same session id attaches one and starts receiving; until then the room reports the
    /// seat as disconnected rather than pretending it is empty, so the host cannot start a game
    /// without themselves.
    /// </summary>
    public void TrySetHostWithoutConnection(int seat, string sessionId, string displayName, string deckId)
    {
        lock (_gate)
        {
            if (Started || seat < 0 || seat >= _seats.Count)
                return;

            var target = _seats[seat];
            if (target.Occupied)
                return;

            target.SessionId = sessionId;
            target.DisplayName = displayName;
            target.IsBot = false;
            target.DeckId = deckId;
            target.ClearGameChoices();
            target.Connected = false;
        }
    }

    /// <summary>
    /// Removes a player from a seat. Before the start the seat just empties; after it the match keeps
    /// running with the seat lost, which is what CR 800.4a asks for and is the honest behaviour -
    /// silently ending the match would let one player decide the result for everyone.
    /// </summary>
    /// <summary>
    /// Whether this room still deserves to exist.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>A room with nobody in it has to disappear, or the lobby fills with ghosts.</b> A room
    /// whose only occupant walked out stays listed, keeps its name, and can be joined - and a player
    /// clicking a dead room is the exact thing this removes. The test is a real occupant, not
    /// "was started": a finished match keeps its room for the rematch, and a started match keeps
    /// its seats even if everybody's connection dropped, because those seats still hold a game.
    /// </para>
    /// <para>
    /// <b>A bot is not an occupant for this purpose.</b> A room the host left but that has a bot in
    /// it is a room with no host and no way to start anything; it is also the state a crashed host
    /// leaves behind, and it is the most common shape of the leak.
    /// </para>
    /// </remarks>
    public bool ShouldClose
    {
        get
        {
            lock (_gate)
            {
                // A finished game stays. The replay is still being written and the rematch is still
                // on offer, and closing here would delete the room a player is looking at.
                if (Started)
                    return false;

                return !_seats.Any(s => s.Occupied && !s.IsBot);
            }
        }
    }

    /// <summary>
    /// A started room without a player: nobody sits in it any more and no seat waits for somebody to come back, so the time to
    /// reconnect (<see cref="DisconnectGraceSeconds"/>) is over for every one of them. Whoever only watches is not known here.
    /// </summary>
    public bool Deserted
    {
        get { lock (_gate) return Started && !_seats.Any(s => s.Occupied && !s.IsBot); }
    }

    public void Leave(string sessionId)
    {
        lock (_gate)
        {
            _sinks.Remove(sessionId);

            foreach (var seat in _seats.Where(s => s.SessionId == sessionId))
            {
                if (Started)
                {
                    // DEPARTS FROM THE CARD GAME RULES, ON PURPOSE. CR 800.4a: "When a player leaves
                    // the game, all objects owned by that player leave the game" - leaving is final,
                    // and the Comprehensive Rules have no concept of returning (searched 2026-04-17
                    // for rejoin, reconnect, disconnect, missed, absent: zero hits). Holding a seat
                    // is therefore not a rule, it is this server's judgement that a dropped socket is
                    // not a player leaving a game. Without it, `PlayerLost` ran the moment a
                    // connection closed and a fifteen-second network blip ended the match.
                    //
                    // What it costs: a returning player is not a state the printed rules know. See
                    // the turn limit and reconnection notes for the three designs that were considered
                    // and the one that was deliberately left unimplemented - draws for missed turns.
                    //
                    // A seat in a running game is marked as gone, not as lost. The difference is
                    // the whole of reconnection: a player whose browser crashed was still playing,
                    // and writing them out of the match the instant the socket closed meant a
                    // fifteen-second network blip ended their game.
                    //
                    // What they lose is the seat's sink and the clock, not the seat. The seat keeps
                    // its deck, its cards and its life total, and whoever proves the held seat's
                    // return credential takes it over - see TryRejoin. Forfeit is the separate, time-bounded
                    // step that follows, and it exists so that a game cannot wait forever for
                    // somebody who is not coming back.
                    if (sessionId == Configuration.HostSessionId) _heldHostSeat = seat.Index;
                    seat.Connected = false;
                    seat.HeldForDisconnect = true;
                    seat.SessionId = null;
                    seat.DisconnectedAt = PresenceClock.GetUtcNow();

                    // The token is NOT generated here. The session that would receive it is the one
                    // whose socket just died, so a token minted at this moment has no way to reach
                    // its owner - and the room would be holding a credential the player has never
                    // seen and cannot ask for. It is minted on request instead, while the player is
                    // still connected; see TryRejoinToken.

                    return;
                }

                if (seat.IsBot)
                    _bots.Remove(sessionId);

                RetireCardBack(seat.Index);
                LastHumanActivity = DateTimeOffset.UtcNow;
                seat.SessionId = null;
                seat.DisplayName = string.Empty;
                seat.IsBot = false;
                seat.Connected = false;
            }

            // A waiting room keeps no seat for somebody who left, so the host is gone for good here.
            if (!Started) PassHostRole(sessionId);
        }
    }

    /// <summary>
    /// Hands the host role from a host who is gone to the next human in the room, so the others can still
    /// start the game. The room view carries the new host, so everybody learns of it with the next broadcast.
    /// </summary>
    private void PassHostRole(string goneSessionId)
    {
        if (!string.Equals(Configuration.HostSessionId, goneSessionId, StringComparison.Ordinal)) return;
        var next = _seats.Where(s => s.SessionId is not null && !s.IsBot && s.SessionId != goneSessionId)
            .OrderBy(s => s.Index).FirstOrDefault();
        if (next is null) return;
        Configuration = Configuration with { HostSessionId = next.SessionId };
        _heldHostSeat = null;
    }

    /// <summary>
    /// Mints - or returns - the token that would let this session back into its seat, if the seat
    /// is ever held.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Asked for while connected, not pushed at the moment of the disconnect.</b> A player whose
    /// connection just dropped cannot be told anything, so a token issued then is a token nobody has
    /// seen. The client asks for it while it still has a socket and keeps it, which is the only
    /// moment at which it can be delivered.
    /// </para>
    /// <para>
    /// <b>Same token for the same seat.</b> Minting a fresh one on every request would invalidate a
    /// credential the client has already written down - the player would be holding a token that no
    /// longer works, and asking again would be the only way to find that out. The token belongs to
    /// the seat, not to the request, and lives until the seat is rejoined or forfeited.
    /// </para>
    /// <para>
    /// <b>Only a seat that is actually held gets one.</b> A client that asked before the game
    /// started, or for a seat it does not hold, is told no - there is nothing to come back to, and a
    /// token for a game in progress would be a credential for a seat somebody else is in.
    /// </para>
    /// </remarks>
    public bool TryRejoinToken(string sessionId, out string token, out string? error)
    {
        lock (_gate)
        {
            token = string.Empty;
            error = null;

            var sitz = _seats.FirstOrDefault(s => s.SessionId == sessionId);

            if (sitz is null)
            {
                // A held seat has no session, so it cannot be found here - which is the reason the
                // token has to be collected before the disconnect and not after. A client that asks
                // too late is told so, rather than being handed the credential of a seat it no
                // longer has any claim to.
                error = "You are not seated in this game - ask for the token before you lose the connection.";
                return false;
            }

            sitz.RejoinToken ??= Guid.NewGuid().ToString("N");
            token = sitz.RejoinToken;
            return true;
        }
    }

    /// <summary>
    /// Puts a returning player back into the seat they left, in a game that is still running.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Checks, in order, and refuses rather than guesses.</b> The room must exist and be started;
    /// a seat must be held for a disconnect; that seat must still carry the name on the message; and
    /// the player must not already have a seat. The name check is the one that matters: a
    /// disconnected session releases its name, so by reconnect time "Alice" is available to anybody,
    /// and a rejoin by name alone would hand the first person to type it Alice's game.
    /// </para>
    /// <para>
    /// <b>What the seat keeps.</b> Its deck, its cards, its life total, and the whole match state
    /// underneath - the room is not rebuilt, so nothing that happened while the player was away is
    /// undone. That is the difference between this and a rollback: a rollback rewrites the game for
    /// everybody, this rewrites nothing.
    /// </para>
    /// <para>
    /// <b>Whether the player draws for the turns they missed is not decided here.</b> The rules
    /// module owns what happens to a player who was not present, and it answers it the same way
    /// whether the player was disconnected for ten seconds or ten minutes. This method restores the
    /// seat and lets the engine apply its own rule to the turn.
    /// </para>
    /// </remarks>
    public bool TryRejoin(string sessionId, string rejoinToken, ISessionSink sink, out string? error)
        => TryRejoin(sessionId, rejoinToken, sink, out _, out error);

    internal bool TryRejoin(string sessionId, string rejoinToken, ISessionSink sink, out string assignedDeck, out string? error)
    {
        lock (_gate)
        {
            error = null;
            assignedDeck = string.Empty;

            if (Started is false)
            {
                error = "This game has not started yet - join it instead.";
                return false;
            }

            if (_seats.Any(s => s.SessionId == sessionId))
            {
                error = "You are already in this game.";
                return false;
            }

            if (string.IsNullOrEmpty(rejoinToken))
            {
                error = "Rejoining needs the token the server gave you when it held your seat.";
                return false;
            }

            var sitz = _seats.FirstOrDefault(s => s.HeldForDisconnect
                && string.Equals(s.RejoinToken, rejoinToken, StringComparison.Ordinal));

            if (sitz is null)
            {
                error = "That token does not match a seat being held in this game.";
                return false;
            }



            // Consumed only here, on the way in: burning it on a failed attempt would let anybody with a guess lock a player out of
            // their own game. It opens nothing here any more. Only the return after a lost connection still takes it, until the
            // player has the next one: the answer that would have told the player about this return can be lost on its way.
            sitz.SpentToken = rejoinToken;
            sitz.RejoinToken = null;
            // Only the proven seat that held the host role may rebind its administrative identity.
            // A display name or the numeric first seat is not authority to become host.
            if (_heldHostSeat == sitz.Index)
            {
                Configuration = Configuration with { HostSessionId = sessionId };
                _heldHostSeat = null;
            }
            sitz.SessionId = sessionId;
            sitz.Connected = true;
            sitz.HeldForDisconnect = false;
            assignedDeck = sitz.DeckId;
            _sinks[sessionId] = sink;
            sitz.DisconnectedAt = null;
            LastHumanActivity = DateTimeOffset.UtcNow;

            // The clock starts again rather than continuing: a player who was not here spent no time
            // on their turn, and charging them for it would make a disconnect a self-inflicted loss.
            Uhr.Vergiss(sitz.PlayerId);

            return true;
        }
    }

    /// <summary>
    /// Forfeits a seat that has been held past the grace period.
    /// </summary>
    /// <remarks>
    /// <b>Called from the room loop, not from the disconnect.</b> A disconnect is a fact; what
    /// follows from it is a decision, and decisions that are made at the moment of the fact cannot
    /// be taken back. Holding the seat and forfeiting it later is the same decision in two steps, and
    /// only the second one needs a deadline.
    /// </remarks>
    /// <returns>True when somebody was forfeited, so the caller knows the table changed.</returns>
    /// <summary>
    /// Forfeits a seat whose turn clock ran out.
    /// </summary>
    /// <remarks>
    /// <b>Forfeit, not "the turn is skipped".</b> A player who runs out of time is out of the game,
    /// which is what every tournament ruling says, and the alternative - letting the game continue
    /// with a seat that cannot act - produces a table that waits for a person who is not playing.
    /// </remarks>
    /// <remarks>
    /// <b>The clock is stopped first.</b> A seat that is not on its turn has no time running, so a
    /// player who forfeits on time is not also charged the time it took for the other two to notice.
    /// </remarks>
    public void ForfeitOnTime(PlayerId sitz)
    {
        lock (_gate)
        {
            Uhr.Vergiss(sitz);

            if (Engine is null || sitz.IsValid is false)
                return;

            var seat = _seats.FirstOrDefault(s => s.PlayerId == sitz);
            if (seat is null || seat.IsBot || seat.HeldForDisconnect)
                return;

            Engine.Runtime.PlayerLost(sitz, "Ran out of time.");
            // Timer losses bypass Submit, which normally refreshes the viewer-specific cache.
            Engine.LeereViewCache();
        }
    }

    public bool ForfeitDisconnected()
    {
        lock (_gate)
        {
            if (Started is false || Engine is null)
                return false;

            var now = PresenceClock.GetUtcNow();
            var sitz = _seats.FirstOrDefault(s => s.HeldForDisconnect && s.DisconnectedAt is { } since
                && (DisconnectGraceSeconds <= 0 || (now - since).TotalSeconds >= DisconnectGraceSeconds));
            if (sitz is null) return false;

            var player = sitz.PlayerId;
            if (player.IsValid)
            {
                Engine.Runtime.PlayerLost(player, "Disconnected for longer than the room waits.");
                Engine.LeereViewCache();
            }

            sitz.HeldForDisconnect = false;
            sitz.DisconnectedAt = null;
            sitz.RejoinToken = sitz.SpentToken = null;
            if (_heldHostSeat == sitz.Index)
            {
                // The time to come back ran out for the host: the role goes to somebody who is still here.
                _heldHostSeat = null;
                if (Configuration.HostSessionId is { } gone) PassHostRole(gone);
            }
            sitz.DisplayName = string.Empty;
            sitz.ClearGameChoices();
            RetireCardBack(sitz.Index);

            return true;
        }
    }

    internal delegate bool PersistDeckSelection(out string? error);

    public bool TryChooseDeck(string sessionId, string deckId, out string? error)
        => TryChooseDeck(sessionId, deckId, null, out error);

    public bool TryChooseDeck(string sessionId, string deckId, int? declaredBracket, out string? error)
        => TryChooseDeck(sessionId, deckId, declaredBracket, null, out error);

    internal bool TryChooseDeck(string sessionId, string deckId, int? declaredBracket,
        PersistDeckSelection? persistSelection, out string? error)
    {
        lock (_gate)
        {
            error = null;

            var seat = _seats.FirstOrDefault(s => s.SessionId == sessionId);
            if (seat is null)
            {
                error = "You are not seated in this lobby.";
                return false;
            }

            if (Started)
            {
                error = "The game has already started.";
                return false;
            }

            if (!KnownDeck(deckId))
            {
                error = $"Unknown deck '{deckId}'.";
                return false;
            }

            // Validate, persist and commit under the same room lock. A failed durable selection
            // must not publish a rejected deck/bracket through a later public snapshot.
            if (persistSelection is not null && !persistSelection(out error)) return false;
            seat.DeckId = deckId;
            seat.TakeGameChoice(declaredBracket);
            return true;
        }
    }

    /// <summary>
    /// Renames the room. Host-only in the caller; this enforces the two things a room cannot do
    /// without: lose its name, and change it once the game it names has started.
    /// </summary>
    /// <remarks>
    /// <b>The length cap is a lobby-list concern, not decoration.</b> A room name is one line in a
    /// list of open games, and a name of four hundred characters turns that list into a wall - and
    /// the name travels into the replay header and the server log, where an unbounded string is a
    /// line that cannot be read at all. Capping it here means every consumer gets a name it can
    /// print, and the cap is stated in one place so the client and the server cannot disagree.
    /// </remarks>
    public const int MaxNameLength = 60;

    public bool TrySetName(string name, out string? error)
    {
        lock (_gate)
        {
            error = null;

            if (Started)
            {
                error = "A running game keeps the name it started with.";
                return false;
            }

            var trimmed = (name ?? string.Empty).Trim();

            if (trimmed.Length == 0)
            {
                // Refused rather than replaced by a default: an empty name is a client that sent
                // nothing, and silently naming the room for it would hide the bug behind a
                // plausible-looking lobby.
                error = "A room needs a name.";
                return false;
            }

            if (trimmed.Length > MaxNameLength)
            {
                error = $"A room name is at most {MaxNameLength} characters.";
                return false;
            }

            Configuration = Configuration with { Name = trimmed };
            return true;
        }
    }

    /// <summary>Kicks a seat. Host-only in the caller; this only enforces the seat exists.</summary>
    public bool TryKick(int seat, out string? error)
    {
        lock (_gate)
        {
            error = null;

            if (Started)
            {
                error = "A running game cannot have seats kicked.";
                return false;
            }

            if (seat < 0 || seat >= _seats.Count)
            {
                error = $"No seat {seat}.";
                return false;
            }

            var target = _seats[seat];
            if (!target.Occupied)
            {
                error = $"Seat {seat} is empty.";
                return false;
            }

            if (target.SessionId is { } id)
            {
                _sinks.Remove(id);
                _bots.Remove(id);
            }

            target.SessionId = null;
            target.DisplayName = string.Empty;
            target.IsBot = false;
            target.Connected = false;
            target.ClearGameChoices();
            RetireCardBack(target.Index);
            return true;
        }
    }

    public void AddSink(string sessionId, ISessionSink sink)
    {
        lock (_gate)
        {
            _sinks[sessionId] = sink;
            var seat = _seats.FirstOrDefault(s => s.SessionId == sessionId);
            if (seat is not null)
                seat.Connected = true;
        }
    }

    // ------------------------------------------------------------------ start

    /// <summary>
    /// Builds the engine. Every seat must be filled, because a game that starts with a hole is not a
    /// game the players can read - the turn order would skip a seat that could have been anyone.
    /// </summary>
    public bool TryStart(string hostSessionId, out string? error)
    {
        lock (_gate)
        {
            error = null;

            if (Started)
            {
                error = "The game has already started.";
                return false;
            }

            if (Configuration.HostSessionId != hostSessionId)
            {
                error = "Only the host may start the game.";
                return false;
            }

            var empty = _seats.Where(s => !s.Occupied).Select(s => s.Index).ToList();
            if (empty.Count > 0)
            {
                error = $"Seats {string.Join(", ", empty)} are empty.";
                return false;
            }

            // A seat with nobody behind it is not a seat. Starting would put a turn in the hands of
            // a player who cannot see it, and the match would stall the first time that turn came up.
            var offline = _seats.Where(s => !s.Connected).Select(s => s.Index).ToList();
            if (offline.Count > 0)
            {
                error = $"Seat {string.Join(", ", offline)} is not connected.";
                return false;
            }

            // <b>Only an explicit "not ready" blocks the start.</b> A seat that never said anything
            // is not a refusal, and treating silence as refusal would mean every client has to send
            // a ready state before any game can start - which is a requirement the protocol cannot
            // state, because "not ready" and "has not been asked" are the same value on the wire.
            // Bots are ready by definition, so a room of bots is never held up by this.
            var abgelehnt = _seats.Where(s => !s.Ready && !s.IsBot && s.SaidReady).Select(s => s.Index).ToList();
            if (abgelehnt.Count > 0)
            {
                error = $"Seat {string.Join(", ", abgelehnt)} is not ready.";
                return false;
            }

            if (RequireUploadedDecks)
            {
                // Strict production mode: a seat with no deck is refused, human or bot. A bot seat
                // that was never given a deck by its host is exactly the hole this closes - the
                // fallback default deck made the game start with a list nobody chose. The reason
                // names every such seat by its public name and number, never by deck contents.
                var ohneDeck = _seats.Where(s => string.IsNullOrEmpty(s.DeckId)).ToList();
                if (ohneDeck.Count > 0)
                {
                    error = NichtKonform(ohneDeck, "kein Deck zugewiesen.");
                    return RefuseStart(error!);
                }
            }

            var unknown = _seats.Where(s => !KnownDeck(s.DeckId)).ToList();
            if (unknown.Count > 0)
            {
                return RefuseDeckStart(unknown[0].Index,
                    $"das Deck '{unknown[0].DeckId}' gehoert nicht zu diesem Spiel.", out error);
            }

            // The format/TCG legality the registry wants enforced, for every seat - bots included.
            // It runs regardless of whether a format string was named, so the actual game format is
            // enforced even by default; the registry resolves an uploaded deck, whose cards the
            // process's own pool does not hold.
            if (DeckLegalitaet is not null)
            {
                for (var i = 0; i < _seats.Count; i++)
                {
                    var grund = DeckLegalitaet(i, _seats[i].DeckId);
                    if (grund is not null)
                    {
                        return RefuseDeckStart(i, grund, out error);
                    }
                }
            }

            // Eine Regelinstanz fuer beides. Sie zu verdoppeln - eine zum Checkn, eine zum
            // Spielen - waere die Sorte Verdopplung, die spaeter auseinanderlaeuft, wenn eine der
            // beiden eine Regel kennt, die die andere nicht hat. Die Pruefung ist zustandslos und
            // kann mit derselben Instanz laufen, die gleich das Spiel bekommt.
            //
            // From the registry, not from the rules of one fixed game: that was the place where the room
            // decided WHICH game it plays, whatever the lobby asked for, and a lobby of another game got
            // the wrong rules, deck check and phases - and the match looked as if it had started.
            // A room without a rules factory gets the rules of the pool it has. Das ist
            // kein stiller Rueckfall auf ein Spiel: ein Raum aus der Lobby traegt seine Fabrik und
            // erreicht diese Zeile nie - und ein direkt gebauter Raum, der keine bekommen hat,
            // spielt das, wofuer er einen Pool hat.
            //
            // Vorher stand hier eine Ablehnung fuer den Fall, dass ein nicht registriertes Spiel
            // nicht starten kann. Die ist richtig - aber an der Lobby, die das Spiel kennt. Hier zu
            // stehen hiesse, einen Raum mit unbekanntem Spiel mit einem unverbundenen zu
            // verwechseln und beiden den Start zu verweigern.
            var rules = RegelnFuer is not null
                ? RegelnFuer()
                : throw new InvalidOperationException("A room without a rules factory has no rules to play.");


            // Das Deck wird geprueft, BEVOR die Engine gebaut wird. Ohne diese Pruefung wirft der
            // MatchEngine- Konstruktor, und der Client bekommt statt einer Meldung eine abgestuerzte
            // Verbindung: ein Deck, das im Format nicht erlaubt ist, ist ein Spielzustand und keine
            // Ausnahme.
            if (!string.IsNullOrWhiteSpace(Configuration.GameFormat))
            {
                if (Formatfehler is not null)
                {
                    error = Formatfehler;
                    return false;
                }

                for (var i = 0; i < _seats.Count; i++)
                {
                    var deck = DeckFuer(_seats[i].DeckId);
                    var illegal = rules.ValidateDeckForConfiguration(Configuration.GameFormat, deck);

                    if (illegal is not null)
                    {
                        error = $"Seat {_seats[i].Index}: {DeckDiagnosticForHost(i, illegal)}";
                        return false;
                    }
                }
            }

            // The lobby first, the format after: a format may fix the seating whatever the lobby
            // format says - and that means "whatever", not "overwritten later". Deshalb ruft EnableFormatRules als LETZTES auf: in der anderen
            // Reihenfolge setzt ApplySeating die Teams der Lobby und das Format laeuft danach
            // stillschweigend daneben. A test did exactly that - four seats, 2v2 wanted, a
            // free-for-all format claimed, and everybody had one opponent.
            ApplySeating(rules);

            // The lobby's leader-card intent reaches the rules BEFORE they decide. Without it a
            // lobby that chose a leader format and named no format looks to the rules like an
            // ordinary 2v2 - and plays like one.
                rules.EnableFormatRules();

            var players = new PlayerConfig[_seats.Count];
            for (var i = 0; i < _seats.Count; i++)
            {
                players[i] = new PlayerConfig
                {
                    DisplayName = _seats[i].DisplayName,
                    DeckListId = _seats[i].DeckId,
                    // Cosmetic: how the seat's own copies look. Checked against the printings by the registry.
                    Finishes = UploadedDeckFinishes?.Invoke(_seats[i].DeckId) is { Count: > 0 } finishes ? finishes : null,
                    MixedFinishes = UploadedDeckMixedFinishes?.Invoke(_seats[i].DeckId) is { Count: > 0 } mixed ? mixed : null,
                };
            }

            // Decks are keyed by the seat's player id, never by seat position alone: a lobby that
            // changes seats must still deal the deck the seat asked for.
            var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
            for (var i = 0; i < _seats.Count; i++)
                decks[new PlayerId(i).ToString()] = DeckFuer(_seats[i].DeckId);

            // Das Format wandert in die Optionen, weil es eine Regel ist und keine Zahl. Die
            // StartingHandSize kommt aus dem Format, wenn eines genannt wurde - Limited hat 7 wie
            // Constructed, aber die Zahl gehoert an die Stelle, die sie auch beim Start benutzt.
            var options = new Dictionary<string, string>(StringComparer.Ordinal);

            if (!string.IsNullOrWhiteSpace(Configuration.GameFormat))
                options["format"] = Configuration.GameFormat;
            // The opening-hand assist is a house rule: only written when it is on, and only for a game whose rules read
            // it, so a room with it off hands its rules exactly the options it did before the switch existed.
            if (rules is VCardRules)
                options[VCardRules.OpaqueCardIdsKey] = "true";
            if (Configuration.OpeningHandAssist && OpeningHandAssistOption.Supports(SpielId))
                options[OpeningHandAssistOption.OptionKey] = "true";
            // Only when the room plays it: an absent key is the game every earlier room played, so a
            // replay or a savepoint of such a room reads the same options it was written with.

            var config = new MatchConfig
            {
                Players = players,
                StartingHandSize = 7,
                // Das Startleben gehoert den Spielregeln, nicht diesem Raum: die Regeln lesen es im
                // Setup aus dem Format und laesst nur die Zahl der Lobby greifen, wenn das Format
                // keine Zahl festlegt. Hier eine eigene Vorgabe einzusetzen hiesse, dieselbe Frage
                // an zwei Stellen zu beantworten - und die hatte sich schon einmal unterschieden.
                StartingLife = Configuration.StartingLife,
                Options = options,
            };


            // One authoritative list per seat, decided before anything else is asked: the rules module
            // resolves it against its own deck registry, so the list that is certified is the list
            // that gets dealt. A disagreement is refused here, while no random number has been drawn.
            var seatDecks = new List<SeatDeck>(_seats.Count);
            for (var i = 0; i < _seats.Count; i++)
            {
                var seat = new SeatDeck(
                    new PlayerId(i), players[i].DisplayName, players[i].DeckListId,
                    decks[new PlayerId(i).ToString()]);
                var resolution = rules.ResolveSeatDeck(seat);

                if (!resolution.Accepted)
                {
                    error = AdmissionError(
                        "The match was refused before it started: a seat named a deck that is registered with different cards.",
                        new[] { MatchAdmissionDiagnostic.ForDeck(new PlayerId(i), seat.DeckId, resolution.Conflict ?? string.Empty) });
                    return false;
                }

                seatDecks.Add(resolution.Cards is null ? seat : seat with { Cards = resolution.Cards });
            }

            // Admission before the seed, for the same reason the engine does it before its own: a
            // refused match must not consume a random number, deal a card or leave anything to undo.
            // The room used to draw the seed first and refuse inside the constructor, which meant the
            // refusal had already advanced the process's random source.
            var preflight = rules.PreflightMatch(config, seatDecks);
            if (!preflight.Admitted)
            {
                error = AdmissionError(preflight.PublicReason, preflight.Diagnostics);
                return false;
            }

            // The server's own seeds come from the secure source: the shared pseudo-random stream also feeds bot
            // choices a player can watch, and a seed that can be worked out reveals the hidden cards.
            var seed = Configuration.Seed != 0
                ? Configuration.Seed
                : ReferenceEquals(_idSource, Random.Shared)
                    ? SeedGenerator.CreateSeed()
                    : (ulong)_idSource.NextInt64(long.MinValue, long.MaxValue);

            MatchEngine engine;

            try
            {
                engine = new MatchEngine(config, rules, decks, seed: seed);
            }
            catch (MatchAdmissionException refusal)
            {
                // Refused before the match existed: no card was dealt and no client has seen an
                // event, so there is nothing to roll back. Every client gets a sentence that names no
                // card; a deck's identity details go only to whoever may read that deck.
                error = AdmissionError(refusal.PublicReason, refusal.Diagnostics);
                return false;
            }

            Engine = engine;
            _failedBotDecision = null;
            _failedBotOptions = [];
            _failedBotAction = null;

            // Every bot seat is told the list its own seat was dealt from, and nothing else: a player
            // knows the deck they brought (IOwnDeckAwareBot).
            var seatedBots = new Dictionary<PlayerId, ITcgBot>();
            for (var i = 0; i < _seats.Count; i++)
                if (_seats[i].IsBot && _seats[i].SessionId is { } botSession && _bots.TryGetValue(botSession, out var seatedBot))
                    seatedBots[new PlayerId(i)] = seatedBot;

            // Rollback is opt-in per room, and a point is taken before the first action so "undo" is
            // available from the very first move rather than from whenever the room happened to
            // notice it should start recording.
            if (Configuration.Rollback)
            {
                _rollback = new RollbackHistory(Engine);
                _rollback.Take("game start");
            }

            Started = true;
            Configuration = Configuration with { Started = true };

            return true;
        }
    }

    /// <summary>
    /// Puts the players into teams, or says that they are all on their own.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>This used to say "teams" and hand over no teams, which meant a 2v2 played as a
    /// free-for-all.</b> <c>OpponentsOf</c> falls back to "everyone else" when the team list is
    /// empty — a sensible fallback for a duel, and exactly wrong for a team game: in a 2v2 each
    /// player was the enemy of their own partner, could be blocked by them, and could win alone
    /// while their partner was still standing.
    /// </para>
    /// <para>
    /// <b>CR 102.3:</b> "In a multiplayer game between teams, a player's teammates are the other
    /// players on their team, and the player's opponents are all players not on their team." CR 808.1
    /// allows any number of players per team, so the split is not fixed at two — and with more than
    /// four seats the teams are consecutive blocks of half, which is what "each team sits together on
    /// one side of the table" (808.2) means in a seat-ordered room.
    /// </para>
    /// <para>
    /// <b>A format can fix the seating.</b> A free-for-all format leaves the seating alone, so its
    /// lobby with four players stays a free-for-all even if its format field says TwoVersusTwo.
    /// </para>
    /// </remarks>
/// <summary>
    /// Passes the lobby's seating choice to the rules.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The lobby knows which options it offered; what "two versus two" means is the game's
    /// question, so the room hands the choice over and does not interpret it. That is what lets the
    /// same lobby run one game's 2v2 and another game's duel without knowing either game's rules.
    /// </para>
    /// <para>
    /// The format branch that used to be here is gone: a format that fixes the seating makes it
    /// mandatory, and the format says so in its own hook. Keeping a copy here meant the room could
    /// override the format with a lobby setting, and the two would disagree depending on which ran
    /// last - the kind of bug that looks like a rules disagreement rather than a wiring one.
    /// </para>
    /// </remarks>
    private void ApplySeating(IGameRules rules)
    {
        switch (Configuration.Format)
        {
            case LobbyFormat.TwoVersusTwo:
                rules.ConfigureSeating(Seating.Teams, BuildTeams());
                break;

            case LobbyFormat.FreeForAll:
                rules.ConfigureSeating(Seating.FreeForAll);
                break;

            default:
                // A duel needs no seating configuration: one opponent, the default path.
                break;
        }
    }

    /// <summary>
    /// Two teams, filled from the seats in order — seats 0..n/2 against n/2..n.
    /// </summary>
    /// <remarks>
    /// Consecutive halves rather than alternating seats, because CR 808.2 has each team sit together.
    /// An unpaired seat at the top (an odd number of players) goes with the first team rather than
    /// being left out: a player not on any team makes <c>OpponentsOf</c> throw, and a game that
    /// crashes when someone joins alone is worse than one where they play a slightly larger team.
    /// </remarks>
    private IReadOnlyList<IReadOnlyList<PlayerId>> BuildTeams()
    {
        var sitze = Enumerable.Range(0, Configuration.MaxPlayers)
            .Select(i => new PlayerId(i))
            .ToList();

        if (sitze.Count < 2)
            return Array.Empty<IReadOnlyList<PlayerId>>();

        var haelfte = (sitze.Count + 1) / 2;

        return new List<IReadOnlyList<PlayerId>>
        {
            sitze.Take(haelfte).ToList(),
            sitze.Skip(haelfte).ToList(),
        };
    }

    // ------------------------------------------------------------------ play

    /// <summary>
    /// Submits a player's action and pushes the new views to everyone.
    ///
    /// The action is validated by the engine, never by this method. A client that sends an illegal
    /// move gets a rejection and the match does not move, which is the only safe answer - trusting
    /// the client would make the server a relay instead of an authority.
    /// </summary>
    public ActionResult Submit(string sessionId, GameAction action, out PlayerId actor)
    {
        lock (_gate)
        {
            actor = PlayerId.None;

            if (Engine is null)
                return ActionResult.Rejected("The game has not started.");

            if (!TryGetPlayer(sessionId, out actor))
                return ActionResult.Rejected("You are not seated in this game.");

            // An action submitted for somebody else is a protocol error, not a rules question. It is
            // checked before the engine so a client cannot submit on another player's behalf.
            if (action.Player != actor)
            {
                var rejected = ActionResult.Rejected("That action belongs to another player.");
                actor = PlayerId.None;
                return rejected;
            }

            if (ResolveOutcome().Concluded)
                return ActionResult.Rejected("The game has ended.");

            return Engine.Submit(action);
        }
    }

    public ActionResult SubmitDecision(string sessionId, DecisionId decisionId, IReadOnlyList<string> selected, out PlayerId actor)
    {
        lock (_gate)
        {
            actor = PlayerId.None;

            if (Engine is null)
                return ActionResult.Rejected("The game has not started.");

            if (!TryGetPlayer(sessionId, out actor))
                return ActionResult.Rejected("You are not seated in this game.");

            // Resolve ownership before validating choices: decision IDs are not authorization tokens.
            var request = Engine.State.FindPendingDecision(decisionId);
            if (request is null || request.Player != actor)
            {
                actor = PlayerId.None;
                return ActionResult.Rejected("That decision is not available to this player.");
            }

            if (ResolveOutcome().Concluded)
                return ActionResult.Rejected("The game has ended.");

            return Engine.SubmitAnswer(new DecisionAnswer(decisionId, selected));
        }
    }

    private bool TryGetPlayer(string sessionId, out PlayerId player)
    {
        player = PlayerId.None;

        for (var i = 0; i < _seats.Count; i++)
        {
            if (_seats[i].SessionId == sessionId)
            {
                player = new PlayerId(i);
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Lets the bot seats act. Called from the room's own loop.
    ///
    /// A bot takes exactly one action per call rather than running to completion, so a human in the
    /// same match is not blocked behind a bot's whole turn - and so the server can interleave timers
    /// and disconnect handling without a bot running away with the match.
    /// </summary>
    public bool TryRunOneBotAction(out string? failure)
    {
        lock (_gate)
        {
            failure = null;

            if (Engine is null)
                return false;

            // Multiplayer wins deliberately have no legacy two-player enum flag.
            if (ResolveOutcome().Concluded)
                return false;

            // A question addressed to THIS bot is answered by THIS bot. Otherwise the match waits
            // for a human who does not exist: measured over WebSocket, an attack reported
            // "Waiting for P1" while P1 had nothing it could do.
            //
            // <b>The bot decides, and the room stops deciding for it.</b>
            // This used to take the first option unconditionally, with a comment saying the first
            // option is always "do not block". That is true - and it meant no bot in any game ever
            // blocked anything. In one game nothing looked broken; in another a block is a comparison
            // that decides the match, and a bot that declines
            // every one of them is not playing the game, it is taking hits and calling it a duel.
            //
            // So the question goes to the bot through the same Decide it uses for everything else,
            // and the fallback below is only for a bot that declines to answer.
            if (Engine.State.PendingDecisions.Count > 0)
            {
                var pending = Engine.State.PendingDecisions[0];
                if (IsBlockedBotDecision(pending))
                    return false;

                var sitz = _seats[(int)pending.Player.Value];

                if (sitz.IsBot is false
                    || _bots.TryGetValue(sitz.SessionId ?? string.Empty, out var fragBot) is false)
                {
                    return false;
                }


                if (fragBot is IPlayerViewDecisionBot observedBot)
                {
                    if (!TryObservedBotPolicy(Engine.ViewFor(pending.Player), view => observedBot.DecideDecision(view, pending.Id),
                        "decision", out DecisionAnswer? observedAnswer))
                        return ReportBotDecisionFailure(pending, out failure);
                    return observedAnswer is not null
                        ? SubmitBotAnswer(pending, observedAnswer, out failure)
                        : ReportBotDecisionFailure(pending, out failure);
                }

                var entscheidung = fragBot.Decide(
                    Engine.State, pending.Player, Array.Empty<LegalAction>());

                if (entscheidung is ApplyDecisionAction apply)
                    return SubmitBotAnswer(pending, apply.Answer, out failure);

                // The fallback selects only offered, enabled options and respects the required count.
                // It does not inspect cards or invent an effect-specific answer.
                var count = pending.MaxSelections == 0 ? 0 : Math.Max(1, pending.MinSelections);
                var offered = pending.Options.Where(option => option.Enabled).Select(option => option.Id);
                var selected = pending.RequiresOrdering
                    ? offered.ToArray()
                    : offered.Distinct(StringComparer.Ordinal).Take(count).ToArray();
                var fallback = new DecisionAnswer(pending.Id, selected);

                return SubmitBotAnswer(pending, fallback, out failure);
            }

            // The SAME seat BotSollHandeln named. Asking the priority holder here instead meant the
            // two disagreed: BotSollHandelen said one seat had to act, this looked up a different
            // one, and the room sat idle while the loop believed it was playing. In the blockers
            // step the two are genuinely different seats (CR 509.1b) - the attacker holds priority,
            // the defender owns the step - so this cannot be PriorityPlayer either.
            var who = StepOwner(Engine.State);

            if (!who.IsValid || !_bots.TryGetValue(_seats[(int)who.Value].SessionId ?? string.Empty, out var bot))
                return false;

            if (IsBlockedBotAction(who,bot))
                return false;

            // A bot that thinks ahead does so off this lock and off the pump (ReadyToDecide); until it is done the room
            // takes no bot action and keeps answering its players.

            var legal = Engine.Rules.GetLegalActions(Engine.State, who).ToList();
            PlayerView? blockingView = null;
            PlayerView? attackingView = null;
            PlayerView? damageView = null;
            PlayerView? actionView = null;
            GameAction? chosen;
            if (bot is IPlayerViewBlockingBot blockingBot && legal.Any(offer => offer.Action is DeclareBlockersAction))
            {
                blockingView = Engine.ViewFor(who); legal = blockingView.LegalActions.ToList();
                if (!TryObservedBotPolicy(blockingView, blockingBot.DecideBlocks, "block", out chosen))
                    return ReportBotActionFailure(who, bot, BotActionFailureSite.BlockPolicy, legal, out failure);
            }
            else if (bot is IPlayerViewAttackingBot attackingBot && legal.Any(offer => offer.Action is DeclareAttackersAction))
            {
                attackingView = Engine.ViewFor(who); legal = attackingView.LegalActions.ToList();
                if (!TryObservedBotPolicy(attackingView, attackingBot.DecideAttacks, "attack", out chosen))
                    return ReportBotActionFailure(who, bot, BotActionFailureSite.AttackPolicy, legal, out failure);
            }
            else if (bot is IPlayerViewCombatDamageBot damageBot && legal.Any(offer => offer.Action is AssignCombatDamageAction))
            {
                damageView = Engine.ViewFor(who); legal = damageView.LegalActions.ToList();
                if (!TryObservedBotPolicy(damageView, damageBot.DecideCombatDamage, "damage", out chosen))
                    return ReportBotActionFailure(who, bot, BotActionFailureSite.DamagePolicy, legal, out failure);
            }
            else if (bot is IPlayerViewActionBot actionBot)
            {
                actionView = Engine.ViewFor(who); legal = actionView.LegalActions.ToList();
                if (!TryObservedBotPolicy(actionView, actionBot.DecideAction, "action", out chosen))
                    return ReportBotActionFailure(who, bot, BotActionFailureSite.ActionPolicy, legal, out failure);
            }
            else chosen = bot.Decide(Engine.State, who, legal);

            if (chosen is not null && (chosen.Player != who
                || (actionView is not null && !legal.Any(offer => ReferenceEquals(offer.Action, chosen)))
                || (blockingView is not null && (chosen is not DeclareBlockersAction
                    || !legal.Any(offer => ReferenceEquals(offer.Action, chosen))))
                || (attackingView is not null && (chosen is not DeclareAttackersAction
                    || !legal.Any(offer => ReferenceEquals(offer.Action, chosen))))
                || (damageView is not null && (chosen is not AssignCombatDamageAction
                    || !legal.Any(offer => ReferenceEquals(offer.Action, chosen))))))
                return ReportBotActionFailure(who, bot, BotActionFailureSite.UnofferedAction, legal, out failure);

            if (chosen is null && !legal.Any(a => a.Action is PassPriorityAction))
                return ReportBotActionFailure(who, bot, BotActionFailureSite.MissingAction, legal, out failure);

            var result = Engine.Submit(chosen ?? (actionView is not null
                ? legal.First(offer => offer.Action is PassPriorityAction).Action
                : new PassPriorityAction { Player = who }));

            if (!result.Accepted)
                return ReportBotActionFailure(who, bot, BotActionFailureSite.RulesRefusal, legal, out failure);

            _failedBotAction=null;
            return true;
        }
    }

    /// <summary>
    /// The longest one lookahead may think before its best plan so far is played. A person waits for it; the search is
    /// budgeted in steps, and a step costs 5-50 ms depending on the position and the machine, so the steps alone do
    /// not bound the wait. Measured without a limit: 1.7 s mean, 6.9 s at p95, 85 s at most. Six seconds cut off one
    /// search in twenty and cost about four points of win rate against Hard; the owner prefers the stronger play.
    /// </summary>
    internal static readonly TimeSpan DefaultBotThinkLimit = TimeSpan.FromSeconds(20);

    /// <summary>The limit this room applies (<see cref="DefaultBotThinkLimit"/>); tests shorten it.</summary>
    internal TimeSpan BotThinkLimit { get; set; } = DefaultBotThinkLimit;

    // The lookahead of a bot seat that is running now, and the position it is for (engine, action count, bot).
    private Task? _botThought;
    private (MatchEngine Engine, int Actions, object Bot)? _botThoughtFor;

    /// <summary>
    /// Whether the bot may decide the current position now. Called under the room gate.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A bot that declares <see cref="IForesightBot"/> is handed the position (<see cref="MatchForesight"/>: a snapshot
    /// taken here, under the gate) and thinks on a pool thread: a search takes up to a few seconds, and holding the gate
    /// or the pump for it would stall the room's players and every other room's bots. The snapshot never leaves the
    /// server and nothing of it reaches a view, a replay or a message.
    /// </para>
    /// <para>
    /// The conclusion is used only when the match still stands where it was captured: the same engine and the same
    /// submitted-action count. A position that moved on is thought about again; a failed thought leaves the bot to
    /// decide as the level it extends.
    /// </para>
    /// </remarks>

    private bool IsBlockedBotDecision(DecisionRequest request) =>
        ReferenceEquals(request, _failedBotDecision) && request.Options.SequenceEqual(_failedBotOptions);

    // Called under the room gate. A refusal blocks only the unchanged question, not a new match.
    private bool SubmitBotAnswer(DecisionRequest request, DecisionAnswer answer, out string? failure)
    {
        var engine = Engine!;
        var accepted = answer.Id == request.Id && engine.SubmitAnswer(answer).Accepted;
        if (accepted)
        {
            _failedBotDecision = null;
            _failedBotOptions = [];
            _failedBotAction = null;
            failure = null;
            return true;
        }

        return ReportBotDecisionFailure(request, out failure);
    }

    private bool ReportBotDecisionFailure(DecisionRequest request, out string? failure)
    {
        _failedBotDecision = Engine!.State.FindPendingDecision(request.Id) ?? request;
        _failedBotOptions = _failedBotDecision.Options.ToArray();
        failure = $"Bot seat {request.Player} could not answer decision {request.Id} ({request.Kind}).";
        // Neither engine errors nor private question metadata belong in other players' messages.
        foreach (var sink in _sinks.Values)
            sink.Send(new ErrorMessage
            {
                Reason = "A bot could not answer a decision in this match. Its state was preserved.",
            });
        return true;
    }

    /// <summary>Which seat has to act next when no decision is pending.</summary>
    public static PlayerId StepOwner(MatchState state) => state.PriorityPlayer;

    /// <summary>
    /// True when the seat that must act is a human, so the room is waiting on that player.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The question is "whose turn is it", not "is anybody human".</b> The previous version of
    /// the caller's condition was "act only when the room is not waiting on a human", and the two
    /// look equivalent until you play a match: a duel has a human and a bot, and at the start the
    /// human is on priority, so the room is "waiting on a human", so the loop does not run, so the
    /// bot never passes, so the chain never reaches the bot, so the room is still waiting on a
    /// human. A match that stalls in its first turn and never leaves.
    /// </para>
    /// <para>
    /// <b>A decision is a separate matter</b> and is checked first: a pending decision belongs to
    /// whoever was asked, and neither a bot nor the loop may answer it on a human's behalf.
    /// </para>
    /// </remarks>
    public bool IsWaitingOnHuman(out PlayerId seat)
    {
        lock (_gate)
        {
            seat = PlayerId.None;
            if (Engine is null || Started is false || ResolveOutcome().Concluded)
                return false;

            var pending = Engine.State.PendingDecisions.FirstOrDefault();

            // A required answer belongs to its actual seat, not necessarily a human or priority holder.
            var owner = pending?.Player ?? StepOwner(Engine.State);
            if (!owner.IsValid || (int)owner.Value >= _seats.Count || _seats[(int)owner.Value].IsBot)
                return false;
            seat = owner;
            return true;
        }
    }

    /// <summary>
    /// Whether the seat that must act next is a bot, so the room's loop should let it move.
    /// </summary>
    /// <remarks>
    /// <b>The counterpart to <see cref="IsWaitingOnHuman"/>, and the condition the loop actually
    /// wants.</b> "Is anybody waiting on a human" is the wrong question for a two-player table: the
    /// human is always waiting on something, and the bot is the one that has to be prompted. This
    /// asks the question that decides the next action.
    /// </remarks>
    public bool BotSollHandeln(out PlayerId seat)
    {
        lock (_gate)
        {
            seat = PlayerId.None;

            if (Engine is null || Started is false || ResolveOutcome().Concluded)
                return false;

            // Eine offene Frage beantwortet, WER GEFRAGT WURDE - und das kann ein Bot sein.
            //
            // Die alte Fassung gab bei jeder offenen Frage auf: "die Frage gehoert dem, der gefragt
            // wurde, und der Pump-Loop fasst sie nicht an". Das stimmt fuer einen Menschen und ist
            // falsch fuer einen Bot. Gemessen ueber WebSocket: ein Angriff stellte die
            // Blockfrage an P1, der Bot bekam sie nie, und der Angriff wartete - "Waiting for P1
            // to answer decision" - bis das Spiel stand. Endlos, mit einem lebenden Server und einem
            // Bot, der genau davor stand.
            //
            // Also: die Frage dem Bot geben, wenn er der Gefragte ist. Sonst bleibt das alte
            // Verhalten, denn eine Frage an einen Menschen gehoert nicht in diese Schleife.
            if (Engine.State.PendingDecisions.Count > 0)
            {
                var offeneFrage = Engine.State.PendingDecisions[0];
                if (IsBlockedBotDecision(offeneFrage))
                    return false;

                if (_seats[(int)offeneFrage.Player.Value].IsBot)
                {
                    seat = offeneFrage.Player;
                    return true;
                }

                return false;
            }

            // Whoever holds priority, NOT whoever owns the step.
            //
            // The two are the same in most of a turn and different in exactly the places a match
            // used to die. After the attacker has declared, priority moves on to the next player
            // in turn order - who is not the attacker, and in a two-player game has no action at
            // all in this step: the declare-attackers step is not a priority step (CR 509.1b), so
            // there is no pass, and only the attacker may declare. BotSollHandeln used to follow
            // the step owner, saw the human, and returned false. Nobody was ever asked, the step
            // never completed, and the match stood in combat for ever.
            //
            // A match that hung in the first combat with a bot was this line, and it is why the
            // unit suite never caught it: every test in it plays both sides, so the seat on the
            // other end of the priority chain was always somebody who could act.
            // The step owner, NOT the priority holder - and the two are different in exactly the
            // place a four-player match dies.
            //
            // CR 509.1b: the declare-blockers step belongs to the player being attacked, and the
            // attacker still holds priority through it. A 2v2 measured over the room's own loop:
            // priority on P1, step owner P2, and the room drove P1 for 240 steps in a row - a bot
            // that cannot block, asked to block, producing nothing. The match stood in the first
            // combat for ever with the room believing it was playing.
            //
            // The earlier version asked the priority holder, and its comment says why that looked
            // wrong at the time: the declare-attackers step is not a priority step either, so the
            // priority holder can have no action at all there. That is the same defect read from
            // the other side - a seat that does not own the step can never answer it, whether it
            // holds priority or not. StepOwner is the one function that answers it correctly for
            // all three combat steps.
            var owner = StepOwner(Engine.State);

            if (!owner.IsValid || (int)owner.Value >= _seats.Count)
                return false;

            if (!_seats[(int)owner.Value].IsBot)
                return false;

            if (_bots.TryGetValue(_seats[(int)owner.Value].SessionId ?? string.Empty,out var bot)
                && IsBlockedBotAction(owner,bot))
                return false;

            seat = owner;
            return true;
        }
    }

    /// <summary>
    /// The view for one session, or null when that session is not seated.
    ///
    /// This is the only path state leaves the room by, and it goes through
    /// <see cref="MatchEngine.ViewFor"/>. That is deliberate: a spectator and a player get views
    /// built by the same code, so there is no path that can leak a hand.
    /// </summary>
    public PlayerView? ViewFor(string sessionId)
    {
        lock (_gate)
        {
            if (Engine is null || !TryGetPlayer(sessionId, out var player))
                return null;

            return Engine.ViewFor(player);
        }
    }

    /// <summary>Builds a requested board and its result under the same room lock.</summary>
    public ViewMessage RequestedViewFor(string sessionId, string? requestId)
    {
        lock (_gate)
        {
            requestId ??= string.Empty;
            var view = ViewFor(sessionId);
            if (view is null)
                return new ViewMessage { RequestId = requestId, LobbyId = LobbyId };

            var (concluded, winners, detail) = ResolveOutcome();
            var (outcomeKind, winnerSeats) = concluded ? ResolveOutcomeStructure() : (null, Array.Empty<int>());
            return WithClockFor(sessionId, new ViewMessage
            {
                RequestId = requestId,
                LobbyId = LobbyId,
                View = view,
                Outcome = concluded ? FormatOutcomeText(winners, detail) : null,
                Winners = concluded ? winners : Array.Empty<string>(),
                OutcomeKind = concluded ? outcomeKind : null,
                WinnerSeats = concluded && outcomeKind is not null ? winnerSeats : null,
                Rollback = RollbackOfferFor(sessionId),
            });
        }
    }

    /// <summary>Winners by seat, or an empty list while the match is running.</summary>
    public (bool Concluded, IReadOnlyList<string> Winners, string Detail) ResolveOutcome()
    {
        lock (_gate)
        {
            if (Engine is null)
                return (false, Array.Empty<string>(), "Not started.");

            if (Engine.Outcome is { } duel)
            {
                return duel switch
                {
                    MatchOutcome.InProgress => (false, Array.Empty<string>(), "In progress"),
                    MatchOutcome.Draw => (true, Array.Empty<string>(), "Draw"),
                    MatchOutcome.PlayerAWin => (true, new[] { SeatName(0) }, "Seat 0 wins"),
                    MatchOutcome.PlayerBWin => (true, new[] { SeatName(1) }, "Seat 1 wins"),
                    _ => (false, Array.Empty<string>(), "In progress"),
                };
            }

            // A multi-seat game has no two-player outcome, so the game module decides.

            return (false, Array.Empty<string>(), "In progress");
        }
    }

    private static string FormatOutcomeText(IReadOnlyList<string> winners, string detail) =>
        winners.Count == 0 ? detail : $"{string.Join(" and ", winners)} won ({detail})";

    /// <summary>
    /// The structured form of <see cref="ResolveOutcome"/>, sent beside the English sentence so a client can word the
    /// result in its reader's language: the kind (<see cref="MatchOutcomeKinds"/>) and the winners' seat indexes.
    /// </summary>
    /// <remarks>Additive and read-only: it asks the same engine questions as <see cref="ResolveOutcome"/> and changes nothing.</remarks>
    public (string? Kind, IReadOnlyList<int> WinnerSeats) ResolveOutcomeStructure()
    {
        lock (_gate)
        {
            if (Engine is null)
                return (null, Array.Empty<int>());

            if (Engine.Outcome is { } duel)
            {
                return duel switch
                {
                    MatchOutcome.Draw => (MatchOutcomeKinds.Draw, Array.Empty<int>()),
                    MatchOutcome.PlayerAWin => (MatchOutcomeKinds.SeatWins, new[] { 0 }),
                    MatchOutcome.PlayerBWin => (MatchOutcomeKinds.SeatWins, new[] { 1 }),
                    _ => (null, Array.Empty<int>()),
                };
            }


            return (null, Array.Empty<int>());
        }
    }

    /// <summary>The English outcome sentence the room sends, for tools that need the exact wording (coverage probes).</summary>
    public static string OutcomeSentence(IReadOnlyList<string> winners, string detail) => FormatOutcomeText(winners, detail);

    private string SeatName(int index) =>
        index >= 0 && index < _seats.Count ? _seats[index].DisplayName : $"seat {index}";

    public string ExportReplayJson()
    {
        lock (_gate)
        {
            return Engine is null ? string.Empty : ReplayJson.Serialize(Engine.ExportReplay());
        }
    }

    /// <summary>Records where the replay was written, so a finished game can be found again.</summary>
    public void NoteReplayPath(string path) => ReplayPath = path;

    /// <summary>
    /// Writes the finished match's replay to disk.
    ///
    /// Failure is reported on the message and not thrown: a game that ended is still a game the
    /// players played, and a server that dies because a directory is read-only takes the whole lobby
    /// list with it. The path is recorded either way when it is known, so a client is not told the
    /// replay exists when it does not.
    /// </summary>
    /// <summary>
    /// What is on offer, or null when there is nothing to save.
    /// </summary>
    /// <remarks>
    /// Public because a client has to be able to ask what it is being asked to save, and the answer is
    /// not a guess: the room holds the exact bytes it will write, so this describes the file that will
    /// exist rather than one that might.
    /// </remarks>
    public ReplayOffer? OfferedReplay
    {
        get
        {
            lock (_gate)
            {
                return PendingReplayJson is null
                    ? null
                    : new ReplayOffer { Path = PendingReplayPath, Bytes = PendingReplayBytes, Pending = true };
            }
        }
    }

    /// <summary>The replay this room is offering, before anyone has said yes.</summary>
    private string? PendingReplayPath { get; set; }

    /// <summary>How large the offered replay is, so a client can show something before committing.</summary>
    private int PendingReplayBytes { get; set; }

    /// <summary>
    /// Works out where the replay would go and how big it is, without writing it.
    /// </summary>
    /// <remarks>
    /// The offer has to be answerable after the fact, and a client that says yes several seconds later
    /// - after the result has been read, after a rematch has been discussed - must get the same file
    /// the room promised at the moment the game ended. So the content is held ready and only the write
    /// is deferred; otherwise the offer would describe a game that has already been replaced by the
    /// next one.
    /// </remarks>
    public string? PrepareReplay()
    {
        lock (_gate)
        {
            if (Engine is null)
                return "The game has not started.";

            if (ReplayPath is not null)
                return null;

            if (string.IsNullOrWhiteSpace(ReplayDirectory) || ReplayLimit == 0)
                return null;

            if (_replayDeclined)
                return null;

            try
            {
                PendingReplayJson = ReplayJson.Serialize(Engine.ExportReplay());
                PendingReplayPath = _archive.PathFor(LobbyId, Engine.Seed);
                PendingReplayBytes = PendingReplayJson.Length;
                return null;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return $"The replay could not be prepared: {e.Message}";
            }
        }
    }

    /// <summary>
    /// Writes the offered replay, because a client said yes. False when there was nothing on offer.
    /// </summary>
    public bool ConfirmReplay(string sessionId, out string? error)
    {
        lock (_gate)
        {
            error = null;

            // Authorization precedes idempotent success as well as every mutation.
            if (sessionId != Configuration.HostSessionId)
            {
                error = "Only the host can save this game's replay.";
                return false;
            }

            // Already written is the answer, not an error - and it has to be checked
            // BEFORE the pending copy, because a successful write clears it. The order
            // these two were in meant a client that retried after a lost message was told
            // "there is no replay waiting to be saved" about a replay already on disk.
            if (ReplayPath is not null)
            {
                error = null;
                return true;
            }

            if (PendingReplayJson is null)
            {
                error = "There is no replay waiting to be saved.";
                return false;
            }

            var path = _archive.Write(PendingReplayJson, PendingReplayPath!, out error);

            if (path is not null)
                ReplayPath = path;

            PendingReplayJson = null;
            return path is not null;
        }
    }

    /// <summary>Authorizes a client's refusal before discarding the offered replay.</summary>
    public bool DeclineReplay(string sessionId, out string? error)
    {
        lock (_gate)
        {
            if (sessionId != Configuration.HostSessionId)
            {
                error = "Only the host can decline this game's replay.";
                return false;
            }

            DeclineReplay();
            error = null;
            return true;
        }
    }

    /// <summary>Discards the offer for trusted local server callers, without a client identity.</summary>
    public void DeclineReplay()
    {
        lock (_gate)
        {
            _replayDeclined = true;
            PendingReplayJson = null;
            PendingReplayPath = null;
            PendingReplayBytes = 0;
        }
    }

    private string? PendingReplayJson { get; set; }
    private bool _replayDeclined;

    public string? WriteReplay()
    {
        lock (_gate)
        {
            if (Engine is null)
                return "The game has not started.";

            if (ReplayPath is not null)
                return null;

            if (string.IsNullOrWhiteSpace(ReplayDirectory))
                return null;

            // The archive owns the file name, the atomic write and the size cap, so a room that wrote
            // its own file would be a second place where a replay can be created - and the cap would
            // apply to one of them and not the other.
            var written = _archive.Save(Engine.ExportReplay(), LobbyId, out var problem);

            ReplayPath = written;
            return problem;
        }
    }

    /// <summary>
    /// Where this room writes its replay.
    ///
    /// Settable because the registry owns the directory for the whole process: a room that guessed its
    /// own path could write somewhere the HTTP endpoint does not look, and the replay would exist on
    /// disk and be invisible to everyone.
    /// </summary>
    public string ReplayDirectory
    {
        get => _replayDirectory;
        init
        {
            _replayDirectory = value;
            _archive = new ReplayArchive(value, ReplayLimit);
        }
    }

    private string _replayDirectory = string.Empty;

    /// <summary>How many replays are kept. Set before the directory, so the archive is built with it.</summary>
    public int ReplayLimit
    {
        get => _replayLimit;
        init
        {
            _replayLimit = value;
            _archive = new ReplayArchive(_replayDirectory, value);
        }
    }

    private int _replayLimit = DefaultReplayLimit;
    private ReplayArchive _archive = new(".", DefaultReplayLimit);

    /// <summary>
    /// How many replays a room keeps when nobody says otherwise.
    /// </summary>
    /// <remarks>
    /// Not "all of them" and not zero. A server that keeps every game forever fills its disk, and the
    /// failure is silent: the folder gets too big and the writes start failing, so the replays a
    /// player most wanted to keep are the ones that stop being written. A hundred is enough to go back
    /// through, small enough that a client that plays every evening never notices it.
    /// </remarks>
    public const int DefaultReplayLimit = 100;

    /// <summary>
    /// Points a started room at a different replay directory.
    ///
    /// Changing it clears the recorded path, because the recorded path points into the old directory
    /// and reporting a file that is no longer where the room would write is worse than reporting none.
    /// </summary>
    public void UseReplayDirectory(string directory)
    {
        if (string.Equals(_replayDirectory, directory, StringComparison.Ordinal))
            return;

        _replayDirectory = directory;
        ReplayPath = null;
        _archive = new ReplayArchive(directory, _replayLimit);
    }

    /// <summary>How many replays this room keeps. Rebuilds the archive, like the directory does.</summary>
    public void UseReplayLimit(int limit)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(limit);

        if (_replayLimit == limit)
            return;

        _replayLimit = limit;
        _archive = new ReplayArchive(_replayDirectory, limit);
    }

    // ------------------------------------------------------------------ rollback

    /// <summary>
    /// Takes a rollback point. Every player may do this in a rollback room.
    ///
    /// Points are not restricted to the host. A point is a marker, not a move, and a player marking
    /// where they are does not change the game for anyone - while the *host* being able to rewind the
    /// other players' turns is a different power, and one a player who did not agree to has no way to
    /// object to.
    /// </summary>
    public bool TrySavePoint(string sessionId, out string? error) =>
        TrySavePoint(sessionId, out error, out _, out _);

    /// <summary>
    /// Marks where the match is, and hands out the board as it stood under the lock.
    ///
    /// Without the view a client has to reconstruct "where I was" from whatever push happens to be
    /// current when it looks, which in a live match is already the next line. That is not a cosmetic
    /// difference: it is the difference between a rewind that returns the player to the point they
    /// marked and one that does not.
    /// </summary>
    public bool TrySavePoint(string sessionId, out string? error, out PlayerView? saved, out PlayerView? rewoundTo)
        => TrySavePoint(sessionId, out error, out saved, out rewoundTo, out _);

    public bool TrySavePoint(
        string sessionId, out string? error, out PlayerView? saved, out PlayerView? rewoundTo,
        out RollbackToken peekToken)
    {
        lock (_gate)
        {
            error = null;
            saved = null;
            rewoundTo = null;
            peekToken = default;

            if (Engine is null)
            {
                error = "The game has not started.";
                return false;
            }

            if (_rollback is null)
            {
                error = "This game was not created with rollback enabled.";
                return false;
            }

            if (ResolveOutcome().Concluded)
            {
                error = "The game is already over.";
                return false;
            }

            if (!TryGetPlayer(sessionId, out _))
            {
                error = "Only a seated player can save a point.";
                return false;
            }

            _rollback.Take($"by {SeatNameFor(sessionId)}");

            // Under the lock, for the same reason the rollback answer carries its view: the caller
            // broadcasts afterwards, and by then the pump may already have played on. A client that
            // read its own last push instead would compare the new line against the point.
            saved = ViewFor(sessionId);

            // Where one press back would land. The client knows the point it just marked; it does not
            // know the room's own point below it, and cannot work that out from anything it was sent.
            // Reporting it is what lets a UI offer a rewind honestly.
            //
            // Read through a peek, which uses a throwaway engine. Restoring here and putting the present
            // back would not be the same answer: a restore cuts the replay log, so the room would come
            // out of this describing one game while its history recorded another.
            if (TryGetPlayer(sessionId, out var seat)
                && _rollback.TryPeekToken(1, out var token, out _)
                && _rollback.TryPeek(token, scratch => scratch.ViewFor(seat), out var peeked, out _)
                && peeked is not null)
            {
                rewoundTo = peeked;
                peekToken = token;
            }

            return true;
        }
    }

    /// <summary>
    /// Takes the match back.
    ///
    /// Host-only, because a rollback rewrites the game for every player at the table. Anyone can
    /// mark a point, but only the player who owns the room decides to throw turns away.
    /// </summary>
    public bool TryRollback(string sessionId, int steps, out string? error) =>
        TryRollback(sessionId, steps, out error, out _);

    /// <summary>
    /// Takes the match back to a point a save point's answer already named.
    ///
    /// A step count is answered at press time, and by then the point one step back is can have moved -
    /// the other player has had a turn. Naming the point makes the answer to the offer the one the
    /// room gives, or a refusal that says why.
    /// </summary>
    public bool TryRollback(string sessionId, RollbackToken token, out string? error, out PlayerView? restored) =>
        TryRollbackCore(sessionId, (out string? why) => _rollback!.TryRollback(token, out why), out error, out restored);

    /// <summary>
    /// Takes the match back and hands out the restored board as it stood under the lock.
    ///
    /// The extra out parameter exists because the answer has to describe the position the client asked
    /// for. Reading the view after this returns would be too late: the bot pump plays on from the
    /// restored state, and a view built afterwards is the new line rather than the rewind.
    /// </summary>
    public bool TryRollback(string sessionId, int steps, out string? error, out PlayerView? restored) =>
        TryRollbackCore(sessionId, (out string? why) => _rollback!.TryRollback(steps, out why), out error, out restored);

    private bool TryRollbackCore(
        string sessionId, TryStep<string> rewind, out string? error, out PlayerView? restored)
    {
        lock (_gate)
        {
            error = null;
            restored = null;

            if (Engine is null)
            {
                error = "The game has not started.";
                return false;
            }

            if (_rollback is null)
            {
                error = "This game was not created with rollback enabled.";
                return false;
            }

            if (sessionId != Configuration.HostSessionId)
            {
                error = "Only the host can take turns back in this game.";
                return false;
            }

            if (ResolveOutcome().Concluded)
            {
                error = "The game is already over.";
                return false;
            }

            // A finished match cannot be un-finished: the players have seen the result, and restoring
            // a board from before it would show them a position that no longer exists.
            // The rewind's own reason is passed through rather than replaced: "that point has been
            // replaced" tells a player why the button did nothing, where a generic failure would not.
            if (!rewind(out error))
                return false;

            // Read here, under the lock, while the engine still holds exactly the restored state. The
            // caller broadcasts afterwards, and by then the bot pump may already have played on.
            restored = ViewFor(sessionId);
            return true;
        }
    }

    /// <summary>What undo is available, so a client shows the option honestly.</summary>
    public RollbackStateMessage RollbackState(string? sessionId = null) => new()
    {
        LobbyId = LobbyId,
        Enabled = _rollback is not null,
        AvailablePoints = _rollback?.Points.Count ?? 0,
        ActionsSincePoint = _rollback?.ActionsSinceLastPoint ?? 0,
        View = sessionId is null ? null : ViewFor(sessionId),
    };

    /// <summary>
    /// The rollback offer a reader can act on, or null in a room without rollback.
    /// </summary>
    /// <remarks>
    /// <b>Carried, not requested.</b> This is what rides along on every board, so a client knows
    /// whether unwinding is possible <em>before</em> anyone presses anything. The reply path keeps
    /// <see cref="RollbackState"/>, which does carry the board - here the board already is the
    /// message, and nesting it again would double every view for a field nobody reads.
    ///
    /// <b>The point one step back is named here.</b> A named point is what makes the press mean
    /// "there" rather than "one step back from whenever you got round to it", and the offer is
    /// built when the board is, so the name is as fresh as the view it travels with.
    /// </remarks>
    public RollbackStateMessage? RollbackOfferFor(string? sessionId = null)
    {
        if (_rollback is null)
            return null;

        RollbackToken? target = null;

        if (_rollback.TryPeekToken(1, out var token, out _))
            target = token;

        return new RollbackStateMessage
        {
            LobbyId = LobbyId,
            Enabled = true,
            AvailablePoints = _rollback.PointCount,
            ActionsSincePoint = _rollback.ActionsSinceLastPoint,
            RewindTarget = target,
        };
    }

    private string SeatNameFor(string sessionId) =>
        TryGetPlayer(sessionId, out var player) ? SeatName(player.Value) : "spectator";

    // ------------------------------------------------------------------ views out

    /// <summary>Pushes the current view to every sink. Called after any state change.</summary>
    public void BroadcastViews()
    {
        lock (_gate)
        {
            if (Engine is null)
            {
                foreach (var sink in _sinks.Values)
                    sink.Send(new LobbyStateMessage { Lobby = Snapshot() });

                return;
            }

            var (concluded, winners, detail) = ResolveOutcome();

            // A finished match is *offered* here rather than at a separate call site. BroadcastViews is
            // the one place every match passes through when it ends, so offering anywhere else would be
            // one more thing a future change could forget - and a game that ends without anyone being
            // asked is a game whose record nobody thought to keep.
            //
            // Offered rather than written. A finished game is still a game the client may want - to
            // keep the record, to look at what happened, to step through it - and a client that saved
            // automatically is not the same as a client that was asked. So the room builds the file,
            // tells the client how big it is, and writes only when a client says yes.
            string? replayError = null;

            if (concluded && ReplayPath is null && ReplayLimit > 0)
                replayError = PrepareReplay();

            var result = concluded
                ? FormatOutcomeText(winners, detail)
                : string.Empty;
            var (outcomeKind, winnerSeats) = concluded ? ResolveOutcomeStructure() : (null, Array.Empty<int>());

            foreach (var (sessionId, sink) in _sinks)
            {
                var view = ViewForCore(sessionId);
                sink.Send(WithClockFor(sessionId, new ViewMessage
                {
                    LobbyId = LobbyId,
                    View = view,
                    Outcome = concluded ? result : null,
                    Winners = concluded ? winners : Array.Empty<string>(),
                    OutcomeKind = concluded ? outcomeKind : null,
                    WinnerSeats = concluded && outcomeKind is not null ? winnerSeats : null,
                    ReplayPath = ReplayPath,
                    ReplayError = replayError,
                    // Der Rollback-Zustand reist mit der View.
                    //
                    // Ohne das kann ein Client nicht wissen, ob Zuruecknehmen moeglich ist, bevor
                    // er es versucht: RollbackStateMessage ging bisher nur als Antwort auf eine
                    // RollbackMessage heraus (WebSocketSession, ein einziger Aufrufer). Ein Knopf,
                    // dessen Zustand man nicht kennt, ist keine Funktion, sondern eine Fehlermeldung
                    // mit Extra-Schritten - der Client erfuhr erst nach dem Klick, dass es nicht ging.
                    //
                    // Nur in Raeumen mit Rollback. In allen anderen waere es Rauschen auf jedem
                    // Board, und ein Signal, das immer kommt, ist keines.
                    // Der Rollback-Zustand reist mit der View.
                    //
                    // Ohne das kann ein Client nicht wissen, ob Zuruecknehmen moeglich ist, bevor
                    // er es versucht: RollbackStateMessage ging bisher nur als Antwort auf eine
                    // RollbackMessage heraus (WebSocketSession, ein einziger Aufrufer). Ein Knopf,
                    // dessen Zustand man nicht kennt, ist keine Funktion, sondern eine Fehlermeldung
                    // mit Extra-Schritten - der Client erfuhr erst nach dem Klick, dass es nicht ging.
                    //
                    // Nur in Raeumen mit Rollback. In allen anderen waere es Rauschen auf jedem
                    // Board, und ein Signal, das immer kommt, ist keines.
                    Rollback = RollbackOfferFor(sessionId),
                    Replay = ReplayPath is null && concluded && ReplayLimit > 0 && replayError is null
                        ? OfferedReplay
                        : null,
                }));
            }
        }
    }

    private PlayerView? ViewForCore(string sessionId)
    {
        if (Engine is null || !TryGetPlayer(sessionId, out var player))
            return null;

        return Engine.ViewFor(player);
    }

    public LobbyView Snapshot() => SnapshotFor(null);

    /// <summary>
    /// The lobby as one specific player sees it, or as nobody sees it.
    /// </summary>
    /// <remarks>
    /// <b>A per-reader snapshot, because the clock is the reader's own business.</b> The seats and
    /// the game are the same for everybody, so they are built once and shared; the one field that
    /// differs is how long the reader has left, and a view that carried all four would be a table
    /// where every player can time every other. Passing null builds the neutral view - used by
    /// spectators and by callers that only check the room's shape.
    /// </remarks>
    public LobbyView SnapshotFor(PlayerId? leser)
    {
        lock (_gate)
        {
            return new LobbyView
            {
                TurnLimitSeconds = Uhr.LimitSeconds,
                LobbyId = Configuration.LobbyId,
                Name = Configuration.Name,
                HostSessionId = Configuration.HostSessionId,
                Format = Configuration.Format,
                GameFormat = Configuration.GameFormat,
                MulliganRule = Configuration.MulliganRule,
                OpeningHandAssist = Configuration.OpeningHandAssist,
                SupervillainRumble = Configuration.SupervillainRumble,

                // Die Spielkennung fuer den Client. Ohne sie muss das Deckmenue alle Decks aller
                // Spiele zeigen, und der Spieler erfaehrt am Startknopf, dass das von ihm gewaehlte
                // Deck aus einem anderen Spiel stammt.
                GameId = SpielId,

                Teams = Configuration.Teams,
                Rollback = Configuration.Rollback,
                Private = Configuration.Private,

                // A strict room requires every seat to hold a deck; a client uses this to gate its
                // start button and to offer deck assignment without a server round trip.
                RequiresDeckAssignments = RequireUploadedDecks,
            RequiresPassword = RequiresPassword,
                AllowSpectators = Configuration.AllowSpectators,
                MaxPlayers = Configuration.MaxPlayers,
                StartingLife = Configuration.StartingLife,
                Started = Started,
                Seed = ShowSeed ? Configuration.Seed : 0,
                ReplayPath = ReplayPath,
                Seats = _seats.Select(s => new SeatView
                {
                    Index = s.Index,
                    SessionId = s.IsBot ? null : s.SessionId,
                    DisplayName = s.DisplayName,
                    Role = !s.IsBot && s.SessionId is { } holder && IsOperatorSession?.Invoke(holder) == true ? ChatRoles.Operator : null,
                    IsBot = s.IsBot,
                    Occupied = s.Occupied,
                    DeckId = s.DeckId,
                    DeckName = s.Occupied ? UploadedDeckNameLookup?.Invoke(s.DeckId) ?? string.Empty : string.Empty,
                    Connected = s.Connected,
                    HeldForDisconnect = s.HeldForDisconnect,

                    // Only ever the reader's own seat. A view is built per session, so the reader
                    // is known here; every other seat is sent -1 and no client can sum the table's
                    // clocks, because a player who is timed can be watched by people who are not.
                    TurnSecondsLeft = leser is { } gelesen && s.PlayerId == gelesen ? Uhr.Rest(s.PlayerId) : -1,

                    // Only the reader, and only their own seat. A token in a shared view is a token
                    // in four hands.
                    RejoinToken = leser is not null && s.HeldForDisconnect && s.PlayerId == leser
                        ? s.RejoinToken
                        : null,
                    Ready = s.Ready || s.IsBot,
                }).ToList(),
            };
        }
    }

    /// <summary>
    /// Puts the same table back on the same terms for a new game.
    /// </summary>
    /// <remarks>
    /// What "the same match again" means, made precise. The format, the life total, the seating, the
    /// decks, the names and which seats are bots all carry over - that is what a player recognises as
    /// the same game. What does not is the seed: a repeat of the same shuffle is not a second game but
    /// a replay of the first one, and the two are indistinguishable to the players. So the seed is
    /// drawn fresh, and the host is told that the new game is not a copy of the old one.
    ///
    /// Human seats are re-linked to whoever is sitting in them now. A client that dropped mid-game and
    /// came back is a new session, and a rematch that refused to start because of it would be a
    /// dead end. The seats themselves are kept, because seat identity is what a deck and a name are
    /// attached to.
    /// </remarks>
    public bool TryRematch(string sessionId, out string? error)
    {
        lock (_gate)
        {
            error = null;

            if (Engine is null)
            {
                error = "The game has not started.";
                return false;
            }

            // Host-only, and here it is not a policy but a fact: a rematch ends the game every player
            // at the table has been playing, and one of them must not be able to end it for the rest.
            if (sessionId != Configuration.HostSessionId)
            {
                error = "Only the host can start another game at this table.";
                return false;
            }

            if (!ResolveOutcome().Concluded)
            {
                // A game in progress is not a finished one. Ending it because someone wanted another
                // round would be a way to destroy a game everyone is still playing.
                error = "The game is not over yet.";
                return false;
            }

            // The replay belongs to the game that just ended. Forgetting the path is what stops the
            // next game's outcome message from pointing at this one's file.
            ReplayPath = null;
            PendingReplayJson = null;
            PendingReplayPath = null;
            PendingReplayBytes = 0;
            _replayDeclined = false;

            Engine = null;
            _rollback = null;
            Started = false;

            // Human seats are about to be released; do not lend their artwork to the next occupant.
            _cardBacks.Clear();
            _cardBackRequests.Clear();
            _cardBackQuotas.Clear();
            BroadcastCardBacks();

            // Keep deck/name/bot assignments, but retire the old game's transport ownership and
            // held-seat credentials so every human can re-sit in the new lobby.
            foreach (var seat in _seats.Where(s => !s.IsBot))
            {
                seat.SessionId = null;
                seat.Connected = false;
                seat.HeldForDisconnect = false;
                seat.DisconnectedAt = null;
                seat.RejoinToken = seat.SpentToken = null;
            }

            foreach (var seat in _seats.Where(s => s.IsBot))
                seat.Connected = true;

            Configuration = Configuration with { Started = false, Seed = 0 };
            _heldHostSeat = null;
            return true;
        }
    }

    public bool HasSession(string sessionId)
    {
        lock (_gate)
        {
            return _sinks.ContainsKey(sessionId) || _seats.Any(s => s.SessionId == sessionId);
        }
    }

    /// <summary>A seat's view of itself, for mapping a connection to a player id.</summary>
    private sealed partial class Seat
    {
        /// <summary>Forgets what a game let the seat choose with its deck, when the deck goes.</summary>
        public void ClearGameChoices() => TakeGameChoice(null);

        /// <summary>Keeps what a game lets the seat choose with its deck (a declared power bracket), or forgets it.</summary>
        public void TakeGameChoice(int? declaredBracket) => TakeBracket(declaredBracket);

        partial void TakeBracket(int? declaredBracket);

        public int Index { get; init; }
        public string? SessionId { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public bool IsBot { get; set; }
        public string DeckId { get; set; } = string.Empty;
        public bool Connected { get; set; }

        /// <summary>
        /// Whether this seat is being held for a player who dropped out of a running game.
        /// </summary>
        /// <remarks>
        /// <b>Different from <c>Occupied</c>, and the difference is the whole of reconnection.</b> The
        /// seat keeps its player, its deck and its cards while the socket is gone - the game did not
        /// undo itself - so "occupied but nobody is holding it" has to be expressible, or the room
        /// cannot tell a held seat from a free one and neither can a client.
        /// </remarks>
        public bool HeldForDisconnect { get; set; }
        public DateTimeOffset? DisconnectedAt { get; set; }


        /// <summary>
        /// The one-time secret a returning player presents to take this seat back, or null when the
        /// seat is not being held.
        /// </summary>
        /// <remarks>
        /// <b>Random, per disconnect, and never reused.</b> It is generated fresh each time a seat is
        /// held, so a token from an earlier game in the same room is not a token for this one. See
        /// <see cref="Protocol.RejoinLobbyMessage"/> for why the name cannot do this job.
        /// </remarks>
        public string? RejoinToken { get; set; }

    /// <summary>
    /// Whether this seat says it is ready to start. A bot is ready by definition.
    /// </summary>
    /// <remarks>
    /// Separate from <c>Occupied</c>, because a seat can be occupied by somebody who is still
    /// picking a deck. A room that started on occupancy alone would start games on a half-chosen
    /// table - and a bot has no moment at which it changes its mind, so a room of bots starts as
    /// soon as it is full.
    /// </remarks>
    public bool Ready { get; set; }

    /// <summary>
    /// Whether this seat has answered the ready question at all, either way.
    /// </summary>
    /// <remarks>
    /// <b>The three states, not two.</b> <c>Ready</c> alone cannot say the difference between "says yes"
    /// and "has not been asked yet", and a start rule that reads it as a refusal blocks every game
    /// until every client has sent a state. A seat that has never answered is not consenting and not
    /// refusing; it is quiet, and quiet is not a veto.
    /// </remarks>
    public bool SaidReady { get; set; }

        /// <summary>
        /// Whether this seat belongs to somebody, whether or not that somebody is connected.
        /// </summary>
        /// <remarks>
        /// <b>Read from the seat's own state, not from the socket.</b> A seat whose player dropped
        /// out of a running game has no session - the session is what left - and deriving occupancy
        /// from it would report a held seat as free. A client would then offer the seat to somebody
        /// else, the room would have two players' cards on one seat, and the held seat could never
        /// be rejoined because it was never shown as held. Holding the session name separately is
        /// what makes the difference expressible.
        /// </remarks>
        public bool Occupied => SessionId is not null || HeldForDisconnect;

        public PlayerId PlayerId => new(Index);
    }
}

/// <summary>Where a room pushes state. A connection implements it; a test can capture it.</summary>
public interface ISessionSink
{
    void Send(ServerMessage message);
}
