// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using TCGEngine.Server;

namespace TCGEngine.Tests;

/// <summary>
/// The wire between editions. An edition's application leaves out the message fields of the games it does not
/// carry; the full server sends them, and a full client sends them to an edition's server. Both directions have
/// to read: a field the reader does not know is ignored, and a field the sender left out takes its default.
/// </summary>
/// <remarks>
/// The foreign fields here are made-up names on purpose: the reader's tolerance does not depend on which game a
/// field belongs to, and every edition compiles this file.
/// </remarks>
public sealed class ProtocolToleranceTests
{
    private static readonly JsonSerializerOptions Wire = WireProtocol.Options;

    private static JsonObject WithForeignFields(JsonObject node)
    {
        node["aFlagOfAnotherGame"] = true;
        node["aListOfAnotherGame"] = new JsonArray("first", "second");
        node["anObjectOfAnotherGame"] = new JsonObject { ["level"] = 3, ["names"] = new JsonArray("x") };
        node["aNumberOfAnotherGame"] = 4;
        node["aNullOfAnotherGame"] = null;
        return node;
    }

    private static string Text<T>(T message) => JsonSerializer.Serialize(message, Wire);

    [Fact]
    public void TheWireOptionsDoNotRefuseUnknownMembers()
    {
        Assert.NotEqual(JsonUnmappedMemberHandling.Disallow, Wire.UnmappedMemberHandling);
    }

    [Fact]
    public void AClientMessageWithFieldsOfAnotherGameIsReadWithoutThem()
    {
        ClientMessage[] sent =
        {
            new CreateLobbyMessage { RequestId = "create", Name = "room", MaxPlayers = 2, GameFormat = "some-format", Seed = 7 },
            new ChooseDeckMessage { RequestId = "deck", LobbyId = "lobby", DeckId = "deck-1" },
        };
        foreach (var message in sent)
        {
            var node = WithForeignFields(JsonSerializer.SerializeToNode(message, Wire)!.AsObject());
            var read = JsonSerializer.Deserialize<ClientMessage>(node.ToJsonString(), Wire);
            Assert.NotNull(read);
            Assert.Equal(message.GetType(), read!.GetType());
            Assert.Equal(Text(message), Text(read));
        }
    }

    [Fact]
    public void AServerViewWithFieldsOfAnotherGameIsReadWithoutThem()
    {
        ServerMessage sent = new LobbyStateMessage
        {
            RequestId = "state",
            Lobby = new LobbyView
            {
                LobbyId = "lobby",
                Name = "room",
                GameFormat = "some-format",
                MaxPlayers = 2,
                Seats = new[] { new SeatView { Index = 0, DisplayName = "Alpha", DeckId = "deck-1" }, new SeatView { Index = 1, IsBot = true } },
            },
        };
        var node = WithForeignFields(JsonSerializer.SerializeToNode(sent, Wire)!.AsObject());
        var lobby = node["lobby"]!.AsObject();
        WithForeignFields(lobby);
        foreach (var seat in lobby["seats"]!.AsArray()) WithForeignFields(seat!.AsObject());

        var read = Assert.IsType<LobbyStateMessage>(JsonSerializer.Deserialize<ServerMessage>(node.ToJsonString(), Wire));
        Assert.Equal(Text(sent), Text<ServerMessage>(read));

        var welcome = WithForeignFields(JsonSerializer.SerializeToNode<ServerMessage>(
            new WelcomeMessage { SessionId = "session", DisplayName = "Alpha" }, Wire)!.AsObject());
        var readWelcome = Assert.IsType<WelcomeMessage>(JsonSerializer.Deserialize<ServerMessage>(welcome.ToJsonString(), Wire));
        Assert.Equal("session", readWelcome.SessionId);
    }

    [Fact]
    public void FieldsTheSenderLeftOutTakeTheirDefaults()
    {
        var create = JsonSerializer.Deserialize<ClientMessage>("""{"$type":"CreateLobby","requestId":"create","name":"room"}""", Wire);
        Assert.Equal(Text<ClientMessage>(new CreateLobbyMessage { RequestId = "create", Name = "room" }), Text(create));

        var state = JsonSerializer.Deserialize<ServerMessage>(
            """{"$type":"LobbyState","lobby":{"lobbyId":"lobby","seats":[{"index":1}]}}""", Wire);
        var expected = new LobbyStateMessage { Lobby = new LobbyView { LobbyId = "lobby", Seats = new[] { new SeatView { Index = 1 } } } };
        Assert.Equal(Text<ServerMessage>(expected), Text(state));
    }
}
