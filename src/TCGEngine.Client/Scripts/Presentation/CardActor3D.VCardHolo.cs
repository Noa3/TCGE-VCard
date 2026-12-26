// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The light of a VCard version on a card in play: one more layer in the material of the card's face, over the picture
/// that was drawn once. No picture is drawn again for it, and a card without a light has no layer.
/// </summary>
public partial class CardActor3D
{
    private const float HoloGlintTime = .8f;
    private ShaderMaterial? _holoLight;
    private VCardHoloLook _holoLook;
    private Tween? _holoGlint;
    private (CardInstanceId Id, string Number)? _holoShown;
    private bool _holoPlaced, _holoArrived;

    internal VCardHoloLook TableHolo => FaceGeometry.MaterialOverlay is null ? VCardHoloLook.None : _holoLook;

    /// <summary>Whether a glint is crossing the card right now.</summary>
    internal bool TableGlinting => _holoGlint is { } glint && glint.IsValid() && glint.IsRunning();

    private void SyncHolo()
    {
        // The layer belongs to the drawn face: a back, a room's back picture and a face-down card have none.
        var look = _lastRevealed && _face.Revealed ? _face.HoloLook : VCardHoloLook.None;
        if (look != _holoLook)
        {
            FaceGeometry.MaterialOverlay = null; _holoLight?.Dispose();
            _holoLight = look == VCardHoloLook.None ? null : VCardHoloSettings.Material(look, table: true);
            _holoLook = _holoLight is null ? VCardHoloLook.None : look;
            FaceGeometry.MaterialOverlay = _holoLight;
        }
        if (_holoLight is not null)
        {
            var whole = DisplayMode == CardDisplayMode.Full;
            _holoLight.SetShaderParameter("strength", VCardHoloLooks.Strength(VCardHoloSettings.Level) * .5f);
            _holoLight.SetShaderParameter("drift", VCardHoloSettings.Still ? 0f : 1f);
            _holoLight.SetShaderParameter("size", new Vector2(1, _face.RenderSize.Y / _face.RenderSize.X));
            _holoLight.SetShaderParameter("whole_print", whole);
            _holoLight.SetShaderParameter("turned", _face.Turned && !whole);
        }
        // A glint for a card that was turned up or took another's place; a first view shows its cards as they lie.
        (CardInstanceId, string)? shown = _holoLook != VCardHoloLook.None && _lastCard is { } card ? (card.Id, card.CollectorNumber) : null;
        if (_holoPlaced && shown is not null && shown != _holoShown) GlintHolo();
        _holoPlaced = true; _holoShown = shown;
    }

    // The first place a card is given: at once for the cards of a first view, with motion for one that came to the table later.
    private void ArriveHolo(bool immediate)
    {
        if (!_holoArrived && !immediate) GlintHolo();
        _holoArrived = true;
    }

    /// <summary>One short glint across the card's light; none without a light and none with reduced motion.</summary>
    private void GlintHolo()
    {
        if (_holoLight is null || VCardHoloSettings.Still || !IsInsideTree()) return;
        _holoGlint?.Kill();
        var light = _holoLight;
        _holoGlint = CreateTween();
        _holoGlint.TweenMethod(Callable.From<float>(value => { if (ReferenceEquals(light, _holoLight)) light.SetShaderParameter("glint", value); }), 0f, 1f, HoloGlintTime);
    }

    private void ReleaseHolo()
    {
        _holoGlint?.Kill(); _holoGlint = null;
        if (IsInstanceValid(FaceGeometry)) FaceGeometry.MaterialOverlay = null;
        _holoLight?.Dispose(); _holoLight = null; _holoLook = VCardHoloLook.None;
    }
}
