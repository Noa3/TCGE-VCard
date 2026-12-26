// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Client.Presentation;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client;

/// <summary>
/// The VCard table check's stage half: the live-stage set (stages, Backstage, truss, lamps, podiums, the World's
/// screen, the house), the VCard card back on piles, the opponent's hand and face-down VTubers, and, in a build with
/// other games, that another game's table keeps none of it.
/// </summary>
/// <remarks>
/// <para>
/// <b>A match of its own.</b> The stage half plays the same starter decks and seed as the first half on a fresh engine
/// (both seats with the first non-pass offer, questions answered with the first options), so it depends on nothing the
/// scenarios before it left behind. It looks at the busy stage, at the first combat moment and at the end.
/// </para>
/// <para>
/// <b>Face down is synthetic, on the real screen.</b> No rules send face-down VTubers yet (the Reveal Phase is in the
/// works). The check builds the two views the contract describes from a real busy stage - the owner's, whose cards carry
/// <c>vcard:face-down</c>, and the opponent's, whose references are unrevealed and nameless - and applies them to the
/// real <see cref="MatchScreen"/>; then the cards turn face up again in the next real view.
/// </para>
/// <para>
/// <b>"Covers".</b> A set piece covers a card if it rises above the card's face where their footprints meet (checked in
/// table units), and the pieces that stand up (lamps, truss, audience, pile stands) must keep their projected boxes off
/// every card body and caption on screen.
/// </para>
/// </remarks>
public partial class VCardTableCheck
{
    private ArenaTable World => _screen.GetNode<ArenaTable>("Arena/Viewport/World");
    private Camera3D Camera => World.GetNode<Camera3D>("Camera");

    private async Task CheckStage()
    {
        var decks = VCardOffer.DeckLists();
        var engine = new MatchEngine(new MatchConfig
        {
            Players =
            [
                new PlayerConfig { DisplayName = UiLocalization.Text("frontend.lesson.player_you"), DeckListId = VCardStarterDecks.WaterId },
                new PlayerConfig { DisplayName = UiLocalization.Text("frontend.lesson.player_opponent"), DeckListId = VCardStarterDecks.FireId },
            ],
            Options = new Dictionary<string, string> { ["format"] = VCardFormat.Standard.Name },
        }, new VCardRules(VCardCatalog.Load(), decks), decks, seed: 70_707UL);
        var me = engine.State.Players[0].Id; var foe = engine.State.Players[1].Id;
        _screen.SetGameFormat(VCardFormat.Standard.Name);
        _screen.SetArtworkGame(VCardOffer.GameId);

        await Show(engine.ViewFor(me));
        await Shot("stage-01-opening");
        var stage = World.VCardStage;
        Check(stage is not null && stage.IsVisibleInTree(), "stage: a VCard match draws the VCard stage");
        if (stage is null) return;
        CheckSetPresent(stage);
        CheckNoBorrowedSet("stage opening");

        PlayerView? busy = null; var combatSeen = false;
        for (var step = 0; step < 900 && engine.Outcome is null; step++)
        {
            if (engine.State.PendingDecisions.Count > 0) { AnswerFirst(engine, engine.State.PendingDecisions[0]); continue; }
            // The seat with priority acts: since rules 10 the opponent can hold it in a Queue (4.6.5) while the turn is not theirs.
            var offers = engine.Rules.GetLegalActions(engine.State, engine.State.PriorityPlayer);
            var chosen = offers.FirstOrDefault(offer => offer.Action is not PassPriorityAction and not ConcedeAction) ?? offers[0];
            if (!engine.Submit(chosen.Action).Accepted) throw new InvalidOperationException($"The rules refused '{chosen.Label}'");
            var view = engine.ViewFor(me);
            // Without a question: a shelf of cards to choose from would lie over the stage that is looked at here.
            if (busy is null && view.PendingDecisions.Count == 0 && BackstageCount(view, me) >= 3 && BackstageCount(view, foe) >= 3 && Occupied(view, me, ZoneKind.MascotSlot))
            {
                busy = view;
                await Show(view);
                await Shot("stage-02-busy");
                CheckSetUnderSpots(stage, view, me, foe, "busy stage");
                CheckNothingCovers(stage, "busy stage");
                CheckLightsFollowView(stage, view, me, foe, "busy stage");
                CheckBacks(me, foe, "busy stage");
                await CheckFaceDown(view, me, foe);
            }
            if (!combatSeen && busy is not null)
            {
                var moments = stage.CombatMoments;
                _screen.Apply(view);
                await Frames(5);
                ResyncHud(view); // VCardTableCheck.Hud: this view reached the badges outside Show.
                if (stage.CombatMoments > moments)
                {
                    combatSeen = true;
                    await Shot("stage-03-combat");
                    var winner = view.Players.OrderByDescending(player => player.Score).First().Id;
                    var (near, far) = stage.LastCombatMoment;
                    Check(near || far, $"stage: a round's combat lights a stage (near {near}, far {far}, winner seat {winner.Value})");
                    Check(near == (winner == me) || near && far, "stage: the combat moment lights the winner's stage (both on a complete tie)");
                    await Frames(25);
                }
            }
        }
        Check(busy is not null, "stage: the stage half's match filled both Backstage rows to judge the set");
        Check(combatSeen, "stage: the stage half's match reached a combat and the stage showed the moment");
        var last = engine.ViewFor(me);
        await Show(last);
        await Shot("stage-06-end");
        CheckSetUnderSpots(stage, last, me, foe, "end");
        CheckNothingCovers(stage, "end");
        CheckLightsFollowView(stage, last, me, foe, "end");
        CheckBacks(me, foe, "end");
        CheckNoBorrowedSet("end");
    }

