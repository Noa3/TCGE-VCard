// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using TCGEngine.Core;

namespace TCGEngine.Server;

/// <summary>
/// The wire protocol between server and client.
///
/// Every message is a single JSON object with a <c>type</c> field, and every message is either a
/// command from a client or a state push to one. The protocol is intentionally thin: it carries
/// intents in and per-player views out, and it never carries <see cref="MatchState"/>. That is the
/// whole point - the server is the only thing that ever holds the real state, so a client cannot be
/// trusted with it even if the client is the one asking.
///
/// Game actions reuse <see cref="ReplayJson.Options"/> rather than getting their own converter,
/// because the replay format already solves polymorphic serialization for exactly these types and a
/// second implementation would be a second thing to keep in sync with the engine.
/// </summary>
public static class WireProtocol
{
    public static readonly JsonSerializerOptions Options = Build();

    private static JsonSerializerOptions Build()
    {
        // A copy, not the shared instance: the protocol needs camelCase and the replay options are
        // shared with on-disk replay files, which must keep their own casing stable.
        var options = new JsonSerializerOptions(ReplayJson.Options)
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        options.Converters.Add(new StringAmountTupleConverter());
        options.Converters.Add(new ProtocolMessageConverter());
        return options;
    }

    /// <summary>
    /// The same options without the message converter.
    ///
    /// The converter has to serialize a message's own properties while the message is being
    /// serialized; reusing the same options would recurse into the converter forever. A separate
    /// instance keeps the recursion impossible rather than merely unlikely. It is a property, not a
    /// field, so it is built on first use - after <see cref="Options"/> exists.
    /// </summary>
    private static readonly Lazy<JsonSerializerOptions> Nested = new(() =>
    {
        // Copying Options would copy its converters, including this one - and a message converter
        // that serializes a message with itself recurses until the process dies. Copying the *policy*
        // and the converters the payloads actually need is what breaks the cycle.
        var options = new JsonSerializerOptions(Options)
        {
            Converters =
            {
                new GameActionConverter(),
                new PlayerIdDictionaryKeyConverter(),
                // The same encoding for PlayerId as a VALUE. The key converter above only fires
                // where a PlayerId is a dictionary key; everywhere else the struct's own shape
                // would be written, and a decision answer carrying its player came back through
                // the action reader as "Operation is not valid due to the current state of the
                // object" - a message that names neither the field nor the type.
                new PlayerIdDictionaryKeyConverter.Converter(),
            },
        };

        // The message converter is registered on Options, so it has to come back off the copy.
        for (var i = options.Converters.Count - 1; i >= 0; i--)
        {
            if (options.Converters[i] is ProtocolMessageConverter)
                options.Converters.RemoveAt(i);
        }

        return options;
    });

    internal static JsonSerializerOptions ForNested => Nested.Value;

    public static string Serialize<T>(T message) => JsonSerializer.Serialize(message, Options);

    public static T? Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json, Options);
}

/// <summary>Renders a message as text without the credentials it carries.</summary>
/// <remarks>
/// <b>A record prints every property it carries, and this protocol carries credentials.</b> The
/// generated <c>ToString()</c> writes a lobby <c>Password</c>, an <c>AccountTicket</c>, a seats
/// <c>SessionId</c> or a <c>RejoinToken</c> straight into a log line, an exception message or a
/// diagnostic dump - and a ticket is the whole proof that a seat is an account. Measured on this
/// assembly before this existed: 25 message types did, and every message deriving from
/// <c>ClientMessage</c> leaked the <c>SessionId</c> it inherits.
/// </remarks>
internal static class Redact
{
    /// <summary>Property names whose value must never reach text.</summary>
    private static bool IstGeheim(string name) => name is
        "Password" or "AccountTicket" or "SessionId" or "RejoinToken" or "ReplayToken" or "Ticket" or "Token" or "Secret";

    /// <summary>The message as text, with every credential replaced by its state.</summary>
    /// <remarks>
    /// <b>Reflection, not a field list.</b> A hand-written list stops printing a new property and -
    /// worse - stops REDACTING a new secret, silently. Reading the type means a property added
    /// later is covered by the same rule, and <c>MessageRedactionTests</c> fails if a message is
    /// ever added without this override.
    /// </remarks>
    internal static string Render(object value)
    {
        var builder = new StringBuilder(value.GetType().Name).Append(" { ");
        var wrote = false;

        foreach (var property in value.GetType().GetProperties(
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
        {
            if (property.GetIndexParameters().Length > 0)
                continue;

            if (wrote)
                builder.Append(", ");

            builder.Append(property.Name).Append(" = ");

            if (IstGeheim(property.Name))
            {
                // "none" and "redacted" are different states and both are useful in a log: they
                // separate a message that carried a secret from one that carried nothing.
                builder.Append(property.GetValue(value) is string s && s.Length > 0 ? "(redacted)" : "(none)");
            }
            else
            {
                builder.Append(property.GetValue(value));
            }

            wrote = true;
        }

        return builder.Append(" }").ToString();
    }
}

/// <summary>Base for everything a client may send.</summary>
/// <remarks>
/// A record with a <c>Type</c> discriminator rather than an interface hierarchy, because a client
/// deserializing into a closed union gets exhaustiveness checking from the switch, and a client on a
/// different language gets a field it can switch on. A rejected message is a normal result, never an
/// exception: a buggy or malicious client must not be able to take the match server down.
/// </remarks>
[JsonConverter(typeof(ProtocolMessageConverter))]
public abstract record ClientMessage
{
    /// <summary>
    /// The discriminator. Written as <c>$type</c>, matching the replay format's action converter, so
    /// a client that already speaks the replay format needs no second convention to learn.
    /// </summary>
    public string Type { get; init; } = string.Empty;

    /// <summary>Correlation id. The server echoes it so a client can match a reply to its request.</summary>
    public string RequestId { get; init; } = string.Empty;

    /// <summary>Which session sent this. Verified against the connection, never trusted as-is.</summary>
    public string SessionId { get; init; } = string.Empty;
}

/// <summary>Base for everything the server sends.</summary>
[JsonConverter(typeof(ProtocolMessageConverter))]
public abstract record ServerMessage
{
    /// <summary>Echoes the <see cref="ClientMessage.RequestId"/>, empty for unsolicited pushes.</summary>
    public string RequestId { get; init; } = string.Empty;
}

// ----------------------------------------------------------------- handshake

/// <summary>First message from a client: who wants to be.</summary>
public sealed record HelloMessage : ClientMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public string DisplayName { get; init; } = string.Empty;

    /// <summary>
    /// The login ticket proving this display name is an account, if it is one.
    /// </summary>
    /// <remarks>
    /// <b>Optional on purpose.</b> A guest sends nothing and the server plays the seat as a guest,
    /// which is how a player opens the game without creating an account. A ticket that is present
    /// and wrong is refused - never silently downgraded, because a silent downgrade gives the
    /// account-only rules to whoever happened to guess a name.
    /// </remarks>
    public string? AccountTicket { get; init; }

    /// <summary>What the sender speaks (<see cref="WireTransport.Version"/>); written by the converter, 0 from a build that does not know it.</summary>
    public int Protocol { get; init; }

    /// <summary>
    /// The match this connection comes back to, with the token of the seat in <see cref="RejoinToken"/>. The token proves the seat, so the
    /// server lets go of a dead connection that still holds it and gives this one the seat's name. <see cref="RejoinLobbyMessage"/> follows.
    /// </summary>
    public string? ReturnLobbyId { get; init; }

    public string? RejoinToken { get; init; }
}

/// <summary>First message from the server: the session id the client must present from now on.</summary>
public sealed partial record WelcomeMessage : ServerMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public string SessionId { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>The account the ticket proved, or null when this seat is a guest.</summary>
    /// <remarks>
    /// <b>Null is the answer, not an empty string.</b> An empty string would be a name, and the
    /// client would draw a signed-in account with no name - and would not clear its identity on
    /// sign-out, because "something is set" is the test it uses.
    /// </remarks>
    public string? AuthenticatedAccount { get; init; }

