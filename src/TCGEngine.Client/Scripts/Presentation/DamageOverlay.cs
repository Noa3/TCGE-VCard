// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Screen-projected card impacts; owns no faces, never takes gameplay input.</summary>
public partial class DamageOverlay : Control
{
    private sealed class Pulse { public CardInstanceId Target; public long Amount; public Vector3 LastPosition; public float Age; }
    private readonly List<Pulse> _pulses=new();
    private readonly CardDamageTracker _tracker=new();
    private MatchPresentationProfile _profile=MatchPresentationProfile.Default;
    private Func<CardInstanceId,Vector2[]?> _corners=null!;
    private Func<Vector3,Vector2> _project=null!;
    private Func<IReadOnlyList<Rect2>> _obstacles=null!;
    private Func<Rect2> _area=null!;
    private Func<CardInstanceId,bool>? _canRetainAnchor;
    private bool _reduced,_suppressed;
    private int _quality=1;
    private int _burstTargets;
    private long _burstAmount;
    private float _burstAge;
    private readonly HashSet<CardInstanceId> _burstIds=new();
    public int SummaryTargetCount=>_burstTargets>Limit?_burstTargets:0;
    public long SummaryAmount=>SummaryTargetCount>0?_burstAmount:0;
    public Rect2? SummaryBadge {get;private set;}
    public bool SummaryDrawn=>SummaryBadge is not null;
    public int ActiveCount=>_pulses.Count;
    public int TotalStarted {get;private set;}
    public int DrawnCount {get;private set;}
    public IReadOnlyList<long> ActiveAmounts=>_pulses.Select(p=>p.Amount).ToArray();
    public IReadOnlyList<Vector2> DrawnCenters {get;private set;}=Array.Empty<Vector2>();
    public IReadOnlyList<Rect2> DrawnBadges {get;private set;}=Array.Empty<Rect2>();
    public override void _Ready(){MouseFilter=MouseFilterEnum.Ignore;FocusMode=FocusModeEnum.None;SetProcess(false);}

