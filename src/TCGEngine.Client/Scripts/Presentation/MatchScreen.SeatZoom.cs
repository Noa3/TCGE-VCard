// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private const int MaximumSeatZoomStep = 4;
    private int _seatZoomStep;

    public void OnFocusZoomIn() => AdjustFocusedZoom(1);
    public void OnFocusZoomOut() => AdjustFocusedZoom(-1);

    private bool AdjustFocusedZoom(int direction)
    {
        if (_view is null || !TableLayout.IsShared(_view) || !_focusedPlayer.HasValue) return false;
        _seatPanDragging = false;
        var next = Math.Clamp(_seatZoomStep + direction, 0, MaximumSeatZoomStep);
        if (next != _seatZoomStep)
        {
            _seatZoomStep = next;
            ResizeSharedTable();
        }
        return true;
    }

    private void UpdateFocusedZoomControls()
    {
        var controls = GetNode<Control>("FocusZoom");
        controls.Visible = _view is not null && TableLayout.IsShared(_view) && _focusedPlayer.HasValue;
        controls.GetNode<Button>("ZoomOut").Disabled = _seatZoomStep == 0;
        controls.GetNode<Button>("ZoomIn").Disabled = _seatZoomStep == MaximumSeatZoomStep;
        var recenter = GetNode<Button>("FocusPanReset");
        recenter.Visible = controls.Visible && _seatZoomStep > 0;
        recenter.Disabled = _seatPan.IsZeroApprox();
        if (!CanPanSeat) _seatPanDragging = false;
    }
}
