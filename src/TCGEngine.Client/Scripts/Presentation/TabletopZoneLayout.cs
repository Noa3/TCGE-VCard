// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Numerics;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public sealed record TabletopZone(ZoneId Id, string Label, string ShortLabel, int Count,
    CardRefView? Top, IReadOnlyList<CardRefView> VisibleCards, Vector2 Position, float Yaw, float Scale)
{
    // Preserve legacy labels for data consumers; native UI resolves these stable catalogue keys.
    public string LabelKey { get; init; } = string.Empty;
    public string ShortLabelKey => LabelKey + ".short";
}

/// <summary>Presentation of supplied zones. Never determines what can be played or revealed.</summary>
public static class TabletopZoneLayout
{
    public static IReadOnlyList<TabletopZone> Build(PlayerView view, bool leaderZone)
    {
        var shared = TableLayout.IsShared(view);
        var seats = shared ? TableLayout.Seats(view) : Array.Empty<TableSeat>();
        var result = new List<TabletopZone>();
        foreach (var zone in view.Zones)
        {
            if (zone.Zone.Owner is not { } owner || !view.Players.Any(p => p.Id == owner)) continue;
            var slot = zone.Zone.Kind switch {
                ZoneKind.Library => 0, ZoneKind.Graveyard => 1, ZoneKind.Exile => 2,
                ZoneKind.CommandZone when leaderZone || zone.Count > 0 => 3,
                ZoneKind.ExtraDeck => 2, ZoneKind.Banished => 3, _ => -1 };
            if (slot < 0) continue;
            // A supplied set-aside pile selects presentation vocabulary, never disclosure.
            // Legacy empty zones of another game are not meaningful on that board; nonempty data stays visible.
            var hasDuelZones = view.Zones.Any(z => z.Zone.Owner == owner && z.Zone.Kind == ZoneKind.ExtraDeck);
            if (hasDuelZones && zone.Count == 0 && zone.Zone.Kind is ZoneKind.Exile or ZoneKind.CommandZone) continue;
            // A supplied Backstage selects the stage words: its board has a Deck and a Discard Spot and
            // nothing called exile or command zone, so those empty piles are not shown. Nonempty data stays visible.
            var hasStage = view.Zones.Any(z => z.Zone.Owner == owner && z.Zone.Kind == ZoneKind.Backstage);
            if (hasStage && zone.Count == 0 && zone.Zone.Kind is ZoneKind.Exile or ZoneKind.CommandZone) continue;
            var (label, shortLabel, labelKey) = zone.Zone.Kind switch {
                ZoneKind.Library => (hasDuelZones || hasStage ? "Deck" : "Bibliothek", "DECK", hasDuelZones || hasStage ? "pile.deck" : "pile.library"),
                ZoneKind.Graveyard when hasStage => ("Ablage", "ABL", "pile.discard"),
                ZoneKind.Graveyard => ("Friedhof", "FH", "pile.graveyard"), ZoneKind.Exile => ("Exil", "EXIL", "pile.exile"),
                ZoneKind.CommandZone => ("Kommandozone", "CMD", "pile.command"),
                _ => ("Verbannt", "BAN", "pile.banished") };
            Vector2 position; float yaw;
            if (shared)
            {
                var seat = seats.Single(s => s.Player == owner);
                var offset = TableGeometry.DockPosition(seats.Count, slot);
                position = TableGeometry.FromSeatLocal(Vector2.Zero, offset, seat.Yaw); yaw = seat.Yaw;
            }
            else
            {
                var near = owner == view.Viewer;
                // A stage seat's Deck stands behind its Discard, mirrored across the middle line like the rest of its stage.
                position = hasStage && slot < 2 ? new Vector2(7.55f, (near ? 1 : -1) * (slot == 0 ? 4.3f : 1.95f))
                    : new Vector2(8.1f + (slot >= 2 ? 1.65f : 0),
                    near ? (slot % 2 == 0 ? 2.2f : .7f) : -(slot % 2 == 0 ? 4.6f : 2.15f));
                yaw = near ? 0 : MathF.PI;
                if (hasDuelZones)
                {
                    // On a duel field the piles lie where the printed mats have them; the far side is the near one turned round.
                    var columns = view.Zones.Where(z => z.Zone.Kind == ZoneKind.MonsterZone && z.Zone.Owner == owner).Select(z => z.Zone.Slot + 1).DefaultIfEmpty(5).Max();
                    var (inner, outer) = (DuelFieldLayout.PileColumn(columns), DuelFieldLayout.OuterPileColumn(columns));
                    position = zone.Zone.Kind switch
                    {
                        ZoneKind.Library => new Vector2(inner, DuelFieldLayout.BackRow), ZoneKind.Graveyard => new Vector2(inner, DuelFieldLayout.FrontRow),
                        ZoneKind.ExtraDeck => new Vector2(-inner, DuelFieldLayout.BackRow), ZoneKind.Banished => new Vector2(outer, DuelFieldLayout.FrontRow),
                        ZoneKind.Exile => new Vector2(outer, DuelFieldLayout.BackRow), _ => new Vector2(outer, 0),
                    } * (near ? 1 : -1);
                }
            }
            var count = Math.Max(0, zone.Count);
            var visible = zone.Cards.Take(count).Where(c => c.Revealed).ToArray();
            // Index zero is top (Core/Zone.Order). Never lift a visible card over a hidden top.
            var top = count > 0 && zone.Cards.FirstOrDefault() is { Revealed: true } reference ? reference : null;
            result.Add(new TabletopZone(zone.Zone, label, shortLabel, count, top, visible, position, yaw, shared ? .64f : hasStage ? .8f : hasDuelZones ? .9f : .68f)
                { LabelKey = labelKey });
        }
        return result.DistinctBy(z => z.Id).ToArray();
    }
}