    // ------------------------------------------------------------------ the set

    private static readonly string[] Pieces =
    [
        "LiveStage_Near", "LiveStage_Far", "Truss_Near", "Truss_Far", "Podium_Near", "Podium_Far", "WorldScreen",
        "Audience_Front_Left_1", "Audience_Front_Right_1", "Audience_Middle_Left", "Audience_Middle_Right", "Audience_Front_FarEnd_1", "Audience_Front_NearEnd_1",
        "House_Left", "House_Right", "Barricade_Near", "Barricade_Far", "RigHeads",
        "Lamp_Near_1", "Lamp_Near_2", "Lamp_Near_3", "Lamp_Near_4", "Lamp_Far_1", "Lamp_Far_2", "Lamp_Far_3", "Lamp_Far_4",
    ];

    private void CheckSetPresent(VCardStage3D stage)
    {
        var missing = Pieces.Where(name => !stage.SetPieces.TryGetValue(name, out var piece) || !piece.IsVisibleInTree()).ToArray();
        Check(missing.Length == 0, $"stage: every set piece is there and visible ({Pieces.Length}; missing: {string.Join(", ", missing)})");
        // The duel housing of another table is gone from the VCard stage: no platform, no housing bars, no rim lights.
        var borrowed = stage.FindChildren("*", "", true, false).Select(node => node.Name.ToString())
            .Where(name => name is "Platform" || name.StartsWith("EdgeHousing", StringComparison.Ordinal) || name.StartsWith("EndHousing", StringComparison.Ordinal)
                || name.StartsWith("SideLight", StringComparison.Ordinal) || name.StartsWith("EndLight", StringComparison.Ordinal)).ToArray();
        Check(borrowed.Length == 0, $"stage: the borrowed duel housing is gone from the VCard stage ({string.Join(", ", borrowed)})");
    }

