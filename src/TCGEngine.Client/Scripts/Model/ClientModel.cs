// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;



using TCGEngine.Server;







namespace TCGEngine.Client.Model;







/// <summary>



/// What the client currently knows, in one place.



/// </summary>



/// <remarks>



/// <para>



/// <b>Why the client keeps its own state instead of re-reading from the engine.</b> The rules engine



/// is not here. A client holds no <c>MatchState</c>, cannot compute a legal action, and cannot



/// decide anything - everything arrives as a <c>PlayerView</c> that the server built for this



/// player. That is the whole point of the split, and a client that could recompute a game state



/// would be a second source of truth wearing a UI.



/// </para>



/// <para>



/// <b>One writer, the main thread.</b> Every field is written by <see cref="Apply"/> and read by the



/// UI, both on the main thread. The socket thread only enqueues.



/// </para>



/// </remarks>



public sealed partial class ClientModel



{











    /// <summary>



    /// The account the server confirmed, or null while the seat is a guest.



    /// </summary>



    /// <remarks>



    /// <b>Null is a state the UI draws, not a missing value.</b> The status line reads it to say



    /// GAST or KONTO BESTAETIGT, so it must be null before the welcome arrives and null again after



    /// a sign-out - and an empty string would read as a confirmed account with no name.



    /// </remarks>



    public string? AuthenticatedAccount { get; private set; }







    /// <summary>



    /// Who is at the table and who is not, as of the last view.



    /// </summary>



    /// <remarks>



    /// <b>Kept beside the view and not inside it.</b> A seat drops while the board stands still, and



    /// the reconnect prompt has to appear for a client whose board has not changed at all. Folding



    /// presence into the match state would make "the same board" and "the same situation" mean the



    /// same thing, and they are not the same thing.



    /// </remarks>



    public MatchPresenceView? Presence { get; private set; }







    /// <summary>Called by the session when the server confirms or drops an account.</summary>



    public void SetAccount(string? konto) => AuthenticatedAccount = konto;







    /// <summary>Called by the session on every view; null clears it when a room has no presence.</summary>



    public void SetPresence(MatchPresenceView? anwesenheit) => Presence = anwesenheit;



    public ConnectionInfo Connection { get; private set; } = new();







    public string SessionId { get; private set; } = string.Empty;



    public string DisplayName { get; private set; } = string.Empty;

    /// <summary>The server's self-description from the welcome, e.g. <c>0.1.0+bridge (…)</c>.</summary>
    public string ServerVersion { get; private set; } = string.Empty;



    public IReadOnlyList<string> AvailableDecks { get; private set; } = Array.Empty<string>();







    /// <summary>What each offered deck may legally be played as.</summary>



    /// <remarks>



    /// Filled in from <c>GET /decks/details</c>. The websocket welcome carries the plain deck list



    /// because that is what an old client needs; the legality is fetched once at connect, because a



    /// client that cannot show it is exactly the client that builds a Limited deck out of a



    /// Constructed one and is refused at the table.



    /// </remarks>



    public IReadOnlyDictionary<string, DeckLegality> DeckLegalities { get; private set; } =



        new Dictionary<string, DeckLegality>();







    /// <summary>The replay the server offered after the last match, if any.</summary>



    public string? GespeichertesReplay { get; set; }







    public void SetDeckLegalities(IEnumerable<DeckLegality> infos) =>



        DeckLegalities = infos.ToDictionary(i => i.DeckId, i => i);



    public IReadOnlyList<string> AvailableGameFormats { get; private set; } = Array.Empty<string>();

    /// <summary>The table sizes the server offers per game; empty for a server that does not say.</summary>
    public IReadOnlyList<GameTableLimits> TableLimits { get; private set; } = Array.Empty<GameTableLimits>();

    /// <summary>How the connected server seats bots (<see cref="BotSeatModes"/>); an old server that does not say means <see cref="BotSeatModes.Any"/>.</summary>
    public string BotSeatMode { get; private set; } = BotSeatModes.Any;







    public IReadOnlyList<LobbyView> Lobbies { get; private set; } = Array.Empty<LobbyView>();

    /// <summary>The main lobby's players, as the chat's player list last heard them.</summary>
    public LobbyUsersMessage? LobbyUsers { get; private set; }

    public void Apply(LobbyUsersMessage message) => LobbyUsers = message;

    public void ClearLobbyUsers() => LobbyUsers = null;