    /// <summary>Private connection-scoped bearer for participant-authorized replay HTTP requests.</summary>
    public string? ReplayToken { get; init; }

    /// <summary>Whether this server keeps and shares card backs.</summary>
    /// <remarks>
    /// Sent in the welcome because a client that offers the feature against a server that does not
    /// implement it waits for a confirmation that never comes, and the player is left with a dialog
    /// that says "share again" and no way to tell whether it worked.
    /// </remarks>
    public bool SupportsCardBacks { get; init; }

    /// <summary>Whether bots of this server play at a pace a person may switch to the quick one (<see cref="SetBotSpeedMessage"/>).</summary>
    /// <remarks>False from an older server and from one whose bots play as fast as they can: the client then only shortens what it shows.</remarks>
    public bool SupportsBotSpeed { get; init; }

    public string ServerVersion { get; init; } = string.Empty;

    /// <summary>What the server speaks (<see cref="WireTransport.Version"/>); written by the converter, 0 from an older server.</summary>
    public int Protocol { get; init; }
    /// <summary>
    /// Every deck the server offers, flat.
    /// </summary>
    /// <remarks>
    /// Kept, because a client that only ever played the default game reads this and must keep working. It
    /// cannot say which game a deck belongs to, which is why
    /// <see cref="AvailableDecksByGame"/> exists - a client of another game needs the grouping, and a
    /// client that does not need it can ignore a field it has never heard of.
    /// </remarks>
    public IReadOnlyList<string> AvailableDecks { get; init; } = Array.Empty<string>();

    /// <summary>
    /// The decks of every registered game, by game id.
    /// </summary>
    /// <remarks>
    /// A dictionary rather than a flat list because "speed-duel" and "constructed" are both deck
    /// ids and mean different games. A client that picked from a flat list would hand one game's
    /// deck to another game's lobby, and the refusal would name a deck the player never saw as an option.
    /// </remarks>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> AvailableDecksByGame { get; init; }
        = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

    /// <summary>
    /// The games this server can start, by name. A client builds its menu from this instead of from
    /// a hard-coded list, so a server that gains a format does not need a matching client build.
    /// </summary>
    public IReadOnlyList<string> AvailableGameFormats { get; init; } = Array.Empty<string>();

    /// <summary>
    /// How bots take seats on this server: one of <see cref="BotSeatModes"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Why a client has to be told.</b> This repository's own server seats a bot in any free seat
    /// at any time before the start. Another server's table may type every seat when it is created - a person's
    /// seat or a computer's - and a computer seat cannot be offered to a person afterwards, nor the
    /// other way round. A client that offered "add a bot" on every free seat of such a table would
    /// offer something the server has to refuse.
    /// </para>
    /// <para>
    /// The default is <see cref="BotSeatModes.Any"/> because a server that never sends this field is
    /// a server from before it existed, and that server behaves exactly like that.
    /// </para>
    /// </remarks>
    public string BotSeats { get; init; } = BotSeatModes.Any;

    /// <summary>
    /// The table sizes each game this server starts offers: how many people play it and whether it has teams.
    /// </summary>
    /// <remarks>
    /// A client that knows a game plays exactly two people without teams can leave the seating out of its create
    /// form. The default is empty because a server from before this field never sent one, and a client then shows
    /// every seating choice, as it always did.
    /// </remarks>
    public IReadOnlyList<GameTableLimits> TableLimits { get; init; } = Array.Empty<GameTableLimits>();
}

/// <summary>How many people play one game, and which of its formats this is about.</summary>
/// <param name="GameId">The id the game's module registered.</param>
/// <param name="Formats">The names of the game's formats, as <see cref="WelcomeMessage.AvailableGameFormats"/> lists them.</param>
/// <param name="MinPlayers">The fewest people at a table.</param>
/// <param name="MaxPlayers">The most people at a table.</param>
/// <param name="TeamsAllowed">Whether the game has team seating.</param>
public sealed record GameTableLimits(string GameId, IReadOnlyList<string> Formats, int MinPlayers, int MaxPlayers, bool TeamsAllowed);

// ----------------------------------------------------------------- lobby

/// <summary>Lists the open games, or every game including private ones the session may see.</summary>
public sealed record ListLobbiesMessage : ClientMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public bool IncludeFinished { get; init; }
}

