// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Numerics;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Where the zones of a VCard match lie on the table. Places supplied zones only; never decides what may be
/// played where.
/// </summary>
/// <remarks>
/// <para>
/// <b>The board reads like the stream it depicts.</b> A VCard board has the five kinds of spot rule 3.1.0.2
/// names - Mascot, Active, Backstage, Deck, Discard - plus the one shared World Spot (3.3.0.1), and it is laid
/// out as a stage: the Active VTuber is the one <em>live</em>, front and centre, facing the opponent's live
/// VTuber across the middle line, because combat is Active against Active (7.3). Its Mascot stands beside it
/// on its own pedestal, the Supports attached to it are tucked under it with their edges showing, and the
/// four Backstage spots (3.1.3.1) wait in a row behind - in rule order, slot 1 at the owner's left, because
/// adjacency is a left-to-right property of that row (7.4.2.2, 8.3.5.1). The shared World sits on the
/// middle line, off to the side, like a backdrop both stages play in front of. Deck and Discard stay with
/// the piles at the table's edge (<see cref="TabletopZoneLayout"/>).
/// </para>
/// <para>
/// <b>Mirrored places, upright cards.</b> The opponent's stage is the near stage reflected through the table's
/// centre, so their slot 1 is at <em>their</em> left - on screen, the right. Reading the row in the
/// owner's order is what makes "the VTuber to the left of X" mean the same thing on both sides.
/// </para>
/// <para>
/// <b>Never guesses.</b> Like <see cref="DuelFieldLayout"/>, a shape this class does not recognise (a
/// fifth Backstage slot, a second Mascot Spot, a seat that is not at the table) returns null, and the
/// screen falls back to the generic arrangement instead of inventing a place.
/// </para>
/// <para>
/// <b>Face down is a place like any other.</b> A face-down VTuber lies in its Active Spot or Backstage slot: the
/// opponent receives an unrevealed reference without a name, the owner the card with <c>vcard:face-down</c>
/// (<see cref="VCardStageCues"/>). Neither changes where the card lies, so neither makes the layout give up; how it
/// is shown (the VCard back) is the screen's business.
/// </para>
/// <para>
/// <b>The set follows the same numbers.</b> The live stage, the Mascot's podium, the World's screen, the truss and
/// the Backstage lamps (<c>VCardStage3D</c>) are placed from the constants and helpers below, and each spot's cards
/// stand on the height of the piece under them (<see cref="SetHeight"/>).
/// </para>
/// </remarks>
public static class VCardStageLayout
{
    /// <summary>Distance of each Active Spot from the middle line.</summary>
    /// <remarks>
    /// The live VTuber is the star: its whole printed card stands here at <see cref="ActiveScale"/>, half as large again as a
    /// Backstage card, so the two stages meet at the middle line with only their lips between them
    /// (<see cref="LiveStage"/>), and the truss (<see cref="TrussDepth"/>) closes each stage off right behind the card.
    /// </remarks>
    public const float ActiveDepth = 1.78f;

    /// <summary>Size of the live VTuber's card, which always shows its whole printed face (<see cref="FullCardDepth"/>).</summary>
    public const float ActiveScale = 1.5f;

    /// <summary>Size of the Mascot's and the Backstage VTubers' cards.</summary>
    public const float SpotScale = 1.12f;

    /// <summary>Depth of a card body that shows the whole face, at scale 1 (<c>CardActor3D</c>).</summary>
    public const float FullCardDepth = 1.82f;

    /// <summary>
    /// Depth of the square tile. The Backstage row always shows tiles: between the truss and the player's hand there is no
    /// room for whole cards, and the reading card shows the print of whichever one the player points at.
    /// </summary>
    public const float TileDepth = 1.3f;

    /// <summary>Distance of the Backstage row from the middle line.</summary>
    public const float BackstageDepth = 4.42f;

    /// <summary>Centre-to-centre distance of neighbouring Backstage spots.</summary>
    public const float BackstagePitch = 2.45f;

