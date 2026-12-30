// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Client.Presentation;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client;

/// <summary>
/// The VCard table check's floor half: the rings cards send over the stage's floor, the light under the pointer, and the
/// stage following a beat.
/// </summary>
/// <remarks>
/// <para>
/// <b>A match with motion.</b> The rest of the check runs with reduced motion; this half plays the starter decks from the
/// first view to the first combat with motion on, and compares every card that came to lie on the stage with the rings the
/// stage then has: one at the card's own place, in the colour the table may show. What landed is read from the views here,
/// apart from the client's reading (<see cref="VCardStageLandings"/>).
/// </para>
/// <para>
/// <b>The pointer</b> is moved with real input events; <b>the beat</b> comes from a test clock. The music itself is not part of
/// this check.
/// </para>
/// </remarks>
public partial class VCardTableCheck
{
    private double _beatClock;
    public override void _Process(double delta) => _beatClock += delta;

    private async Task CheckFloor()
    {
        var decks = VCardOffer.DeckLists();
        MatchEngine Fresh() => new(new MatchConfig
        {
            Players =
            [
                new PlayerConfig { DisplayName = UiLocalization.Text("frontend.lesson.player_you"), DeckListId = VCardStarterDecks.WaterId },
                new PlayerConfig { DisplayName = UiLocalization.Text("frontend.lesson.player_opponent"), DeckListId = VCardStarterDecks.FireId },
            ],
            Options = new Dictionary<string, string> { ["format"] = VCardFormat.Standard.Name },
        }, new VCardRules(VCardCatalog.Load(), decks), decks, seed: 70_707UL);
        var engine = Fresh();
        var me = engine.State.Players[0].Id;
        _screen.SetGameFormat(VCardFormat.Standard.Name);
        _screen.SetArtworkGame(VCardOffer.GameId);
        _screen.OnMotionToggled(false); World.SetQuality(2, false);
        ResyncHud(engine.ViewFor(me)); // another match: its score starts again
        await Show(engine.ViewFor(me));
        if (World.VCardStage is not { } stage) { Check(false, "floor: a VCard match draws the VCard stage"); return; }
        var source = stage.BeatSource; stage.BeatSource = null;
        try
        {
            Check(stage.LandingsShown == 0 && Rings(stage).Length == 0, "floor: nothing before this half, with reduced motion, and no first view of a match has sent a ring");
            await CheckFloorPointer(stage);
            await CheckFloorRings(stage, engine, me);
            await CheckFloorBeat(stage);
            await CheckFloorMiddleQuality(stage, me);
            await CheckFloorStandsStill(stage, engine, me);
        }
        finally { stage.BeatSource = source; _screen.OnMotionToggled(true); World.SetQuality(2, true); }
    }

    private static StageWave[] Rings(VCardStage3D stage) => stage.Waves.OfType<StageWave>().Where(ring => ring.End > stage.WaveClock).ToArray();

    /// <summary>Waits until every coin the match threw has left the table and the last ring has faded: coins send rings of their own.</summary>
    private async Task FloorAtRest(VCardStage3D stage)
    {
        var throws = _screen.OutcomeStage;
        for (var frame = 0; frame < 3600 && (frame < 240 || throws.Current is not null || throws.Waiting > 0 || Rings(stage).Length > 0); frame++) await Frames(1);
    }

    private static readonly ZoneKind[] StageZones = [ZoneKind.ActiveSpot, ZoneKind.Backstage, ZoneKind.MascotSlot, ZoneKind.AttachedSupport, ZoneKind.WorldZone];

    private static HashSet<CardInstanceId> OnStage(PlayerView view) =>
        view.Zones.Where(zone => StageZones.Contains(zone.Zone.Kind)).SelectMany(zone => zone.Cards).Select(card => card.Id).ToHashSet();

