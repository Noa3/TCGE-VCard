// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Server;

/// <summary>One seat's public transport state, which is not a rule and not a secret.</summary>
/// <param name="Index">Seat number, so a client can match this to a HUD it already drew.</param>
/// <param name="Connected">Whether the seat is reachable right now.</param>
/// <param name="IsBot">Whether a person is expected on the other end of this seat at all.</param>
/// <param name="DisconnectedSeconds">How long it has been gone, or null when it is present.</param>
/// <remarks>
/// <para>
/// <b>Public on purpose.</b> "This player has gone" is the one fact every client at the table needs
/// and nobody may hide: the reconnect countdown runs on the other players' screens. What stays
/// hidden is the rejoin token that proves the seat is yours - that never travels in this message,
/// and a client that had it would be able to take a seat that belongs to somebody else.
/// </para>
/// <para>
/// <b>Null, not zero, for "present".</b> A disconnected time of 0 would mean either "just left" or
/// "never had a session", and the badge shows different things for those.
/// </para>
/// </remarks>
public sealed record PlayerPresenceView(int Index, bool Connected, bool IsBot, int? DisconnectedSeconds);

/// <summary>
/// Who is at the table, and whether the table can be played right now.
/// </summary>
/// <remarks>
/// <para>
/// <b>Its own message rather than a field on the view.</b> A seat drops while the board stands
/// exactly as it was, so folding this into the view would mean resending the whole board to say
/// "that player left" - and a client that got the second message without the first could not tell
/// a lost connection from a lost seat.
/// </para>
/// <para>
/// <b>WaitingForReconnect and CanChoose are separate questions.</b> A table can be waiting for a
/// player to come back and still be playable by the rest, and it can be playable and still need a
/// choice. A client that reads one field for both will either grey out a table that is fine or
/// leave a table unplayable while it looks normal.
/// </para>
/// </remarks>
public sealed record MatchPresenceView
{
    /// <summary>Every seat, in seat order.</summary>
    public IReadOnlyList<PlayerPresenceView> Players { get; init; } = Array.Empty<PlayerPresenceView>();

    /// <summary>Whether the table is holding for a player to return.</summary>
    public bool WaitingForReconnect { get; init; }

    /// <summary>Whether somebody has to decide something before play continues.</summary>
    public bool ChoiceRequired { get; init; }

    /// <summary>Whether this client is the one who may make that decision.</summary>
    public bool CanChoose { get; init; }

    /// <summary>
    /// Increases whenever this message changes, so a client can discard a stale one.
    /// </summary>
    /// <remarks>
    /// Two presence messages can be in flight at once and arrive out of order. Without a revision
    /// the client would keep whichever it read last, which is not necessarily the newest - and a
    /// client that optimistically unpauses on a stale message is a client that lets a player take
    /// a turn the server has already handed to somebody else.
    /// </remarks>
    public long Revision { get; init; }

    /// <summary>Why the table cannot be played, when it cannot.</summary>
    public string? BlockedReason { get; init; }
}

/// <summary>
/// Who is at the table, sent on its own rather than folded into the board.
/// </summary>
/// <remarks>
/// <para>
/// <b>The transport half of a pair the client can already read.</b>
/// <see cref="MatchPresenceView"/>, <see cref="PlayerPresenceView"/> and
/// <see cref="SetReconnectPolicyMessage"/> were defined here while the client learned to use
/// them, but no message carried them. A client model that stores a presence view and is never
/// handed one is a feature that reads as working and never once does - so this is the missing
/// envelope, not a new idea.
/// </para>
/// <para>
/// <b>Separate from the view, and deliberately.</b> A seat drops while the board stands exactly
/// as it was. Folding presence into the board would mean resending every card to every client
/// to say that one player left, and a client that received the second message without the first
/// could no longer tell a lost connection from a lost seat.
/// </para>
/// </remarks>
public sealed record MatchPresenceMessage : ServerMessage
{
    public string LobbyId { get; init; } = string.Empty;

    public MatchPresenceView? Presence { get; init; }
}