/// <summary>Creates a game others can join.</summary>
public sealed partial record CreateLobbyMessage : ClientMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public string Name { get; init; } = string.Empty;
    /// <summary>How the seats are arranged: duel, free-for-all, two-versus-two, or a game's own arrangement.</summary>
    public string Format { get; init; } = LobbyFormat.Duel;

    /// <summary>
    /// Which game is played: constructed, limited, draft, or a game's own kind. Empty means constructed.
    /// </summary>
    /// <remarks>
    /// Separate from <see cref="Format"/> and not derivable from it, because the two answer
    /// different questions. Format says who sits where - two-versus-two is four seats in two teams,
    /// and that has nothing to do with what may be in a deck. GameFormat says what a deck may be:
    /// forty cards with no lands, a hundred with one of everything. A "limited" two-versus-two leader table is
    /// nonsense, and the model that made it impossible to say is the one that gave the lobby one
    /// field for both.
    /// </remarks>
    public string GameFormat { get; init; } = string.Empty;

    public int MaxPlayers { get; init; } = 2;
    public bool Teams { get; init; }
    public string? DeckId { get; init; }
    public bool AllowSpectators { get; init; } = true;
    public int StartingLife { get; init; }
    public ulong Seed { get; init; }
    public bool Private { get; init; }

    /// <summary>
    /// The password a player has to give to join, or null for none.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Separate from <see cref="Private"/>, and neither implies the other.</b> A private game is
    /// simply not in the public list; a password game is in the list and refuses the wrong answer.
    /// The first says "this is not for you", the second says "this is for us, prove it". A player who
    /// wants "hidden from the list" sets Private; a player who wants "visible, but ours" sets a
    /// password and leaves Private off, and a room can be both.
    /// </para>
    /// <para>
    /// <b>Never echoed back.</b> <c>LobbyView</c> carries a flag saying a password is required, not
    /// the password: a lobby state goes to every seated player and to every spectator, and a message
    /// containing the password hands it to everyone who was ever in the room.
    /// </para>
    /// <para>
    /// Compared in constant time on the server. A lobby list and a join attempt are both reachable
    /// without authenticating, so a comparison that returns early on the first wrong character lets
    /// a caller recover a password one character at a time. This is a room password on a game
    /// server, not a bank, and the cost of getting it right is a few lines.
    /// </para>
    /// </remarks>
    public string? Password { get; init; }

    /// <summary>
    /// Offers undo. Off by default.
    ///
    /// Off by default because a rollback rewrites the match for every player at the table, and a
    /// player who did not agree to that has no way to object mid-game. It is a room setting, chosen
    /// before anyone sits down - not something one player can turn on for themselves later.
    /// </summary>
    public bool Rollback { get; init; }

    /// <summary>
    /// Seconds a seat may take on one turn, or zero for no limit.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Zero means off, not "expire at once".</b> The room exists before anybody turns this on,
    /// and a default that read as "no time at all" would end every game the moment it started. A
    /// caller that has not heard of the field sends nothing, and nothing must be the safe reading.
    /// </para>
    /// <para>
    /// <b>Off by default, because a clock nobody agreed to is the same as a clock nobody can
    /// expect.</b> A room owner sets it when the room is created, next to <see cref="Rollback"/>,
    /// which is also a room-wide decision made before anybody sits down. Turning it on later, mid
    /// game, is the thing this deliberately does not allow.
    /// </para>
    /// <para>
    /// <b>Not a turn timer and not a move timer.</b> It bounds one player's turn, and a turn is a
    /// whole turn: every phase and step of it, however many actions the player takes inside it. A
    /// per-action limit would punish a player for thinking about their options.
    /// </para>
    /// </remarks>
    public int TurnLimitSeconds { get; init; }
    /// <summary>Optional opening rule of a game. Legacy clients omit it and keep their existing startup.</summary>
    public string MulliganRule { get; init; } = "none";

    /// <summary>
    /// Optional house rule: each player gets one random Power Level 8 VTuber directly into the
    /// opening hand, instead of the game's own revealing-and-redrawing procedure (rule 6.1.1.4b). Off by
    /// default, which is the official rule. Legacy clients omit it and keep the official procedure.
    /// Only games whose rules module supports it accept it on; the server refuses or ignores it
    /// otherwise - see <c>LobbyRegistry.CreateLobby</c>.
    /// </summary>
    public bool OpeningHandAssist { get; init; }

    /// <summary>
    /// Plays the free-for-all setup of a game's team format instead of its team setup (a rule option of that
    /// game's module). Off by default.
    /// </summary>
    public bool SupervillainRumble { get; init; }

    /// <summary>
    /// How many seats, counted from the last one, are kept for bots.
    /// </summary>
    /// <remarks>
    /// Read only by a server whose welcome said <see cref="BotSeatModes.Reserved"/>: there a seat's
    /// kind is fixed when the room is made, so the host says now which seats the bots will take. A
    /// server that seats bots anywhere ignores it, and the host adds bots to the room afterwards as
    /// before. At least one seat always stays for the host.
    /// </remarks>
    public int BotSeats { get; init; }
}

/// <summary>Joins an open game.</summary>
public sealed record JoinLobbyMessage : ClientMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public string LobbyId { get; init; } = string.Empty;
    public string? DeckId { get; init; }
    public bool AsBot { get; init; }

    /// <summary>
    /// The password offered for a room that requires one. Ignored by rooms that do not.
    /// </summary>
    /// <remarks>
    /// Sent on every join attempt rather than remembered per room, so a client that switches rooms
    /// does not have to remember which password belongs where, and so that retyping it is the way
    /// to fix a typo instead of reopening the room. The server decides which rooms ask.
    /// </remarks>
    public string? Password { get; init; }
}