    private async Task CheckFloorRings(VCardStage3D stage, MatchEngine engine, PlayerId me)
    {
        var last = engine.ViewFor(me); var near = "5fd6ff"; var far = "ff5f93"; var flips = _screen.VCardFlips;
        int played = 0, hidden = 0, foes = 0, elements = 0; var wrong = new List<string>(); var combat = false;
        for (var step = 0; step < 900 && engine.Outcome is null && !combat; step++)
        {
            if (engine.State.PendingDecisions.Count > 0) AnswerFirst(engine, engine.State.PendingDecisions[0]);
            else
            {
                var offers = engine.Rules.GetLegalActions(engine.State, engine.State.PriorityPlayer);
                engine.Submit((offers.FirstOrDefault(offer => offer.Action is not PassPriorityAction and not ConcedeAction) ?? offers[0]).Action);
            }
            var view = engine.ViewFor(me);
            var came = OnStage(view); came.ExceptWith(OnStage(last));
            var points = view.Players.Any(player => player.Score > last.Players.First(old => old.Id == player.Id).Score);
            var moments = stage.CombatMoments;
            // A card that turned face up sends its ring when it lies still, which can be this very frame: only what this view adds counts.
            var running = Rings(stage);
            _screen.Apply(view);
            var now = stage.WaveClock; var rings = Rings(stage).Except(running).Where(ring => ring.Start <= now + .0001 && ring.Start > now - .0001).ToArray();
            var actors = World.GetNode<Node3D>("Cards").GetChildren().OfType<CardActor3D>().ToDictionary(actor => actor.CardId, actor => actor);
            foreach (var id in came)
            {
                var zone = view.Zones.First(entry => entry.Cards.Any(card => card.Id == id)).Zone;
                var card = view.AllKnownCards.FirstOrDefault(known => known.Id == id);
                var shown = view.Zones.First(entry => entry.Zone == zone).Cards.First(entry => entry.Id == id).Revealed && card is not null && !VCardStageCues.IsFaceDown(card);
                var at = actors[id].LandingCenter;
                var ring = rings.Where(entry => new Vector2(entry.At.X, entry.At.Y).DistanceTo(new Vector2(at.X, at.Z)) < .3f).ToArray();
                var tone = !shown ? VCardStageLandings.NeutralTone : VCardElements.Of(VCardElements.ElementOf(card!))?.Glow ?? (at.Z >= 0 ? near : far);
                played++; if (!shown) hidden++; if (zone.Owner != me) foes++; if (shown && VCardElements.ElementOf(card!) is not null) elements++;
                if (!ring.Any(entry => entry.Tone == tone)) wrong.Add($"{id.Value}@{zone.Kind}{zone.Slot} wants {tone}, has {string.Join("/", ring.Select(entry => entry.Tone))}");
                if (played == 1)
                {
                    // As above, without the ring of a card that turned face up just before.
                    var sent = Rings(stage).Except(running).Count();
                    Check(sent == 3, $"floor: a card sends one ring at once and two on the next beats ({sent}, {running.Length} running before)");
                    await Frames(8); await Shot("floor-01-first-ring");
                }
            }
            Check(Rings(stage).Length <= StageWaves.Limit, $"floor: at most {StageWaves.Limit} rings run at a time ({Rings(stage).Length})");
            if (stage.CombatMoments > moments)
            {
                combat = true;
                var clash = rings.Where(ring => MathF.Abs(MathF.Abs(ring.At.Y) - VCardStageLayout.ActiveDepth) < .01f && ring.At.X == 0).ToArray();
                Check(clash.Select(ring => MathF.Sign(ring.At.Y)).Distinct().Count() == 2, $"floor: a combat sends a ring from both live stages ({clash.Length})");
                var wave = Rings(stage).Except(running).Where(ring => ring.Reach > 2 * stage.DeckHalf.X).ToArray();
                Check(wave.Length == (points ? 1 : 0) && (!points || MathF.Sign(wave[0].At.Y) == (stage.LastCombatMoment.Near ? 1 : -1)),
                    $"floor: a point sends one wave over the whole floor from the winner's stage ({wave.Length})");
                await Frames(24); await Shot("floor-02-point");
            }
            else if (!points && !ZonesDiffer(last, view) && rings.Any(ring => !ring.Echo)) wrong.Add($"step {step}: a ring without a card");
            last = view;
            await Frames(2);
            ResyncHud(view);
        }
        Check(wrong.Count == 0, $"floor: every card that comes onto the stage sends its ring from its own place in the colour it may show ({played} cards; wrong: {string.Join("; ", wrong.Take(5))})");
        Check(played >= 8 && hidden >= 2 && foes >= 3 && elements >= 3, $"floor: the match brought cards of both seats, face down and face up ({played} cards, {hidden} face down, {foes} of the opponent, {elements} with an element)");
        Check(combat, "floor: the match reached a combat");
        Check(_screen.VCardFlips - flips is var turned && turned > 0 && stage.RevealsShown == turned, $"floor: every card that turned face up sent a ring once it lay face up ({stage.RevealsShown} of {_screen.VCardFlips - flips})");

        // The same view again, as a language change shows it, and a match joined in the middle.
        await FloorAtRest(stage);
        var before = stage.LandingsShown; var coins = stage.CoinRings;
        _screen.Apply(last); await Frames(2);
        _screen.SetGameFormat(VCardFormat.Standard.Name); _screen.SetArtworkGame(VCardOffer.GameId);
        _screen.Apply(engine.ViewFor(me)); await Frames(2);
        Check(stage.LandingsShown == before && stage.CoinRings == coins && Rings(stage).Length == 0, "floor: the same view again and a match joined in the middle send no ring");
        ResyncHud(last);
    }