    /// <summary>The pieces lie under their spots: read from the cards the screen placed, not from the layout's numbers.</summary>
    private void CheckSetUnderSpots(VCardStage3D stage, PlayerView view, PlayerId me, PlayerId foe, string moment)
    {
        var actors = World.GetNode<Node3D>("Cards").GetChildren().OfType<CardActor3D>().Where(actor => actor.IsVisibleInTree())
            .ToDictionary(actor => actor.CardId, actor => actor);
        Vector2 Floor(CardActor3D actor) => new(actor.GlobalPosition.X, actor.GlobalPosition.Z);
        // Where the piece really stands (its drawn geometry), not where the layout meant it to.
        bool Under(string piece, CardActor3D actor) => Footprint(stage, piece) is { } area && area.Grow(.01f).HasPoint(Floor(actor));
        foreach (var (owner, name) in new[] { (me, "Near"), (foe, "Far") })
        {
            foreach (var zone in view.Zones.Where(zone => zone.Zone.Owner == owner))
                foreach (var card in zone.Cards)
                {
                    if (!actors.TryGetValue(card.Id, out var actor)) continue;
                    var piece = zone.Zone.Kind switch
                    {
                        // An Ally under a Backstage VTuber (slot 1 + k) lies in the wings with its host, not on the stage.
                        ZoneKind.ActiveSpot => "LiveStage_" + name,
                        ZoneKind.AttachedSupport when zone.Zone.Slot == 0 => "LiveStage_" + name,
                        ZoneKind.MascotSlot => "Podium_" + name,
                        _ => null,
                    };
                    if (piece is null) continue;
                    Check(Under(piece, actor) && actor.GlobalPosition.Y >= SetTop(stage, piece) - .001f,
                        $"{moment}: seat {owner.Value}'s {zone.Zone.Kind} card stands on {piece} ({Floor(actor)}, base {actor.GlobalPosition.Y:0.00})");
                }
            // The Backstage lies behind the truss, the truss behind the stage: depth from the middle line grows.
            if (Footprint(stage, "LiveStage_" + name) is not { } stageArea || Footprint(stage, "Truss_" + name) is not { } truss)
            {
                Check(false, $"{moment}: seat {owner.Value}'s live stage and truss are registered set pieces");
                continue;
            }
            var stageBack = name == "Near" ? stageArea.End.Y : -stageArea.Position.Y;
            var trussMid = MathF.Abs(truss.GetCenter().Y);
            var backstage = view.Zones.Where(zone => zone.Zone.Owner == owner && zone.Zone.Kind == ZoneKind.Backstage)
                .SelectMany(zone => zone.Cards).Where(card => actors.ContainsKey(card.Id)).Select(card => MathF.Abs(actors[card.Id].GlobalPosition.Z)).ToArray();
            Check(stageBack < trussMid && backstage.All(depth => depth > trussMid + .3f),
                $"{moment}: seat {owner.Value}'s truss runs between its live stage and its Backstage (stage back {stageBack:0.00}, truss {trussMid:0.00}, Backstage {string.Join(" ", backstage.Select(d => d.ToString("0.00")))})");
        }
        var world = view.Zones.FirstOrDefault(zone => zone.Zone.Kind == ZoneKind.WorldZone)?.Cards.FirstOrDefault();
        if (world is not null && actors.TryGetValue(world.Id, out var worldActor))
            Check(Under("WorldScreen", worldActor), $"{moment}: the World card lies on the LED screen ({Floor(worldActor)})");
        // The screen and the podiums lie where their spots are even while empty: the frames say where the spots are.
        foreach (var (id, frame) in stage.Frames)
        {
            if (id.Kind == ZoneKind.Backstage)
            {
                // Each slot's dressing-room lamp stands right beside it, on its owner's left (the screen's left for the
                // viewer, the right across the table).
                var near = id.Owner == me;
                var lamp = Footprint(stage, $"Lamp_{(near ? "Near" : "Far")}_{id.Slot + 1}");
                var offset = lamp is { } box ? box.GetCenter().X - frame.GlobalPosition.X : float.NaN;
                Check(lamp is { } found && MathF.Abs(found.GetCenter().Y - frame.GlobalPosition.Z) < .1f
                        && MathF.Abs(offset) is > .8f and < 1.2f && MathF.Sign(offset) == (near ? -1 : 1),
                    $"{moment}: seat {id.Owner?.Value}'s Backstage {id.Slot + 1} has its lamp beside it on its owner's left (offset {offset:0.00})");
            }
            var piece = id.Kind switch
            {
                ZoneKind.WorldZone => "WorldScreen",
                ZoneKind.MascotSlot => "Podium_" + (id.Owner == me ? "Near" : "Far"),
                ZoneKind.ActiveSpot => "LiveStage_" + (id.Owner == me ? "Near" : "Far"),
                _ => null,
            };
            if (piece is null) continue;
            var at = new Vector2(frame.GlobalPosition.X, frame.GlobalPosition.Z);
            Check(Footprint(stage, piece) is { } under && under.HasPoint(at) && frame.GlobalPosition.Y > SetTop(stage, piece),
                $"{moment}: the {id.Kind} frame of seat {id.Owner?.Value.ToString() ?? "-"} lies on top of {piece}");
        }
    }

