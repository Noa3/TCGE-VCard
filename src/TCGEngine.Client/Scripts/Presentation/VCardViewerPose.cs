// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>
/// How the card of the viewer is held and from how near it is looked at. Lengths are card widths, angles radians, and a point on
/// the screen is given from its middle in halves of its height, x to the right and y up, so nothing here knows a window's size.
/// </summary>
/// <remarks>
/// Zooming narrows the view instead of moving the eye nearer: the eye can never enter a card that is turned towards it, and the
/// foil keeps answering to the angle the card is held at.
/// </remarks>
public sealed class VCardViewerPose
{
    public const float CardHalfWidth = .5f, CardHalfHeight = 88f / 63f / 2;
    public const float MinimumZoom = .7f, MaximumZoom = 6f;
    /// <summary>A card is tilted up or down as far as its picture can still be made out.</summary>
    public const float MaximumPitch = 1.25f;
    // A drag over the whole height of the screen turns the card a little more than half round.
    private const float TurnPerHeight = MathF.PI * 1.15f;
    private const float Slowing = 5.5f, IntroTime = .9f;

    private readonly float _halfHeight;
    private float _spin, _tip, _held, _idle;
    private float? _yawGoal, _pitchGoal, _zoomGoal;
    private (float X, float Y)? _panGoal;
    private bool _touched, _grabbed;
    private (float, float, float, float, float) _seen = (float.NaN, 0, 0, 0, 0);

    /// <param name="halfHeight">Half the height of what the eye sees at zoom 1, in card widths.</param>
    /// <param name="still">Reduced motion: the card is shown at once and never moves by itself.</param>
    public VCardViewerPose(float halfHeight, bool still)
    {
        _halfHeight = halfHeight; Still = still;
        if (!still) Yaw = -1.1f;
    }

    public bool Still { get; set; }
    public float Yaw { get; private set; }
    public float Pitch { get; private set; }
    public float Zoom { get; private set; } = 1;
    public float PanX { get; private set; }
    public float PanY { get; private set; }

    /// <summary>Whether the back looks at the viewer.</summary>
    public bool ShowsBack => MathF.Cos(_yawGoal ?? Yaw) < 0;

    /// <summary>A finger or button takes hold of the card: whatever ran on stops.</summary>
    public void Grab() { Take(); Stop(); _yawGoal = _pitchGoal = null; _grabbed = true; }

    /// <summary>A drag by a way on the screen: right turns the card to the right, up tips it back.</summary>
    public void Turn(float x, float y, float seconds)
    {
        Take(); _yawGoal = _pitchGoal = null;
        var yaw = x / 2 * TurnPerHeight; var pitch = -y / 2 * TurnPerHeight;
        Yaw += yaw; Pitch = Math.Clamp(Pitch + pitch, -MaximumPitch, MaximumPitch);
        // The speed of the last moments, not of one event: a mouse sends them unevenly.
        var share = Math.Clamp(seconds * 18, .05f, 1);
        if (seconds > 0) { _spin += (yaw / seconds - _spin) * share; _tip += (pitch / seconds - _tip) * share; }
        _held = .08f;
    }

    /// <summary>The finger or button is let go: the card runs on if it was moving just now.</summary>
    public void LetGo() { _grabbed = false; if (_held <= 0 || Still) Stop(); }

    /// <summary>Moves the view over the card by a way on the screen; the card follows the hand.</summary>
    public void Shift(float x, float y)
    {
        Take(); _panGoal = null;
        PanX -= x * _halfHeight / Zoom; PanY -= y * _halfHeight / Zoom; Hold();
    }

    /// <summary>Nearer (above 1) or further away; the place of the card under the point stays under it.</summary>
    public void ZoomAt(float factor, float x, float y)
    {
        Take(); _zoomGoal = null; _panGoal = null;
        var before = Zoom; Zoom = Math.Clamp(Zoom * factor, MinimumZoom, MaximumZoom);
        PanX += x * _halfHeight * (1 / before - 1 / Zoom); PanY += y * _halfHeight * (1 / before - 1 / Zoom); Hold();
    }