    private static bool ZonesDiffer(PlayerView a, PlayerView b)
    {
        static string Places(PlayerView view) => string.Join(" ", view.Zones.Where(zone => StageZones.Contains(zone.Zone.Kind))
            .SelectMany(zone => zone.Cards.Select(card => $"{card.Id.Value}:{zone.Zone.Kind}{zone.Zone.Slot}{card.Revealed}{VCardStageCues.IsFaceDown(view.AllKnownCards.FirstOrDefault(known => known.Id == card.Id))}")).Order());
        return Places(a) != Places(b);
    }

    private Vector2 OnScreen(float x, float z) => _screen.GetGlobalTransformWithCanvas() * (Camera.UnprojectPosition(new Vector3(x, 0, z)) + _screen.GetNode<Control>("Arena").Position);

    private async Task CheckFloorPointer(VCardStage3D stage)
    {
        var free = new Vector2(5.2f, 2.6f);
        await Move(OnScreen(free.X, free.Y)); await Frames(12);
        Check(stage.PointerLight is { At: { } at, Light: 1, Spot: 0 } && at.DistanceTo(free) < .05f, $"floor: the hexagons under the pointer light up where it is ({stage.PointerLight})");
        await Shot("floor-03-pointer");

        var spot = stage.Frames.First(pair => pair.Key.Kind == ZoneKind.Backstage && pair.Value.Position.Z > 0).Key; var place = stage.Frames[spot].Position;
        var lights = stage.SpotLights;
        await Move(OnScreen(place.X, place.Z)); await Frames(20);
        Check(stage.PointerLight is { Light: 1, Spot: 0 }, $"floor: a spot that cannot be chosen gets no stronger light ({stage.PointerLight})");
        stage.SetSpotLights(new Dictionary<ZoneId, SpotLight> { [spot] = SpotLight.Target }); await Frames(20);
        Check(stage.PointerLight.Spot == 1, $"floor: a spot that can be chosen now answers the pointer more strongly ({stage.PointerLight})");
        await Shot("floor-04-spot");
        stage.SetSpotLights(lights);

        foreach (var name in new[] { "Player", "Opponent", "Rail", "Hand" })
        {
            var panel = _screen.GetNode<Control>(name);
            if (!panel.IsVisibleInTree()) { Check(false, $"floor: the {name} panel is there to point at"); continue; }
            await Move(OnScreen(free.X, free.Y)); await Frames(6);
            await Move(name == "Hand" ? panel.GetGlobalRect().GetCenter() with { Y = 885 } : panel.GetGlobalRect().GetCenter()); await Frames(20);
            Check(stage.PointerLight is { At: null, Light: 0 }, $"floor: the pointer over the {name} lights nothing on the floor ({stage.PointerLight})");
        }

        // A hand card carried over the table: the pointer belongs to the hand, the floor answers all the same.
        var held = _screen.GetNode<Control>("Hand").GetGlobalRect().GetCenter() with { Y = 860 };
        await Move(held); await Frames(8);
        void Button(MouseButton button, Vector2 point, bool pressed)
        {
            using var press = new InputEventMouseButton { Position = point, GlobalPosition = point, ButtonIndex = button, Pressed = pressed, ButtonMask = pressed && button == MouseButton.Left ? MouseButtonMask.Left : 0 };
            GetViewport().PushInput(press, true);
        }
        Button(MouseButton.Left, held, true); await Frames(2);
        await Move(OnScreen(free.X, free.Y)); await Frames(20);
        Check(_screen.GetNode<HandController>("Hand").HasActiveGesture && stage.PointerLight is { Light: 1 }, $"floor: a hand card carried over the table lights the floor below ({stage.PointerLight})");
        Button(MouseButton.Right, OnScreen(free.X, free.Y), true); Button(MouseButton.Right, OnScreen(free.X, free.Y), false); Button(MouseButton.Left, OnScreen(free.X, free.Y), false);
        await Frames(4);

        // A finger: its position stays behind when it lets go.
        async Task Touch(bool pressed)
        {
            var point = OnScreen(free.X, free.Y);
            using var motion = new InputEventMouseMotion { Position = point, GlobalPosition = point, Device = (int)InputEvent.DeviceIdEmulation, ButtonMask = pressed ? MouseButtonMask.Left : 0 };
            GetViewport().PushInput(motion, true);
            await Frames(20);
        }
        await Touch(true);
        Check(stage.PointerLight is { Light: 1 }, $"floor: a finger on the table lights the floor ({stage.PointerLight})");
        await Touch(false);
        Check(stage.PointerLight is { At: null, Light: 0 }, $"floor: a finger that let go lights nothing ({stage.PointerLight})");
        await Move(new Vector2(6, 6));
    }