    /// <summary>The floor area a set piece's drawn geometry covers (x across, y towards the viewer), or null when it is missing.</summary>
    private static Rect2? Footprint(VCardStage3D stage, string piece)
    {
        if (!stage.SetPieces.TryGetValue(piece, out var node)) return null;
        Rect2? result = null;
        foreach (var mesh in (node is GeometryInstance3D self ? new[] { self } : Array.Empty<GeometryInstance3D>())
                     .Concat(node.FindChildren("*", "GeometryInstance3D", true, false).OfType<GeometryInstance3D>()))
        {
            var box = mesh.GlobalTransform * mesh.GetAabb();
            var area = new Rect2(box.Position.X, box.Position.Z, box.Size.X, box.Size.Z);
            result = result is { } sum ? sum.Merge(area) : area;
        }
        return result;
    }

    private static float SetTop(VCardStage3D stage, string piece) =>
        stage.SetPieces.TryGetValue(piece, out var node) && node is GeometryInstance3D geometry ? (geometry.GlobalTransform * geometry.GetAabb()).End.Y : float.MaxValue;

    /// <summary>No set piece rises over a card's face where they meet, and the standing pieces keep off cards and captions on screen.</summary>
    private void CheckNothingCovers(VCardStage3D stage, string moment)
    {
        var actors = World.GetNode<Node3D>("Cards").GetChildren().OfType<CardActor3D>().Where(actor => actor.IsVisibleInTree()).ToArray();
        // An audience block is one MultiMesh whose box spans many rows; its places are checked one by one below.
        var meshes = stage.GetNode("Set").FindChildren("*", "GeometryInstance3D", true, false).OfType<GeometryInstance3D>()
            .Where(mesh => mesh.IsVisibleInTree() && mesh is not MultiMeshInstance3D).ToArray();
        var covering = new List<string>();
        foreach (var actor in actors)
        {
            var corners = actor.HitCorners.Select(corner => actor.ToGlobal(corner)).ToArray();
            var foot = new Rect2(corners.Min(c => c.X), corners.Min(c => c.Z), 0, 0).Expand(new Vector2(corners.Max(c => c.X), corners.Max(c => c.Z)));
            var face = actor.GlobalPosition.Y + .058f * actor.Scale.Y;
            foreach (var mesh in meshes)
            {
                var box = mesh.GlobalTransform * mesh.GetAabb();
                var area = new Rect2(box.Position.X, box.Position.Z, box.Size.X, box.Size.Z);
                if (area.Intersects(foot) && box.End.Y > face) covering.Add($"{PieceName(mesh)} over {actor.CardId.Value}");
            }
        }
        Check(covering.Count == 0, $"{moment}: no set piece rises over a card's face ({covering.Count}: {string.Join(", ", covering.Distinct().Take(6))})");
        // Everybody in the house stands clear of the cards: past the widest card at the sides or the deepest one at the ends.
        var widest = actors.Max(actor => actor.HitCorners.Max(corner => MathF.Abs(actor.ToGlobal(corner).X)));
        var deepest = actors.Max(actor => actor.HitCorners.Max(corner => MathF.Abs(actor.ToGlobal(corner).Z)));
        var people = 0; var inside = new List<string>();
        foreach (var (name, piece) in stage.SetPieces)
        {
            if (piece is not MultiMeshInstance3D { Multimesh: { } crowd } || !(name.StartsWith("Audience_", StringComparison.Ordinal) || name.StartsWith("RigHeads", StringComparison.Ordinal))) continue;
            for (var i = 0; i < crowd.InstanceCount; i++)
            {
                var at = (piece.GlobalTransform * crowd.GetInstanceTransform(i)).Origin; people++;
                if (MathF.Abs(at.X) - .2f <= widest && MathF.Abs(at.Z) - .2f <= deepest) inside.Add($"{name}[{i}] at {at.X:0.0}, {at.Z:0.0}");
            }
        }
        Check(people > 200 && inside.Count == 0, $"{moment}: the audience and the light rig stand outside every card ({people} places round {widest:0.00} x {deepest:0.00}; inside: {string.Join(", ", inside.Take(4))})");

        // The standing pieces, projected: off every card body and every spot caption on screen.
        var bodies = _screen.TableCardsOnScreen().Where(entry => !entry["hand"].AsBool()).Select(entry => entry["rect"].AsRect2()).ToArray();
        var captions = _screen.GetNode<Control>("FieldLabels").GetChildren().OfType<Label>().Where(label => label.Visible && label.Text.Length > 0)
            .Select(label => label.GetGlobalRect()).ToArray();
        var standing = stage.SetPieces.Where(pair => pair.Key.StartsWith("Lamp_", StringComparison.Ordinal)).Select(pair => (pair.Key, Rect: Projected(pair.Value)))
            .Where(pair => pair.Rect.HasValue).ToArray();
        var hits = standing.Where(piece => bodies.Any(body => body.Intersects(piece.Rect!.Value))).Select(piece => piece.Key).ToArray();
        Check(hits.Length == 0, $"{moment}: the dressing-room lamps stand beside the Backstage cards, not over them ({string.Join(", ", hits)})");
        var captionHits = standing.Where(piece => captions.Any(caption => caption.Intersects(piece.Rect!.Value))).Select(piece => piece.Key).ToArray();
        Check(captionHits.Length == 0, $"{moment}: no lamp stands in a spot caption ({string.Join(", ", captionHits)})");
        var stands = World.GetNode<TabletopZones3D>("TabletopZones").Piles.Values
            .Select(pile => pile.GetNodeOrNull<Node3D>(TabletopZones3D.VCardStandName)).OfType<Node3D>().Select(Projected).OfType<Rect2>().ToArray();
        var standHits = stands.Count(stand => bodies.Any(body => body.Intersects(stand)));
        Check(standHits == 0, $"{moment}: the pile stands keep off the field cards ({standHits})");
    }

