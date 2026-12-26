// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private float _restFov, _lensTime, _lensAmount, _lensDuration;

    // Animate the actual projection, not an image of it. The card, badge and hit
    // projections all see the same lens. Shared seats keep their existing pan owner.
    private void CueTableLens(bool opening, PublicPresentationDelta changes)
    {
        if (_view is null || _view.Outcome is not null || _world.Quality == 0 || _world.ReducedMotion
            || _camera.Projection != Camera3D.ProjectionType.Perspective || GameplayBlocked
            || _hand.HasActiveGesture || AltZoomActive || PreviewPinned || _hovered.HasValue) return;
        if (!opening && (changes.IsBaseline || _view.PendingDecisions.Count > 0 || _view.LegalActions.Count > 0
            || (changes.StartedCombat.Count == 0 && changes.AddedStack.Count == 0))) return;
        _restFov = _camera.Fov;
        _lensTime = 0;
        _lensDuration = opening ? .72f : .48f;
        _lensAmount = opening ? 1.85f : -.34f;
        AdvanceTableLens(0);
    }

    private void AdvanceTableLens(float delta)
    {
        if (_lensDuration == 0) return;
        _lensTime += delta;
        if (_lensTime >= _lensDuration || _world.ReducedMotion || _world.Quality == 0 || GameplayBlocked
            || _hand.HasActiveGesture || _hovered.HasValue || AltZoomActive || PreviewPinned)
        {
            _camera.Fov = _restFov;
            _lensDuration = 0;
            return;
        }
        float t = _lensTime / _lensDuration;
        float weight = _lensAmount > 0 ? 1 - t*t*(3 - 2*t) : Mathf.Pow(Mathf.Sin(t*Mathf.Pi), 2);
        _camera.Fov = _restFov + _lensAmount * weight;
    }
}
