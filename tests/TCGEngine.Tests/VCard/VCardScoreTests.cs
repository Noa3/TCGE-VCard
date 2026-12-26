// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// The score, the winning condition, and the format that decides how many points win.
/// </summary>
/// <remarks>
/// <para>
/// <b>These tests exist because three defects made the module look finished while being wrong.</b>
/// The format option was a no-op that always returned Standard, so "one point wins" silently played
/// to three; the score inherited the engine's default life total of 20 lost at zero; and <c>GetOutcome</c> answered
/// "no result" for every state, which meant no match could ever end.
/// </para>
/// <para>
/// <b>What is still missing is the source of points, not the condition.</b> Combat awards them in
/// chapter 7; here the score is set directly so the win condition itself can be measured. A green test
/// here does not mean a match can be won by playing - it means the rule that ends it works.
/// </para>
/// </remarks>
public sealed class VCardScoreTests
{
    private static List<string> Expand(IReadOnlyList<(string Id, int Count)> list)
    {
        var cards = new List<string>();
        foreach (var (id, count) in list)
            for (var copy = 0; copy < count; copy++)
                cards.Add(id);
        return cards;
    }

    private static (MatchEngine Engine, VCardRules Rules) CreateMatch(string? format = null)
    {
        var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            [VCardStarterDecks.WaterId] = Expand(VCardStarterDecks.Water()),
            [VCardStarterDecks.FireId] = Expand(VCardStarterDecks.Fire()),
        };

        // A fixture of later rules: rules version 9's start (no Board Setup, seat 0 first), VCardRules.OpenStartKey.
        var options = new Dictionary<string, string>(StringComparer.Ordinal) { [VCardRules.OpenStartKey] = "true" };
        if (format is not null)
            options[VCardRules.FormatKey] = format;

        var config = new MatchConfig
        {
            Players =
            [
                new PlayerConfig { DisplayName = "Noa", DeckListId = VCardStarterDecks.WaterId },
                new PlayerConfig { DisplayName = "Guest", DeckListId = VCardStarterDecks.FireId },
            ],
            Options = options,
            RulesVersion = VCardRules.Version,
        };