    private static string PieceName(Node node)
    {
        for (var current = node; current is not null; current = current.GetParent())
            if (current.GetParent()?.Name == "Set") return current.Name;
        return node.Name;
    }

    /// <summary>The screen rectangle a node's visible geometry projects to, or null when nothing of it is in front of the camera.</summary>
    private Rect2? Projected(Node3D node)
    {
        var area = _screen.GetNode<Control>("Arena").Position;
        Rect2? result = null;
        IEnumerable<GeometryInstance3D> Meshes() => (node is GeometryInstance3D self ? new[] { self } : Array.Empty<GeometryInstance3D>())
            .Concat(node.FindChildren("*", "GeometryInstance3D", true, false).OfType<GeometryInstance3D>()).Where(mesh => mesh.IsVisibleInTree());
        foreach (var mesh in Meshes())
        {
            var box = mesh.GlobalTransform * mesh.GetAabb();
            for (var i = 0; i < 8; i++)
            {
                var corner = box.GetEndpoint(i);
                if (Camera.IsPositionBehind(corner)) continue;
                var point = Camera.UnprojectPosition(corner) + area;
                result = result is { } rect ? rect.Expand(point) : new Rect2(point, Vector2.Zero);
            }
        }
        return result;
    }

    /// <summary>Turn, lamps and Backstage read from the view.</summary>
    private void CheckLightsFollowView(VCardStage3D stage, PlayerView view, PlayerId me, PlayerId foe, string moment)
    {
        Check(stage.NearStageLit == (view.ActivePlayer == me),
            $"{moment}: the stage of the seat whose turn it is is lit (near lit {stage.NearStageLit}, active seat {view.ActivePlayer.Value})");
        foreach (var (owner, side) in new[] { (me, 1), (foe, -1) })
        {
            var taken = VCardStageCues.BackstageTaken(view, owner);
            var lit = Enumerable.Range(0, VCardStageLayout.BackstageSlots).Select(slot => stage.LampLit(side, slot)).ToArray();
            Check(taken.SequenceEqual(lit), $"{moment}: seat {owner.Value}'s dressing-room lamps are on exactly where a VTuber waits ({string.Join("", taken.Select(t => t ? 1 : 0))} / {string.Join("", lit.Select(l => l ? 1 : 0))})");
        }
    }

