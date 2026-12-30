// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Presentation;
using TCGEngine.Core;

namespace TCGEngine.Client;

/// <summary>
/// The VCard table check's points part (<c>--vcard-stage-show=points</c>, with <c>--motion</c>): a real combat of the rules,
/// shown from both seats as a point, as the point that brings a match point and as the last point, then a concession and the
/// one-point format's first point. Each moment is played once to be measured (lengths, nothing told before the blow,
/// nothing left afterwards), once skipped by a key, and with <c>--vcard-shots</c> once more for its picture series.
/// </summary>
public partial class VCardTableCheck
{
    private sealed record Moment(string Name, PlayerView Before, PlayerView After, int Winner, bool Last, (bool Near, bool Far) Call, float Longest);

    private async Task PointsSeries(MatchEngine engine)
    {
        var stage = World.VCardStage!;
        var (mine, theirs) = RealCombat(engine);
        var reduced = World.ReducedMotion;
        var moments = new List<Moment>();
        foreach (var (before, after) in new[] { mine, theirs })
        {
            var side = VCardMoments.Duel(before, after)!.Winner;
            var who = side > 0 ? "won" : "lost";
            var winner = after.Players.Single(player => player.Score > before.Players.Single(old => old.Id == player.Id).Score).Id;
            moments.Add(new($"point-{who}", before, after, side, false, default, reduced ? 1.6f : 3.1f));
            moments.Add(new($"matchpoint-{who}", Scored(before, winner, 1), Scored(after, winner, 1), side, false, side > 0 ? (true, false) : (false, true), reduced ? 2.2f : 3.3f));
            moments.Add(new($"last-{who}", Scored(before, winner, 2), Ended(Scored(after, winner, 2), winner), side, true, default, reduced ? 3.8f : 5.2f));
        }
        var nodes = new List<int>();
        foreach (var moment in moments)
        {
            await Measure(moment, stage);
            await Skip(moment, stage);
            if (_shots is not null) await Series(moment);
            nodes.Add(GetTree().GetNodeCount());
        }
        // The second round of the same six moments finds every picture of the show already built.
        foreach (var moment in moments) await Measure(moment, stage, quiet: true);
        Check(GetTree().GetNodeCount() == nodes[^1], $"points: a second round of moments keeps the node count ({nodes[^1]} -> {GetTree().GetNodeCount()})");

        // A concession has no blow: the short finale, from both seats.
        foreach (var (before, side) in new[] { (mine.Before, -1), (theirs.Before, 1) })
        {
            // The first seat gives up: a defeat in its own view, a victory in the other's.
            var loser = engine.State.Players[0].Id;
            var after = Copy(before, before.Players.Select(player => player with { HasLost = player.Id == loser }).ToList(), MatchOutcome.PlayerBWin);
            await Measure(new($"concede-{(side > 0 ? "won" : "lost")}", before, after, side, true, default, reduced ? 2.4f : 2.5f), stage, concession: true);
            if (_shots is not null) await Series(new($"concede-{(side > 0 ? "won" : "lost")}", before, after, side, true, default, 2.5f));
        }

        // The one-point format: the first point is the last, with its finale and without a match point.
        _screen.SetGameFormat(TCGEngine.Games.VCard.VCardFormat.Quick.Name);
        var first = mine.After.Players.Single(player => player.Score > mine.Before.Players.Single(old => old.Id == player.Id).Score).Id;
        await Measure(new("quick-first", mine.Before, Ended(mine.After, first), VCardMoments.Duel(mine.Before, mine.After)!.Winner, true, default, reduced ? 3.8f : 5.2f), stage);
        _screen.SetGameFormat(TCGEngine.Games.VCard.VCardFormat.Standard.Name);
    }

    /// <summary>Plays on with the rules until a combat gives a point, and returns the views round it for both seats.</summary>
    private static ((PlayerView Before, PlayerView After) Mine, (PlayerView Before, PlayerView After) Theirs) RealCombat(MatchEngine engine)
    {
        var me = engine.State.Players[0].Id; var foe = engine.State.Players[1].Id;
        var before = (Me: engine.ViewFor(me), Foe: engine.ViewFor(foe));
        for (var step = 0; step < 4000 && engine.Outcome is null; step++)
        {
            if (engine.State.PendingDecisions.Count > 0) AnswerFirst(engine, engine.State.PendingDecisions[0]);
            else
            {
                var offers = engine.Rules.GetLegalActions(engine.State, engine.State.PriorityPlayer);
                Submit(engine, (offers.FirstOrDefault(offer => offer.Action is not PassPriorityAction and not ConcedeAction) ?? offers.First(offer => offer.Action is PassPriorityAction)).Action);
            }
            var now = (Me: engine.ViewFor(me), Foe: engine.ViewFor(foe));
            if (VCardMoments.Duel(before.Me, now.Me) is { Winner: not 0 } && now.Me.Outcome is null)
                return ((before.Me, now.Me), (before.Foe, now.Foe));
            before = now;
        }
        throw new InvalidOperationException("points: no combat gave a point");
    }

