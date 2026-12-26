// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Numerics;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public sealed record DuelFieldSlot(ZoneId Id, string Label, Vector2 Position, float Yaw)
{
    /// <summary>Offset from one card of this slot to the next; zero stacks them on one spot.</summary>
    public Vector2 Spread { get; init; }

    /// <summary>Uniform scale of the cards placed here.</summary>
    public float CardScale { get; init; } = .95f;

    /// <summary>The body depth of the cards here at scale 1 when they always show their whole face; null follows the player's card display.</summary>
    public float? CardDepth { get; init; }

    /// <summary>Height above the table; a card tucked under another sits lower than its host.</summary>
    public float Height { get; init; } = .1f;

    /// <summary>A catalogue key for the caption; when set it wins over <see cref="Label"/>.</summary>
    public string? LabelKey { get; init; }

    /// <summary>Arguments of <see cref="LabelKey"/>.</summary>
    public object[] LabelArguments { get; init; } = [];
}

/// <summary>Only places supplied zones. Null means the existing generic layout must be used.</summary>
/// <remarks>
/// The rows and columns are those of the printed mats: the front row at the middle line, the back row behind it, at a player's
/// left hand the field card and the second deck, at the right the discarded cards and the deck, outside what left the match. The
/// far side is the near one turned by half a circle. The pieces of a drawn table are made to these sizes.
/// </remarks>
public static class DuelFieldLayout
{
    /// <summary>Distance between two columns, and of the two rows from the middle line.</summary>
    public const float ColumnPitch = 2.3f, FrontRow = 2.1f, BackRow = 4.2f;

    /// <summary>How far the piles beside the field, and the banished cards beside them, lie from the middle column.</summary>
    public static float PileColumn(int columns) => (columns - 1) * .5f * ColumnPitch + 2.35f;
    public static float OuterPileColumn(int columns) => PileColumn(columns) + 1.9f;

    public static IReadOnlyList<DuelFieldSlot>? Build(PlayerView view, MatchPresentationProfile profile)
    {
        if (!profile.IsDuel || view.Players.Count != 2 || !view.Players.Any(p => p.Id == view.Viewer)) return null;
        var zones = view.Zones.Where(z => TableLayout.IsBoard(z.Zone.Kind)).ToArray();
        if (zones.Select(z => z.Zone).Distinct().Count() != zones.Length) return null;
        // The shared core battlefield is not a duel slot. Ignore only its canonical empty shape.
        zones = zones.Where(z => !(z.Zone.Kind == ZoneKind.Battlefield && z.Zone.Owner is null
            && z.Zone.Slot == 0 && z.Count == 0 && z.Cards.Count == 0)).ToArray();
        if (zones.Length == 0) return null;
        var extraZones = zones.Where(z => z.Zone.Kind == ZoneKind.ExtraMonsterZone).ToArray();
        if (extraZones.Any(z => z.Zone.Owner is null) && extraZones.Any(z => z.Zone.Owner is not null)) return null;
        var result = new List<DuelFieldSlot>();
        foreach (var zone in zones)
        {
            var id = zone.Zone;
            if (zone.Cards.Count > 1 || zone.Count > 1) return null;
            var side = id.Owner == view.Viewer ? 1f : -1f;
            Vector2 position; string label, key;
            if (id.Kind == ZoneKind.ExtraMonsterZone && id.Owner is null && profile == MatchPresentationProfile.Master && id.Slot is 0 or 1)
            {
                var orientation = view.Viewer == view.Players[0].Id ? 1f : -1f;
                position = new Vector2((id.Slot == 0 ? -ColumnPitch : ColumnPitch) * orientation, 0);
                label = "EXTRA " + (id.Slot + 1); key = "duel.zone.extra";
            }
            else
            {
                if (id.Owner is not { } owner || !view.Players.Any(p => p.Id == owner)) return null;
                if (id.Kind is ZoneKind.MonsterZone or ZoneKind.SpellTrapZone && id.Slot >= 0 && id.Slot < profile.FieldColumns)
                {
                    position = new Vector2((id.Slot - (profile.FieldColumns - 1) * .5f) * ColumnPitch * side,
                        side * (id.Kind == ZoneKind.MonsterZone ? FrontRow : BackRow));
                    label = (id.Kind == ZoneKind.MonsterZone ? "MONSTER " : "ZAUBER / FALLE ") + (id.Slot + 1);
                    key = id.Kind == ZoneKind.MonsterZone ? "duel.zone.monster" : "duel.zone.spell";
                }
                else if (id.Kind == ZoneKind.ExtraMonsterZone && profile == MatchPresentationProfile.Master && id.Slot == 0)
                {
                    // Preserve supplied owner-scoped zones; this is not a shared-zone rules conversion.
                    position = new Vector2(-ColumnPitch * side, 0); label = "EXTRA " + owner; key = "duel.zone.extra_own";
                }
                else if (id.Kind == ZoneKind.FieldZone && id.Slot == 0)
                {
                    position = new Vector2(-PileColumn(profile.FieldColumns) * side, side * FrontRow); label = "FELD"; key = "duel.zone.field";
                }
                else return null; // Never guess how an unrecognized server shape maps onto the field.
            }
            result.Add(new DuelFieldSlot(id, label, position, id.Owner is null || side > 0 ? 0 : MathF.PI) { LabelKey = key, LabelArguments = [id.Slot + 1] });
        }
        return result;
    }
}