    // ------------------------------------------------------------------ backs

    private void CheckBacks(PlayerId me, PlayerId foe, string moment)
    {
        var zones = World.GetNode<TabletopZones3D>("TabletopZones");
        foreach (var (id, pile) in zones.Piles)
        {
            var stand = pile.GetNodeOrNull<Node3D>(TabletopZones3D.VCardStandName);
            Check(stand is { Visible: true } && pile.GetNodeOrNull<Node3D>("ObsidianPedestal") is not { Visible: true },
                $"{moment}: seat {id.Owner?.Value}'s {id.Kind} stands on its VCard stand, not on the stone pedestal");
            var face = pile.GetNode<CardActor3D>("Face");
            if (!face.Visible || face.IsRevealed) continue;
            var texture = (face.FaceGeometry.MaterialOverride as StandardMaterial3D)?.AlbedoTexture;
            var tone = VCardCardBack.ToneOf(texture);
            var wanted = id.Owner == me ? VCardBackTone.Near : VCardBackTone.Far;
            Check(tone == wanted, $"{moment}: seat {id.Owner?.Value}'s {id.Kind} shows the VCard back in its seat's colour ({tone?.ToString() ?? "another back"})");
        }
        var hands = World.GetNode<OpponentHands3D>("OpponentHands");
        var fan = hands.GetNodeOrNull<Node3D>("Player" + foe.Value);
        var backs = fan?.GetChildren().OfType<MeshInstance3D>().Select(mesh => (mesh.MaterialOverride as StandardMaterial3D)?.AlbedoTexture).ToArray() ?? [];
        Check(hands.ShowsVCardBack(foe) && backs.Length > 0 && backs.All(texture => VCardCardBack.ToneOf(texture) == VCardBackTone.Far),
            $"{moment}: the opponent's hand shows the VCard back in the far seat's colour ({backs.Length} cards)");
    }

    // ------------------------------------------------------------------ face down

