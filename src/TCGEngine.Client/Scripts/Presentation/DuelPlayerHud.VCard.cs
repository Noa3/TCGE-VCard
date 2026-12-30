// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The seat panel at a VCard table: VCard's seat badge in place of the life crest, and the panel styled as part of
/// the same show (navy plates with the seat colour's LED edge, silver rows, VCard's role words).
/// </summary>
/// <remarks>
/// <para>
/// <b>Every other game keeps its crest.</b> The badge is chosen per profile when a view is applied; a seat panel of
/// any other table builds and keeps the <see cref="LifeCrest"/> exactly as before. <see cref="VCardSeat"/> lets the
/// match screen build the right one from the start, so a VCard match never creates a life crest at all.
/// </para>
/// <para>
/// <b>Names stay.</b> Rows keep their node names and catalogue keys (checks read <c>Crest</c>, <c>Roles</c>,
/// <c>ScoreCaption</c>, <c>Counts</c>, <c>Resources</c>, <c>PublicZones</c>); only colours, plates and the role
/// wording change.
/// </para>
/// </remarks>
public partial class DuelPlayerHud
{
    private VCardSeatBadge? _badge;
    private StyleBoxFlat? _vcardPlate, _vcardNamePlate, _vcardZones, _vcardZonesHover;
    private Color _vcardSeat = new(VCardSeatBadgePresentation.NearHex);
    private bool _vcardStyled;

    /// <summary>Build VCard's seat badge instead of the life crest (set before the panel enters the tree).</summary>
    public bool VCardSeat { get; set; }

    /// <summary>The game whose stored card pictures the VCard badge may show; null shows emblems only.</summary>
    public string? PictureGame { get; set; }

    /// <summary>The seat badge or the life crest, whichever this table uses; its node is always named <c>Crest</c>.</summary>
    private Control SeatBadge => _badge is not null ? _badge : _crest!;

    /// <summary>The score the seat's badge shows, whichever badge it is.</summary>
    private string DisplayedSeatScore => _badge?.DisplayedScore ?? _crest?.DisplayedScore ?? "";

    /// <summary>VCard's seat badge, or null at any other table.</summary>
    internal VCardSeatBadge? VCardBadge => _badge;

    /// <summary>A lesson speaks about this seat's points: the badge says so until it is told to stop.</summary>
    public void PointAtScore(bool on) { if (_badge is not null) _badge.Pointed = on; }

    /// <summary>The points and the goal they count towards, in global coordinates: the part of the panel a lesson lights.</summary>
    public Rect2 ScoreRect
    {
        get
        {
            if (_badge is null) return GetGlobalRect(); // Another game's lesson lights the whole panel, as it was laid out for.
            var badge = _badge.GetGlobalRect();
            return _caption.IsVisibleInTree() ? badge.Merge(_caption.GetGlobalRect()) : badge;
        }
    }

    private void CreateSeatBadge(bool vcard)
    {
        Control slot = vcard ? _badge = new VCardSeatBadge { Name = "Crest" } : _crest = new LifeCrest { Name = "Crest" };
        AddChild(slot);
    }

    /// <summary>Swaps crest and badge when the table's game differs from the one the panel was built for.</summary>
    private void EnsureSeatBadge(bool vcard)
    {
        if (vcard == (_badge is not null)) return;
        var old = SeatBadge; var index = old.GetIndex();
        old.RemoveChild(_presenceBadge); old.RemoveChild(_target);
        RemoveChild(old); old.QueueFree();
        _crest = null; _badge = null;
        CreateSeatBadge(vcard); MoveChild(SeatBadge, index);
        SeatBadge.AddChild(_presenceBadge); SeatBadge.AddChild(_target);
        _target.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    /// <summary>Colours and plates of a VCard seat; any other table gets the panel's own look back.</summary>
    private void ApplySeatPanelStyle(PlayerView view, PlayerViewEntry player, bool vcard, bool hasInput)
    {
        if (!vcard)
        {
            // Only a panel that was styled for VCard is put back; any other keeps its untouched look.
            if (!_vcardStyled) return;
            _vcardStyled = false;
            _name.AddThemeColorOverride("font_color", MatchStyle.Text);
            foreach (var row in new[] { _caption, _counts }) row.AddThemeColorOverride("font_color", MatchStyle.Muted);
            _zones.RemoveThemeStyleboxOverride("hover");
            MatchStyle.AddBox(_zones, "normal", new Color(UiLook.Now.HudZones), MatchStyle.Gold.Darkened(.55f), 5);
            return;
        }
        _vcardStyled = true;
        var side = VCardSeatBadgePresentation.SideOf(view, player.Id);
        _vcardSeat = new Color(VCardSeatBadgePresentation.SeatHex(side));
        var ink = new Color(VCardSeatBadgePresentation.InkHex);
        _vcardPlate ??= new StyleBoxFlat();
        Plate(_vcardPlate, ink with { A = .92f }, _vcardSeat with { A = .55f }, 10);
        _vcardPlate.BorderWidthLeft = 3; // The LED edge on the stage side, in the seat colour.
        _vcardNamePlate ??= new StyleBoxFlat();
        Plate(_vcardNamePlate, _vcardSeat.Darkened(.72f) with { A = .95f }, _vcardSeat with { A = .8f }, 12);
        _name.AddThemeColorOverride("font_color", Colors.White);
        var silver = new Color("c9d6e4");
        foreach (var row in new[] { _caption, _counts }) row.AddThemeColorOverride("font_color", silver);
        _resources.AddThemeColorOverride("font_color", _vcardSeat.Lightened(.35f));
        _roles.AddThemeColorOverride("font_color", player.HasLost ? MatchStyle.Danger : hasInput ? _vcardSeat.Lightened(.25f) : silver);
        _vcardZones ??= new StyleBoxFlat(); _vcardZonesHover ??= new StyleBoxFlat();
        Plate(_vcardZones, ink with { A = .9f }, _vcardSeat with { A = .45f }, 8);
        Plate(_vcardZonesHover, _vcardSeat.Darkened(.6f), _vcardSeat, 8);
        _zones.AddThemeStyleboxOverride("normal", _vcardZones);
        _zones.AddThemeStyleboxOverride("hover", _vcardZonesHover);
    }

    private static void Plate(StyleBoxFlat box, Color fill, Color border, int radius)
    {
        box.BgColor = fill; box.BorderColor = border; box.SetBorderWidthAll(1); box.SetCornerRadiusAll(radius);
        box.ContentMarginLeft = box.ContentMarginRight = 6; box.ContentMarginTop = box.ContentMarginBottom = 2;
    }

    private void DisposeVCardStyle()
    {
        _vcardPlate?.Dispose(); _vcardNamePlate?.Dispose(); _vcardZones?.Dispose(); _vcardZonesHover?.Dispose();
    }
}
