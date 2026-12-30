// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;
using TCGEngine.Server;

namespace TCGEngine.Client.Presentation;

/// <summary>Persistent, server-provided conclusion over the last disclosed battlefield.</summary>
public partial class MatchResultScreen : Control
{
    public event Action<ClientMessage>? CommandRequested;
    private PanelContainer _panel=null!;
    private VBoxContainer _content=null!;
    private GridContainer _standings=null!;
    private ScrollContainer _scroll=null!;
    private Label _brand=null!,_heading=null!,_summary=null!,_meta=null!,_notice=null!,_detail=null!;
    private Button _again=null!,_leave=null!,_historyButton=null!;
    private ResultCrest _crest=null!;
    private VCardResultBadge? _vcardBadge;
    private StyleBoxFlat _plate=null!,_primary=null!,_hover=null!;
    private readonly List<StandingRow> _rows=new();
    private bool _configured,_host;
    private string _lobby="";
    private string? _pending;
    private ulong _deadline;
    private Tween? _entrance;
    private ResultPresentation? _presentation;
    private MatchOverMessage? _conclusion;
    private int _turnNumber;
    private string _scoreName="";
    private string _scoreId="";
    private bool _participant;
    private string? _noticeKey;
    public ResultKind Kind { get; private set; }
    public string? PendingRequest => _pending;
    private bool HasLiveControls => GodotObject.IsInstanceValid(this) && IsInsideTree() && !IsQueuedForDeletion();
    public ResultCrest Crest => _crest;
    /// <summary>A stage table's own result badge, shown instead of <see cref="Crest"/>; null elsewhere.</summary>
    public VCardResultBadge? VCardBadge => _vcardBadge;