    private async Task CheckFloorBeat(VCardStage3D stage)
    {
        // Every view the match screen shows gives the stage the music's clock again; without one the motion settles in about two seconds.
        stage.BeatSource = null;
        await Frames(240);
        Check(stage.Rhythm is { Lead: 0, AtRest: true }, "beat: without a clock the stage keeps its own calm motion");
        stage.BeatSource = () => new StageBeat(_beatClock * 124 / 60, 124, .8f, .7f, PartyLevel.Show);
        await Frames(150);
        var off = Math.Abs((stage.Rhythm.Position - _beatClock * 124 / 60 + 2) % 4); off = Math.Abs((off + 4) % 4 - 2);
        Check(stage.Rhythm.Lead > .98f && off < .12, $"beat: the stage follows the clock (lead {stage.Rhythm.Lead:0.00}, {off:0.00} beats off)");
        Check(stage.Rhythm.Mood == StageMood.Of(PartyLevel.Show), "beat: the show's level has blended in");
        await Shot("floor-05-show");
        stage.BeatSource = () => new StageBeat(0, 0, 0, 0, PartyLevel.Show);
        await Frames(240);
        Check(stage.Rhythm.AtRest, "beat: at tempo 0 the calm motion is back");
        stage.BeatSource = null;
    }

    private async Task CheckFloorMiddleQuality(VCardStage3D stage, PlayerId me)
    {
        World.SetQuality(1, false); await FloorAtRest(stage);
        stage.Land(new StageLanding(new CardInstanceId(1), VCardRules.ActiveSpot(me), StageWaveSize.Large, "Fire", false), new Vector2(0, 1.78f));
        Check(Rings(stage).Length == 1, $"floor: at the middle quality a card sends one ring ({Rings(stage).Length})");
    }

    /// <summary>Reduced motion and the lowest quality: a floor that stands still, whatever happens on it.</summary>
    private async Task CheckFloorStandsStill(VCardStage3D stage, MatchEngine engine, PlayerId me)
    {
        foreach (var (name, quality, reduced) in new[] { ("reduced motion", 2, true), ("the lowest quality", 0, false) })
        {
            World.SetQuality(quality, reduced);
            stage.BeatSource = () => new StageBeat(_beatClock * 2, 120, 1, 1, PartyLevel.Show);
            var shown = stage.LandingsShown;
            stage.Land(new StageLanding(new CardInstanceId(1), VCardRules.ActiveSpot(me), StageWaveSize.Large, "Fire", false), new Vector2(0, 1.78f));
            stage.Point(true, false); stage.Clash();
            await Move(OnScreen(5.2f, 2.6f)); await Frames(20);
            Check(stage.LandingsShown == shown && Rings(stage).Length == 0 && stage.PointerLight is { At: null, Light: 0 } && stage.Rhythm.AtRest && !stage.IsProcessing(),
                $"floor: with {name} no ring runs, the pointer lights nothing and no beat moves the stage");
        }
        await Move(new Vector2(6, 6));
        stage.BeatSource = null;
    }
}