    /// <summary>The same views with <paramref name="more"/> points more for one seat.</summary>
    private static PlayerView Scored(PlayerView view, PlayerId seat, int more) =>
        Copy(view, view.Players.Select(player => player.Id == seat ? player with { Score = player.Score + more, Life = player.Life + more } : player).ToList(), view.Outcome);

    private static PlayerView Ended(PlayerView view, PlayerId winner) =>
        Copy(view, view.Players.Select(player => player with { HasLost = player.Id != winner }).ToList(),
            winner == view.Players[0].Id ? MatchOutcome.PlayerAWin : MatchOutcome.PlayerBWin);

    /// <summary>A view of the same table with other seats and outcome; a view is no record, so it is copied whole.</summary>
    private static PlayerView Copy(PlayerView view, IReadOnlyList<PlayerViewEntry> players, MatchOutcome? outcome)
    {
        var copy = (PlayerView)typeof(object).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(view, null)!;
        typeof(PlayerView).GetProperty(nameof(PlayerView.Players))!.SetValue(copy, players);
        typeof(PlayerView).GetProperty(nameof(PlayerView.Outcome))!.SetValue(copy, outcome);
        return copy;
    }

    private VCardSeatBadge? Badge(bool near) =>
        _screen.GetNodeOrNull<VBoxContainer>(near ? "Player" : "Opponent")?.GetChildren().OfType<DuelPlayerHud>().FirstOrDefault()?.GetNodeOrNull<VCardSeatBadge>("Crest");

    /// <summary>Shows the view before the moment and waits until the table is at rest.</summary>
    private async Task Before(Moment moment)
    {
        _screen.Apply(moment.Before);
        for (var wait = 0; wait < 900 && (_screen.VCardShowPlaying || !_screen.StageCardsAtRest); wait++) await Frames(1);
        _screen.VCardShow?.Finish();
        await Frames(20);
    }

    private async Task Measure(Moment moment, VCardStage3D stage, bool quiet = false, bool concession = false)
    {
        await Before(moment);
        var name = moment.Name;
        var winnerBadge = Badge(moment.Winner > 0)!; var otherBadge = Badge(moment.Winner < 0)!;
        var shownBefore = winnerBadge.DisplayedScore; var strikes = stage.Strikes;
        var finales = _screen.VCardShow?.FinalesShown ?? 0; var calls = _screen.VCardShow?.CallsShown ?? 0; var flown = _screen.VCardShow?.PointsFlown ?? 0;
        var still = World.ReducedMotion;
        _screen.Apply(moment.After);
        Check(_screen.VCardShow is not null, $"points {name}: the view brings a show");
        var show = _screen.VCardShow!;
        var began = Time.GetTicksMsec(); var told = new List<string>(); var met = false; var lineSeen = false; var callSeen = false; var landedAt = -1f;
        for (var frame = 0; frame < 1200 && _screen.VCardShowPlaying; frame++)
        {
            var age = show.Age; var showing = show.Showing;
            met |= stage.Strikes > strikes || still;
            if (!met && !concession)
            {
                // Before the blow both outcomes look alike: the old number, no flood, no line, no call.
                if (winnerBadge.DisplayedScore != shownBefore) told.Add($"badge {winnerBadge.DisplayedScore} at {age:0.00}");
                if (show.FinaleLine.Length > 0 || show.CallLine.Length > 0) told.Add($"words at {age:0.00}");
                if (stage.FinaleDark > 0) told.Add($"dark at {age:0.00}");
                if (winnerBadge.AtMatchPoint && moment.Call != default) told.Add($"pill at {age:0.00}");
            }
            if (landedAt < 0 && !winnerBadge.HoldingPoint && winnerBadge.DisplayedScore != shownBefore) landedAt = age;
            lineSeen |= show.FinaleLine.Length > 0; callSeen |= show.CallLine.Length > 0;
            await Frames(1);
        }
        var seconds = (Time.GetTicksMsec() - began) / 1000f;
        if (quiet) return;
        Check(told.Count == 0, $"points {name}: nothing tells the result before the blow ({string.Join(", ", told)})");
        Check(!_screen.VCardShowPlaying && seconds <= moment.Longest, $"points {name}: the moment takes {seconds:0.00} s of at most {moment.Longest} s");
        if (!concession)
        {
            Check(stage.Strikes == strikes + (still ? 0 : 1) || still, $"points {name}: the stage answered the blow once ({stage.Strikes - strikes})");
            Check(!winnerBadge.HoldingPoint && winnerBadge.DisplayedScore != shownBefore, $"points {name}: the badge took the point ({shownBefore} -> {winnerBadge.DisplayedScore})");
            if (!still) Check(show.PointsFlown == flown + 1 && landedAt >= 1.7f, $"points {name}: the point flew and landed at {landedAt:0.00} s of the show");
        }
        Check(show.CallsShown == calls + (moment.Call != default ? 1 : 0) && callSeen == (moment.Call != default), $"points {name}: the match point was called {show.CallsShown - calls} times");
        if (moment.Call != default)
            Check(winnerBadge.AtMatchPoint && winnerBadge.MatchPointText.Length > 0 && !otherBadge.AtMatchPoint,
                $"points {name}: the winner's badge says '{winnerBadge.MatchPointText}', the other none");
        Check(show.FinalesShown == finales + (moment.Last ? 1 : 0) && lineSeen == moment.Last, $"points {name}: the finale was shown {show.FinalesShown - finales} times");
        AtRest(name, stage);
        GD.Print($"POINTS: {name} {seconds:0.00} s, landed {landedAt:0.00}, still {still}");
    }