    public LobbyView Room { get; private set; } = LobbyView.Empty;







    public PlayerView? Game { get; private set; }



    public MatchOverMessage? MatchOver { get; private set; }







    /// <summary>



    /// Seconds left on the reader's own turn, or -1 when the room has no limit.



    /// </summary>



    /// <remarks>



    /// <b>The only clock a client shows.</b> The server sends every seat's number to nobody but its



    /// own player, so this is the only one there is - not a choice, and not something a client could



    /// work out by asking for more. -1 is the off value and never means zero, because zero would



    /// have to mean either "no limit" or "already out of time" and the UI cannot tell them apart.



    /// </remarks>



    public int TurnSecondsLeft { get; private set; } = -1;







    /// <summary>The room's limit, so the UI can show "2:13 / 5:00" rather than a bare number.</summary>



    public int TurnLimitSeconds { get; private set; }
    public bool TurnClockEligible { get; private set; }







    /// <summary>



    /// The token that puts this player back into the seat they left, or null when there is none.



    /// </summary>



    /// <remarks>



    /// <b>Survives <see cref="Disconnected"/>.</b> Everything else in this class is cleared when the



    /// socket drops, because a client showing a stale hand is lying about what it knows. The token



    /// is the exception because it is not knowledge of the game - it is the means of getting the game



    /// knowledge back, and clearing it here would forfeit the seat the moment the network flickered.



    /// </remarks>



    public string? RueckkehrToken { get; private set; }







    /// <summary>



    /// What undo is available, so the table can offer it honestly.



    /// </summary>



    /// <remarks>



    /// <b>Mirrors the server's own answer rather than guessing from the action count.</b> The room



    /// clamps a request to the points it actually holds, refuses when the game is over, and refuses



    /// when the asker is not the host. A client that computed "I can undo three turns" from its own



    /// history would offer a button the server then refuses, which is worse than no button: the



    /// player learns the feature is broken by pressing it.



    /// </remarks>



    public RollbackStateMessage? Rollback { get; private set; }







    /// <summary>Whether the table should show an undo button at all.</summary>



    public bool UndoMoeglich => Rollback is { Enabled: true } && Rollback.AvailablePoints > 0;







    /// <summary>



    /// The point the last offer named, to be sent back with a rollback request.



    /// </summary>



    /// <remarks>



    /// <b>A named point, not a step count.</b> A step count is resolved when the button is pressed,



    /// and by then one step back can be a different position than it was when the client asked - the



    /// other player has had a turn in between. Naming the point makes the room either go there or



    /// say it cannot, rather than silently delivering a client somewhere else.



    /// </remarks>



    public RollbackToken? UndoZiel { get; private set; }







    public void Apply(RollbackStateMessage message)



    {



        Rollback = message;







        // The offer carries a named point, and that is what makes the request mean "there" rather



        // than "one step back". A step count is resolved when the button is pressed, and by then one



        // step back can be a different position than the one the client looked at.



        UndoZiel = message.RewindTarget;



        UndoVorschau = message.RewindPreview;







        if (message.View is { } nachher)



            Game = nachher;



    }







    /// <summary>



    /// What the table looked like one point back, shown before the player commits.



    /// </summary>



    /// <remarks>



    /// <b>A preview, not a promise.</b> Rolling back rewrites the game for everybody, and a player



    /// who presses undo without seeing where they land is trusting the server's bookkeeping rather



    /// than their own memory of the board. The server computes this by peeking — which is why



    /// <c>TryPeekToken</c> exists: it reads a point without restoring it, so the question "where



    /// would this go" costs nothing and changes nothing.



    /// </remarks>



    public PlayerView? UndoVorschau { get; private set; }







    /// <summary>Forgets the rollback offer, once it has been used or has gone stale.</summary>



    public void RollbackVerbraucht() => UndoZiel = null;







    /// <summary>Whether the room is holding a seat for this player right now.</summary>



    public bool PlatzGehalten =>



        MySeat >= 0 && MySeat < Room.Seats.Count && Room.Seats[MySeat].HeldForDisconnect;







    /// <summary>The last thing the server refused, for the status line.</summary>



    public string LastError { get; private set; } = string.Empty;







    public bool IsInRoom => Room.LobbyId.Length > 0;



    public bool IsPlaying => Game is not null;







    /// <summary>This player's seat, or -1 when they hold none.</summary>