    /// <summary>Sideways offset of the Mascot Spot from the Active Spot (towards the owner's left).</summary>
    public const float MascotOffset = 2.75f;

    /// <summary>Where the shared World Spot lies on the middle line.</summary>
    public const float WorldX = -6.55f;

    /// <summary>How far each attached Support shows beside the previous card (towards the owner's right).</summary>
    public const float SupportPeek = .55f;

    /// <summary>
    /// How far the last attached Support may reach from the live spot. Beyond four Supports the fan closes up
    /// instead of growing: rule 6.2.2.2b allows two a turn and none of them leave, so a long match piles them
    /// up, and an open fan would reach the World on the far side and the piles on the near one.
    /// </summary>
    public const float SupportFanReach = 2.2f;

    /// <summary>The number of Backstage spots this layout draws (rule 3.1.3.1: four per player).</summary>
    public const int BackstageSlots = 4;

    /// <summary>
    /// How far an Ally under a Backstage VTuber shows beside it (towards the owner's right), and how far the last one may
    /// reach: the gap to the next slot holds that slot's dressing-room lamp, so the fan stays short of it.
    /// </summary>
    /// <remarks>
    /// Since rules 11 an Ally attaches to any VTuber its owner controls (4.1.3.5a); the rules keep the Allies of Backstage
    /// Spot k in <see cref="ZoneKind.AttachedSupport"/> slot 1 + k (slot 0 is the live VTuber's). Without a place for them
    /// the whole stage gave way to the generic table the moment the first one arrived.
    /// </remarks>
    public const float BackstageSupportPeek = .3f;

    /// <inheritdoc cref="BackstageSupportPeek"/>
    public const float BackstageSupportReach = .45f;

    /// <summary>The step between two Allies under one Backstage VTuber: a full peek for two, closing up beyond.</summary>
    public static float BackstageSupportStep(int count) =>
        count <= 1 ? BackstageSupportPeek : MathF.Min(BackstageSupportPeek, (BackstageSupportReach - BackstageSupportPeek) / (count - 1));

    /// <summary>The Backstage slot whose VTuber an attachment zone belongs to, or null for the live VTuber's (slot 0).</summary>
    public static int? BackstageHostSlot(ZoneId id) =>
        id.Kind == ZoneKind.AttachedSupport && id.Slot is >= 1 and <= BackstageSlots ? id.Slot - 1 : null;

    // ------------------------------------------------------------------ the set under the spots (VCardStage3D)

    /// <summary>Height of the live stage's deck: the Active Spot and its Supports stand on it.</summary>
    public const float StageRise = .10f;

    /// <summary>Height of the Mascot's podium.</summary>
    public const float PodiumRise = .07f;

    /// <summary>Radius of the Mascot's round podium: a full-size card's corners stay on it.</summary>
    public const float PodiumRadius = 1.26f;

    /// <summary>Height of the World's LED screen.</summary>
    public const float ScreenRise = .05f;

    /// <summary>Distance of the truss line between a live stage and its Backstage from the middle line.</summary>
    public const float TrussDepth = 3.38f;

    /// <summary>Half the width of the truss line and of the Backstage floor behind it.</summary>
    public const float BackstageHalfWidth = 5.6f;

    /// <summary>Sideways distance of a Backstage slot's dressing-room lamp from the slot's centre (towards the owner's left).</summary>
    // A tapped full card extends .91 on either side. Leave room for its perspective
    // projection as well as the adjacent slot's support fan (up to .45 + .663).
    public const float LampOffset = 1.04f;
    // Only the outermost lamp has no adjacent support fan; perspective is strongest there.
    public const float OuterLampClearance = .1f;

