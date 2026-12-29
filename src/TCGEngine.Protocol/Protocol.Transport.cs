// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json;
using TCGEngine.Core;

namespace TCGEngine.Server;

/// <summary>
/// The client is still there. Sent every few seconds over a real network, never answered: a socket whose other end vanished
/// (a phone that lost its network) otherwise looks connected to the server for many minutes.
/// </summary>
public sealed record HeartbeatMessage : ClientMessage
{
    public override string ToString() => Redact.Render(this);

    /// <summary>How often a client sends it.</summary>
    public static TimeSpan Every { get; } = TimeSpan.FromSeconds(10);

    /// <summary>How long a server waits for anything from a client that has sent one.</summary>
    public static TimeSpan SilenceLimit { get; } = TimeSpan.FromSeconds(45);
}

/// <summary>What the two ends of a connection agree on about how messages travel.</summary>
public static class WireTransport
{
    /// <summary>
    /// The one version of the messages this build speaks. Both ends must have the same; the converter writes it into every hello and
    /// every welcome, so an end that does not send it is an older one. Raise it when a message changes its meaning.
    /// </summary>
    /// <remarks>2: a view leaves out its card list while that is unchanged (<see cref="KnownCardsSender"/>).</remarks>
    public const int Version = 2;

    /// <summary>
    /// Messages that carry a credential are sent without compression: the size of a compressed message can give away a secret that
    /// stands beside text somebody else chose.
    /// </summary>
    public static bool CarriesSecret(object message) => message is HelloMessage or WelcomeMessage or RejoinLobbyMessage
        or RejoinTokenIssuedMessage or JoinLobbyMessage or CreateLobbyMessage;
}

/// <summary>
/// Leaves the list of known cards out of a view while it is the same as in the view before. The list is more than half of every view
/// and changes only when a card is seen for the first time. One instance belongs to one connection.
/// </summary>
public sealed class KnownCardsSender
{
    private IReadOnlyList<CardView>? _list;
    private byte[]? _sent;

    public ViewMessage Shrink(ViewMessage message)
    {
        if (message.View is not { } view) return message;
        if (!ReferenceEquals(_list, view.AllKnownCards))
        {
            var now = JsonSerializer.SerializeToUtf8Bytes(view.AllKnownCards, WireProtocol.Options);
            var same = _sent is not null && now.AsSpan().SequenceEqual(_sent);
            _list = view.AllKnownCards;
            if (!same) { _sent = now; return message; }
        }
        return message with { KnownCardsUnchanged = true, View = view.WithKnownCards([]) };
    }
}

/// <summary>Puts the list back that <see cref="KnownCardsSender"/> left out. One instance belongs to one connection.</summary>
public sealed class KnownCardsReceiver
{
    private IReadOnlyList<CardView>? _list;

    /// <exception cref="InvalidDataException">The first view of a connection claims to be unchanged.</exception>
    public ServerMessage Restore(ServerMessage message)
    {
        if (message is not ViewMessage { View: { } view } received) return message;
        if (!received.KnownCardsUnchanged) { _list = view.AllKnownCards; return message; }
        return received with
        {
            KnownCardsUnchanged = false,
            View = view.WithKnownCards(_list ?? throw new InvalidDataException("The server left out a card list it never sent.")),
        };
    }
}