    private async Task CheckFaceDown(PlayerView real, PlayerId me, PlayerId foe)
    {
        CardRefView? First(PlayerId owner, ZoneKind kind) =>
            real.Zones.Where(zone => zone.Zone.Owner == owner && zone.Zone.Kind == kind).OrderBy(zone => zone.Zone.Slot).SelectMany(zone => zone.Cards).FirstOrDefault();
        var mine = new[] { First(me, ZoneKind.ActiveSpot), First(me, ZoneKind.Backstage) }.OfType<CardRefView>().Select(card => card.Id).ToHashSet();
        var theirs = new[] { First(foe, ZoneKind.ActiveSpot), First(foe, ZoneKind.Backstage) }.OfType<CardRefView>().Select(card => card.Id).ToHashSet();
        Check(mine.Count == 2 && theirs.Count == 2, "face down: the busy stage has an Active and a Backstage VTuber on both seats to turn face down");
        // The owner's view: the same references, the cards with the keyword. The opponent's: nameless, unrevealed, unknown.
        var zones = real.Zones.Select(zone => zone with
        {
            Cards = zone.Cards.Select(card => theirs.Contains(card.Id) ? card with { Name = null, Revealed = false } : card).ToArray(),
        }).ToArray();
        var known = real.AllKnownCards.Where(card => !theirs.Contains(card.Id))
            .Select(card => mine.Contains(card.Id) ? card with { Keywords = card.Keywords.Append(VCardStageCues.FaceDownKeyword).ToArray() } : card).ToArray();
        var faceDown = CopyOf(real, zones, known);
        var flipsBefore = _screen.VCardFlips;
        await Show(faceDown);
        await Shot("stage-04-face-down");

        Check(_screen.UsesFieldSlots, "face down: unrevealed cards on the stage keep the stage layout (VCardStageLayout placed them)");
        var bodies = _screen.TableCardsOnScreen().Where(entry => !entry["hand"].AsBool())
            .ToDictionary(entry => new CardInstanceId((int)entry["id"].AsInt64()), entry => entry);
        var actors = World.GetNode<Node3D>("Cards").GetChildren().OfType<CardActor3D>().ToDictionary(actor => actor.CardId, actor => actor);
        foreach (var id in mine.Concat(theirs))
        {
            var own = mine.Contains(id);
            var who = own ? "own" : "opponent's";
            Check(bodies.ContainsKey(id) && actors.TryGetValue(id, out var actor) && !actor.IsRevealed
                    && actor.FaceSurface.BackArtworkPath == VCardCardBack.ArtworkPath && actor.FaceSurface.Card is null,
                $"face down: the {who} face-down VTuber {id.Value} lies in its spot showing the VCard back, no face drawn");
            var marked = actors.TryGetValue(id, out var holder) && holder.GetNodeOrNull<Node3D>(VCardStage3D.FaceDownMarkName) is { } mark && mark.IsVisibleInTree();
            Check(marked == own, $"face down: the {who} face-down VTuber {(own ? "carries" : "carries no")} the owner's eye mark");
            Check(_screen.VCardFaceDown.TryGetValue(id, out var knows) && knows == own,
                $"face down: the screen counts the {who} VTuber {id.Value} as face down, {(own ? "known to its owner" : "unknown")}");
            Check(!own || bodies[id]["name"].AsString().Length > 0 == known.Any(card => card.Id == id),
                $"face down: the owner still knows the card behind the back ({id.Value})");
            Check(own || bodies.TryGetValue(id, out var entry) && entry["name"].AsString().Length == 0,
                $"face down: the opponent's face-down VTuber {id.Value} gives no name away");
        }

        // The owner peeks: hovering the own face-down Active previews the card; the opponent's shows no card.
        var preview = _screen.GetNode<PanelContainer>("CardPreview");
        var ownActive = mine.First(); var theirActive = theirs.First();
        await Move(bodies[ownActive]["rect"].AsRect2().GetCenter());
        await Frames(6);
        var heading = preview.GetNode<Label>("Content/Details/Heading").Text;
        var ownName = known.First(card => card.Id == ownActive).Name;
        Check(preview.Visible && heading == ownName, $"face down: hovering an own face-down VTuber peeks at it (preview '{heading}', card '{ownName}')");
        await Shot("stage-04b-peek");
        await Move(bodies[theirActive]["rect"].AsRect2().GetCenter());
        await Frames(6);
        var theirName = real.AllKnownCards.First(card => card.Id == theirActive).Name;
        Check(!preview.Visible || preview.GetNode<Label>("Content/Details/Heading").Text != theirName,
            "face down: hovering the opponent's face-down VTuber shows nothing of the card");
        await Move(new Vector2(6, 6));

        // Face up again in the next real view: each of the four flips.
        _screen.Apply(real);
        await Frames(8);
        ResyncHud(real); // VCardTableCheck.Hud: this view reached the badges outside Show.
        await Shot("stage-05-flip");
        await Frames(30);
        Check(_screen.VCardFlips - flipsBefore == mine.Count + theirs.Count,
            $"face down: every face-down VTuber flips when it turns face up ({_screen.VCardFlips - flipsBefore} of {mine.Count + theirs.Count})");
        Check(mine.Concat(theirs).All(id => actors.TryGetValue(id, out var actor) && actor.IsRevealed
                && actor.GetNodeOrNull<Node3D>(VCardStage3D.FaceDownMarkName) is null && actor.CombatPose.IsEqualApprox(Transform3D.Identity)),
            "face down: turned face up, the cards show their faces, lose the mark and lie flat again");
    }