    /// <summary>A rectangle of the set on the table floor: centre and half size, in table units (x across, y towards the viewer).</summary>
    public readonly record struct SetRect(Vector2 Center, Vector2 HalfSize)
    {
        public float Left => Center.X - HalfSize.X;
        public float Right => Center.X + HalfSize.X;
        public float Near => Center.Y + HalfSize.Y;
        public float Far => Center.Y - HalfSize.Y;
        public bool Contains(Vector2 point) => MathF.Abs(point.X - Center.X) <= HalfSize.X && MathF.Abs(point.Y - Center.Y) <= HalfSize.Y;
    }

    /// <summary>
    /// The raised live stage of a seat (<paramref name="side"/> +1 for the viewer's, -1 for the opponent's): under the
    /// Active Spot and the whole fan of its Supports, which reach towards the owner's right
    /// (<see cref="SupportFanReach"/>), and in front of the truss.
    /// </summary>
    public static SetRect LiveStage(float side) => new(new Vector2(side * 1.02f, side * ActiveDepth), new Vector2(2.42f, 1.5f));

    /// <summary>The centre of a seat's Mascot podium: under its Mascot Spot.</summary>
    public static Vector2 Podium(float side) => new(-side * MascotOffset, side * ActiveDepth);

    /// <summary>The World's LED screen on the middle line.</summary>
    public static SetRect WorldScreen => new(new Vector2(WorldX, 0), new Vector2(1.75f, 1.3f));

    /// <summary>The Backstage floor of a seat: behind its truss, under the four Backstage slots.</summary>
    public static SetRect BackstageFloor(float side) =>
        new(new Vector2(0, side * (BackstageDepth + .1f)), new Vector2(BackstageHalfWidth, 1.25f));

    /// <summary>Where the dressing-room lamp of a Backstage slot stands: beside the slot, on the owner's left.</summary>
    public static Vector2 BackstageLamp(float side, int slot) =>
        new(side * ((slot - (BackstageSlots - 1) * .5f) * BackstagePitch - LampOffset
            - (slot == 0 ? OuterLampClearance : 0)), side * BackstageDepth);

    /// <summary>The height of the set piece a spot's cards stand on: the stage, the podium, the screen or the floor.</summary>
    public static float SetHeight(ZoneKind kind) => kind switch
    {
        ZoneKind.ActiveSpot or ZoneKind.AttachedSupport => StageRise,
        ZoneKind.MascotSlot => PodiumRise,
        ZoneKind.WorldZone => ScreenRise,
        _ => 0f,
    };

    private static readonly ZoneKind[] StageKinds =
        [ZoneKind.ActiveSpot, ZoneKind.Backstage, ZoneKind.MascotSlot, ZoneKind.AttachedSupport, ZoneKind.WorldZone];

    /// <summary>True for every zone kind a VCard stage places.</summary>
    public static bool IsStageZone(ZoneKind kind) => StageKinds.Contains(kind);

    /// <summary>
    /// The slots of a VCard board, or null when the view is not one this layout can place without guessing.
    /// </summary>
    public static IReadOnlyList<DuelFieldSlot>? Build(PlayerView view, MatchPresentationProfile profile)
    {
        if (profile != MatchPresentationProfile.VCard || view.Players.Count != 2 || !view.Players.Any(p => p.Id == view.Viewer))
            return null;

        var stage = view.Zones.Where(zone => IsStageZone(zone.Zone.Kind)).ToArray();
        var zones = stage.Select(zone => zone.Zone).ToArray();
        if (zones.Length == 0 || zones.Distinct().Count() != zones.Length)
            return null;

        // Cards on the board in a zone this stage does not place would have no body at all once the stage takes
        // over the table, so such a view keeps the generic arrangement, where every board card is shown.
        if (view.Zones.Any(zone => TableLayout.IsBoard(zone.Zone.Kind) && !IsStageZone(zone.Zone.Kind)
                && (zone.Cards.Count > 0 || zone.Count > 0)))
            return null;

        var result = new List<DuelFieldSlot>();
        foreach (var zone in stage)
        {
            // Every spot holds one card (3.1.1.2, 3.1.2.2, 3.1.3.2, 3.3.0.2); evolution and a new World replace
            // the old card. Only the Supports under the live VTuber are a pile. Two cards on a one-card spot is
            // a shape this layout does not know, and stacking them would hide one.
            if (zone.Zone.Kind != ZoneKind.AttachedSupport && (zone.Cards.Count > 1 || zone.Count > 1))
                return null;
            if (Place(zone.Zone, view, Math.Max(zone.Cards.Count, zone.Count)) is not { } slot)
                return null; // Never guess how an unrecognised server shape maps onto the stage.
            result.Add(slot);
        }

        return result;
    }

