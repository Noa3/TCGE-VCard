// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public enum AltZoomCloseReason
{
    None, AltReleased, Escape, WindowShortcut, WindowFocusLost, ApplicationFocusLost,
    MatchHidden, ViewInvalidated, GameplayBlocked, Cancelled,
}

public partial class MatchScreen
{
    public AltZoomCloseReason LastAltZoomCloseReason { get; private set; }
    private CardZoomView _altZoom = null!;
    private CardInstanceId? _zoomCard;
    private PlayerId _zoomViewer;
    private ZoneId? _zoomZone;
    private bool AltZoomActive => _altZoom is not null && _altZoom.Visible;

    private void InitializeAltZoom()
    {
        _previewPanel.GetNode<Control>("Content/Details/AltHint").Visible = !DeviceUi.IsMobile;
        _altZoom = GetNode<CardZoomView>("AltZoomLayer/CardZoom");
    }

    private CardView? ResolveAltZoomCard(CardInstanceId id, out ZoneId? zone)
    {
        zone = null;
        if (_view is null || _view.Outcome is not null) return null;
        var references = _view.Zones.SelectMany(z => z.Cards.Where(c => c.Id == id).Select(c => (Zone: z.Zone, Card: c))).Take(2).ToArray();
        if (references.Length != 1) return null;
        var currentZone = references[0].Zone;
        zone = currentZone;
        var known = _view.AllKnownCards.Where(c => c.Id == id).Take(2).ToArray();
        if (CardDamageTracker.IsDisclosed(_view, id)) return known.Length == 1 ? known[0] : null;
        if (references[0].Card.Revealed) return null;
        var inspections = _view.InspectableCards.Where(c => c.Id == id).Take(2).ToArray();
        if (inspections.Length != 1 || inspections[0].Zone != currentZone) return null;
        var printed = inspections[0];
        return new CardView(id, printed.Name, printed.OracleText, printed.Types, Array.Empty<string>(),
            Array.Empty<(string, int)>(), printed.PrintedPower, printed.PrintedToughness, 0, false, null, Array.Empty<CardInstanceId>())
            { SetCode = printed.SetCode, CollectorNumber = printed.CollectorNumber, PrintedManaCost = printed.PrintedManaCost, Finish = printed.Finish };
    }

    private void CloseAltZoom(AltZoomCloseReason reason = AltZoomCloseReason.Cancelled)
    {
        _zoomCard = null; _zoomZone = null;
        if (_altZoom is null || !_altZoom.Visible) return;
        // Preserve the first effective cause; late key-up/duplicate notifications are not new retirements.
        LastAltZoomCloseReason = reason;
        // Suppress the hand's transient Preview(null) while transferring input back.
        _hand.SetInteractionBlocked(GameplayBlocked);
        _altZoom.Close();
        _hovered = null;
        if (_previewPin.ButtonPressed && _preview.Card is not null) _previewPanel.Visible = true;
    }

    private void RefreshAltZoom()
    {
        if (!AltZoomActive || _zoomCard is not { } id) return;
        var card = ResolveAltZoomCard(id, out var zone);
        if (_view?.Viewer != _zoomViewer || zone != _zoomZone || card is null || GameplayBlocked)
        { CloseAltZoom(GameplayBlocked ? AltZoomCloseReason.GameplayBlocked : AltZoomCloseReason.ViewInvalidated); return; }
        _altZoom.ShowCard(card, DescribePreview(card), !CardDamageTracker.IsDisclosed(_view!, id));
        _hand.SetInteractionBlocked(true);
    }

    private bool HandleAltZoomInput(InputEvent input)
    {
        if (_altZoom is null) return false;
        if (input is InputEventKey { Keycode: Key.Alt } alt)
        {

            if (!alt.Pressed) { var active = AltZoomActive; CloseAltZoom(AltZoomCloseReason.AltReleased); return active; }
            if (alt.Echo || alt.CtrlPressed || alt.MetaPressed || AltZoomActive || GameplayBlocked || !IsVisibleInTree()
                || GetViewport().GuiIsDragging() || _hand.HasActiveGesture) return AltZoomActive;
            var owner = GetViewport().GuiGetFocusOwner();
            if (owner is LineEdit or TextEdit || owner is not null && !IsAncestorOf(owner)) return false;
            var candidate = _hand.CardUnderPointer(GetGlobalTransformWithCanvas() * Pointer)?.Id ?? PickBoard(ignorePreview: true);

            if (candidate is not { } id || ResolveAltZoomCard(id, out var zone) is not { } card) return false;
            LastAltZoomCloseReason = AltZoomCloseReason.None;
            _zoomCard = id; _zoomViewer = _view!.Viewer; _zoomZone = zone;
            _seatPanDragging = false;
            _altZoom.ShowCard(card, DescribePreview(card), !CardDamageTracker.IsDisclosed(_view!, id));
            _hand.SetInteractionBlocked(true);
            _previewPanel.Visible = false;
            _altZoom.SetPointer(0);
            return true;
        }
        if (!AltZoomActive) return false;
        if (input is InputEventKey { Pressed: true, Keycode: Key.Escape }) { CloseAltZoom(AltZoomCloseReason.Escape); return true; }
        // Leave OS window-switch/close shortcuts alone, but never keep a stale inspection behind them.
        if (input is InputEventKey { Pressed: true, AltPressed: true } key && key.Keycode is Key.Tab or Key.F4)
        { CloseAltZoom(AltZoomCloseReason.WindowShortcut); return false; }
        if (input is InputEventMouseMotion) _altZoom.SetPointer(Pointer.Y / Math.Max(1, Size.Y));
        return input is InputEventMouse or InputEventKey;
    }
}
