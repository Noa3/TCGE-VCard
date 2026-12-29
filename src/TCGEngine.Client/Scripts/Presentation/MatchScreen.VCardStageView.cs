// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// How the VCard stage fills the screen: the lens over it, the hand in front of it and the captions on its spots.
/// </summary>
/// <remarks>
/// <para>
/// <b>The show reaches every edge.</b> The stage is rendered under the prompt card and the hand, not beside them, and its
/// centre stays in the middle of the part neither covers. The hand rests with its lower third below the screen and comes
/// up whole when the player reaches for it, which leaves the height to the cards on the stage.
/// </para>
/// <para>
/// <b>Captions name places, cards name themselves.</b> A caption stands inside its empty spot; once a card lies there it
/// goes, except the live badge over the two VTubers that fight.
/// </para>
/// </remarks>
public partial class MatchScreen
{
    // A little flatter than the duel table's view: the set pieces and the audience have a height to show.
    private static readonly Vector3 VCardEye = new(0, 18f, 8.2f), VCardAim = new(0, 0, 1.18f);

    /// <summary>Half the stage's width in table units that must fit beside the prompt card: the World to the piles.</summary>
    private const float VCardHalfWidth = 8.55f;

    /// <summary>How far the hand rests below the edge of the screen, and how large its cards are.</summary>
    private const float VCardHandDrop = 124f, VCardHandScale = .78f;

    private const float StagePanelTop = 26;

    /// <summary>True while a two-player VCard match fills the screen with its stage.</summary>
    private bool HasStageOverlay => _presentation == MatchPresentationProfile.VCard && _view?.Players.Count == 2 && _fieldLayout is not null;

    /// <summary>A spot that states its card's depth decides itself: the live VTubers whole, the Backstage as tiles.</summary>
    private CardDisplayMode CardModeOn(DuelFieldSlot slot) => slot.CardDepth switch
    {
        null => _cardMode,
        VCardStageLayout.TileDepth => CardDisplayMode.Compact,
        _ => CardDisplayMode.Full,
    };

    /// <summary>Half the depth of a card body on a stage spot at scale 1.</summary>
    private float HalfCardDepth(DuelFieldSlot slot) => (slot.CardDepth ?? (_cardMode == CardDisplayMode.Compact ? 1.3f : 1.82f)) / 2;

    /// <summary>How many display pixels one pixel of a card face covers on this spot, so its surface is drawn that fine.</summary>
    private float SurfaceDensityOn(DuelFieldSlot slot)
    {
        var height = Math.Max(1, GetNode<Control>("Arena").Size.Y);
        var perUnit = height / (2 * VCardEye.DistanceTo(VCardAim) * Mathf.Tan(Mathf.DegToRad(_camera.Fov) / 2));
        return perUnit * 1.245f * slot.CardScale / CardFace.FaceSize.X * _world.TableDensity;
    }

    /// <summary>The words of the open question, at a VCard table without the paragraph number.</summary>
    private string QuestionText(DecisionView decision)
    {
        var text = DecisionLabels.Prompt(decision, UiLocalization.Text);
        if (_presentation != MatchPresentationProfile.VCard) return text;
        text = VCardEffectPresentation.Question(text);
        if (VCardEffectPresentation.PlacesTheFirstFaceDown(decision.Prompt)) return text + "\n" + UiLocalization.Text("match.vcard.setup_reveal");
        return DiscardReason(decision) is { } reason ? text + "\n" + reason : text;
    }

    /// <summary>The show's own light on the main button instead of the shared brass.</summary>
    private void DressStageButtons()
    {
        if (_presentation != MatchPresentationProfile.VCard) return;
        var light = VCardStageStyle.Backstage;
        MatchStyle.AddBox(_primary, "normal", light, light, 10);
        MatchStyle.AddBox(_primary, "hover", light.Lightened(.25f), Colors.White, 10);
        MatchStyle.AddBox(_primary, "pressed", light.Darkened(.12f), light, 10);
        MatchStyle.AddBox(_primary, "hover_pressed", light.Darkened(.12f), light, 10);
    }

    private void KeepWholeStageCards()
    {
        if (_view is null || _fieldLayout is null) return;
        foreach (var slot in _fieldLayout.Where(slot => slot.CardDepth is not null))
            foreach (var card in _view.Zones.Where(zone => zone.Zone == slot.Id).SelectMany(zone => zone.Cards))
                if (_cards.TryGetValue(card.Id, out var actor)) actor.SetDisplayMode(CardModeOn(slot));
    }

    /// <summary>Gives the stage the whole screen and lowers the hand; every other table gets its own arrangement back.</summary>
    private void ConfigureStageOverlay()
    {
        var stage = HasStageOverlay;
        _hand.SetRest(stage ? VCardHandDrop : 0, stage ? VCardHandScale : HandController.DefaultScale);
        // What can be played, and the button that plays it, have to be seen on a phone as well.
        _hand.GlowWeight = stage ? 2.2f : 1;
        if (_glow is not null) _glow.Weight = stage ? 1.6f : 1;
        if (_ring is not null) _ring.Bold = stage;
        if (!stage) return;
        // The opponent's panel starts at the upper edge (no header stands there), clear of the World platform below it.
        var panel = GetNode<Control>("Opponent");
        if (_tableMode && panel.OffsetTop > StagePanelTop) { panel.OffsetBottom -= panel.OffsetTop - StagePanelTop; panel.OffsetTop = StagePanelTop; }
        GetNode<Control>("BoardInput").OffsetBottom = -(230 - VCardHandDrop); // spots reach down between the resting cards
        _camera.Position = VCardEye;
        _camera.LookAt(VCardAim, Vector3.Up);
    }

    /// <summary>The lens over the stage: wide enough for its width, centred in the part the prompt card leaves free.</summary>
    private void ResizeStageOverlay()
    {
        var full = GetNode<Control>("Arena").Size;
        var free = GetNode<Control>("Rail").Visible ? GetNode<Control>("BoardInput").Size.X : full.X;
        var height = Math.Max(1, full.Y);
        var distance = VCardEye.DistanceTo(VCardAim);
        var halfAngle = Math.Max(Mathf.Tan(Mathf.DegToRad(_presentation.MinimumFov) / 2), VCardHalfWidth * height / (distance * Math.Max(1, free)));
        _camera.Fov = Mathf.RadToDeg(2 * Mathf.Atan(halfAngle));
        _camera.Position = VCardEye + _camera.Basis.X * ((full.X - free) * distance * halfAngle / height);
    }

    /// <summary>An empty spot's caption stands in the spot; the live badge stays beside the VTuber that fights.</summary>
    private void PositionStageCaption(DuelFieldSlot slot, Label label, Control area)
    {
        var occupied = _view!.Zones.Any(zone => zone.Zone == slot.Id && (zone.Cards.Count > 0 || zone.Count > 0));
        var live = slot.Id.Kind == ZoneKind.ActiveSpot;
        // The badge takes the corner of the stage no card and no Support reaches: beside the VTuber, at the middle line.
        var side = Math.Sign(slot.Position.Y);
        var point = occupied && live ? new Vector3(side * 2.45f, slot.Height, side * .55f) : new Vector3(slot.Position.X, slot.Height, slot.Position.Y);
        label.Position = _camera.UnprojectPosition(point) + area.Position - label.Size / 2;
        label.Visible = label.Text.Length > 0 && (!occupied || live) && !_camera.IsPositionBehind(point) && area.GetRect().Encloses(label.GetRect());
    }
}