/// <summary>
/// Takes a seat back after a disconnect, in a game that is already running.
/// </summary>
/// <remarks>
/// <para>
/// <b>Different from joining, because the game moved on without this player.</b> A join adds a
/// session to a seat before the start. A rejoin reattaches a socket to a seat that a previous
/// session held, in a started game, with the seat's deck and life total exactly where they are.
/// Treating it as a join would either refuse it (the room is full) or give the player a second
/// seat in a game that already has them in one.
/// </para>
/// <para>
/// <b>What the server checks.</b> That a seat exists, that it was held by a session that is gone, that
/// it still has that player's name, and that the game is one the player can be readmitted to. A
/// rejoin for a seat that was never held, or that now belongs to somebody else, is refused rather
/// than honoured - the alternative is a stranger sitting in a game they have no part of.
/// </para>
/// <para>
/// <b>Why this is a separate message rather than a flag on the join.</b> The two ask different
/// questions and fail differently. A join that fails is a person who cannot find a game; a rejoin
/// that fails is a person whose game ended while they were away. One message with a boolean produces
/// one error message for both, and the second case would tell a returning player they were not
/// allowed in a game they were playing an hour ago.
/// </para>
/// </remarks>
public sealed record RejoinLobbyMessage : ClientMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public string LobbyId { get; init; } = string.Empty;

    /// <summary>
    /// A one-time secret the server gave this player when it held their seat, proving the returning
    /// session is the same player rather than somebody who typed the right name.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Why not the name.</b> A disconnected session releases its name, so by the time somebody
    /// reconnects "Alice" is available to anybody. Rejoining by name alone means the first person to
    /// log in as Alice walks into Alice's game - on Alice's turn, with Alice's cards, and able to
    /// concede it. A name is public and unique; it is not a secret and cannot be used as one.
    /// </para>
    /// <para>
    /// <b>What the server issues it.</b> The token is generated when the seat is held, handed to
    /// that session in the view that announces the disconnect, and consumed by the first rejoin that
    /// presents it. It is not a password and not an account credential: it authorises one seat in
    /// one game, it is worthless anywhere else, and a player who has their accounts password back
    /// still cannot guess it.
    /// </para>
    /// <para>
    /// <b>Why one-time.</b> A token that survived its use could be replayed by anything that had
    /// seen it - a log, a proxy, a client that kept it past the game. Consuming it on use means the
    /// window in which a leaked token is useful is the window in which the seat is still held, and
    /// after that the seat is forfeit or gone.
    /// </para>
    /// </remarks>
    public string RejoinToken { get; init; } = string.Empty;
}

/// <summary>
/// Asks the server for the token that would let this player back into their seat, while they are
/// still connected.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why the token is fetched rather than pushed.</b> A token issued at the moment of a disconnect
/// would have to travel to a socket that is already gone - the player whose seat is being held is,
/// by definition, the one client that cannot receive anything. Pushing it at them is impossible;
/// storing it in the room until they come back is worse, because a credential the server keeps
/// cannot be one the server forgets.
/// </para>
/// <para>
/// <b>So the client collects it in advance, while it still has a socket.</b> The client asks for it
/// when it enters a running game, keeps it, and offers it on the next connection. A token for a seat
/// that is not being held is refused - there is nothing to come back to, and a client that collected
/// a token for every game it ever played would be carrying a pile of dead credentials.
/// </para>
/// <para>
/// <b>And a token already in hand survives.</b> Asking again while connected is idempotent as long
/// as the seat is held: the same seat returns the same token, because regenerating it would
/// invalidate a credential the client has already written down.
/// </para>
/// </remarks>
public sealed record RejoinTokenMessage : ClientMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public string LobbyId { get; init; } = string.Empty;
}

/// <summary>The token that would let this session back into its seat, if it ever has to.</summary>
/// <remarks>
/// Its own message rather than a field on a lobby or view message, because a client that is about
/// to lose its connection cannot be reached by a broadcast - and a credential that arrives with
/// everything else is a credential that arrives too late to be stored.
/// </remarks>
public sealed record RejoinTokenIssuedMessage : ServerMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public string LobbyId { get; init; } = string.Empty;
    public string RejoinToken { get; init; } = string.Empty;
}

/// <summary>Leaves a game without closing it.</summary>
public sealed record LeaveLobbyMessage : ClientMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public string LobbyId { get; init; } = string.Empty;
}

/// <summary>Changes a seat's deck before the game starts.</summary>
public sealed partial record ChooseDeckMessage : ClientMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public string LobbyId { get; init; } = string.Empty;
    public string DeckId { get; init; } = string.Empty;
    /// <summary>
    /// The seat this deck is for, or null for the sender's own seat.
    /// </summary>
    /// <remarks>
    /// <b>Host-only, and only for a bot seat.</b> A host configures the seats it owns; a guest that
    /// sent this for another seat is refused. Null (the default) keeps the older meaning exactly:
    /// "this is my deck". The field rides on the same message rather than a new one because choosing
    /// a deck and choosing whose deck are the same intent, and a second round trip would let the two
    /// disagree.
    /// </remarks>
    public int? Seat { get; init; }
}

/// <summary>
/// Registers a deck the player brought, in the same text a <c>.txt</c> file holds.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why this exists, when the server already reads deck files.</b> It does - from the command
/// line, at startup, into the pool. That covers an operator and not a player: a deck built at
/// the table cannot be typed into a file, handed to the server process and restarted. So the
/// only way to import one was to write it out and restart, which is not a feature a player can
/// reach.
/// </para>
/// <para>
/// <b>Registered, not stored per seat.</b> The text goes through the same loader the file does,
/// into the same pool, and comes back as a <see cref="ChooseDeckMessage"/> by id. The room
/// therefore cannot offer a deck the rules module does not know, which is the one thing a deck
/// list must never do.
/// </para>
/// </remarks>
public sealed record ImportDeckMessage : ClientMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public string Name { get; init; } = string.Empty;

    /// <summary>The deck text, in the format <c>DeckListLoader</c> reads.</summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>
    /// The lobby the deck is meant for, so the server knows which game and format to store it under.
    /// </summary>
    /// <remarks>
    /// <b>The server derives game and mode from the room, never from this payload.</b> This names
    /// the room; the room names the game. A client that stated the game itself could file a deck
    /// under a game it is not playing, and the deck would then be offered - and refused - in a room
    /// it never belonged to. Empty keeps the old behaviour: register into the pool with no storage.
    /// </remarks>
    public string LobbyId { get; init; } = string.Empty;

    /// <summary>
    /// The seat the deck is for, or null for the sender's own seat. Host-only, like
    /// <see cref="ChooseDeckMessage.Seat"/>: a host may upload a deck for a bot seat it owns.
    /// </summary>
    public int? TargetSeat { get; init; }
}