    /// <summary>The step between two attached Supports: a full peek up to four, closing up beyond.</summary>
    public static float SupportStep(int count) =>
        count <= 1 ? SupportPeek : MathF.Min(SupportPeek, (SupportFanReach - SupportPeek) / (count - 1));

    private static DuelFieldSlot? Place(ZoneId id, PlayerView view, int cards)
    {
        if (id.Kind == ZoneKind.WorldZone)
        {
            // One World for the table, owned by nobody: on the middle line, readable from the near seat.
            return id.Owner is null && id.Slot == 0
                ? new DuelFieldSlot(id, "WORLD", new Vector2(WorldX, 0), 0) { LabelKey = "vcard.zone.world", CardScale = 1f, Height = ScreenRise }
                : null;
        }

        if (id.Owner is not { } owner || !view.Players.Any(player => player.Id == owner))
            return null;

        // +1 on the viewer's half (towards the camera), -1 on the opponent's. Both axes flip, so the
        // opponent's stage is the near one reflected through the centre. Its cards stay upright all the same: a stream has
        // one audience, and a Power Level read upside down turns a 6 into a 9.
        var side = owner == view.Viewer ? 1f : -1f;
        const float yaw = 0f;

        return id.Kind switch
        {
            ZoneKind.ActiveSpot when id.Slot == 0 =>
                new DuelFieldSlot(id, "LIVE", new Vector2(0, side * ActiveDepth), yaw)
                    { LabelKey = "vcard.zone.active", CardScale = ActiveScale, CardDepth = FullCardDepth, Height = StageRise + .14f },

            // Tucked under the live VTuber and fanned out to the owner's right, so each Support shows an edge.
            ZoneKind.AttachedSupport when id.Slot == 0 =>
                new DuelFieldSlot(id, "", new Vector2(side * SupportPeek, side * ActiveDepth), yaw)
                    { Spread = new Vector2(side * SupportStep(cards), 0), CardScale = ActiveScale - .06f, CardDepth = FullCardDepth, Height = StageRise + .07f },

            // An Ally under a Backstage VTuber (rules 11): tucked under it and peeking out towards the owner's right, lower
            // than its host (a Backstage card lies at the default height .1).
            ZoneKind.AttachedSupport when BackstageHostSlot(id) is { } host =>
                new DuelFieldSlot(id, "", new Vector2(side * ((host - (BackstageSlots - 1) * .5f) * BackstagePitch + BackstageSupportPeek),
                        side * BackstageDepth), yaw)
                    { Spread = new Vector2(side * BackstageSupportStep(cards), 0), CardScale = SpotScale - .1f, CardDepth = TileDepth, Height = .07f },

            ZoneKind.MascotSlot when id.Slot == 0 =>
                new DuelFieldSlot(id, "MASCOT", new Vector2(-side * MascotOffset, side * ActiveDepth), yaw)
                    { LabelKey = "vcard.zone.mascot", CardScale = SpotScale, Height = PodiumRise },

            ZoneKind.Backstage when id.Slot is >= 0 and < BackstageSlots =>
                new DuelFieldSlot(id, "BACKSTAGE " + (id.Slot + 1),
                        new Vector2(side * (id.Slot - (BackstageSlots - 1) * .5f) * BackstagePitch, side * BackstageDepth), yaw)
                    { LabelKey = "vcard.zone.backstage", LabelArguments = [id.Slot + 1], CardScale = SpotScale, CardDepth = TileDepth },

            _ => null,
        };
    }
}
