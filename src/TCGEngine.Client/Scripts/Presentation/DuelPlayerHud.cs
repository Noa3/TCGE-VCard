// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Persistent display-only player identity, public counts, resource values and life crest.</summary>
public partial class DuelPlayerHud : VBoxContainer
{
    private Label _name = null!, _roles = null!, _caption = null!, _counts = null!, _resources = null!;
    private LifeCrest? _crest;
    private Label _offices = null!;
    private PanelContainer _presenceBadge = null!;
    private Label _presenceTime = null!;
    public PlayerId? Player => _player;
    private Button _zones = null!;

    /// <summary>Persistent mana display, gated by format and current viewer authorization.</summary>
    private ManaPoolPanel? _mana;
    private PlayerId? _player, _viewer;
    private readonly StyleBoxFlat _plate = MatchStyle.Box(new Color(UiLook.Now.HudPlate), new Color(UiLook.Now.HudEdge), 4);
    public event Action? ZonesRequested;
    private Button _target = null!;
    private bool _targetSelected;
    /// <summary>Raised when the player clicks this seat's crest while it is offered as a target.</summary>
    public event Action<PlayerId>? TargetRequested;
    public bool IsTargetCandidate => _target is not null && _target.Visible;

    /// <summary>
    /// Shows the crest as something a selected action can be aimed at. The owner decides which
    /// received offer a click stands for; this control only reports the click.
    /// </summary>
    public void SetTargetCandidate(bool candidate, bool selected, string caption = "")
    {
        if (_target is null || _target.Visible == candidate && _targetSelected == selected && _target.TooltipText == caption) return;
        _target.Visible = candidate; _targetSelected = selected; _target.TooltipText = caption;
        QueueRedraw();
    }

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(166,0); MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 2);
        _name = Text("Name", 16); _name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _name.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        _name.AddThemeColorOverride("font_color", MatchStyle.Text); _name.MouseFilter = MouseFilterEnum.Pass;
        CreateSeatBadge(VCardSeat);
        _presenceBadge = new PanelContainer { Name="PresenceBadge",Position=new Vector2(15,0),Size=new Vector2(136,24),Visible=false };
        MatchStyle.AddBox(_presenceBadge,"panel",new Color(UiLook.Now.HudBadge),MatchStyle.Gold,4);
        _presenceTime=MatchStyle.Label("",12,MatchStyle.Gold); _presenceTime.HorizontalAlignment=HorizontalAlignment.Center;
        _presenceBadge.AddChild(_presenceTime); SeatBadge.AddChild(_presenceBadge);
        _target = new Button { Name = "PlayerTarget", Visible = false, Flat = true, FocusMode = FocusModeEnum.All,
            MouseDefaultCursorShape = CursorShape.PointingHand, AutoTranslateMode = AutoTranslateModeEnum.Disabled };
        foreach (var state in new[] { "normal", "hover", "pressed", "disabled" })
        {
            using var none = new StyleBoxEmpty();
            _target.AddThemeStyleboxOverride(state, none);
        }
        // Reachable by keyboard, so the keyboard position has to be visible like on every other button.
        using (var ring = new StyleBoxFlat { DrawCenter = false, BorderColor = MatchStyle.Mint,
                   BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2,
                   CornerRadiusTopLeft = 10, CornerRadiusTopRight = 10, CornerRadiusBottomLeft = 10, CornerRadiusBottomRight = 10 })
            _target.AddThemeStyleboxOverride("focus", ring);
        SeatBadge.AddChild(_target); _target.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _target.Pressed += () =>
        {
            if (IsInstanceValid(this) && IsInsideTree() && _target.IsVisibleInTree() && _player is { } id) TargetRequested?.Invoke(id);
        };
        _roles = Text("Roles", 13); _roles.CustomMinimumSize = new Vector2(0,19);
        _offices = Text("Offices", 13); _offices.AddThemeColorOverride("font_color", MatchStyle.Gold); _offices.Hide();
        _caption = Text("ScoreCaption", 11); _caption.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _counts = Text("Counts", 13);
        _caption.MouseFilter = _counts.MouseFilter = _roles.MouseFilter = MouseFilterEnum.Pass;
        _resources = Text("Resources", 13); _resources.MouseFilter = MouseFilterEnum.Pass; _resources.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        // No payment consumer is connected here; preserve counts without promising a dead operation.
        _mana = new ManaPoolPanel { RequestsEnabled = false };
        AddChild(_mana);

        _zones = MatchStyle.Button("match.hud.zones"); _zones.Name = "PublicZones"; _zones.CustomMinimumSize = new Vector2(0,27);
        _zones.AddThemeFontSizeOverride("font_size", 12); MatchStyle.AddBox(_zones, "normal", new Color(UiLook.Now.HudZones), MatchStyle.Gold.Darkened(.55f), 5);
        _zones.Pressed += () => ZonesRequested?.Invoke(); AddChild(_zones);
        Resized += QueueRedraw;
        DressEditionHud();
        RefreshHudLanguage();
    }

    // An edition's own plate layout (its game's Look folder); the shared one when none.
    partial void DressEditionHud();

    private Label Text(string name, int size)
    {
        var label = new Label { Name = name, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", size); label.AddThemeColorOverride("font_color", MatchStyle.Muted);
        AddChild(label); return label;
    }

    public void Apply(PlayerView view, PlayerViewEntry player, MatchPresentationProfile profile, bool reduced) =>
        Apply(view, player, profile, reduced, false);

    public void Apply(PlayerView view, PlayerViewEntry player, MatchPresentationProfile profile, bool reduced, bool baseline)
    {
        var sameSeat = _player == player.Id && _viewer == view.Viewer;
        var reset = baseline || !sameSeat; _player = player.Id; _viewer = view.Viewer;
        _name.Text = player.DisplayName; _name.TooltipText = player.DisplayName;
        _publicMonuments = profile.PriorityTable ? PlayerMonuments.Read(player) : [];
        var hasInput = PlayerHudPresentation.SeatHasInput(view, player);
        var stage = profile.IsStage;
        _roleKey = PlayerHudPresentation.SeatRoleKey(view, player, profile);
        // VCard has turns, not priority: its seat reads in VCard's words (the LIVE pill shows the turn as well).
        if (stage) _roleKey = VCardSeatBadgePresentation.RoleKey(_roleKey);
        _roles.AddThemeColorOverride("font_color", player.HasLost ? MatchStyle.Danger : hasInput ? MatchStyle.Mint : MatchStyle.Gold);
        var weights = EnvironmentInfluence.FromView(view, player.Id);
        var tint = new Color(profile.Accent).Darkened(.2f);
        if (profile.PriorityTable)
            tint = new Color(.16f + weights.White * .55f + weights.Red * .7f + weights.Black * .25f,
                .32f + weights.Green * .6f + weights.White * .3f, .35f + weights.Blue * .6f + weights.Black * .3f);
        EnsureSeatBadge(stage);
        if (_badge is not null)
        {
            _badge.PictureGame = PictureGame;
            // The final view of a match is a baseline for the table's motion, but the point that won it is the
            // moment a VCard seat badge exists for: only another seat or viewer starts the badge over.
            _badge.Apply(view, player, PointsToWin, reduced, !sameSeat);
        }
        else
        _crest!.Apply(PlayerHudPresentation.Score(view, player), tint, hasInput, reduced, reset);
        _scoreCaptionKey = ResultPresentation.ScoreCaptionKey(view.Score.Id);
        // A VCard crest counts points towards the format's goal (2.1.0.1); MatchScreen.Hud reads the goal from the
        // format record compiled into the client, not from the view (a decision recorded in VCARD_TABLE_CHECKPOINT).
        _scoreCaptionArgs = view.Score.Id == "vcard.points" && PointsToWin is { } goal ? [goal] : [];
        if (_scoreCaptionArgs.Length > 0) _scoreCaptionKey = "match.hud.points_goal";
        _rawScoreCaption = view.Score.DisplayName;
        _libraryCount = view.Zones.Where(z => z.Zone.Kind == ZoneKind.Library && z.Zone.Owner == player.Id).Sum(z => z.Count);
        _handCount = player.HandSize;
        _hasCaptionData = true;
        // Respect the current view's disclosure boundary; do not infer opponent pool values.
        _mana!.Visible = profile.PriorityTable;
        _mana.SetPool(player, _mana.Visible && player.Id == view.Viewer);

        _resourceCaption = PlayerHudPresentation.Resources(view, player, profile, UiLocalization.Text);
        // Retain only the received public rows, never a PlayerView or private pool for translation.
        _publicResourceRows = profile == MatchPresentationProfile.Master || profile == MatchPresentationProfile.Speed
            || profile.IsStage
            ? player.Resources.ToDictionary(row => row.Key, row => row.Value, StringComparer.Ordinal) : null;
        _vcardRows = profile.IsStage; _vcardActiveSeat = view.ActivePlayer == player.Id;
        // A stage table shows two short rows, one per line; a single trimmed line cut the second one off. Other tables
        // keep their one trimmed line.
        _resources.TextOverrunBehavior = _vcardRows ? TextServer.OverrunBehavior.NoTrimming : TextServer.OverrunBehavior.TrimEllipsis;
        _resources.AutowrapMode = _vcardRows ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
        _resources.AddThemeColorOverride("font_color", MatchStyle.Mint);
        _zones.Visible = player.Id == view.Viewer;
        ApplySeatPanelStyle(view, player, stage, hasInput);
        if (!stage)
        {
            var active = hasInput && !player.HasLost;
            _plate.BorderColor = active ? MatchStyle.Mint.Darkened(.25f) : new Color(UiLook.Now.HudEdge);
            _plate.BgColor = active ? new Color(UiLook.Now.HudActive) : new Color(UiLook.Now.HudPlate);
        }
        CallDeferred(CanvasItem.MethodName.QueueRedraw);
        RefreshHudLanguage();
    }

    public override void _Draw()
    {
        if (_roles is null) return;
        var firstRow = _roles.Visible ? _roles : _offices.Visible ? _offices : _caption;
        var top = firstRow.Position.Y - 3;
        var rows = _badge is not null && _vcardPlate is not null ? _vcardPlate : _plate;
        var name = _badge is not null && _vcardNamePlate is not null ? _vcardNamePlate : _plate;
        DrawStyleBox(rows, new Rect2(new Vector2(0, top), new Vector2(Size.X, Size.Y - top + 2)));
        DrawStyleBox(name, new Rect2(Vector2.Zero, new Vector2(Size.X, _name.Size.Y + 2)));
        if (!IsTargetCandidate) return;
        // The same light a targetable card gets, around the crest that stands for the player.
        var center = SeatBadge.Position + new Vector2(SeatBadge.Size.X / 2, 55);
        var color = TableGlow.ColorOf(_targetSelected ? GlowState.Selected : GlowState.Target);
        DrawArc(center, 62, 0, Mathf.Tau, 72, color with { A = .22f }, 9, true);
        DrawArc(center, 62, 0, Mathf.Tau, 72, color, 2.6f, true);
    }

    public void SetPresence(string? elapsed)
    {
        _presenceElapsed = elapsed;
        RefreshPresenceLanguage();
    }
    public void SetReducedMotion(bool reduced)
    {
        _crest?.SetReducedMotion(reduced);
        _badge?.SetReducedMotion(reduced);
    }
    public override void _ExitTree()
    {
        _plate.Dispose();
        DisposeVCardStyle();
    }
}
