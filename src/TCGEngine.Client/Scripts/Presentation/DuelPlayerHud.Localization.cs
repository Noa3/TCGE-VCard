// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class DuelPlayerHud
{
    private string? _roleKey, _presenceElapsed;
    private int _handCount, _libraryCount;
    private bool _hasCaptionData;
    private PlayerMonuments.Mark[] _publicMonuments = [];
    private string? _scoreCaptionKey;
    private string _rawScoreCaption = "";
    private IReadOnlyDictionary<string, int>? _publicResourceRows;
    private bool _vcardRows, _vcardActiveSeat;
    private object[] _scoreCaptionArgs = [];

    /// <summary>The points that win this match, when the table counts points towards a goal; null otherwise.</summary>
    public int? PointsToWin { get; set; }

    /// <summary>The turns each player takes before a round's combat; null when the table has none.</summary>
    public int? TurnsPerRound { get; set; }
    private (bool Visible, string Text, string Tooltip) _resourceCaption;

    public override void _Notification(int what)
    {
        if (what == NotificationTranslationChanged && _zones is not null)
            Callable.From(RefreshHudLanguage).CallDeferred();
    }

    private void RefreshHudLanguage()
    {
        if (!IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion() || _zones is null) return;
        _zones.Text = UiLocalization.Text("match.hud.zones");
        RefreshPresenceLanguage();
        if (!_hasCaptionData) return;
        _name.TooltipText = _name.Text + PlayerMonuments.Tooltip(_publicMonuments);
        _offices.Text = PlayerMonuments.Offices(_publicMonuments); _offices.Visible = _offices.Text.Length>0;
        _caption.Text = _scoreCaptionKey is null ? TCGEngine.Client.Localization.ServerTextLocalization.Localize(_rawScoreCaption) : UiLocalization.Text(_scoreCaptionKey, _scoreCaptionArgs);
        _caption.TooltipText = _caption.Text;
        var resource = _publicResourceRows is null ? _resourceCaption
            : _vcardRows ? PlayerHudPresentation.VCardResources(_publicResourceRows, _vcardActiveSeat, TurnsPerRound, (key, args) => UiLocalization.Text(key, args))
            : _resourceCaption;
        _resources.Visible = resource.Visible;
        _resources.Text = resource.Text;
        _resources.TooltipText = resource.Tooltip;
        _roles.Text = _roleKey is null ? "" : UiLocalization.Text(_roleKey);
        _roles.Visible = _roleKey is not null;
        _roles.TooltipText = _roles.Text;
        _counts.Text = UiLocalization.Text("match.hud.counts", _handCount, _libraryCount);
        // Only already-authorized displayed values survive a locale refresh; never reapply the crest.
        TooltipText = UiLocalization.Text("match.hud.tooltip", _name.Text, DisplayedSeatScore, _caption.Text, _roles.Text, _counts.Text);
        _counts.TooltipText = TooltipText;
        _badge?.RefreshBadgeLanguage();
    }

    private void RefreshPresenceLanguage()
    {
        if (_presenceBadge is null) return;
        _presenceBadge.Visible = _presenceElapsed is not null;
        _presenceTime.Text = _presenceElapsed is null ? "" : UiLocalization.Text("match.presence.badge", _presenceElapsed);
        _presenceBadge.TooltipText = UiLocalization.Text("match.hud.presence_help");
    }
}