/// <summary>The server's answer to an import: what it became, or why it did not.</summary>
public sealed record DeckImportedMessage : ServerMessage
{
    /// <summary>The registered deck id, empty when nothing could be read.</summary>
    public string DeckId { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    /// <summary>The format the deck's header named, or empty when it named none.</summary>
    public string Format { get; init; } = string.Empty;

    public int Cards { get; init; }

    /// <summary>Cards the server does not have, so the player knows what is missing.</summary>
    public IReadOnlyList<string> Unresolved { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Card lines of an imported deck whose foil or etched mark the copies do not get, because the printing was not
    /// made in that finish: the deck is imported, and the player is told which copies stay ordinary. Empty from a
    /// server that does not say.
    /// </summary>
    public IReadOnlyList<string> FinishesNotKept { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Card lines of an imported deck whose printing the server does not list, as the file writes them: another printing of
    /// the same card is dealt, and the player is told. Empty from a server that does not say.
    /// </summary>
    public IReadOnlyList<string> PrintingsReplaced { get; init; } = Array.Empty<string>();

    /// <summary>The message that made this import fail, or empty when it worked.</summary>
    public string Error { get; init; } = string.Empty;

    /// <summary>
    /// The deck list as the server sees it now, so a client can show the new deck at once.
    /// </summary>
    /// <remarks>
    /// <b>Why this field exists.</b> <c>AvailableDecks</c> arrives in <c>WelcomeMessage</c> and
    /// nowhere else - <c>LobbyStateMessage</c> carries a <c>LobbyView</c>, and a <c>LobbyView</c>
    /// has no deck list at all. So a player who imported a deck saw it appear in the message and
    /// then could not find it in the chooser until they reconnected. Measured: the import
    /// succeeded, the list still read the four built-in decks.
    ///
    /// <b>Why it rides on this message.</b> A new request and a new answer would be a second
    /// round trip for information the server already has in hand, and the import is the exact
    /// moment it changes.
    /// </remarks>
    public IReadOnlyList<string> AvailableDecks { get; init; } = Array.Empty<string>();
    public IReadOnlyDictionary<string, string> DeckNames { get; init; } = new Dictionary<string, string>();
}

/// <summary>Hands a free seat to a bot, or takes a bot seat back.</summary>
/// <summary>Says whether this player's seat is ready to start.</summary>
public sealed record SetReadyMessage : ClientMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public string LobbyId { get; init; } = string.Empty;
    public bool Ready { get; init; }
}

public sealed record SetSeatBotMessage : ClientMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public string LobbyId { get; init; } = string.Empty;
    public int Seat { get; init; }
    public bool IsBot { get; init; }
}

/// <summary>Starts the game. The server refuses unless every seat is filled.</summary>
public sealed record StartMatchMessage : ClientMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public string LobbyId { get; init; } = string.Empty;
}

/// <summary>Kicks a seat. Only the host may do this, and only before the start.</summary>
public sealed record KickSeatMessage : ClientMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public string LobbyId { get; init; } = string.Empty;
    public int Seat { get; init; }
}

/// <summary>
/// Renames the room. Only the host may do this, and only before the start.
/// </summary>
/// <remarks>
/// A room name is a table label, not decoration: it is what a player reads in the lobby list before
/// joining, so it is the host's to set at creation - and the host's to correct afterwards, when the
/// name they typed turns out to be the same as the last three rooms. Refusing after the start is
/// deliberate: the name is part of what a replay and a log entry identify a game by, and a game
/// that renames itself halfway through is a game nobody can find again.
/// </remarks>
public sealed record SetLobbyNameMessage : ClientMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public string LobbyId { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
}

// ----------------------------------------------------------------- play

/// <summary>Submits an action. The server re-validates it; a client cannot assert its own legality.</summary>
public sealed record SubmitActionMessage : ClientMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public GameAction? Action { get; init; }
}

/// <summary>Answers a decision the server asked this session.</summary>
public sealed record SubmitDecisionMessage : ClientMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public DecisionId DecisionId { get; init; }
    public IReadOnlyList<string> SelectedOptionIds { get; init; } = Array.Empty<string>();
}

/// <summary>Concedes. Recorded in the replay, so a replayed match still ends.</summary>
public sealed record ConcedeMessage : ClientMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public string Reason { get; init; } = string.Empty;
}

/// <summary>
/// The person at a table of bots picks the quick pace for them, or the calm one. Accepted from a seated person only, and only when
/// every other seat is a bot; the server's own bounds stay.
/// </summary>
public sealed record SetBotSpeedMessage : ClientMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public bool Fast { get; init; }
}

/// <summary>Asks for the full current view, e.g. after a reconnect.</summary>
public sealed record RequestViewMessage : ClientMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public string LobbyId { get; init; } = string.Empty;
}

/// <summary>
/// Takes the match back to a rollback point.
///
/// Rejected unless the lobby is in rollback mode, which the host sets when creating it. A rollback
/// rewrites the match for everyone, so it is not something one player may do to another: the option
/// is a property of the room, agreed before anyone sits down, and the host is told when the depth is
/// exhausted rather than being allowed to keep rewinding.
/// </summary>
public sealed record RollbackMessage : ClientMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public string LobbyId { get; init; } = string.Empty;

    /// <summary>How many points back to go. Clamped by the server to what exists.</summary>
    public int Steps { get; init; } = 1;

    /// <summary>Takes a new point instead of going back. Every player in a rollback match can.</summary>
    public bool SavePoint { get; init; }

    /// <summary>
    /// The point a save point's answer offered, sent back to be held to.
    ///
    /// A step count is resolved when the button is pressed, and by then one step back can be a
    /// different position than it was when the client asked - the other player has had a turn. Naming
    /// the point instead makes the room either go there or say it cannot, and a client that was shown a
    /// preview is not silently delivered somewhere else.
    /// </summary>
    public RollbackToken? Target { get; init; }
}

/// <summary>
/// Answers the offer of a finished game's replay.
/// </summary>
public sealed record SaveReplayMessage : ClientMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public string LobbyId { get; init; } = string.Empty;

    /// <summary>True to keep it, false to let it go. Answering is the client's choice, not a default.</summary>
    public bool Save { get; init; } = true;
}

/// <summary>
/// Puts the same table back on the same terms for another game.
/// </summary>
/// <remarks>
/// A rematch is a *request to the room*, not a command: the room decides whether the game it is being
/// asked to repeat is one that can be repeated, and says so in words if not. Anything else would let a
/// client declare a game over that players are still playing.
/// </remarks>
public sealed record RematchMessage : ClientMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public string LobbyId { get; init; } = string.Empty;
}

