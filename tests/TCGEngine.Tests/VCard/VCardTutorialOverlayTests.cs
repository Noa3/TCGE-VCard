// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// The veil's geometry and its interaction policy: where the light falls, where the panel goes, and where a
/// click still reaches the board.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why these are tested apart from the drawing.</b> The drawing is judged in a rendered run of the lesson;
/// what can be checked here is every decision that has a wrong answer: does the light cover both things a
/// step points at, does the panel cover the thing it explains, does a click reach what the step lights and
/// nothing else. A shader that draws the wrong rectangle is a rendering bug; a plan that returns the wrong
/// rectangle is a bug in the lesson.
/// </para>
/// <para>
/// <b>The case that produced a fix before any test existed.</b> The click-through area was matched to the
/// step's required anchor by list index. A missing anchor shifts every index after it, so the click would
/// have passed through the wrong hole - worse than not passing at all, because the player would act on a
/// control the step never mentioned. It is matched by name now, and the test below keeps it that way.
/// </para>
/// </remarks>
public sealed class VCardTutorialOverlayTests
{
    private static readonly VCardRect Viewport = new(0, 0, 1600, 900);

    private static readonly (float Width, float Height) Panel = (420f, 180f);

    /// <summary>A board where every anchor has a distinct, known rectangle.</summary>
    private static VCardRect? Board(string anchor) => anchor switch
    {
        "Score.Me" => new VCardRect(40, 20, 200, 60),
        "Score.Opponent" => new VCardRect(1360, 20, 200, 60),
        "Hand.Me" => new VCardRect(200, 700, 1200, 180),
        "ActiveSpot.Me" => new VCardRect(600, 400, 180, 240),
        "ActiveSpot.Opponent" => new VCardRect(600, 120, 180, 240),
        "PowerLevel.Me" => new VCardRect(790, 470, 90, 40),
        "MascotSpot.Me" => new VCardRect(400, 400, 160, 200),
        "Backstage.Me.0" => new VCardRect(120, 400, 160, 200),
        "WorldSpot" => new VCardRect(700, 660, 200, 30),
        "EndTurn.Me" => new VCardRect(1400, 820, 180, 60),
        _ => null,
    };

    private static VCardTutorialStep Step(string id) =>
        VCardLessons.All.SelectMany(lesson => lesson.Steps).First(step => step.Id == id);

    [Fact]
    public void ASingleAnchorProducesOneHoleAroundItAndNotACircle()
    {
        var plan = VCardTutorialOverlay.Plan(Step("intro"), Board, Viewport, Panel);

        var hole = Assert.Single(plan.Holes);
        var source = Board("Hand.Me")!.Value;

        // The hole is the control's rectangle, grown so it does not look clipped - not a shape centred on
        // some guessed point.
        Assert.Equal(source.X - VCardTutorialOverlay.HoleMargin, hole.X, 3);
        Assert.Equal(source.Y - VCardTutorialOverlay.HoleMargin, hole.Y, 3);
        Assert.Equal(source.Width + 2 * VCardTutorialOverlay.HoleMargin, hole.Width, 3);
        Assert.Equal(source.Height + 2 * VCardTutorialOverlay.HoleMargin, hole.Height, 3);
        Assert.Empty(plan.MissingAnchors);
    }

    [Fact]
    public void ATwoAnchorStepLightsBothAreasAndOneCircleCouldNotCoverThem()
    {
        // A step that points at the Power Level and the Active Spot: disjoint rectangles.
        var plan = VCardTutorialOverlay.Plan(Step("read-power-level") with { Anchors = ["PowerLevel.Me", "ActiveSpot.Me"] }, Board, Viewport, Panel);

        Assert.Equal(2, plan.Holes.Count);

        var power = plan.Holes[0];
        var active = plan.Holes[1];

        // The Power Level sits inside the Active Spot's column but below it; a bounding box would have lit
        // both and everything between them.
        Assert.False(power.Overlaps(active) && power.IsInside(active) && active.IsInside(power));
        Assert.NotEqual(power, active);
    }

    [Fact]
    public void ThePanelNeverCoversWhatItExplains()
    {
        // Every step, against a board that provides every anchor: the one failure a tutorial cannot recover
        // from is an explanation covering its own subject.
        foreach (var step in VCardTutorial.Steps)
        {
            var plan = VCardTutorialOverlay.Plan(step, Board, Viewport, Panel);

            foreach (var hole in plan.Holes)
                Assert.False(plan.Panel.Overlaps(hole), $"{step.Id}: the panel covers a highlighted area.");

            Assert.True(plan.Panel.IsInside(Viewport), $"{step.Id}: the panel leaves the screen.");
        }
    }

    [Fact]
    public void AReadStepLetsNothingThroughAndAnActOrEventStepOnlyWhatItLights()
    {
        // A Read step is a page: nothing passes through.
        Assert.Empty(VCardTutorialOverlay.Plan(Step("goal"), Board, Viewport, Panel).ClickThrough);

        // An Act step lets the click reach what it lights - the card in the hand AND the spot it goes to. The
        // first policy passed only the spot, and on the real table that locked the learner out of the very
        // card it asked them to play: a card is played by pointing at it in the hand.
        var plan = VCardTutorialOverlay.Plan(Step("evolve"), Board, Viewport, Panel);
        Assert.Equal(plan.Holes, plan.ClickThrough);
        Assert.Equal(2, plan.ClickThrough.Count);

        // The step that ends the turn lights the button that does it, so that passes through too.
        var end = VCardTutorialOverlay.Plan(Step("end-turn"), Board, Viewport, Panel);
        Assert.Equal(end.Holes, end.ClickThrough);
        Assert.Contains(Board("EndTurn.Me")!.Value.Inflate(VCardTutorialOverlay.HoleMargin), end.ClickThrough);

        // Nothing outside a lit area passes, whatever the step.
        foreach (var step in VCardTutorial.Steps)
        {
            var each = VCardTutorialOverlay.Plan(step, Board, Viewport, Panel);
            Assert.All(each.ClickThrough, rect => Assert.Contains(rect, each.Holes));
        }
    }