    private async Task Skip(Moment moment, VCardStage3D stage)
    {
        await Before(moment);
        var show = _screen.VCardShow!;
        _screen.Apply(moment.After);
        for (var frame = 0; frame < 600 && _screen.VCardShowPlaying && show.Age < (moment.Last ? 1.0f : .5f); frame++) await Frames(1);
        var at = show.Age;
        using (var key = new InputEventKey { Keycode = Key.Space, PhysicalKeycode = Key.Space, Pressed = true }) GetViewport().PushInput(key);
        await Frames(2);
        Check(!_screen.VCardShowPlaying, $"points {moment.Name}: one key at {at:0.00} s ends the moment");
        var badge = Badge(moment.Winner > 0)!;
        Check(!badge.HoldingPoint, $"points {moment.Name}: after the skip the point is in the badge ({badge.DisplayedScore})");
        AtRest(moment.Name + " skipped", stage);
        using (var key = new InputEventKey { Keycode = Key.Space, PhysicalKeycode = Key.Space, Pressed = false }) GetViewport().PushInput(key);
    }

    /// <summary>Nothing of the show is left on the screen, in the stage or on the camera.</summary>
    private void AtRest(string name, VCardStage3D stage)
    {
        var show = _screen.VCardShow!;
        var shown = show.GetChildren().OfType<CanvasItem>().Where(item => item.Visible).Select(item => item.Name.ToString()).ToArray();
        var camera = _screen.GetNode<SubViewport>("Arena/Viewport").GetCamera3D();
        Check(shown.Length == 0 && stage.FinaleDark == 0 && camera.HOffset == 0 && camera.VOffset == 0 && !Badge(true)!.HoldingPoint && !Badge(false)!.HoldingPoint,
            $"points {name}: nothing is left (shown: {string.Join(", ", shown)}, dark {stage.FinaleDark}, camera {camera.HOffset}/{camera.VOffset})");
    }

    /// <summary>The picture series: a shot at fixed moments of the show, named by its time.</summary>
    private async Task Series(Moment moment)
    {
        await Before(moment);
        var show = _screen.VCardShow!;
        var times = moment.Last
            ? new[] { .5f, .9f, 1.0f, 1.15f, 1.4f, 1.75f, 2.0f, 2.4f, 3.0f, 3.6f, 4.2f }
            : new[] { .5f, .9f, .98f, 1.1f, 1.35f, 1.6f, 1.85f, 2.0f, 2.3f, 2.6f, 2.9f };
        if (World.ReducedMotion) times = [.3f, 1.0f, 1.8f, 2.6f, 3.2f];
        _screen.Apply(moment.After);
        var began = Time.GetTicksMsec();
        foreach (var time in times)
        {
            for (var frame = 0; frame < 900 && _screen.VCardShowPlaying && (World.ReducedMotion ? (Time.GetTicksMsec() - began) / 1000f : show.Age) < time; frame++)
                await Frames(1);
            if (!_screen.VCardShowPlaying) break;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = GetViewport().GetTexture().GetImage();
            image.SavePng(System.IO.Path.Combine(_shots!, $"{moment.Name}-{(int)(time * 100):000}.png"));
        }
        for (var wait = 0; wait < 900 && _screen.VCardShowPlaying; wait++) await Frames(1);
        await Frames(10);
        using (var image = GetViewport().GetTexture().GetImage()) image.SavePng(System.IO.Path.Combine(_shots!, $"{moment.Name}-zz-after.png"));
    }
}