// ----------------------------------------------------------------- server pushes

/// <summary>The lobby list.</summary>
public sealed record LobbyListMessage : ServerMessage
{
    public IReadOnlyList<LobbyView> Lobbies { get; init; } = Array.Empty<LobbyView>();
}

/// <summary>One lobby's state, pushed to everyone in it on every change.</summary>
public sealed record LobbyStateMessage : ServerMessage
{
    public const string ServerFaultCloseReason = "server-fault";

    public LobbyView Lobby { get; init; } = LobbyView.Empty;

    /// <summary>When present, this empty-room departure applies only to the named current room.</summary>
    public string? ClosedLobbyId { get; init; }

    /// <summary>Optional public reason token carried atomically with a bound departure, never exception prose.</summary>
    public string? CloseReason { get; init; }
}

/// <summary>The authoritative per-player view. The only state a client ever receives.</summary>
public sealed record ViewMessage : ServerMessage
{
    public string LobbyId { get; init; } = string.Empty;

    /// <summary>
    /// Null for a seat that is not playing (lobby host, spectator, bot seat). A client must not
    /// synthesize a view for itself.
    /// </summary>
    public PlayerView? View { get; init; }

    /// <summary>
    /// The view's card list was left out because it is the one of the view before (<see cref="KnownCardsSender"/>). The connection puts it
    /// back before anybody sees the message.
    /// </summary>
    public bool KnownCardsUnchanged { get; init; }

    /// <summary>
    /// How long the reader has left on this turn, or -1 when the room has no limit.
    /// </summary>
    /// <remarks>
    /// <b>Sent on every view, on purpose.</b> The countdown is the one piece of match state that
    /// changes without anybody acting, so a channel that only sends views after actions would show a
    /// frozen number. One field per view is the smallest thing that keeps it honest, and it is the
    /// reader's own number - a view is built per player and nothing here is anybody else's.
    /// </remarks>
    /// <remarks>
    /// <b>-1 for "off", never 0 for "no time".</b> A zero would have to mean either "no limit" or
    /// "already out of time", and the client cannot tell those apart - it would show an urgent red
    /// timer on a room that never set one.
    /// </remarks>
    public int TurnSecondsLeft { get; init; } = -1;

    /// <summary>The room's limit, so a client can draw the total next to the remainder.</summary>
    public int TurnLimitSeconds { get; init; }

    /// <summary>Whether this reader owns a step that the server charges to their turn clock.</summary>
    /// <remarks>Eligibility is viewer-specific; presence can independently pause an eligible clock.</remarks>
    public bool TurnClockEligible { get; init; }

    /// <summary>Who is at the table, sent beside the view rather than inside it.</summary>
    /// <remarks>
    /// <b>Separate, because they change independently.</b> A seat drops while the board stands
    /// exactly as it was, and folding presence into the view would mean resending the whole board
    /// to say "that player left" - so every drop would cost a full view for one fact.
    /// </remarks>
    public MatchPresenceView? Presence { get; init; }

    /// <summary>Null while the match runs. On a conclusion, who won and why.</summary>
    public string? Outcome { get; init; }

    public IReadOnlyList<string> Winners { get; init; } = Array.Empty<string>();

    /// <summary>
    /// How the match ended, as a token beside the English <see cref="Outcome"/> sentence (<see cref="MatchOutcomeKinds"/>),
    /// so a client words the result in its reader's language. Null while the match runs and from older servers.
    /// </summary>
    public string? OutcomeKind { get; init; }

    /// <summary>The winners' seat indexes, in the order of <see cref="Winners"/>. Null while running and from older servers.</summary>
    public IReadOnlyList<int>? WinnerSeats { get; init; }

    /// <summary>
    /// A finished game, answered when the match ends.
    /// </summary>
    /// <remarks>
    /// The offer, not the decision. A finished game is still a game a client may want - to keep the
    /// record, to look at what happened, to step through it - and a client that saved automatically is
    /// not the same as a client that was asked. What the client does with the offer is its own; the
    /// server only stops offering once it has been taken or declined, so the question is asked once.
    /// </remarks>
    public ReplayOffer? Replay { get; init; }


    /// <summary>
    /// Where the replay was written, once the match is over. Null while it runs, and null after a
    /// conclusion where writing failed - a client must check <see cref="ReplayError"/> rather than
    /// assume a finished game has a file.
    /// </summary>
    public string? ReplayPath { get; init; }

    /// <summary>Why the replay could not be written. A finished game is still a game; this says so
    /// rather than taking the server down over a read-only directory.</summary>
    public string? ReplayError { get; init; }

    /// <summary>The room's rollback state, carried on every view.</summary>
    /// <remarks>
    /// <b>Null in rooms without rollback, which is the answer.</b> A client cannot know whether
    /// unwinding is possible before trying - only afterwards, from a rejection. A control whose
    /// state is unknown is not a feature. Null when rollback is off keeps the signal itself
    /// meaningful: a value that arrives means rewind is possible here.
    /// </remarks>
    public RollbackStateMessage? Rollback { get; init; }
}

/// <summary>An action was refused. Always structured, never an exception on the client.</summary>
public sealed record ActionRejectedMessage : ServerMessage
{
    public string Reason { get; init; } = string.Empty;
}

/// <summary>Something about the request was wrong before it even reached the engine.</summary>
public sealed record ErrorMessage : ServerMessage
{
    public string Reason { get; init; } = string.Empty;
}

/// <summary>
/// The match reached a conclusion.
/// </summary>
public sealed record MatchOverMessage : ServerMessage
{
    public string LobbyId { get; init; } = string.Empty;
    public IReadOnlyList<string> Winners { get; init; } = Array.Empty<string>();
    public string Detail { get; init; } = string.Empty;
    public string? ReplayJson { get; init; }

    /// <summary>Additive: the structured form of <see cref="Detail"/> (<see cref="MatchOutcomeKinds"/>); null from older senders.</summary>
    public string? Kind { get; init; }

    /// <summary>Additive: the winners' seat indexes in the order of <see cref="Winners"/>; null from older senders.</summary>
    public IReadOnlyList<int>? WinnerSeats { get; init; }
}

/// <summary>
/// The ways a match ends that the server tells apart, sent beside the English outcome sentence. Additive protocol:
/// a client that does not know a token shows the sentence as before.
/// </summary>
public static class MatchOutcomeKinds
{
    /// <summary>Nobody won (a duel ended in a draw).</summary>
    public const string Draw = "draw";

