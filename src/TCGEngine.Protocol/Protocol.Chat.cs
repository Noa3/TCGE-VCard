// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Server;

// Room identity is supplied for stale-screen protection, never as authorization.
public sealed record SendChatMessage : ClientMessage
{
    public string? RoomId { get; init; }
    public string Text { get; init; } = string.Empty;
    public override string ToString() => "SendChatMessage { payload redacted }";
}

public sealed record ReadChatMessage : ClientMessage
{
    public string? RoomId { get; init; }
    public override string ToString() => "ReadChatMessage { payload redacted }";
}

/// <summary>
/// The kinds of line a transcript can hold.
/// </summary>
/// <remarks>
/// <b>Why a string and not an enum.</b> The field travels over the wire and an enum member this client
/// does not know would fail to deserialize the whole message, taking every line with it. A string is
/// read as the closest known kind and an unknown value still renders as ordinary talk.
/// </remarks>
public static class ChatKinds
{
    /// <summary>What one player said to the room.</summary>
    public const string Talk = "talk";

    /// <summary>Server prose: joins, leaves, game notices, rule messages.</summary>
    public const string Status = "status";

    /// <summary>A private line another player sent to this player (<c>WHISPER_FROM</c>).</summary>
    public const string WhisperFrom = "whisper-from";

    /// <summary>A private line this player sent to another player (<c>WHISPER_TO</c>).</summary>
    public const string WhisperTo = "whisper-to";

    /// <summary>A direct answer from the server to this player only (<c>USER_INFO</c>).</summary>
    public const string Info = "info";
}

/// <summary>
/// What a person is on this server, as the server knows it. Sent only for a role somebody holds; a client that does not know the
/// field shows a plain name, which is what it always did.
/// </summary>
public static class ChatRoles
{
    /// <summary>Signed in as one of the accounts the server was started with <c>--operator</c> for. A name alone never gives it.</summary>
    public const string Operator = "operator";
}

/// <summary>One line of a room's transcript.</summary>
/// <param name="Sequence">The room's own ordering number.</param>
/// <param name="SenderName">Who said it; <c>System</c> for a server line.</param>
/// <param name="Text">The words.</param>
/// <param name="SentAt">When the server stamped it.</param>
public sealed record ChatEntry(long Sequence, string SenderName, string Text, DateTimeOffset SentAt)
{
    /// <summary>One of <see cref="ChatKinds"/>. Defaults to ordinary talk, so older senders keep working.</summary>
    public string Kind { get; init; } = ChatKinds.Talk;

    /// <summary>The colour a bridged server asked for, such as <c>YELLOW</c> for a whisper, or null.</summary>
    public string? Color { get; init; }

    /// <summary>A bridged server's turn stamp on a table's chat, such as <c>T3</c>, or null.</summary>
    public string? Turn { get; init; }

    /// <summary>One of <see cref="ChatRoles"/> for a sender who holds a role, else null (not sent).</summary>
    public string? Role { get; init; }

    public override string ToString() => "ChatEntry { payload redacted }";
}

public sealed record ChatStateMessage : ServerMessage
{
    public string? RoomId { get; init; }
    public IReadOnlyList<ChatEntry> Entries { get; init; } = Array.Empty<ChatEntry>();
    public override string ToString() => "ChatStateMessage { payload redacted }";
}

/// <summary>Asks who is online in the main lobby, for the chat's player list.</summary>
public sealed record ListLobbyUsersMessage : ClientMessage
{
    public override string ToString() => "ListLobbyUsersMessage";
}

/// <summary>
/// The players online in the main lobby, as the lobby chat's player list.
/// </summary>
/// <remarks>
/// <b>Names only.</b> The list exists to start a private line, and a name is what a whisper command
/// takes. Ratings and activity are not needed to whisper; sending them would also turn a chat feature
/// into a presence feature with its own privacy question.
/// </remarks>
public sealed record LobbyUsersMessage : ServerMessage
{
    public IReadOnlyList<string> Users { get; init; } = Array.Empty<string>();

    /// <summary>The names in <see cref="Users"/> that belong to the server's operators; null when there are none (not sent).</summary>
    public IReadOnlyList<string>? Operators { get; init; }

    /// <summary>
    /// Whether the server understands a whisper (<c>/w name text</c>).
    /// </summary>
    /// <remarks>
    /// The client draws a Whisper button only when this is true. The own TCGEngine server has no
    /// private channel, so a button there would post the private words to the whole room - the one
    /// failure worse than not offering the button.
    /// </remarks>
    public bool SupportsWhispers { get; init; }

    public override string ToString() => "LobbyUsersMessage { users redacted }";
}

public sealed record ChatAcceptedMessage : ServerMessage
{
    public string? RoomId { get; init; }
    public long Sequence { get; init; }
    public string? Notice { get; init; }
    public override string ToString() => "ChatAcceptedMessage { payload redacted }";
}