    public int MySeat



    {



        get



        {



            for (var i = 0; i < Room.Seats.Count; i++)



            {



                if (Room.Seats[i].SessionId == SessionId)



                    return i;



            }







            return -1;



        }



    }







    /// <summary>The deck this player has chosen, or the first one on offer.</summary>



    public string ChosenDeck => MySeat >= 0 && MySeat < Room.Seats.Count && Room.Seats[MySeat].DeckId.Length > 0



        ? Room.Seats[MySeat].DeckId



        : AvailableDecks.FirstOrDefault() ?? string.Empty;







    public void Apply(ConnectionInfo info) => Connection = info;







    /// <summary>
    /// Takes a deck list that arrived outside the welcome - after an import, for instance.
    /// </summary>
    /// <remarks>
    /// <b>Why this is not just a field write.</b> <c>AvailableDecks</c> has a private setter and is
    /// only assigned from <see cref="Apply(WelcomeMessage)"/>, so an import could not add to it
    /// without reaching around the model. A room menu that never heard about a freshly imported
    /// deck is a deck a player cannot pick - and that is exactly what was measured: the import
    /// succeeded, the list still read the four built-in decks.
    /// </remarks>
    public void ApplyAvailableDecks(IReadOnlyList<string> decks) => AvailableDecks = decks;

    public void Apply(WelcomeMessage message)



    {



        ClearCardBacks();



        SupportsCardBacks = message.SupportsCardBacks;
        SupportsBotSpeed = message.SupportsBotSpeed;



        SessionId = message.SessionId;



        AuthenticatedAccount=message.AuthenticatedAccount;



        DisplayName = message.DisplayName;



        ServerVersion = message.ServerVersion;



        AvailableDecks = message.AvailableDecks;



        AvailableGameFormats = message.AvailableGameFormats;
        TableLimits = message.TableLimits ?? Array.Empty<GameTableLimits>();

        BotSeatMode = message.BotSeats is BotSeatModes.Reserved or BotSeatModes.None ? message.BotSeats : BotSeatModes.Any;



        LastError = string.Empty;



    }







    public void Apply(LobbyListMessage message) => Lobbies = message.Lobbies;







    public void Apply(LobbyStateMessage message)



    {



        if (!AcceptsRoomState(message)) return;
        if (Room.LobbyId != message.Lobby.LobbyId) ClearCardBacks();



        Room = message.Lobby.LobbyId.Length == 0 ? LobbyView.Empty : message.Lobby;



        RueckkehrToken = LeseRueckkehrToken();







        // Leaving a room ends the game view. A client that kept the board around after a rematch



        // would show a table nobody is playing on.



        if (!IsInRoom || !Room.Started)



        {



            Game = null; Presence = null;



            MatchOver = null;



            Rollback = null;



            UndoZiel = null;



            UndoVorschau = null;



            TurnSecondsLeft = -1;
            TurnClockEligible = false;



            TurnLimitSeconds = 0;



        }



    }







    public void Apply(ViewMessage message)



    {



        Game = message.View;



        Presence = message.Presence;



        TurnSecondsLeft = message.TurnSecondsLeft;
        TurnClockEligible = message.TurnClockEligible;



        TurnLimitSeconds = message.TurnLimitSeconds;



        // Current servers include the conclusion in ViewMessage rather than sending the legacy packet.



        MatchOver = message.Outcome is null ? null : new MatchOverMessage



        {



            LobbyId = message.LobbyId,



            Winners = message.Winners,



            Detail = message.Outcome,



            Kind = message.OutcomeKind,



            WinnerSeats = message.WinnerSeats,



        };







        // Der Rollback-Zustand kommt mit der View.



        //



        // Das ist der Punkt: RollbackStateMessage ging ausschliesslich als Antwort auf eine



        // RollbackMessage heraus, kam also erst NACH einem Klick. Damit war UndoMoeglich



        // immer false - nicht weil Zuruecknehmen nicht geht, sondern weil der Client es nicht



        // wissen konnte. Ein Knopf, dessen Zustand man erst nach dem Druecken erfahrt, ist eine



        // Fehlermeldung mit Extra-Schritten.



        //



        // Auch das Leeren zaehlt: ein Raum ohne Rollback schickt null. Einen alten Wert stehen



        // zu lassen hiesse, nach einem Wechsel in einen Raum ohne Rollback weiter einen Knopf



        // anzubieten, den der Server sofort zurueckweisen wuerde.



        if (message.Rollback is { } rb)



            Apply(rb);



        else



            Rollback = null;



    }