    /// <summary>One seat of a duel won (<c>"Seat N wins"</c>).</summary>
    public const string SeatWins = "seat-wins";

    /// <summary>A multi-seat game was decided by the rules module; the winners are listed (possibly none).</summary>
    public const string Concluded = "concluded";
}

/// <summary>What undo is available, so a client can show the option honestly rather than guessing.</summary>
public sealed record RollbackStateMessage : ServerMessage
{
    public string LobbyId { get; init; } = string.Empty;

    /// <summary>False when the room was not created in rollback mode. A client should hide undo then.</summary>
    public bool Enabled { get; init; }

    /// <summary>Points currently on the stack. Rolling back more than this is clamped.</summary>
    public int AvailablePoints { get; init; }

    /// <summary>Actions played since the newest point - the granularity undo actually works at.</summary>
    public int ActionsSincePoint { get; init; }

    /// <summary>
    /// The asking player's view of the restored board.
    ///
    /// Without this a client cannot tell a successful rewind from a failed one: the room rebroadcasts
    /// views after restoring, but in a bot match those pushes are overtaken within a second by the
    /// pump playing on from the restored position, so whatever the client holds when it looks is the
    /// new line rather than the board it asked to go back to. Carrying the view here makes the
    /// restored position something the client can render and verify, and it is the asker's own view,
    /// so it is exactly as much as that player is allowed to see.
    /// </summary>
    public PlayerView? View { get; init; }

    /// <summary>
    /// The board a single rewind would land on, when this answer is for a save point.
    ///
    /// Null for a rollback, where <see cref="View"/> already is the restored position, and null when
    /// there is nowhere to go back to. Sent because a client cannot derive it: the points are the
    /// room's bookkeeping, and a UI that offers a rewind has to know what it is offering.
    /// </summary>
    public PlayerView? RewindPreview { get; init; }

    /// <summary>
    /// Names the point <see cref="RewindPreview"/> described, so a later rollback can be held to it.
    ///
    /// Without this a client says "one step back" and the room resolves that at press time - by which
    /// point one step back is can have changed, because the other player has had a turn. The room
    /// would then rewind somewhere other than where it promised, and the client could not tell.
    /// </summary>
    public RollbackToken? RewindTarget { get; init; }

    /// <summary>The room's rollback state, carried on every view.</summary>
    /// <remarks>
    /// <b>Null in rooms without rollback, which is the answer.</b> A client cannot know whether
    /// unwinding is possible before trying - only afterwards, from a rejection. A control whose
    /// state is unknown is not a feature. Null when rollback is off keeps the signal itself
    /// meaningful: a value that arrives means rewind is possible here.
    /// </remarks>
    public RollbackStateMessage? Rollback { get; init; }
}

/// <summary>
/// One finished game, offered for keeping.
/// </summary>
/// <param name="Path">Where it would be written. Null when the server keeps no replays.</param>
/// <param name="Bytes">How large it is, so a client can show something before committing to it.</param>
public sealed record ReplayOffer
{
    public string? Path { get; init; }

    public int Bytes { get; init; }

    /// <summary>False once the client has answered, so the offer is not asked a second time.</summary>
    public bool Pending { get; init; } = true;
}

// ----------------------------------------------------------------- shared shapes

/// <summary>Formats a lobby can be created in. Named by rule, not by seat count alone.</summary>
public static class LobbyFormat
{
    public const string Duel = "duel";
    public const string FreeForAll = "free-for-all";
    public const string TwoVersusTwo = "2v2";

    public static readonly IReadOnlyList<string> All = new[]
    {
        Duel, FreeForAll, TwoVersusTwo,
    };
}

/// <summary>
/// How a server seats bots, as its welcome says in <see cref="WelcomeMessage.BotSeats"/>.
/// </summary>
public static class BotSeatModes
{
    /// <summary>A bot can take any free seat at any time before the start (this repository's own server).</summary>
    public const string Any = "any";

    /// <summary>
    /// The seats for bots are chosen when the room is created (<see cref="CreateLobbyMessage.BotSeats"/>)
    /// and only bots can take them; the host sets the bots into them before the start (a table of another
    /// server reached through a bridge, where that server's own computer players play them).
    /// </summary>
    public const string Reserved = "reserved";

    /// <summary>This server seats no bots at all (a server whose operator switched computer players off).</summary>
    public const string None = "none";
}

/// <summary>A lobby as seen from outside. Contains no hidden information - there is none yet.</summary>
public sealed partial record LobbyView
{
    public static readonly LobbyView Empty = new();
    public bool RequiresDeckAssignments { get; init; }

