// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The duel's battlefield rows and the plaques of the left column (a game's extra plaques) share the table without overlap.
/// </summary>
/// <remarks>
/// The plaques stand in the left column of a duel; a row of four or more permanents reaches under them. A row whose
/// projected card bodies would lie under a plaque is moved right, on the table itself, by exactly as much as the plaque
/// reaches into it (measured through the camera, plus the gap the hand keeps), and no further than the board's right edge
/// allows. Rows no plaque reaches keep their place exactly, so a duel without such plaques is laid out as before.
/// </remarks>
public partial class MatchScreen
{
    /// <summary>Each placed duel row: its cards with their unshifted target and yaw, keyed by side and row depth.</summary>
    private readonly Dictionary<(int Side, float Z), List<(CardActor3D Actor, Vector3 Base, float Yaw)>> _duelRows = new();
    private readonly Dictionary<(int Side, float Z), float> _duelRowShift = new();
    private bool _duelRowsSnap;

    /// <summary>How far (table units) the plaques push the duel rows to the right, by row; for checks.</summary>
    internal IReadOnlyDictionary<(int Side, float Z), float> DuelRowShifts => _duelRowShift;

    private void BeginDuelRows(bool snap)
    {
        _duelRows.Clear();
        _duelRowsSnap = snap || _world.ReducedMotion;
    }

    /// <summary>Records a card's place in its row and returns where it goes now, the row's current shift applied.</summary>
    private Vector3 DuelRowTarget(int side, CardActor3D actor, Vector3 basePosition, float yaw)
    {
        var key = (side, basePosition.Z);
        if (!_duelRows.TryGetValue(key, out var row)) _duelRows[key] = row = new();
        row.Add((actor, basePosition, yaw));
        return basePosition + Vector3.Right * _duelRowShift.GetValueOrDefault(key);
    }

    private void ReserveBoardBesidePlaques()
    {
        if (_camera is null || !IsInstanceValid(_camera) || !_camera.IsInsideTree()) return;
        var obstacles = new List<Rect2>();
        if (_view is not null && HasDuelOverlay && !TableLayout.IsShared(_view))
            foreach (var plaque in VariantPlaques())
                if (plaque is not null && IsInstanceValid(plaque) && plaque.Visible) obstacles.Add(plaque.GetRect());
        var area = PlaySurfaceRect();
        Span<Vector3> corners = stackalloc Vector3[4];
        foreach (var key in _duelRowShift.Keys.Where(key => !_duelRows.ContainsKey(key)).ToArray()) _duelRowShift.Remove(key);
        foreach (var (key, row) in _duelRows)
        {
            var cards = row.Where(card => IsInstanceValid(card.Actor) && card.Actor.IsInsideTree()).ToArray();
            if (cards.Length == 0) continue;
            var parent = cards[0].Actor.GetParent<Node3D>().GlobalTransform;
            Rect2 Bounds(CardActor3D actor, Vector3 position, float yaw, Span<Vector3> local)
            {
                actor.CopyHitCorners(local);
                var place = parent * new Transform3D(new Basis(Vector3.Up, yaw).Scaled(actor.Scale), position);
                var rect = new Rect2(area.Position + _camera.UnprojectPosition(place * local[0]), Vector2.Zero);
                for (var i = 1; i < 4; i++) rect = rect.Expand(area.Position + _camera.UnprojectPosition(place * local[i]));
                return rect;
            }
            var shift = 0f;
            for (var pass = 0; pass < 4 && obstacles.Count > 0; pass++)
            {
                float need = 0, room = float.MaxValue;
                foreach (var (actor, basePosition, yaw) in cards)
                {
                    var body = Bounds(actor, basePosition + Vector3.Right * shift, yaw, corners);
                    room = Math.Min(room, area.End.X - PlaqueHandGap - body.End.X);
                    foreach (var plaque in obstacles)
                        if (body.Position.Y < plaque.End.Y && body.End.Y > plaque.Position.Y && body.Position.X < plaque.End.X + PlaqueHandGap
                            && body.End.X > plaque.Position.X)
                            need = Math.Max(need, plaque.End.X + PlaqueHandGap - body.Position.X);
                }
                if (need <= .5f || room <= .5f) break;
                // Screen pixels per table unit at this row, through the same camera that draws it.
                var at = parent * (cards[0].Base + Vector3.Right * shift);
                var perUnit = Math.Abs(_camera.UnprojectPosition(at + parent.Basis.X.Normalized()).X - _camera.UnprojectPosition(at).X);
                if (perUnit < .01f) break;
                shift += Math.Min(need, room) / perUnit;
            }
            if (Math.Abs(shift - _duelRowShift.GetValueOrDefault(key)) < .001f) continue;
            if (shift == 0) _duelRowShift.Remove(key); else _duelRowShift[key] = shift;
            foreach (var (actor, basePosition, yaw) in cards) actor.MoveTo(basePosition + Vector3.Right * shift, yaw, _duelRowsSnap);
        }
    }
}