    public override void _Ready()
    {
        UiLook.DressScene(this); // the scene file is written in the shared look
        _panel=GetNode<PanelContainer>("Center/Panel"); _content=GetNode<VBoxContainer>("Center/Panel/Content");
        _plate=MatchStyle.Box(new Color(UiLook.Now.ResultPlate),MatchStyle.Gold,30);
        _plate.ShadowColor=new Color(0,0,0,.55f); _plate.ShadowSize=22;
        _panel.AddThemeStyleboxOverride("panel",_plate); _panel.FocusMode=FocusModeEnum.All;
        _brand=Text("",14,MatchStyle.Muted); _brand.Name="ResultBrand"; _content.AddChild(_brand);
        _crest=new ResultCrest {Name="ResultCrest",CustomMinimumSize=new Vector2(0,128)}; _content.AddChild(_crest);
        _heading=Text("",54,MatchStyle.Gold); _heading.AutoTranslateMode=AutoTranslateModeEnum.Always; _heading.Name="ResultHeading"; FrontendStyle.Inscribe(_heading,700,2); _content.AddChild(_heading);
        _summary=Text("",21,MatchStyle.Text,2); _summary.Name="ResultSummary"; _content.AddChild(_summary);
        _meta=Text("",14,MatchStyle.Muted); _meta.Name="ResultContext"; _content.AddChild(_meta);
        _scroll=new ScrollContainer {Name="StandingsScroll",HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,VerticalScrollMode=ScrollContainer.ScrollMode.Reserve};
        _scroll.MouseFilter=MouseFilterEnum.Stop;
        _standings=new GridContainer {Name="Standings",Columns=1,SizeFlagsHorizontal=SizeFlags.ExpandFill};
        _standings.AddThemeConstantOverride("h_separation",12); _standings.AddThemeConstantOverride("v_separation",8);
        _scroll.AddChild(_standings); _content.AddChild(_scroll);
        _standings.MinimumSizeChanged+=()=>CallDeferred(nameof(Reflow));
        _notice=Text("",16,MatchStyle.Muted,2); _notice.Name="ResultNotice"; _notice.CustomMinimumSize=new Vector2(0,40); _content.AddChild(_notice);
        var buttons=new HBoxContainer {Name="ResultActions"}; buttons.AddThemeConstantOverride("separation",12);
        _again=MatchStyle.Button("result.action.rematch",true); _again.Name="Rematch"; _again.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        _leave=MatchStyle.Button("result.action.leave"); _leave.Name="Leave"; _leave.CustomMinimumSize=new Vector2(190,48); FrontendStyle.StyleAction(_leave);
        _primary=MatchStyle.Box(MatchStyle.Gold,MatchStyle.Gold,10); _hover=MatchStyle.Box(MatchStyle.Gold.Lightened(.18f),MatchStyle.Gold,10);
        _again.AddThemeStyleboxOverride("normal",_primary); _again.AddThemeStyleboxOverride("hover",_hover);
        _again.Pressed+=RequestRematch; _leave.Pressed+=RequestLeave; BackKey.Leaves(_leave, BackKey.Dialog);
        _historyButton=MatchStyle.Button("result.action.history"); _historyButton.Name="History"; FrontendStyle.StyleAction(_historyButton);
        _historyButton.Pressed+=()=>GetNode<MatchScreen>("Board").OpenHistory();
        GetNode<MatchScreen>("Board").OnHistoryClosed(()=> { if (!_historyButton.Disabled) _historyButton.GrabFocus(); else _panel.GrabFocus(); });
        buttons.AddChild(_again); buttons.AddChild(_leave); buttons.AddChild(_historyButton); _content.AddChild(buttons);
        _detail=Text("",13,MatchStyle.Muted,2); _detail.Name="ServerConclusion"; _content.AddChild(_detail);
        _panel.FocusNext=_panel.GetPathTo(_again); _panel.FocusPrevious=_panel.GetPathTo(_historyButton);
        _again.FocusNext=_again.GetPathTo(_leave); _again.FocusPrevious=_again.GetPathTo(_panel);
        _leave.FocusNext=_leave.GetPathTo(_historyButton); _leave.FocusPrevious=_leave.GetPathTo(_again);
        _historyButton.FocusNext=_historyButton.GetPathTo(_panel); _historyButton.FocusPrevious=_historyButton.GetPathTo(_leave);
        Resized+=Reflow; Reflow(); SetProcess(false);
    }
    public void Configure(MatchOverMessage result,PlayerView view,bool host,bool participant=true,ClientPreferences? preferences=null)
    {
        var first=!_configured; var hostChanged=_configured && _host!=host;
        preferences ??= ClientPreferences.Load();
        _host=host; _lobby=result.LobbyId;
        var presentation=ResultPresentation.Create(view,result.Winners,participant); Kind=presentation.Kind;
        _presentation=presentation; _conclusion=result; _turnNumber=view.TurnNumber; _participant=participant; _scoreName=view.Score.DisplayName; _scoreId=view.Score.Id;
        var board=GetNode<MatchScreen>("Board");
        board.SuppressAudio(); board.SuppressDamage();
        board.OnQualitySelected(preferences.Quality); board.OnMotionToggled(true); board.Apply(view);
        // Freeze without saving preferences. Native game input and animated bindings must stay inactive.
        board.ProcessMode=ProcessModeEnum.Disabled;
        board.GetNode<Control>("HistoryLayer/History").ProcessMode=ProcessModeEnum.Always;
        foreach(var name in new[] {"Rail","Header","Player","Opponent","Seats","Overview"}) board.GetNode<Control>(name).Visible=false;
        board.ExpandResultBackdrop();
        // An unseated audience cannot reuse a seated projection containing a private hand or score.
        board.Visible=participant || !view.Players.Any(p=>p.Id==view.Viewer);
        _historyButton.Disabled=!board.Visible;
        if (!board.Visible) board.ClearHistory();
        var profile=board.Presentation;
        var accent=Kind switch { ResultKind.Defeat=>new Color("d89b93"),ResultKind.Draw=>new Color("b9b6e4"),ResultKind.Finished=>new Color("a7bfca"),_=>Winning(profile) };
        _brand.AddThemeColorOverride("font_color", new Color(profile.Accent));
        _plate.BorderColor=new Color(accent.R,accent.G,accent.B,.75f);
        _primary.BgColor=_primary.BorderColor=new Color(profile.Result.Motif==ResultMotif.Mended?UiLook.Now.Gold:profile.Accent);
        _hover.BgColor=_primary.BgColor.Lightened(.18f); _hover.BorderColor=_primary.BgColor;
        _plate.CornerRadiusTopLeft=_plate.CornerRadiusTopRight=_plate.CornerRadiusBottomLeft=_plate.CornerRadiusBottomRight=profile.IsDuel?1:6;
        _heading.Text=presentation.Heading; _heading.AddThemeColorOverride("font_color",accent);
        for(var i=0;i<presentation.Standings.Count;i++)
        {
            if (i==_rows.Count) { var row=new StandingRow(); _rows.Add(row); _standings.AddChild(row.Panel); }
            _rows[i].Apply(presentation.Standings[i],LocalizedScoreName(),Winning(profile));
        }
        while (_rows.Count>presentation.Standings.Count)
        { var row=_rows[^1]; _rows.RemoveAt(_rows.Count-1); _standings.RemoveChild(row.Panel); row.Panel.QueueFree(); row.Plate.Dispose(); }
        // A stage table shows its own badge (both seats' final points as live rings); every other game keeps the shared emblem.
        var stage=profile.IsStage;
        if (stage && first) DressForVCard();
        else if (first && GetNode<ColorRect>("Dim") is { Material: ShaderMaterial ink } dim)
        {
            // The scene's veil is shared: this screen darkens a copy with its own look's colour.
            dim.Material=(ShaderMaterial)ink.Duplicate(); UiLook.DressVeil(dim);
        }
        _crest.Visible=!stage;
        if (stage)
        {
            if (_vcardBadge is null)
            { _vcardBadge=new VCardResultBadge {Name="VCardResultBadge"}; _content.AddChild(_vcardBadge); _content.MoveChild(_vcardBadge,_crest.GetIndex()+1); }
            _vcardBadge.Visible=true; _vcardBadge.PictureGame=((ICardArtworkContext)board).ArtworkGameId;
            _vcardBadge.Present(VCardSeatBadgePresentation.ResultRings(view,presentation,board.VCardPointsToWin),preferences.ReducedMotion,preferences.Quality,first);
        }
        else
        {
            if (_vcardBadge is not null) _vcardBadge.Visible=false;
            _crest.Present(profile.Result,Kind,accent,preferences.ReducedMotion,preferences.Quality,first);
        }
        if (first || (hostChanged && _pending is null))
            NoticeLocalized(host?"result.notice.host":"result.notice.guest",false);
        if (first)
        {
            // Land on a non-actionable focus stop: a held gameplay confirmation must not rematch or leave.
            _panel.GrabFocus();
            if (!preferences.ReducedMotion && preferences.Quality>0)
            {
                _content.Modulate=new Color(1,1,1,.55f);
                _entrance=CreateTween(); _entrance.TweenProperty(_content,"modulate:a",1f,profile.Result.IntroSeconds*.65f);
            }
        }
        if (preferences.ReducedMotion || preferences.Quality==0) { _entrance?.Kill(); _entrance=null; _content.Modulate=Colors.White; }
        _configured=true; RefreshLocalizedText(); UpdateButtons(); Reflow();
    }
    private VCardPartyMusic? _party;
    /// <summary>The VCard music that plays the show out; null at every other table.</summary>
    public VCardPartyMusic? Party=>_party;
    /// <summary>
    /// Carries the match's VCard music on: the closing sting that may just have begun, then its calm afterglow. Without a
    /// running music (a player who joins a finished match) only the afterglow plays.
    /// </summary>
    internal void PlayOn(VCardPartyMusic? running,ClientPreferences? preferences=null)
    {
        if (GetNode<MatchScreen>("Board").Presentation!=MatchPresentationProfile.VCard || _party is not null) { running?.QueueFree(); return; }
        if (running is not null) { _party=running; running.MoveTo(this); return; }
        _party=new VCardPartyMusic {Name="Party"}; AddChild(_party);
        _party.Give(new PartyMoment(PartyLevel.Finale),true);
        _party.SetVolume(MatchSoundscape.PartyVolume(preferences ?? ClientPreferences.Load()));
    }
    /// <summary>The winner's colour: the stage look keeps its own gold for winning.</summary>
    private static Color Winning(MatchPresentationProfile profile) =>
        profile==MatchPresentationProfile.VCard ? VCardStageStyle.World :
        new Color(profile.Accent);
    /// <summary>The house lights go down in the show's own night blue, and the quieter buttons leave the shared green frame.</summary>
    private void DressForVCard()
    {
        var veil=GetNode<ColorRect>("Dim"); veil.Material=null; veil.Color=VCardStageStyle.House with { A=.72f };
        _plate.BgColor=new Color(UiLook.Now.ResultPlate);
        foreach (var button in new[] {_leave,_historyButton})
        {
            MatchStyle.AddBox(button,"normal",MatchStyle.Panel,null,14);
            MatchStyle.AddBox(button,"hover",new Color(UiLook.Now.ButtonHover),VCardStageStyle.Backstage,14);
            MatchStyle.AddBox(button,"pressed",new Color(UiLook.Now.ButtonPressed),MatchStyle.Press,14);
            MatchStyle.AddBox(button,"hover_pressed",new Color(UiLook.Now.ButtonPressed),MatchStyle.Press,14);
            MatchStyle.AddBox(button,"disabled",new Color(UiLook.Now.ButtonDisabled),null,14);
        }
    }
    public void RequestRematch()
    {
        if (!_host) return;
        Request(new RematchMessage {RequestId=NewId(),LobbyId=_lobby},"result.notice.rematch_pending");
    }
    /// <summary>True for a quick match: its way out is the main menu, not the lobby of a server only this window uses.</summary>
    public bool LeavesToMenu { set => _leave.Text = value ? "connect.return.leave" : "result.action.leave"; }
    public void RequestLeave() => Request(new LeaveLobbyMessage {RequestId=NewId()},"result.notice.leave_pending");
    private bool CanRequestResultAction()
    {
        if (!HasLiveControls || !IsVisibleInTree()) return false;
        for (var parent = GetParent(); parent is not null; parent = parent.GetParent())
            if (parent.IsQueuedForDeletion()) return false;
        return true;
    }
    private void Request(ClientMessage message,string noticeKey)
    {
        // Visibility restricts new intent, not completion of an already pending request.
        if (!CanRequestResultAction() || !_configured || _pending is not null) return;
        if (CommandRequested is null) { NoticeLocalized("result.notice.no_connection",true); return; }
        _pending=message.RequestId; _deadline=Time.GetTicksMsec()+8000;
        NoticeLocalized(noticeKey,false); UpdateButtons(); _panel.GrabFocus(); SetProcess(true); CommandRequested.Invoke(message);
    }
    public void Reject(string requestId,string reason)
    {
        if (!HasLiveControls || _pending is null || _pending!=requestId) return;
        _pending=null; SetProcess(false); Notice(reason,true); UpdateButtons();
    }
    public override void _Process(double delta)
    {
        if (!HasLiveControls) return;
        if (_pending is not null && Time.GetTicksMsec()>=_deadline)
        {
            Reject(_pending,UiLocalization.Text("result.notice.timeout"));
            _noticeKey="result.notice.timeout";
        }
    }
    private void UpdateButtons()
    {
        var focused=GetViewport().GuiGetFocusOwner();
        _again.Disabled=!_host || _pending is not null; _leave.Disabled=_pending is not null;
        // Disabling a focused native button can leave focus on the now unusable action.
        if ((focused==_again && _again.Disabled) || (focused==_leave && _leave.Disabled))
            _panel.GrabFocus();
        _again.Text=_host?"result.action.rematch":"result.action.wait_host";
        _panel.FocusNext=_panel.GetPathTo(_pending is not null?(_historyButton.Disabled?_panel:_historyButton):_again.Disabled?_leave:_again);
        _panel.FocusPrevious=_panel.GetPathTo(_historyButton.Disabled?(_pending is not null?_panel:_leave):_historyButton);
        _leave.FocusNext=_leave.GetPathTo(_historyButton.Disabled?_panel:_historyButton);
        _historyButton.FocusPrevious=_historyButton.GetPathTo(_pending is not null?_panel:_leave);
        _leave.FocusPrevious=_leave.GetPathTo(_again.Disabled?_panel:_again);
    }
    private void Notice(string message,bool error)
    { _noticeKey=null; _notice.Text=message; _notice.TooltipText=message; _notice.MouseFilter=MouseFilterEnum.Pass; _notice.AddThemeColorOverride("font_color",error?MatchStyle.Danger:MatchStyle.Muted); }
    private void NoticeLocalized(string key,bool error)
    { Notice(UiLocalization.Text(key),error); _noticeKey=key; }

