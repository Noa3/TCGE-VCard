// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests;

/// <summary>A player can leave a VCard match at any moment, and a player the server takes out of it has lost it.</summary>
public sealed class VCardConcessionTests
{
    private static MatchEngine Create(string format = "vcard-standard")
    {
        static List<string> Expand(IReadOnlyList<(string Id, int Count)> list) =>
            list.SelectMany(entry => Enumerable.Repeat(entry.Id, entry.Count)).ToList();

        var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            [VCardStarterDecks.WaterId] = Expand(VCardStarterDecks.Water()),
            [VCardStarterDecks.FireId] = Expand(VCardStarterDecks.Fire()),
        };
        var config = new MatchConfig
        {
            Players =
            [
                new PlayerConfig { DisplayName = "Noa", DeckListId = VCardStarterDecks.WaterId },
                new PlayerConfig { DisplayName = "Guest", DeckListId = VCardStarterDecks.FireId },
            ],
            Options = new Dictionary<string, string>(StringComparer.Ordinal) { [VCardRules.FormatKey] = format },
            RulesVersion = VCardRules.Version,
        };
        return new MatchEngine(config, new VCardRules(VCardCatalog.Load(), decks), decks, seed: 20_261_224UL);
    }

    private static MatchOutcome WonAgainst(int loser) => loser == 0 ? MatchOutcome.PlayerBWin : MatchOutcome.PlayerAWin;

    private static void PlayUntil(MatchEngine engine, Func<MatchState, bool> reached)
    {
        for (var step = 0; step < 400 && !reached(engine.State); step++)
        {
            if (engine.State.PendingDecisions.FirstOrDefault() is { } question)
            {
                var options = question.Options.Take(Math.Max(1, question.MinSelections)).Select(option => option.Id).ToArray();
                var answered = engine.SubmitAnswer(new DecisionAnswer(question.Id, options));
                Assert.True(answered.Accepted, answered.Error);
                continue;
            }

            var offer = engine.State.Players.SelectMany(player => engine.ViewFor(player.Id).LegalActions).First();
            var result = engine.Submit(offer.Action);
            Assert.True(result.Accepted, result.Error);
        }

        Assert.True(reached(engine.State), "the match never reached the position this test needs");
    }

    [Theory]
    [InlineData("vcard-quick", 0)]
    [InlineData("vcard-quick", 1)]
    [InlineData("vcard-standard", 0)]
    [InlineData("vcard-standard", 1)]
    public void EitherSeatMayConcedeWhileTheSetupStillAsks(string format, int seat)
    {
        var engine = Create(format);
        Assert.NotEmpty(engine.State.PendingDecisions);

        var result = engine.Submit(new ConcedeAction { Player = new PlayerId(seat) });

        Assert.True(result.Accepted, result.Error);
        Assert.Equal(WonAgainst(seat), engine.Outcome);
        Assert.True(engine.State.Player(new PlayerId(seat)).HasLost);
        Assert.Equal("Conceded", engine.State.Player(new PlayerId(seat)).LossReason);
        Assert.False(engine.State.Player(new PlayerId(1 - seat)).HasLost);
        Assert.False(engine.Submit(new ConcedeAction { Player = new PlayerId(1 - seat) }).Accepted);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ConcedingWorksInAMainPhaseOnEitherSidesTurn(bool own)
    {
        var engine = Create();
        PlayUntil(engine, state => state.Phase == VCardRules.PhaseMain && state.PendingDecisions.Count == 0);
        var active = engine.State.ActivePlayer.Value;
        var loser = own ? active : 1 - active;

        Assert.True(engine.Submit(new ConcedeAction { Player = new PlayerId(loser) }).Accepted);
        Assert.Equal(WonAgainst(loser), engine.Outcome);
    }

    [Fact]
    public void ConcedingIsNotOfferedAsAMoveSoNoBotAndNoButtonOnTheTableTakesIt()
    {
        var engine = Create();
        PlayUntil(engine, state => state.Phase == VCardRules.PhaseMain && state.PendingDecisions.Count == 0);
        Assert.DoesNotContain(engine.State.Players.SelectMany(player => engine.ViewFor(player.Id).LegalActions),
            offer => offer.Action is ConcedeAction);
    }

    /// <summary>The room does this when a player's time runs out or the connection does not come back.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void APlayerTheServerTakesOutHasLostTheMatch(int seat)
    {
        var engine = Create();
        Assert.Null(engine.Outcome);
        engine.Runtime.PlayerLost(new PlayerId(seat), "Ran out of time.");
        Assert.Equal(WonAgainst(seat), engine.Outcome);
    }
}