    /// <summary>A view like <paramref name="view"/> with other zones and known cards; everything else as received.</summary>
    private static PlayerView CopyOf(PlayerView view, IReadOnlyList<ZoneView> zones, IReadOnlyList<CardView> known) => new()
    {
        Viewer = view.Viewer, TurnNumber = view.TurnNumber, Phase = view.Phase, PhaseStep = view.PhaseStep, ActivePlayer = view.ActivePlayer,
        PriorityPlayer = view.PriorityPlayer, RequiredActionPlayer = view.RequiredActionPlayer, Players = view.Players, Opponents = view.Opponents,
        Zones = zones, Stack = view.Stack, AllKnownCards = known, InspectableCards = view.InspectableCards, PendingDecisions = view.PendingDecisions,
        LegalActions = view.LegalActions, Outcome = view.Outcome, CardDamage = view.CardDamage, LifeGains = view.LifeGains,
        PlayerDamage = view.PlayerDamage, Log = view.Log, LogOffset = view.LogOffset, Score = view.Score,
    };

    // ------------------------------------------------------------------ other tables

    /// <summary>Nothing of another game's set stands in a VCard match.</summary>
    private void CheckNoBorrowedSet(string moment)
    {
        var world = World;
        var borrowed = new[] { "DuelStage", "DuelCorners", "Base", "Surface", "Dressing", "StoneSurround", "CourtStoneLips", "SharedPlayerModules",
                "SharedRuinGarden", "SharedCentre", "SharedNatureInset", "SharedTidalInset", "SharedEmberInset", "SharedSwampInset", "SharedSunlitInset",
                "MoorSeam", "NearLandforms", "FarLandforms", "LeftRail", "RightRail", "NearSeal", "FarSeal", "PolygonTable", "TableHardware" }
            .Select(name => world.GetNodeOrNull<Node3D>(name)).OfType<Node3D>()
            .Where(node => node.IsVisibleInTree() && (node is not GeometryInstance3D || node is GeometryInstance3D { Visible: true })
                && (node is GeometryInstance3D || node.FindChildren("*", "GeometryInstance3D", true, false).OfType<GeometryInstance3D>().Any(mesh => mesh.IsVisibleInTree())))
            .Select(node => node.Name.ToString()).ToList();
        borrowed.AddRange(world.FindChildren("ObsidianPedestal", "", true, false).OfType<Node3D>().Where(node => node.IsVisibleInTree()).Select(node => node.GetPath().ToString()));
        Check(borrowed.Count == 0, $"{moment}: no set piece of another game's table is visible in a VCard match ({string.Join(", ", borrowed)})");
        // The player's table theme of another game (its inlay, its lanterns) stays on the tables it was made for.
        var deck = world.VCardStage?.GetNodeOrNull<MeshInstance3D>("Floor");
        var floor = Enumerable.Range(0, deck?.Mesh.GetSurfaceCount() ?? 0).Select(i => deck!.GetSurfaceOverrideMaterial(i)).OfType<ShaderMaterial>()
            .FirstOrDefault(material => material.Shader.ResourcePath.EndsWith("vcard-stage.gdshader", StringComparison.Ordinal));
        Check(floor is not null && floor.GetShaderParameter("embroidery").VariantType == Variant.Type.Nil,
            $"{moment}: no inlay of the player's table theme lies on the VCard floor");
        // Diagnostic: what the arena shows besides the VCard set, so a new borrowed piece is easy to spot in the log.
        GD.Print("VCARD_TABLE: arena children visible: " + string.Join(", ", world.GetChildren().OfType<Node3D>().Where(node => node.Visible).Select(node => node.Name.ToString())));
    }

}