    public override void _Notification(int what)
    {
        if (what==NotificationTranslationChanged && _configured && IsInsideTree() && !IsQueuedForDeletion())
            CallDeferred(nameof(RefreshLocalizedText));
    }

    private void RefreshLocalizedText()
    {
        if (!GodotObject.IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion()
            || _presentation is null || _conclusion is null) return;
        var profile=GetNode<MatchScreen>("Board").Presentation;
        _brand.Text=UiLocalization.Text("result.brand",EditionTitle.Of(profile.Title).Replace(" ","").Replace("/"," / "));
        var winners=_conclusion.Winners ?? Array.Empty<string>();
        _summary.Text=winners.Count>0 ? UiLocalization.Text("result.summary.winners",string.Join(" · ",winners))
            : UiLocalization.Text(Kind==ResultKind.Draw?"result.summary.draw":"result.summary.finished");
        _summary.TooltipText=_summary.Text; _summary.MouseFilter=MouseFilterEnum.Pass;
        _meta.Text=UiLocalization.Text(_participant?"result.context.player":"result.context.spectator",_turnNumber);
        _detail.Text=UiLocalization.Text("result.server_detail",string.IsNullOrEmpty(_conclusion.Detail) && _conclusion.Kind is null
            ? UiLocalization.Text("result.default_detail")
            : OutcomeLine.From(_conclusion).Format(UiLocalization.Text,text=>ServerTextLocalization.Localize(text)));
        _detail.TooltipText=_detail.Text; _detail.MouseFilter=MouseFilterEnum.Pass;
        for(var i=0;i<_rows.Count && i<_presentation.Standings.Count;i++)
            _rows[i].Apply(_presentation.Standings[i],LocalizedScoreName(),Winning(profile));
        if (_noticeKey is not null) { _notice.Text=UiLocalization.Text(_noticeKey); _notice.TooltipText=_notice.Text; }
        _vcardBadge?.RefreshLanguage();
        Reflow();
    }
    private string LocalizedScoreName() => ResultPresentation.ScoreCaptionKey(_scoreId) is { } key ? UiLocalization.Text(key) : _scoreName;
    private void Reflow()
    {
        if (_panel is null) return;
        var compact=Size.Y<820;
        _panel.CustomMinimumSize=new Vector2(Math.Min(920,Math.Max(480,Size.X-64)),0);
        _content.AddThemeConstantOverride("separation", compact ? 6 : 10);
        _plate.ContentMarginLeft = _plate.ContentMarginRight = Size.X < 820 ? 16 : 30;
        _notice.CustomMinimumSize = new Vector2(0, compact ? 24 : 40);
        _crest.CustomMinimumSize=new Vector2(0,compact?88:128);
        if (_vcardBadge is not null) _vcardBadge.CustomMinimumSize=new Vector2(0,compact?190:270);
        _heading.AddThemeFontSizeOverride("font_size",compact?42:54);
        // Keep both duel scores in view on short, wide windows without squeezing names on narrow ones.
        _standings.Columns = Size.X >= 820 && (_rows.Count > 2 || compact && _rows.Count == 2) ? 2 : 1;
        _scroll.CustomMinimumSize=new Vector2(0,Math.Min(compact?246:272,_standings.GetCombinedMinimumSize().Y));
        _plate.ContentMarginTop=_plate.ContentMarginBottom=compact?16:28;
    }
    public override void _ExitTree()
    {
        _entrance?.Kill(); _entrance=null;
        foreach(var row in _rows) row.Plate.Dispose(); _rows.Clear(); _plate?.Dispose(); _primary?.Dispose(); _hover?.Dispose();
    }
    private static string NewId()=>Guid.NewGuid().ToString("N");
    private static Label Text(string text,int size,Color color,int lines=1)
    {
        var label=MatchStyle.Label(text,size,color); label.HorizontalAlignment=HorizontalAlignment.Center;
        // These labels contain already-translated templates or literal server data, not lookup keys.
        label.AutoTranslateMode=AutoTranslateModeEnum.Disabled;
        label.AutowrapMode=TextServer.AutowrapMode.WordSmart; label.MaxLinesVisible=lines;
        label.TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis; return label;
    }
    private sealed class StandingRow
    {
        public PanelContainer Panel {get;}=new() {CustomMinimumSize=new Vector2(0,66),SizeFlagsHorizontal=SizeFlags.ExpandFill};
        public StyleBoxFlat Plate {get;}=MatchStyle.Box(new Color(UiLook.Now.ResultRow),new Color(UiLook.Now.ResultRowEdge),10);
        private readonly Label _name=Text("",18,MatchStyle.Text),_tags=Text("",12,MatchStyle.Muted),_score=Text("",27,MatchStyle.Text),_scoreName=Text("",11,MatchStyle.Muted);
        public StandingRow()
        {
            Panel.AddThemeStyleboxOverride("panel",Plate);
            Panel.MouseFilter = MouseFilterEnum.Pass;
            var row=new HBoxContainer(); row.AddThemeConstantOverride("separation",10); Panel.AddChild(row);
            var identity=new VBoxContainer {SizeFlagsHorizontal=SizeFlags.ExpandFill}; identity.AddThemeConstantOverride("separation",2);
            _name.HorizontalAlignment=_tags.HorizontalAlignment=HorizontalAlignment.Left;
            identity.AddChild(_name); identity.AddChild(_tags); row.AddChild(identity);
            var score=new VBoxContainer {CustomMinimumSize=new Vector2(98,0)}; score.AddThemeConstantOverride("separation",0);
            _score.HorizontalAlignment=_scoreName.HorizontalAlignment=HorizontalAlignment.Right;
            score.AddChild(_score); score.AddChild(_scoreName); row.AddChild(score);
        }
        public void Apply(ResultStanding row,string scoreName,Color accent)
        {
            Panel.Name="ResultSeat"+row.Id.Value; _name.Text=row.Name; _name.TooltipText=row.Name;
            _tags.Text=UiLocalization.Text(row.CaptionKey);
            _tags.AddThemeColorOverride("font_color",row.IsWinner?accent:MatchStyle.Muted);
            _score.Text=row.Score; _score.TooltipText=row.Score+" · "+scoreName; _scoreName.Text=scoreName;
            Panel.TooltipText=UiLocalization.Text("result.standing.tooltip",row.Name,_tags.Text,row.Score,scoreName);
            _score.AddThemeFontSizeOverride("font_size",row.Score.Length>8?18:27);
            var surface = new Color(UiLook.Now.ResultRow);
            Plate.BgColor = row.IsWinner ? surface.Lerp(accent, .10f) : surface;
            Plate.BorderColor=row.IsWinner?new Color(accent.R,accent.G,accent.B,.7f):new Color(UiLook.Now.ResultRowEdge);
            _score.AddThemeColorOverride("font_color",row.IsWinner?accent:MatchStyle.Text);
        }
    }
}