    public void Configure(Func<CardInstanceId,Vector2[]?> corners,Func<Vector3,Vector2> project,Func<IReadOnlyList<Rect2>> obstacles,Func<Rect2> area,
        Func<CardInstanceId,bool>? canRetainAnchor=null)
    { _corners=corners;_project=project;_obstacles=obstacles;_area=area;_canRetainAnchor=canRetainAnchor; }
    public void SetPreferences(int quality,bool reduced){_quality=Math.Clamp(quality,0,2);_reduced=reduced;while(_pulses.Count>Limit)_pulses.RemoveAt(0);QueueRedraw();}
    private int Limit=>_quality==0?4:8;
    public void Suppress(){_suppressed=true;Clear();}
    public void Clear(){_pulses.Clear();_burstIds.Clear();_burstTargets=0;_burstAmount=0;SummaryBadge=null;SetProcess(false);QueueRedraw();}
    public void Apply(PlayerView view,bool baseline,IReadOnlyDictionary<CardInstanceId,Vector3> previousPositions,MatchPresentationProfile profile)
    {
        _profile=profile;
        var impacts=_tracker.Observe(view,baseline);
        if(_tracker.IsBaseline || _suppressed || view.Outcome is not null)Clear();
        var disclosed=CardDamageTracker.DisclosedCards(view);
        _pulses.RemoveAll(p=>!disclosed.Contains(p.Target));
        if(!_burstIds.IsSubsetOf(disclosed)){_burstIds.Clear();_burstTargets=0;_burstAmount=0;SummaryBadge=null;}
        WithdrawUnavailableAnchors();
        if(!_suppressed && view.Outcome is null)
        {
            // Only previously disclosed board anchors participate, including public departures.
            var anchored=impacts.Where(impact=>previousPositions.ContainsKey(impact.Target)
                && (_canRetainAnchor is null || _canRetainAnchor(impact.Target))).ToArray();
            if(anchored.Length>0)
            {
                _burstIds.Clear();_burstIds.UnionWith(anchored.Select(impact=>impact.Target));
                _burstTargets=anchored.Length;_burstAmount=anchored.Sum(impact=>impact.Amount);_burstAge=0;
            }
            foreach(var impact in anchored.TakeLast(Limit))
            {
                var position=previousPositions[impact.Target];
                _pulses.RemoveAll(p=>p.Target==impact.Target);
                if(_pulses.Count>=Limit)_pulses.RemoveAt(0);
                _pulses.Add(new(){Target=impact.Target,Amount=impact.Amount,LastPosition=position});TotalStarted++;
            }
        }
        SetProcess(_pulses.Count>0 || SummaryTargetCount>0);QueueRedraw();
    }
    public override void _Process(double delta)
    {
        WithdrawUnavailableAnchors();
        foreach(var pulse in _pulses)pulse.Age+=(float)delta;
        _pulses.RemoveAll(p=>p.Age>=_profile.Damage.Seconds);
        _burstAge+=(float)delta;
        if(_burstAge>=_profile.Damage.Seconds){_burstIds.Clear();_burstTargets=0;_burstAmount=0;}
        if(_pulses.Count==0 && SummaryTargetCount==0)SetProcess(false);
        QueueRedraw();
    }
    private void WithdrawUnavailableAnchors()
    {
        if(_canRetainAnchor is null)return;
        for(var i=_pulses.Count-1;i>=0;i--)
            if(!_canRetainAnchor(_pulses[i].Target))_pulses.RemoveAt(i);
        foreach(var id in _burstIds)
            if(!_canRetainAnchor(id))
            {
                _burstIds.Clear();_burstTargets=0;_burstAmount=0;SummaryBadge=null;
                break;
            }
        if(_pulses.Count==0 && SummaryTargetCount==0)SetProcess(false);
    }
    public override void _Draw()
    {
        // Recheck before projection too: native hiding/deletion may follow this frame's Process.
        WithdrawUnavailableAnchors();
        DrawnCount=0;SummaryBadge=null;var badges=new List<Rect2>();DrawnBadges=badges;var centers=new List<Vector2>();DrawnCenters=centers;
        if((_pulses.Count==0 && SummaryTargetCount==0) || _area is null)return;
        var area=_area().Grow(-12);if(area.Size.X<100 || area.Size.Y<100)return;
        var obstacles=_obstacles();var font=ThemeDB.FallbackFont;
        var sides=_profile.Damage.Sides;var n=sides==0?48:sides;
        Span<Vector2> lines=n<=48?stackalloc Vector2[96]:new Vector2[n*2];
        foreach(var pulse in _pulses)
        {
            var points=_corners(pulse.Target);
            var center=points is {Length:>0}?points.Aggregate(Vector2.Zero,(a,p)=>a+p)/points.Length:_project(pulse.LastPosition);
            var bounds=points is {Length:>0}?new Rect2(new(points.Min(p=>p.X),points.Min(p=>p.Y)),new(points.Max(p=>p.X)-points.Min(p=>p.X),points.Max(p=>p.Y)-points.Min(p=>p.Y))):new Rect2(center-new Vector2(35,25),new(70,50));
            var t=Math.Clamp(pulse.Age/_profile.Damage.Seconds,0,1);var fade=1-Mathf.SmoothStep(.55f,1,t);
            var tint=new Color(new Color(_profile.Damage.Accent),fade);var staticCue=_reduced || _quality==0;
            if(area.Encloses(bounds.Grow(14)))
            {
                var radius=bounds.Size*.57f+Vector2.One*(staticCue?6:8+17*Mathf.Sin(Mathf.Pi*t));
                var count=0;var previous=center+new Vector2(radius.X,0);
                for(var i=1;i<=n;i++)
                {
                    var point=center+new Vector2(Mathf.Cos(i*Mathf.Tau/n),Mathf.Sin(i*Mathf.Tau/n))*radius;
                    if(DecorationClear(previous,point,7,area,obstacles)){lines[count++]=previous;lines[count++]=point;}
                    previous=point;
                }
                if(count>0)
                {
                    // Disconnected pairs cannot bridge an occluded arc; the glow owns the clearance.
                    DrawMultiline(lines[..count],new Color(tint,fade*.16f),7,true);
                    DrawMultiline(lines[..count],tint,1.6f,true);
                }
                count=0;
                if(!staticCue && _pulses.Count<=3)
                    for(var i=0;i<(_quality==2?9:5);i++)
                    {
                        var angle=i*2.39996f;var direction=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                        var a=center+direction*(radius+Vector2.One*(8+24*t));var b=a+direction*(5+10*(1-t));
                        if(DecorationClear(a,b,2,area,obstacles)){lines[count++]=a;lines[count++]=b;}
                    }
                if(count>0)DrawMultiline(lines[..count],new Color(tint,fade*(1-t)),2,true);
            }
            var label=pulse.Amount.ToString(System.Globalization.CultureInfo.InvariantCulture);var fontSize=Math.Clamp(160/Math.Max(5,label.Length),14,30);
            var caption=UiLocalization.Text("match.damage.caption");
            var width=Math.Max(76,Math.Max(font.GetStringSize(label,fontSize:fontSize).X,font.GetStringSize(caption,fontSize:10).X)+24);var size=new Vector2(width,49);
            var rise=staticCue?0:12*t;
            var candidates=new[]{new Vector2(center.X-width/2,bounds.Position.Y-57-rise-_profile.Damage.LabelClearance),new Vector2(bounds.End.X+10,center.Y-25),new Vector2(bounds.Position.X-width-10,center.Y-25),new Vector2(center.X-width/2,bounds.End.Y+10)};
            var rects=candidates.Select(p=>new Rect2(p,size)).ToArray();
            var usable=rects.Where(rect=>area.Encloses(rect)&&!obstacles.Any(o=>o.Intersects(rect))&&!badges.Any(o=>o.Intersects(rect))).ToArray();
            // No forced fallback: optional numbers must not obscure registered protected bounds.
            if(usable.Length==0)continue;
            var badge=usable[0];
            DrawRect(badge,new Color(.025f,.04f,.055f,fade*.96f));DrawRect(badge,tint,false,1.2f);
            var measured=font.GetStringSize(label,fontSize:fontSize).X;
            DrawString(font,badge.Position+new Vector2((width-measured)/2,29),label,fontSize:fontSize,modulate:new Color(1,.94f,.83f,fade));
            var small=font.GetStringSize(caption,fontSize:10).X;
            DrawString(font,badge.Position+new Vector2((width-small)/2,43),caption,fontSize:10,modulate:tint);
            badges.Add(badge);centers.Add(center);DrawnCount++;
        }
        if(SummaryTargetCount>0)
        {
            var label=UiLocalization.Text("match.damage.summary",SummaryTargetCount,SummaryAmount);
            const int fontSize=18;
            var size=new Vector2(font.GetStringSize(label,fontSize:fontSize).X+28,36);
            var fade=1-Mathf.SmoothStep(.55f,1,Math.Clamp(_burstAge/_profile.Damage.Seconds,0,1));
            // Optional summary follows the same no-forced-overlap rule as individual badges.
            for(var y=area.Position.Y;y+size.Y<=area.End.Y;y+=size.Y+8)
            for(var x=area.Position.X;x+size.X<=area.End.X;x+=size.X+8)
            {
                var badge=new Rect2(new Vector2(x,y),size);
                if(obstacles.Any(obstacle=>obstacle.Intersects(badge)) || badges.Any(other=>other.Intersects(badge)))continue;
                DrawRect(badge,new Color(.025f,.04f,.055f,fade*.96f));
                DrawRect(badge,new Color(new Color(_profile.Damage.Accent),fade),false,1.2f);
                DrawString(font,badge.Position+new Vector2(14,25),label,fontSize:fontSize,modulate:new Color(1,.94f,.83f,fade));
                SummaryBadge=badge;return;
            }
        }
    }

    private static bool DecorationClear(Vector2 a,Vector2 b,float width,Rect2 area,IReadOnlyList<Rect2> obstacles)
    {
        // Include stroke thickness and an antialias guard, not just the centreline endpoints.
        var footprint=new Rect2(new(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y)),
            new(Math.Abs(a.X-b.X),Math.Abs(a.Y-b.Y))).Grow(width*.5f+2);
        if(!area.Encloses(footprint))return false;
        for(var i=0;i<obstacles.Count;i++)
            if(obstacles[i].Intersects(footprint))return false;
        return true;
    }
}