    public string LobbyId { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string HostSessionId { get; init; } = string.Empty;
    public string Format { get; init; } = LobbyFormat.Duel;

    /// <summary>Which game is played. Empty means constructed.</summary>
    public string GameFormat { get; init; } = string.Empty;
    /// <summary>
    /// Which game this room plays, by id - the id its module registered.
    /// </summary>
    /// <remarks>
    /// <b>Separate from <see cref="GameFormat"/> because a client needs both.</b> The format name is
    /// what the rules check against; the game id is what a client uses to pick the deck list, because
    /// the decks are grouped by game and a deck id alone cannot say which game it belongs to.
    /// Without this the lobby menu offers a player one game's deck in another game, and they find
    /// out at the start button - after choosing a format, filling seats and waiting.
    /// </remarks>
    public string GameId { get; init; } = string.Empty;

    public bool Teams { get; init; }
    public bool Private { get; init; }

    /// <summary>
    /// Whether this room asks for a password, so a list can mark it without disclosing it.
    /// </summary>
    /// <remarks>
    /// A flag and not the password, because <c>LobbyView</c> goes to every seated player and every
    /// spectator, and to anybody who asks for a single room by id. Sending the password in the room
    /// would hand it to exactly the people it is meant to keep out.
    /// </remarks>
    public bool RequiresPassword { get; init; }
    public bool AllowSpectators { get; init; } = true;
    public int MaxPlayers { get; init; } = 2;
    public int StartingLife { get; init; }
    public bool Started { get; init; }

    /// <summary>
    /// The room's turn limit in seconds, or zero when the room has none.
    /// </summary>
    /// <remarks>
    /// <b>Room-wide, unlike the per-seat countdowns.</b> Everybody knowing the room is on five
    /// minutes is public information - it is announced at the table. Everybody knowing how many
    /// seconds Alice personally has left is not, and <see cref="SeatView.TurnSecondsLeft"/> is the
    /// only field that carries it.
    /// </remarks>
    public int TurnLimitSeconds { get; init; }
    public ulong Seed { get; init; }
    public IReadOnlyList<SeatView> Seats { get; init; } = Array.Empty<SeatView>();
    public string MulliganRule { get; init; } = "none";

    /// <summary>
    /// Whether this room's opening hand is dealt with the opening-hand assist house rule. False
    /// for a legacy room that never sent the field, which is the official rule.
    /// </summary>
    public bool OpeningHandAssist { get; init; }

    /// <summary>Whether this room plays its format's free-for-all setup instead of the team setup. Public: announced at the table.</summary>
    public bool SupervillainRumble { get; init; }

    public string? ReplayPath { get; init; }

    /// <summary>Whether this room offers undo. A client should not show an undo button otherwise.</summary>
    public bool Rollback { get; init; }

    /// <summary>How many replays this server keeps. A client shows this before it offers to save.</summary>
    public int ReplayLimit { get; init; }

    /// <summary>True when every seat is filled and the game can start.</summary>
    /// <summary>
    /// Whether every seat is filled and every occupant says they are ready.
    /// </summary>
    /// <remarks>
    /// Occupancy alone is not enough, and the difference is a whole class of bad games. A seat can
    /// be occupied by somebody who has not picked a deck yet, and starting then gives a player a
    /// game in which they are handed a hand of somebody else's deck. A bot counts as ready because
    /// a bot has no moment at which it changes its mind, so a room of bots starts as soon as it is
    /// full and a room with one human waits for that human.
    /// </remarks>
    public bool ReadyToStart =>
        !Started && Seats.Count > 0 && Seats.All(s => s.Occupied && s.Ready);
}

/// <summary>One seat in a lobby. A vacant seat exists, so seat indices are stable.</summary>
public sealed partial record SeatView
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    /// <summary>The seat index. Stable for the life of the lobby.</summary>
    public int Index { get; init; }

    public string? SessionId { get; init; }
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>One of <see cref="ChatRoles"/> for a player who holds a role, else null (not sent).</summary>
    public string? Role { get; init; }
    public bool IsBot { get; init; }
    public bool Occupied { get; init; }
    public string DeckId { get; init; } = string.Empty;
    /// <summary>Public label for this assigned deck; never a card list or selection identity.</summary>
    public string DeckName { get; init; } = string.Empty;
    public bool Connected { get; init; }

    /// <summary>
    /// Whether this seat is being held for a player who is not here.
    /// </summary>
    /// <remarks>
    /// <b>Occupied and disconnected are different, and the difference is reconnection.</b> A seat
    /// whose player left a running game is still occupied - the cards are on the battlefield, the
    /// life total is theirs - but nobody is holding the socket. Without this flag a client cannot
    /// tell "waiting for this player" from "this seat is free", and those look identical in every
    /// other field of this record.
    /// </remarks>
    public bool HeldForDisconnect { get; init; }

    /// <summary>
    /// This seat's rejoin token - but only to the session that is being disconnected right now.
    /// </summary>
    /// <remarks>
    /// <b>Sent once, to one reader, and never to the room.</b> A token that arrived in every
    /// player's view would be a token every player has, which is a token that identifies nobody. It
    /// is therefore addressed to the session losing its socket: that is the one client that needs to
    /// keep it, and the only one that may be told.
    /// </remarks>
    public string? RejoinToken { get; init; }

    /// <summary>
    /// The turn clock, in whole seconds left, or -1 when the room has no limit.
    /// </summary>
    /// <remarks>
    /// <b>Only the seat's own number is ever sent.</b> A view goes to every player in the room and
    /// every spectator, and a table showing four countdown timers is a table where everybody is
    /// timing everybody. A player needs their own, and the others' business is nobody's.
    /// </remarks>
    public int TurnSecondsLeft { get; init; } = -1;

    /// <summary>
    /// Whether this seat's player says they are ready to start.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Separate from <see cref="Occupied"/>, and the difference is the whole point. A seat can be
    /// occupied by a player who is still picking a deck, and a room that started on occupancy alone
    /// would start games on a half-chosen table.
    /// </para>
    /// <para>
    /// A bot is ready by definition, because a bot has no moment at which it changes its mind. A
    /// room of bots therefore starts as soon as the seats are filled, and a room with one human
    /// waits for that human.
    /// </para>
    /// </remarks>
    public bool Ready { get; init; }

    /// <summary>
    /// Whether only a bot can take this seat.
    /// </summary>
    /// <remarks>
    /// Set where the server fixed the seat for a bot when the room was made (another server's computer
    /// seat, see <see cref="BotSeatModes.Reserved"/>). Such a seat is not a free seat for a person: a
    /// join would be refused, so a lobby list must not count it as room for one more player.
    /// </remarks>
    public bool BotSeat { get; init; }
}

/// <summary>
/// A player decides whether the table waits for an absent player to return.
/// </summary>
/// <remarks>
/// <para>
/// <b>Only the last connected active human may send this, against the revision it saw.</b> Both
/// halves matter: the revision is what stops a click from five seconds ago deciding about a table
/// that has since moved on, and the rule about who may send it is what stops a spectator or a
/// dropped seat from deciding for everybody else.
/// </para>
/// <para>
/// <b>Wait is a bool, not a policy enum.</b> The server has two behaviours - wait for the player, or
/// continue without them - and a third (never wait) is the absence of a timeout rather than a mode.
/// An enum would make the third case something a client could ask for and the server could not
/// honour.
/// </para>
/// </remarks>
public sealed record SetReconnectPolicyMessage : ClientMessage
{
    /// <summary>The message as text, with every credential it carries redacted.</summary>
    public override string ToString() => Redact.Render(this);

    public string LobbyId { get; init; } = string.Empty;

    /// <summary>The presence revision this decision was made against.</summary>
    public long Revision { get; init; }

    /// <summary>True to hold the table for the absent player, false to carry on without them.</summary>
    public bool Wait { get; init; } = true;
}
