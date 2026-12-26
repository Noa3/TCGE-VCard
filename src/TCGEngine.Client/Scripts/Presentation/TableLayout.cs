// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Seat locations in display space, not game zones or game rules.</summary>
public readonly record struct TableSeat(PlayerId Player, int Number, float X, float Z)
{
    public float Yaw => MathF.Atan2(X, Z);
}

public static class TableLayout
{
    public static bool IsShared(PlayerView view) => view.Players.Count is >= 3 and <= 6;

    public static IReadOnlyList<TableSeat> Seats(PlayerView view)
    {
        var players = view.Players.Select(p => p.Id).Distinct().ToArray();
        if (players.Length == 0) return Array.Empty<TableSeat>();
        var start = Array.IndexOf(players, view.Viewer);
        if (start < 0) start = 0;
        return Enumerable.Range(0, players.Length).Select(i => {
            var center = TableGeometry.SeatCenter(players.Length, i);
            return new TableSeat(players[(start + i) % players.Length], (start + i) % players.Length + 1, center.X, center.Y);
        }).ToArray();
    }

    /// <summary>True for every zone whose cards lie on the table as bodies a player can see and click.</summary>
    /// <remarks>
    /// The stage zones are part of the board: without them a stage match showed an empty table with
    /// thirteen cards in play (measured in the first table check of that game). <see cref="ZoneKind.ActiveSpot"/>
    /// is shared with another game module, so its card there counts as a board card everywhere this is asked - the
    /// generic arrangement draws it, and the match history, arrival and departure cues, sounds and table-mode clicks
    /// treat it as on the field. Some zones of other modules are still not drawn, a gap that predates the stage.
    /// </remarks>
    public static bool IsBoard(ZoneKind kind) => kind is ZoneKind.Battlefield or ZoneKind.MonsterZone
        or ZoneKind.SpellTrapZone or ZoneKind.FieldZone or ZoneKind.ExtraMonsterZone
        || VCardStageLayout.IsStageZone(kind)
        ;

    public static IReadOnlySet<CardInstanceId> ConflictingBoardIdentities(PlayerView view)
    {
        // Sized for the board, so a full table does not regrow the set on every snapshot.
        var board = 0;
        foreach (var zone in view.Zones) if (IsBoard(zone.Zone.Kind)) board += zone.Cards.Count;
        var revealed = new HashSet<CardInstanceId>(board);
        var hidden = new HashSet<CardInstanceId>();
        foreach (var zone in view.Zones)
        {
            foreach (var reference in zone.Cards)
                if (!reference.Revealed) hidden.Add(reference.Id);
                else if (IsBoard(zone.Zone.Kind)) revealed.Add(reference.Id);
        }
        // A concealed reference anywhere vetoes a public board identity, independent of order.
        revealed.IntersectWith(hidden);
        return revealed;
    }

    public static PlayerId? VisibleController(ZoneView zone, CardRefView reference, IReadOnlyDictionary<CardInstanceId, CardView> known)
    {
        // A remembered face does not authorize using its controller for a hidden reference.
        return reference.Revealed && known.TryGetValue(reference.Id, out var card) && card.Controller.HasValue
            ? card.Controller : zone.Zone.Owner;
    }
}
