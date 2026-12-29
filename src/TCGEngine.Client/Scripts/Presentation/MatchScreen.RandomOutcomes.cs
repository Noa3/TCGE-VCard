// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Coin flips and die rolls a card or rule made (<see cref="PlayerView.RandomOutcomes"/>), thrown onto the table.
/// </summary>
/// <remarks>
/// <para>
/// <b>Read, never decided.</b> The screen shows what the received views hold and sends nothing. Each outcome is
/// animated once, when it first appears in a view; the first view this screen gets (joining, rejoining, a new
/// viewer) only marks what it already holds as seen. The history drawer lists every outcome.
/// </para>
/// <para>
/// <b>Where.</b> The pieces land in the middle of the play area: the board input region (which already leaves out
/// the hand strip and the side rail) without the duel's crest column on the left. The stage draws above the rendered
/// table and below every panel, so even a long caption cannot cover the prompt card or the hand.
/// </para>
/// </remarks>
public partial class MatchScreen
{
    private RandomOutcomeStage _outcomeStage = null!;
    private readonly RandomOutcomeTracker _outcomeTracker = new();
    private Label? _planeLastRoll;

    internal RandomOutcomeStage OutcomeStage => _outcomeStage;

    private void InitializeRandomOutcomes()
    {
        _outcomeStage = new RandomOutcomeStage { Name = "RandomOutcomes", AreaProvider = OutcomeArea, ObstacleProvider = OutcomeCaptionObstacles,
            ReducedMotion = _world.ReducedMotion };
        AddChild(_outcomeStage);
        _outcomeStage.ThrowLanded += RefreshPlanarLastRoll;
        _outcomeStage.CoinViewProvider = VCardCoinView;
        // Above the rendered table (and the table-mode glow), below the crests, hand, rail and every panel.
        MoveChild(_outcomeStage, GetNode<Control>("BoardInput").GetIndex() + 1);
    }

    /// <summary>Where throws land, in this screen's coordinates.</summary>
    internal Rect2 OutcomeArea()
    {
        var board = GetNode<Control>("BoardInput").GetRect();
        // The board region already leaves out the hand strip and the side rail. The pieces land around its centre -
        // the table's centre line - and never reach its left edge, where a duel keeps its crests and the plaque
        // plaque: five dice span 571 logical pixels and the caption at most 760 (OutcomeOverlaps proves it per table).
        return board.Grow(-8);
    }

    private void ObserveRandomOutcomes(PlayerView? previous, PlayerView view)
    {
        if (previous is not null && previous.Viewer != view.Viewer) { _outcomeTracker.Reset(); _outcomeStage.Clear(); }
        var batch = _outcomeTracker.Observe(view);
        if (!batch.Baseline)
            foreach (var outcome in batch.Fresh)
                _outcomeStage.Enqueue(outcome, RandomOutcomePresentation.Caption(outcome, PlayerName(view, outcome.Who)));
        // The plaque may have been refreshed before these throws were queued; read it again now that they are.
        RefreshPlanarLastRoll();
    }

    private static string PlayerName(PlayerView view, PlayerId id) =>
        view.Players.FirstOrDefault(player => player.Id == id)?.DisplayName ?? UiLocalization.Text("match.stack.player", id.Value + 1);

    /// <summary>The last planar die roll the view holds, or null.</summary>
    internal static RandomOutcomeView? LastPlanarRoll(PlayerView? view, RandomOutcomeStage? stage = null) =>
        view?.RandomOutcomes?.Recent.Where(RandomOutcomePresentation.IsPlanarDie).Where(RandomOutcomePresentation.IsDrawable)
            .Where(outcome => stage is null || !stage.IsUnresolved(outcome.Sequence))
            .OrderBy(outcome => outcome.Sequence).LastOrDefault();

    /// <summary>The plaque names the last planar die result with the same face the thrown die shows.</summary>
    private void RefreshPlanarLastRoll()
    {
        if (_planeLastRoll is null || !IsInstanceValid(_planeLastRoll)) return;
        // A roll still in the air is not named yet: the plaque would give away the face the caption holds back.
    }

    /// <summary>
    /// What the resting throw (pieces and caption) overlaps on screen: the prompt card or rail, a card held in hand,
    /// a seat crest or seat panel, the plaques, the corner buttons. Empty is the goal (rendered geometry).
    /// </summary>
    internal IReadOnlyList<string> OutcomeOverlaps()
    {
        var found = new List<string>();
        if (_outcomeStage.Current is null) return found;
        var mine = _outcomeStage.LandingRects().ToList();
        if (_outcomeStage.CaptionPanel.Visible) mine.Add(_outcomeStage.CaptionPanel.GetRect());
        mine.AddRange(_outcomeStage.WordRects());
        foreach (var (name, other) in OutcomeObstacles())
            if (mine.Any(rect => rect.Intersects(other))) found.Add(name);
        return found;
    }

    /// <summary>Everything drawn above the throw stage, named, in this screen's coordinates.</summary>
    private List<(string Name, Rect2 Rect)> OutcomeObstacles()
    {
        var found = new List<(string, Rect2)>();
        var inverse = GetGlobalTransform().AffineInverse();
        foreach (var name in new[] { "Rail", "Opponent", "Player", "Seats", "Overview", "FocusZoom" })
            if (GetNodeOrNull<Control>(name) is { } control && control.IsVisibleInTree())
            {
                if (name == "Seats") foreach (var seat in _seatPanels.Values.Where(panel => panel.IsVisibleInTree())) found.Add(("seat " + seat.Name, inverse * seat.GetGlobalRect()));
                else found.Add((name, inverse * control.GetGlobalRect()));
            }
        if (_tableBar is { } bar && bar.IsVisibleInTree()) found.Add(("TableBar", inverse * bar.GetGlobalRect()));
        if (FloatingChat() is { } chat && chat.IsVisibleInTree()) found.Add(("PlayerChat", inverse * chat.GetGlobalRect()));
        // The pile captions (Library 47, Graveyard 2, ...) are buttons drawn above the stage.
        foreach (var label in _zonePlacedLabels) found.Add(("zone caption at " + label.Position, label));
        if (_view is { } view)
            foreach (var card in view.AllKnownCards)
                if (_hand.TryGetFaceRect(card.Id, out var held)) found.Add(("hand " + card.Name, inverse * held));
        return found;
    }

    /// <summary>What the throw's caption keeps free; the stage asks whenever it places the caption.</summary>
    private IReadOnlyList<Rect2> OutcomeCaptionObstacles()
    {
        if (!IsInstanceValid(this) || !IsInsideTree()) return Array.Empty<Rect2>();
        var inverse = _outcomeStage.GetTransform().AffineInverse();
        return OutcomeObstacles().Select(obstacle => inverse * obstacle.Rect).ToArray();
    }

    private void UpdateOutcomePreferences()
    {
        if (_outcomeStage is not null && IsInstanceValid(_outcomeStage)) _outcomeStage.ReducedMotion = _world.ReducedMotion;
    }
}