    [Fact]
    public void AMissingAnchorIsReportedAndDoesNotShiftTheClickThrough()
    {
        // The board cannot supply the hand, so the step's first anchor is missing. The click-through must
        // still be the Active Spot's lit area and not an area for an anchor nobody supplied.
        VCardRect? PartialBoard(string anchor) =>
            anchor == "Hand.Me" ? null : Board(anchor);

        var plan = VCardTutorialOverlay.Plan(Step("evolve"), PartialBoard, Viewport, Panel);

        Assert.Equal(["Hand.Me"], plan.MissingAnchors);
        Assert.Single(plan.Holes);

        var through = Assert.Single(plan.ClickThrough);
        Assert.Equal(plan.Holes[0], through);
    }

    [Fact]
    public void AHoleIsClampedToTheViewportInsteadOfHangingOverTheEdge()
    {
        // A control half off screen: the lit area follows the visible part, so the veil never leaves a gap
        // at the border that looks like a second hole.
        VCardRect? EdgeBoard(string anchor) =>
            anchor == "Score.Me" ? new VCardRect(-30, -20, 100, 60) : Board(anchor);

        var plan = VCardTutorialOverlay.Plan(Step("point"), EdgeBoard, Viewport, Panel);

        var hole = Assert.Single(plan.Holes);
        Assert.True(hole.IsInside(Viewport), $"The hole leaves the viewport: {hole}");
    }

    [Fact]
    public void ThePanelLeavesARunningDownloadFreeButNeverForALitArea()
    {
        // Every step, with something in the way exactly where the panel would stand.
        foreach (var step in VCardTutorial.Steps)
        {
            var alone = VCardTutorialOverlay.Plan(step, Board, Viewport, Panel);
            var dock = new VCardRect(alone.Panel.X + 40, alone.Panel.Y + 40, 200, 60);
            var beside = VCardTutorialOverlay.Plan(step, Board, Viewport, Panel, dock);

            Assert.False(beside.Panel.Overlaps(dock), $"'{step.Id}': the panel stands on the download at {beside.Panel}");
            Assert.True(beside.Panel.IsInside(Viewport));
            Assert.DoesNotContain(beside.Holes, hole => hole.Overlaps(beside.Panel));
        }

        // With no place free of both, the lit areas win and the plan is the one without the download.
        var full = VCardTutorialOverlay.Plan(Step("intro"), Board, Viewport, Panel, Viewport);
        Assert.Equal(VCardTutorialOverlay.Plan(Step("intro"), Board, Viewport, Panel).Panel, full.Panel);
    }

    [Fact]
    public void APanelWithNoFreeSideFallsBackInsideTheViewport()
    {
        // A board that covers nearly everything: no side is free, so the panel takes the bottom edge and
        // stays readable instead of being pushed off screen.
        VCardRect? Crowded(string anchor) => anchor is "Score.Me" or "Score.Opponent"
            ? new VCardRect(0, 0, Viewport.Width, Viewport.Height - 200)
            : Board(anchor);

        var plan = VCardTutorialOverlay.Plan(Step("goal"), Crowded, Viewport, Panel);

        // The panel keeps the size it asked for and stays readable; what the fallback gives up is the
        // preferred side, not the width. An earlier assertion demanded the full viewport width, which was
        // this test's mistake rather than the code's.
        Assert.True(plan.Panel.IsInside(Viewport), $"The panel left the viewport: {plan.Panel}");
        Assert.Equal(Math.Min(Panel.Width, Viewport.Width), plan.Panel.Width, 3);
        Assert.Equal(Math.Min(Panel.Height, Viewport.Height), plan.Panel.Height, 3);
    }

    [Fact]
    public void AHandCardThatHangsOverTheEdgeIsLitWhereItIsSeenAndNotAHiddenPartsHeightAboveIt()
    {
        // Shifted instead of cropped, the light began 116 pixels too high and the visible foot of the card took no click.
        var card = new VCardRect(811, 746, 199, 270);
        var plan = VCardTutorialOverlay.Plan(Step("boost"), anchor => anchor == "Hand.Me" ? card : null, Viewport, Panel);
        var hole = Assert.Single(plan.Holes);
        Assert.Equal(card.Y - VCardTutorialOverlay.HoleMargin, hole.Y, 3);
        Assert.Equal(Viewport.Bottom, hole.Bottom, 3);
        Assert.Equal(hole, Assert.Single(plan.ClickThrough));
        Assert.True(plan.Panel.IsInside(Viewport) && !plan.Panel.Overlaps(hole));
    }

    [Fact]
    public void ThePanelGoesAboveAHandCardWhenAskedToAndBesideItOtherwise()
    {
        var card = new VCardRect(700, 700, 180, 180);
        VCardRect Place(bool above) => VCardTutorialOverlay.Plan(Step("boost"), anchor => anchor == "Hand.Me" ? card : null, Viewport, Panel, above: above).Panel;
        Assert.True(Place(above: true).Bottom <= card.Y);
        Assert.True(Place(above: false).X >= card.Right);
    }
}
