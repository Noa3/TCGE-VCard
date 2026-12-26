// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private LifeGainVfx _lifeGains = null!;
    private readonly Dictionary<PlayerId, Control> _lifeGainHud = new();

    private void ApplyLifeGains(PlayerView view, bool baseline)
    {
        _lifeGainHud.Clear();
        foreach (var player in view.Players)
        {
            if (player.HasLost || !(player.ScoreIsPublic || player.Id == view.Viewer)) continue;
            Control? control;
            if (TableLayout.IsShared(view)) _seatPanels.TryGetValue(player.Id, out control);
            else
            {
                var parent = player.Id == view.Viewer ? "Player" : "Opponent";
                control = GetNodeOrNull<Control>($"{parent}/PlayerHud_{player.Id.Value}/Crest");
            }
            if (control is not null) _lifeGainHud.TryAdd(player.Id, control);
        }
        _lifeGains.Apply(view, baseline);
    }

    private Rect2? LifeGainHudAnchor(PlayerId player) => PlayerHudAnchor(player, _lifeGains);

    private Rect2? PlayerHudAnchor(PlayerId player, Control overlay)
    {
        if (!_lifeGainHud.TryGetValue(player, out var control)
            || !IsInstanceValid(control) || control.IsQueuedForDeletion() || !control.IsVisibleInTree()) return null;
        var rect = control.GetGlobalRect();
        if (_previewPanel.IsVisibleInTree() && _previewPanel.GetGlobalRect().Intersects(rect)) return null;
        var transform = overlay.GetGlobalTransformWithCanvas().AffineInverse();
        var low = transform * rect.Position; var high = transform * rect.End;
        return new(low.Min(high), high.Max(low) - low.Min(high));
    }
}
