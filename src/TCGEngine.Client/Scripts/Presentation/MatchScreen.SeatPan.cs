// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private Vector2 _seatPan;
    private Vector2 _seatPanLimit;
    private bool _seatPanDragging;
    private bool _seatPanWindowFocused = true, _seatPanApplicationFocused = true;
    private bool CanPanSeat => _view is not null && TableLayout.IsShared(_view)
        && _focusedPlayer.HasValue && _seatZoomStep > 0 && IsInsideTree() && IsVisibleInTree()
        && _seatPanWindowFocused && _seatPanApplicationFocused;

    public void OnFocusPanReset()
    {
        if (!CanPanSeat) return;
        ResetSeatPan(); ResizeSharedTable();
    }

    private void ResetSeatPan() { _seatPan = Vector2.Zero; _seatPanDragging = false; }

    private bool HandlePilePan(InputEvent input)
    {
        // Public pile controls stop GUI propagation so their left-click inspector owns
        // the surface. Share camera handling only for middle gestures or an owned drag.
        if (AltZoomActive || input is not InputEventMouse) return false;
        return (input is InputEventMouseButton { ButtonIndex: MouseButton.Middle } || _seatPanDragging)
            && HandleSeatPan(input);
    }

    private bool HandleSeatPan(InputEvent @event)
    {
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Middle } middle)
        {
            if (!middle.Pressed) { _seatPanDragging = false; return false; }
            if (!CanPanSeat) return false;
            _seatPanDragging = true;
            if (!PreviewPinned)
            {
                if (_hovered is { } id && _cards.TryGetValue(id, out var actor)) actor.SetHovered(false);
                _hovered = null; Preview(null);
            }
            GetViewport().SetInputAsHandled(); return true;
        }
        if (!_seatPanDragging) return false;
        if (@event is InputEventMouseMotion motion)
        {
            if (!CanPanSeat || (motion.ButtonMask & MouseButtonMask.Middle) == 0)
            { _seatPanDragging = false; return false; }
            if (float.IsFinite(motion.Relative.X) && float.IsFinite(motion.Relative.Y))
            {
                var units = _camera.Size / Math.Max(1, GetNode<Control>("Arena").Size.Y);
                var next = (_seatPan - new Vector2(motion.Relative.X, motion.Relative.Y / MathF.Sqrt(.5f)) * units)
                    .Clamp(-_seatPanLimit, _seatPanLimit);
                var change = next - _seatPan;
                _seatPan = next;
                // Mouse polling can exceed the frame rate; reuse the public fit instead
                // of rebuilding its outline/envelopes for every motion event.
                var right = _cameraTargetBasis.X;
                _cameraTarget += right * change.X + new Vector3(-right.Z, 0, right.X) * change.Y;
                if (_world.ReducedMotion) _camera.Position = _cameraTarget;
                GetNode<Button>("FocusPanReset").Disabled = _seatPan.IsZeroApprox();
            }
            GetViewport().SetInputAsHandled(); return true;
        }
        // A second button ends camera ownership without selecting/playing a card.
        if (@event is InputEventMouseButton)
        { _seatPanDragging = false; GetViewport().SetInputAsHandled(); return true; }
        return false;
    }
}