    public void Apply(MatchOverMessage message) => MatchOver = message;







    public void Apply(ActionRejectedMessage message) => LastError = message.Reason;







    public void Apply(ErrorMessage message) => LastError = message.Reason;







    /// <summary>Clears everything a disconnect makes untrue.</summary>



    /// <remarks>



    /// Not just the connection flag. A client that comes back from a dropped socket and still shows



    /// the old hand, the old room and the old opponent is displaying information it no longer has -



    /// and the server is under no obligation to keep sending it, so the display is a lie the user



    /// acts on.



    /// </remarks>



    public void Disconnected()



    {



        Connection = new ConnectionInfo { State = Net.ConnectionState.Disconnected };
        TurnSecondsLeft = -1; TurnLimitSeconds = 0; TurnClockEligible = false;



        ClearCardBacks();



        SupportsCardBacks = false;
        SupportsBotSpeed = false;

        BotSeatMode = BotSeatModes.Any;



        SessionId = string.Empty;



        AuthenticatedAccount=null;



        Lobbies = Array.Empty<LobbyView>();



        Room = LobbyView.Empty;



        Game = null; Presence = null;



        MatchOver = null;



    }







    /// <summary>



    /// The rejoin token from this player's own seat, if the room is issuing one.



    /// </summary>



    /// <remarks>



    /// <b>Read from the reader's seat only.</b> The server sends the token to exactly one session -



    /// the one losing its socket - and a token that arrived in four views would be a token in four



    /// hands. A client that looked for it anywhere else would find nothing, which is the correct



    /// answer.



    /// </remarks>



    private string? LeseRueckkehrToken()



    {



        var sitz = MySeat;







        return sitz >= 0 && sitz < Room.Seats.Count



            ? Room.Seats[sitz].RejoinToken



            : null;



    }







    /// <summary>Forgets the rejoin token, once it has been used.</summary>



    public void RueckkehrVerbraucht() => RueckkehrToken = null;



}







/// <summary>Where we are, for the status line.</summary>



public sealed record ConnectionInfo



{



    public Net.ConnectionState State { get; init; } = Net.ConnectionState.Disconnected;



    public string Address { get; init; } = string.Empty;



    public string Error { get; init; } = string.Empty;



}











/// <summary>One deck and the formats it may be played in.</summary>



/// <remarks>



/// Mirrors the server's <c>DeckInfoView</c> rather than being a client-side guess: the client shows



/// what the server will actually accept, and the two cannot drift.



/// </remarks>



public sealed record DeckLegality(


    string DeckId,


    int CardCount,


    IReadOnlyDictionary<string, string?> LegalIn,


    IReadOnlyList<DeckCard> Cards)


{



    /// <summary>Formats this deck can be played in.</summary>



    public IReadOnlyList<string> PlayableFormats =>



        LegalIn.Where(kv => kv.Value is null).Select(kv => kv.Key).ToList();







    /// <summary>A short line for the deck list, or null when the deck is playable in the chosen format.</summary>



    public string? ProblemFuer(string format) =>



        LegalIn.TryGetValue(format, out var grund) ? grund : null;



}





/// <summary>


/// One distinct card in a deck, as the client received it.


/// </summary>


/// <param name="Name">The printed card name.</param>


/// <param name="SetCode">The set the printing is from.</param>


/// <param name="CollectorNumber">The number within that set.</param>


/// <param name="Count">How many the deck holds.</param>


/// <remarks>


/// <para>


/// <b>A mirror of the server's <c>DeckCardView</c>, deliberately not a reference to it.</b> The


/// client project references the server assembly for the wire types, but a client-side copy that


/// cannot drift by accident is worth the eight lines: the client's model is the client's own, and


/// a change on the server should show up as a missing field rather than as a silent recompilation


/// of a shared type.


/// </para>


/// <para>


/// <b>Three fields, because two of them are not optional.</b> A name identifies a card only until


/// it appears in a second set - many cards do, and so do a great many others - and the


/// picture provider addresses printings by set and number. A download plan built from names alone


/// fetches whichever printing it happens to find first.


/// </para>


/// </remarks>


public sealed record DeckCard(


    string Name,


    string SetCode,


    string CollectorNumber,


    int Count);