        var rules = new VCardRules(VCardCatalog.Load(), decks);
        return (new MatchEngine(config, rules, decks, seed: 4_242UL), rules);
    }

    [Fact]
    public void PointsStartAtZeroAndArePublic()
    {
        var (engine, rules) = CreateMatch();
        var state = engine.State;

        Assert.Equal("vcard.points", rules.ScoreSystem.Id);
        Assert.Equal("Points", rules.ScoreSystem.DisplayName);
        Assert.True(rules.ScoreSystem.IsPublic);
        Assert.Equal(0, rules.ScoreSystem.StartingScore);

        foreach (var player in state.Players)
            Assert.Equal(0, rules.ScoreSystem.ScoreOf(state, player.Id));

        // The inherited default would have said 20 life - the number this test exists to prevent.
        Assert.NotEqual(20, rules.ScoreSystem.ScoreOf(state, state.Players[0].Id));
    }

    [Fact]
    public void TwoPointsDoNotEndTheMatchAndThreeDo()
    {
        var (engine, rules) = CreateMatch();
        var state = engine.State;
        var first = state.Players[0].Id;

        rules.ScoreSystem.ChangeScore(state, first, 2);
        Assert.Equal(2, rules.ScoreSystem.ScoreOf(state, first));
        Assert.Null(rules.GetOutcome(state));

        rules.ScoreSystem.ChangeScore(state, first, 1);
        Assert.Equal(3, rules.ScoreSystem.ScoreOf(state, first));

        // Rule 7.4.3.2: the player who reached the target is declared the winner.
        Assert.Equal(MatchOutcome.PlayerAWin, rules.GetOutcome(state));
    }

    [Fact]
    public void TheScoreCannotGoBelowZeroOrPastTheTarget()
    {
        var (engine, rules) = CreateMatch();
        var state = engine.State;
        var first = state.Players[0].Id;

        Assert.Equal(0, rules.ScoreSystem.ChangeScore(state, first, -5));
        Assert.Equal(3, rules.ScoreSystem.ChangeScore(state, first, 10));
    }

    [Fact]
    public void TheQuickFormatWinsAtOnePointWhichProvesTheFormatIsRead()
    {
        // The defect this covers: ResolveFormat returned Standard in both branches, so this match
        // would have needed three points and the setting would have been a lie.
        var (engine, rules) = CreateMatch(VCardFormat.Quick.Name);
        var state = engine.State;
        var first = state.Players[0].Id;

        rules.ScoreSystem.ChangeScore(state, first, 1);

        Assert.Equal(1, ((VCardScoreSystem)rules.ScoreSystem).PointsToWin);
        Assert.Equal(MatchOutcome.PlayerAWin, rules.GetOutcome(state));
    }

    [Fact]
    public void TheMarathonFormatNeedsFivePoints()
    {
        var (engine, rules) = CreateMatch(VCardFormat.Marathon.Name);
        var state = engine.State;
        var first = state.Players[0].Id;

        rules.ScoreSystem.ChangeScore(state, first, 3);
        Assert.Null(rules.GetOutcome(state));

        rules.ScoreSystem.ChangeScore(state, first, 2);
        Assert.Equal(MatchOutcome.PlayerAWin, rules.GetOutcome(state));
    }

    [Fact]
    public void AnUnknownFormatIsRefusedInsteadOfSilentlyPlayingStandard()
    {
        var error = Assert.Throws<InvalidOperationException>(() => CreateMatch("two-points"));

        Assert.Contains("two-points", error.Message);
        Assert.Contains("standard", error.Message);
    }

    [Fact]
    public void TheOpponentCannotPassOnTheActiveSeatsTurn()
    {
        var (engine, _) = CreateMatch();
        var state = engine.State;
        var opponent = state.Players.Select(player => player.Id).First(id => id != state.ActivePlayer);

        // The defect this covers: any seat could pass, and the phase walk acts on the active player -
        // so the opponent could end a Main Phase that was not theirs.
        var refused = VCardQuestions.Submit(engine, new PassPriorityAction { Player = opponent });

        Assert.False(refused.Accepted);
        Assert.Contains("Only the active player", refused.Error);
        Assert.Equal(VCardRules.PhaseStartOfTurn, state.Phase);
        Assert.Equal(1, state.TurnNumber);
    }

    [Fact]
    public void ARestoredMatchKeepsTheFormatItStartedWith()
    {
        // The defect this covers: CreateSnapshotRules handed out a rules instance built from the
        // catalogue and the decks alone, so a Quick match (one point) would have resumed at three after a
        // rollback - the score still right and the target wrong, which is a replay that no longer
        // reproduces. The format is carried since version 3; this is the test that says so.
        var (engine, rules) = CreateMatch(VCardFormat.Quick.Name);
        var state = engine.State;
        var first = state.Players[0].Id;

        rules.ScoreSystem.ChangeScore(state, first, 1);
        Assert.Equal(MatchOutcome.PlayerAWin, rules.GetOutcome(state));

        var snapshot = MatchSnapshotter.Capture(engine);
        Assert.True(MatchSnapshotter.TryRestore(engine, snapshot, out var error), error);

        var restored = Assert.IsType<VCardRules>(engine.Rules);
        var restoredScore = Assert.IsType<VCardScoreSystem>(restored.ScoreSystem);

        // One point still wins after the restore, and the point is still on the board.
        Assert.Equal(1, restoredScore.PointsToWin);
        Assert.Equal(1, restoredScore.ScoreOf(engine.State, first));
        Assert.Equal(MatchOutcome.PlayerAWin, restored.GetOutcome(engine.State));
    }

    [Fact]
    public void ADeckIsValidatedAgainstTheNamedFormatAndAnUnknownOneIsRefused()
    {
        var (engine, rules) = CreateMatch();
        var deck = Expand(VCardStarterDecks.Water());

        Assert.Null(rules.ValidateDeckForConfiguration(VCardFormat.Standard.Name, deck));
        Assert.Contains("Unknown VCard format", rules.ValidateDeckForConfiguration("no-such-format", deck));
        Assert.NotNull(engine.State);
    }
}
