// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private Control _damageArena = null!, _damageHeader = null!, _damageOverview = null!;
    // Value-only scratch storage: no card/actor references and no cross-frame geometry cache.
    private readonly List<Rect2> _damageObstacleBuffer = new();

    private void CopyDamageProjection(CardActor3D card, Span<Vector2> destination, Vector2 offset)
    {
        Span<Vector3> corners = stackalloc Vector3[4];
        card.CopyHitCorners(corners);
        var transform = card.GlobalTransform;
        for (var index = 0; index < 4; index++)
            destination[index] = _camera.UnprojectPosition(transform * corners[index]) + offset;
    }

    private Vector2[]? ProjectDamageCorners(CardInstanceId id)
    {
        if (!_cards.TryGetValue(id, out var card) || !HasDamageAnchorGeometry(card) || !card.IsRevealed) return null;
        // Preserve the callback's owned-result semantics; the draw path may read the whole returned quad.
        var projected = new Vector2[4];
        CopyDamageProjection(card, projected, _damageArena.Position);
        return projected;
    }

    private IReadOnlyList<Rect2> CollectDamageObstacles()
    {
        // Borrowed until the next immediate obstacle query; DamageOverlay consumes it within one Draw.
        _damageObstacleBuffer.Clear();
        var offset = _damageArena.Position;
        Span<Vector2> projected = stackalloc Vector2[4];
        foreach (var card in _cards.Values)
        {
            // Anonymous bodies protect exactly the same geometry without inspecting their printed data.
            if (!HasDamageAnchorGeometry(card)) continue;
            CopyDamageProjection(card, projected, offset);
            var min = projected[0]; var max = min;
            for (var index = 1; index < 4; index++)
            {
                min = new(Math.Min(min.X, projected[index].X), Math.Min(min.Y, projected[index].Y));
                max = new(Math.Max(max.X, projected[index].X), Math.Max(max.Y, projected[index].Y));
            }
            _damageObstacleBuffer.Add(new(min, max - min));
        }
        foreach (var panel in _seatPanels.Values)
            if (panel.Visible) _damageObstacleBuffer.Add(panel.GetRect());
        if (_damageHeader.IsVisibleInTree()) _damageObstacleBuffer.Add(_damageHeader.GetRect());
        if (_damageOverview.IsVisibleInTree()) _damageObstacleBuffer.Add(_damageOverview.GetRect());
        if (_previewPanel.IsVisibleInTree()) _damageObstacleBuffer.Add(_previewPanel.GetRect());
        _damageObstacleBuffer.Add(_hand.GetRect());
        return _damageObstacleBuffer;
    }
}
