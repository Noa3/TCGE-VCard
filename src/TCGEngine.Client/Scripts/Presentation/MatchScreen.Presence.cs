// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;
using TCGEngine.Server;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private MatchPresenceView? _presence;
    private PanelContainer _presencePanel = null!;
    private Label _presenceHeading = null!, _presenceDetail = null!;
    private HBoxContainer _presenceButtons = null!;
    private Button _waitPresence = null!, _continuePresence = null!;
    private double _presenceAge, _policyAge;
    private long? _policyPending;
    private string? _policyNotice;
    private bool _hasAbsentPlayers;
    public MatchPresenceView? Presence => _presence;
    public event Action<long,bool>? ReconnectPolicyRequested;

    private void CreatePresence()
    {
        _presencePanel = new PanelContainer { Name="PresencePanel", Visible=false };
        _presencePanel.AddThemeStyleboxOverride("panel",MatchStyle.Box(new Color(UiLook.Now.PresencePanel),MatchStyle.Gold.Darkened(.3f),7));
        var content = new VBoxContainer(); _presencePanel.AddChild(content);
        _presenceHeading=MatchStyle.Label("",15,MatchStyle.Gold); _presenceHeading.Name="PresenceHeading"; content.AddChild(_presenceHeading);
        _presenceDetail=MatchStyle.Label("",13,MatchStyle.Text); _presenceDetail.Name="PresenceDetail";
        _presenceDetail.AutowrapMode=TextServer.AutowrapMode.WordSmart; content.AddChild(_presenceDetail);
        _presenceButtons=new HBoxContainer(); content.AddChild(_presenceButtons);
        _waitPresence=PresenceButton("WaitReconnect","match.presence.wait",true);
        _continuePresence=PresenceButton("ContinueWithoutPlayer","match.presence.continue",false);
        var rail=GetNode<VBoxContainer>("Rail/Content"); rail.AddChild(_presencePanel); rail.MoveChild(_presencePanel,1);
    }

    private Button PresenceButton(string name,string text,bool wait)
    {
        var button=MatchStyle.Button(text); button.Name=name; button.CustomMinimumSize=new Vector2(0,34);
        button.AddThemeFontSizeOverride("font_size",13); button.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        button.TooltipText=wait ? "match.presence.wait_tooltip" : "match.presence.continue_tooltip";
        button.Pressed+=()=>
        {
            if (!IsInsideTree() || IsQueuedForDeletion() || !IsVisibleInTree()
                || !GodotObject.IsInstanceValid(button) || button.IsQueuedForDeletion()
                || !button.IsVisibleInTree() || button.Disabled
                || _presence is not { CanChoose:true } || _policyPending is not null || MenuOpen) return;
            _policyNotice = null;
            _policyPending=_presence.Revision; _policyAge=0; RefreshPresenceUi();
            ReconnectPolicyRequested?.Invoke(_presence.Revision,wait);
        };
        _presenceButtons.AddChild(button); return button;
    }

    public void ApplyPresence(MatchPresenceView? presence)
    {
        if (presence?.Revision != _presence?.Revision)
        {
            _policyPending = null;
            _policyNotice = null;
        }
        _hasAbsentPlayers = presence?.Players.Any(p => !p.Connected && !p.IsBot) == true;
        _presence=presence; _presenceAge=0;
        if (!IsNodeReady()) return;
        _hand.SetInteractionBlocked(GameplayBlocked || AltZoomActive);
        if (presence?.WaitingForReconnect==true) Cancel(); else BuildActions();
        RefreshPresenceUi();
        OnPresenceForBots();
    }

    public void RejectReconnectPolicy()
    {
        _policyPending = null;
        _policyNotice = "match.presence.declined";
        if (IsNodeReady()) RefreshPresenceUi();
    }

    private void TickPresence(double delta)
    {
        if (!_hasAbsentPlayers && _policyPending is null) return;
        var old = (int)_presenceAge;
        _presenceAge += delta;
        var refresh = (int)_presenceAge != old;
        if (_policyPending is not null)
        {
            var previous = _policyAge;
            _policyAge += delta;
            if (_policyAge >= 8)
            {
                _policyPending = null;
                _policyNotice = "match.presence.unconfirmed";
                refresh = true;
            }
            else if (previous < SlowReplySeconds && _policyAge >= SlowReplySeconds) refresh = true;
        }
        if (refresh) RefreshPresenceUi();
    }

    private void RefreshPresenceUi()
    {
        if (_presencePanel is null || _view is null) return;
        var absent=_presence?.Players.Where(p=>!p.Connected && !p.IsBot &&
            _view.Players.Any(v=>v.Id.Value==p.Index && !v.HasLost)).ToArray() ?? Array.Empty<PlayerPresenceView>();
        _presencePanel.Visible=absent.Length>0;
        if (absent.Length>0)
        {
            _presenceHeading.Text=_presence!.ChoiceRequired ? "match.presence.alone"
                : _presence.WaitingForReconnect ? "match.presence.waiting" : "match.presence.offline";
            var players=string.Join("\n",absent.Select(p=>UiLocalization.Text("match.presence.player",
                _view.Players.FirstOrDefault(v=>v.Id.Value==p.Index)?.DisplayName
                    ?? UiLocalization.Text("room.seat.fallback_name",p.Index+1),AbsenceText(p))));
            var message=_presence.BlockedReason is not null ? "match.presence.decision_required" : _presence.CanChoose
                ? _presence.WaitingForReconnect ? "match.presence.your_choice" : "match.presence.auto_pass"
                : _presence.WaitingForReconnect ? "match.presence.waiting_players" : "match.presence.playing";
            _presenceDetail.Text=UiLocalization.Text("match.presence.details",players,UiLocalization.Text(message));
            var notice = _policyPending is null ? _policyNotice
                : _policyAge < SlowReplySeconds ? "match.action.sending" : "match.action.waiting_reply";
            if (_presence.CanChoose && notice is not null)
                _presenceDetail.Text += "\n" + UiLocalization.Text(notice);
            _presenceButtons.Visible=_presence.CanChoose;
            _waitPresence.Disabled=_policyPending is not null || (_presence.WaitingForReconnect && !_presence.ChoiceRequired);
            _continuePresence.Disabled=_policyPending is not null || !_presence.WaitingForReconnect;
        }
        foreach (var parent in new[]{GetNode("Player"),GetNode("Opponent")})
            foreach (var hud in parent.GetChildren().OfType<DuelPlayerHud>())
            {
                var entry=_presence?.Players.FirstOrDefault(p=>p.Index==hud.Player?.Value);
                hud.SetPresence(entry is { Connected:false,IsBot:false } ? AbsenceText(entry) : null);
            }
        foreach (var (id,panel) in _seatPanels)
        {
            var entry=_presence?.Players.FirstOrDefault(p=>p.Index==id.Value);
            if (panel is not Button button) continue;
            var badge=button.GetNodeOrNull<Label>("PresenceBadge");
            if (badge is null)
            {
                badge=MatchStyle.Label("",12,MatchStyle.Gold); badge.Name="PresenceBadge";
                badge.MouseFilter=MouseFilterEnum.Ignore; badge.Position=new Vector2(0,-21);
                badge.Size=new Vector2(180,20); badge.HorizontalAlignment=HorizontalAlignment.Center;
                badge.AddThemeConstantOverride("outline_size",4); badge.AddThemeColorOverride("font_outline_color",new Color(UiLook.Now.HudOutline)); button.AddChild(badge);
            }
            badge.Visible=entry is { Connected:false,IsBot:false };
            if (badge.Visible) badge.Text=UiLocalization.Text("match.presence.badge",AbsenceText(entry!));
        }
    }

    private string AbsenceText(PlayerPresenceView player)
    {
        var seconds=(long)(player.DisconnectedSeconds??0)+(long)_presenceAge;
        return seconds>=3600 ? $"{seconds/3600}:{seconds/60%60:00}:{seconds%60:00}" : $"{seconds/60:00}:{seconds%60:00}";
    }
}