    /// <summary>Turns the other side to the front.</summary>
    public void Flip()
    {
        Take(); Stop();
        var side = MathF.Round((_yawGoal ?? Yaw) / MathF.PI);
        _yawGoal = (side + 1) * MathF.PI; _pitchGoal = 0; Settle();
    }

    /// <summary>The front, straight and whole.</summary>
    public void Reset()
    {
        Take(); Stop();
        _yawGoal = MathF.Round(Yaw / MathF.Tau) * MathF.Tau; _pitchGoal = 0; _zoomGoal = 1; _panGoal = (0, 0); Settle();
    }

    /// <summary>Lets time pass. True when the card is held otherwise than at the last step, whether a hand or time moved it.</summary>
    public bool Step(float seconds)
    {
        Move(seconds);
        var now = (Yaw, Pitch, Zoom, PanX, PanY);
        if (now == _seen) return false;
        _seen = now;
        return true;
    }

    private void Move(float seconds)
    {
        _held = Math.Max(0, _held - seconds);
        if (!_touched)
        {
            if (Still) { Yaw = Pitch = 0; return; }
            // It turns in from the side and sways until somebody takes it: that is what shows a foil.
            _idle += seconds;
            var here = 1 - MathF.Pow(1 - Math.Min(1, _idle / IntroTime), 3);
            Yaw = -1.1f * (1 - here) + .30f * MathF.Sin(_idle * .8f) * here; Pitch = .10f * MathF.Sin(_idle * .55f) * here;
            return;
        }
        var near = 1 - MathF.Exp(-9 * seconds);
        if (_yawGoal is { } yaw) { Yaw += (yaw - Yaw) * near; if (MathF.Abs(yaw - Yaw) < .0008f) { Yaw = yaw; _yawGoal = null; } }
        if (_pitchGoal is { } pitch) { Pitch += (pitch - Pitch) * near; if (MathF.Abs(pitch - Pitch) < .0008f) { Pitch = pitch; _pitchGoal = null; } }
        if (_zoomGoal is { } zoom) { Zoom += (zoom - Zoom) * near; if (MathF.Abs(zoom - Zoom) < .0008f) { Zoom = zoom; _zoomGoal = null; } }
        if (_panGoal is { } pan)
        {
            PanX += (pan.X - PanX) * near; PanY += (pan.Y - PanY) * near;
            if (MathF.Abs(pan.X - PanX) + MathF.Abs(pan.Y - PanY) < .0008f) { (PanX, PanY) = pan; _panGoal = null; }
        }
        if (!_grabbed && (_spin != 0 || _tip != 0))
        {
            Yaw += _spin * seconds; Pitch = Math.Clamp(Pitch + _tip * seconds, -MaximumPitch, MaximumPitch);
            var left = MathF.Exp(-Slowing * seconds); _spin *= left; _tip *= left;
            if (MathF.Abs(_spin) + MathF.Abs(_tip) < .01f) Stop();
        }
    }

    private void Take() => _touched = true;
    private void Stop() => _spin = _tip = 0;

    // With reduced motion a goal is a place, not a way.
    private void Settle()
    {
        if (!Still) return;
        Yaw = _yawGoal ?? Yaw; Pitch = _pitchGoal ?? Pitch; Zoom = _zoomGoal ?? Zoom; (PanX, PanY) = _panGoal ?? (PanX, PanY);
        _yawGoal = _pitchGoal = _zoomGoal = null; _panGoal = null;
    }

    // The middle of the view stays on the card, and a card seen whole stays in the middle.
    private void Hold()
    {
        var reach = Math.Max(0, 1 - 1 / Zoom);
        PanX = Math.Clamp(PanX, -CardHalfWidth * reach, CardHalfWidth * reach); PanY = Math.Clamp(PanY, -CardHalfHeight * reach, CardHalfHeight * reach);
    }
}
