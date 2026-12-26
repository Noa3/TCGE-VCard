// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private Vector3 _cameraFrameStart, _cameraFrameTarget, _cameraFrameLast;
    private double _cameraFrameAge;
    private bool _cameraFrameInitialized;
    private float _cameraZoomStart, _cameraZoomTarget, _cameraZoomLast;
    private double _cameraZoomAge;
    private bool _cameraZoomInitialized;

    private void UpdateSharedCameraFrame(double delta)
    {
        var position = _camera.Position;
        if (!_cameraFrameInitialized || _cameraFrameTarget != _cameraTarget || _cameraFrameLast != position)
        {
            _cameraFrameInitialized = true;
            _cameraFrameStart = position;
            _cameraFrameTarget = _cameraTarget;
            _cameraFrameAge = 0;
        }
        if (position != _cameraTarget) _cameraFrameAge += Math.Max(0, delta);
        // Preserve the exponential response, but do not feed rounded native values back each frame.
        var positionAmount = _world.ReducedMotion ? 1 : 1 - Mathf.Exp(-8 * (float)_cameraFrameAge);
        var nextPosition = _cameraFrameStart.Lerp(_cameraTarget, positionAmount);
        const float endpoint = .00001f;
        _camera.Position = _world.ReducedMotion || nextPosition.DistanceSquaredTo(_cameraTarget) <= endpoint * endpoint
            ? _cameraTarget : nextPosition;
        _cameraFrameLast = _camera.Position;

        var size = _camera.Size;
        if (!_cameraZoomInitialized || _cameraZoomTarget != _cameraSize || _cameraZoomLast != size)
        {
            _cameraZoomInitialized = true;
            _cameraZoomStart = size;
            _cameraZoomTarget = _cameraSize;
            _cameraZoomAge = 0;
        }
        if (size != _cameraSize) _cameraZoomAge += Math.Max(0, delta);
        var zoomAmount = _world.ReducedMotion ? 1 : 1 - Mathf.Exp(-8 * (float)_cameraZoomAge);
        var nextSize = Mathf.Lerp(_cameraZoomStart, _cameraSize, zoomAmount);
        // Only finish an invisible tail. Target generation and public layout bounds are unchanged.
        _camera.Size = _world.ReducedMotion || Math.Abs(nextSize - _cameraSize) <= endpoint ? _cameraSize : nextSize;
        _cameraZoomLast = _camera.Size;
    }
}
