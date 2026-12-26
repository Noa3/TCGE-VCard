// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;
using TCGEngine.Server;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// A VCard room started the way a lobby starts it plays the format the room was created with.
/// </summary>
/// <remarks>
/// <para>
/// <b>Found in review, not by a test.</b> The server hands the room's format to the rules as
/// <c>Options["format"]</c> (<c>MatchRoom</c>); <see cref="VCardRules"/> read only its own key
/// <see cref="VCardRules.FormatKey"/> and fell back to Standard, so a "Kurzduell (1 Punkt)" room played to three
/// points while its panel said one, and a Marathon room ended at three while saying five. Every module test passed,
/// because each one set the module's own key - the configurable goal the owner asked for worked everywhere except in a
/// room. This test goes through <see cref="LobbyRegistry"/> and <see cref="MatchRoom"/>, the way a hosted match does.
/// </para>
/// </remarks>
public sealed class VCardRoomFormatTests
{
    private sealed class Sink : ISessionSink
    {
        public void Send(ServerMessage message) { }
    }

    private static VCardRules StartRoom(string format)
    {
        var games = new SpielRegistry();
        Assert.True(VCardOffer.RegisterIn(games, out var registration), registration);
        var registry = new LobbyRegistry(VCardOffer.Pool(), spiele: games);
        var host = registry.CreateSession("Host");
        var guest = registry.CreateSession("Guest");
        host.Sink = new Sink();
        guest.Sink = new Sink();

        var lobby = registry.CreateLobby(host, "VCard", LobbyFormat.Duel, 2, false, false, VCardStarterDecks.WaterId,
            false, 0, 7, false, false, null, out var created, format, 300, 300);
        Assert.True(created is null, created);
        Assert.True(registry.TryJoin(guest, lobby.LobbyId, VCardStarterDecks.FireId, false, null, out _, out var joined), joined);
        Assert.True(registry.TrySetReady(host, true, out var ready), ready);
        Assert.True(registry.TrySetReady(guest, true, out ready), ready);

        var room = registry.GetRoom(lobby.LobbyId)!;
        Assert.True(room.TryStart(host.Id, out var started), started);
        return Assert.IsType<VCardRules>(room.Engine!.Rules);
    }

    [Theory]
    [InlineData("vcard-quick", 1)]
    [InlineData("vcard-standard", 3)]
    [InlineData("vcard-marathon", 5)]
    public void TheRoomPlaysToTheGoalOfTheFormatItWasCreatedWith(string format, int goal)
    {
        var rules = StartRoom(format);
        Assert.Equal(goal, Assert.IsType<VCardScoreSystem>(rules.ScoreSystem).PointsToWin);
    }
}
