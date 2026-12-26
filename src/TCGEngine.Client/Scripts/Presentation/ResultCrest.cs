// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>A bounded, original vector emblem; only the supplied presentation category drives it.</summary>
public partial class ResultCrest : Control
{
    private ResultStyle _style;
    private ResultKind _kind;
    private Color _color;
    private float _progress=1;
    private bool _high;
    public float Progress => _progress;
    public int EntranceCount { get; private set; }
    public override void _Ready() { MouseFilter=MouseFilterEnum.Ignore; Resized+=QueueRedraw; SetProcess(false); }
    public void Present(ResultStyle style,ResultKind kind,Color color,bool reduced,int quality,bool entrance)
    {
        _style=style; _kind=kind; _color=color; _high=quality>1;
        if (entrance) EntranceCount++;
        if (entrance && !reduced && quality>0) _progress=0;
        else if (reduced || quality==0) _progress=1;
        SetProcess(_progress<1); QueueRedraw();
    }
    public override void _Process(double delta)
    {
        _progress=Math.Min(1,_progress+(float)delta/Math.Max(.1f,_style.IntroSeconds));
        QueueRedraw(); if (_progress>=1) SetProcess(false);
    }
    public override void _Draw()
    {
        var center=Size*.5f; var radius=Math.Max(1,Math.Min(Size.Y*.44f,72));
        var ease=Mathf.SmoothStep(0,1,_progress); var reveal=.5f+.5f*ease;
        var color=_color; color.A=reveal;
        var faint=color; faint.A*=.25f;
        var own=false; DrawEditionCrest(center,radius,color,ease,ref own); if (!own) DrawOwnMotif(center,radius,color,ease,ref own); if (own) return;
        for(var i=5;i>0;i--) DrawCircle(center,radius*(.64f+i*.11f),new Color(color.R,color.G,color.B,.009f*(6-i)));
        DrawCircle(center,radius*.69f,new Color("0b1420"));
        var accent=color; accent.A*=.65f;
        if (_style.Motif==ResultMotif.Hexagon)
        {
            Ring(center,radius,color,6,.05f*(1-ease)); Ring(center,radius*.85f,faint,6,0);
            for(var i=0;i<6;i++) { var angle=Mathf.Tau*i/6; var direction=Vector2.FromAngle(angle); DrawLine(center+direction*radius*1.05f,center+direction*radius*1.16f,accent,2,true); }
        }
        else if (_style.Motif==ResultMotif.Chevron)
        {
            for(var side=-1;side<=1;side+=2)
                for(var i=0;i<3;i++) DrawPolyline(new[] {center+new Vector2(side*(radius*.5f+i*8),-radius*.55f),center+new Vector2(side*(radius*.8f+i*8),0),center+new Vector2(side*(radius*.5f+i*8),radius*.55f)},i==0?color:faint,2,true);
        }
        else
        {
            DrawArc(center,radius*.88f,-Mathf.Pi*.86f,Mathf.Pi*.86f,72,accent,1.4f,true);
            DrawArc(center,radius*.72f,0,Mathf.Tau,72,faint,1,true);
            for(var i=0;i<12;i++)
            {
                var angle=Mathf.Pi*.17f+Mathf.Pi*.66f*i/11;
                foreach(var side in new[] {-1,1})
                {
                    var point=center+new Vector2(side*Mathf.Sin(angle),Mathf.Cos(angle))*radius;
                    var tangent=new Vector2(side*Mathf.Cos(angle),-Mathf.Sin(angle));
                    DrawLine(point,point+tangent*8+new Vector2(side*3,-2),accent,2,true);
                }
            }
        }
        var spread=radius*2.2f;
        DrawLine(center+new Vector2(-spread,0),center+new Vector2(-radius*1.28f,0),faint,1,true);
        DrawLine(center+new Vector2(radius*1.28f,0),center+new Vector2(spread,0),faint,1,true);
        var unit=radius*.42f*(.9f+.1f*ease);
        if (_kind==ResultKind.Victory)
        {
            var points=new[] {new Vector2(-1,.36f),new Vector2(-1.2f,-.66f),new Vector2(-.48f,-.16f),new Vector2(0,-1.15f),new Vector2(.48f,-.16f),new Vector2(1.2f,-.66f),new Vector2(1,.36f)}.Select(p=>center+p*unit).ToArray();
            DrawColoredPolygon(points,new Color(color.R,color.G,color.B,.12f*reveal));
            DrawPolyline(points.Concat(new[] {points[0]}).ToArray(),color,2.4f,true);
            DrawLine(center+new Vector2(-.88f,.65f)*unit,center+new Vector2(.88f,.65f)*unit,color,3,true);
            Diamond(center+new Vector2(0,.15f)*unit,unit*.17f,color);
        }
        else if (_kind==ResultKind.Draw)
        {
            DrawLine(center+new Vector2(0,-1)*unit,center+new Vector2(0,.8f)*unit,color,2,true);
            DrawLine(center+new Vector2(-1,-.5f)*unit,center+new Vector2(1,-.5f)*unit,color,2,true);
            foreach(var side in new[] {-1,1})
            { var p=center+new Vector2(side*.8f,.2f)*unit; DrawLine(p+new Vector2(0,-.7f)*unit,p,color,1,true); DrawArc(p,unit*.4f,0,Mathf.Pi,20,color,2,true); }
            DrawLine(center+new Vector2(-.5f,.9f)*unit,center+new Vector2(.5f,.9f)*unit,color,2,true);
        }
        else
        {
            Diamond(center,unit*1.2f,accent);
            if (_kind==ResultKind.Defeat) DrawPolyline(new[] {center+new Vector2(.3f,-1.2f)*unit,center+new Vector2(-.25f,-.1f)*unit,center+new Vector2(.2f,.15f)*unit,center+new Vector2(-.3f,1.2f)*unit},color,2.5f,true);
            else { DrawLine(center+new Vector2(-.7f,0)*unit,center+new Vector2(.7f,0)*unit,color,1.5f,true); DrawLine(center+new Vector2(0,-.7f)*unit,center+new Vector2(0,.7f)*unit,color,1.5f,true); }
        }
        if (_progress<1)
        {
            var pulse=color; pulse.A=(1-ease)*.24f;
            DrawArc(center,radius*(.8f+ease*.5f),0,Mathf.Tau,80,pulse,2,true);
            if (_high) for(var i=0;i<16;i++)
            { var angle=i*Mathf.Tau/16; DrawCircle(center+Vector2.FromAngle(angle)*radius*(.8f+ease*.6f),1.5f,pulse); }
        }
    }
    /// <summary>A game with an emblem of its own draws it here and sets <paramref name="drawn"/>.</summary>
    partial void DrawOwnMotif(Vector2 center,float radius,Color color,float ease,ref bool drawn);
    /// <summary>An edition's own emblem, drawn instead of the game's (<see cref="EditionLook"/>).</summary>
    partial void DrawEditionCrest(Vector2 center,float radius,Color color,float ease,ref bool drawn);
    private void Diamond(Vector2 center,float radius,Color color)
        =>DrawPolyline(new[] {center+Vector2.Up*radius,center+Vector2.Right*radius*.65f,center+Vector2.Down*radius,center+Vector2.Left*radius*.65f,center+Vector2.Up*radius},color,1.8f,true);
    private void Ring(Vector2 center,float radius,Color color,int sides,float rotation)
        =>DrawPolyline(Enumerable.Range(0,sides+1).Select(i=>center+Vector2.FromAngle(Mathf.Tau*i/sides+rotation)*radius).ToArray(),color,1.6f,true);
}
