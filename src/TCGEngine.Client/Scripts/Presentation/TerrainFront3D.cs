// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>A non-interactive contact strip. Its local +Z points outwards; the banks are in local +/-X.</summary>
public partial class TerrainFront3D : Node3D
{
    private MeshInstance3D? _skin;
    private MultiMeshInstance3D? _rock, _steam;
    private ShaderMaterial? _finish, _vapour;
    private StandardMaterial3D? _basalt;
    private (float Length,int Seed,ContactFinish Recipe,TerrainElement Plus,TerrainElement Minus)? _built;
    private (int Quality,bool Still)? _style;
    private float _birth=1;

    internal void Configure(Vector2 axis,float inner,float outer,float y,TerrainElement plus,TerrainElement minus,int seed,int quality,bool still)
    {
        var recipe=ElementContact.Between(plus,minus);
        Visible=quality>0 && recipe!=ContactFinish.None;
        if(!Visible) { _built=null; _style=null; SetProcess(false); return; }
        Position=new(axis.X*(inner+outer)*.5f,y,axis.Y*(inner+outer)*.5f);
        Rotation=new(0,MathF.Atan2(axis.X,axis.Y),0);
        float length=outer-inner;
        if(_skin==null) Create();
        var key=(length,seed,recipe,plus,minus);
        if(_built!=key) {
            _built=key; _style=null;
            var plane=(PlaneMesh)_skin!.Mesh; plane.Size=new(1.66f,length);
            float salt=seed%3211*.0141f;
            _finish!.SetShaderParameter("half_length",length*.5f); _finish.SetShaderParameter("recipe",(int)recipe);
            _finish.SetShaderParameter("plus_kind",(int)plus); _finish.SetShaderParameter("minus_kind",(int)minus); _finish.SetShaderParameter("seed",salt);
            var ridges=recipe is ContactFinish.Quench or ContactFinish.Fumarole or ContactFinish.Glass or ContactFinish.Ice or ContactFinish.Scree;
            _rock!.Visible=ridges;
            _basalt!.AlbedoColor=new Color(recipe switch { ContactFinish.Ice=>"a4dada", ContactFinish.Glass=>"2c4b4b",ContactFinish.Scree=>"978374",_=>"53525b" });
            _basalt.Roughness=recipe is ContactFinish.Ice or ContactFinish.Glass ? .29f : .85f;
            for(int i=0;i<_rock.Multimesh.InstanceCount;i++) {
                float u=(i+.5f)/_rock.Multimesh.InstanceCount;
                float z=(u-.5f)*(length-.75f); float x=Spine(z,salt)+.062f*MathF.Sin(i*5.72f+salt);
                var h=.12f+.09f*(.5f+.5f*MathF.Cos(salt+2.7f*i));
                var basis=Basis.FromEuler(new(.09f*MathF.Cos(i),i*1.7f,.11f*MathF.Sin(i+salt))).ScaledLocal(new Vector3(.15f+.065f*MathF.Cos(i*1.9f),h,.16f+.035f*MathF.Sin(i*1.41f)));
                _rock.Multimesh.SetInstanceTransform(i,new(basis,new(x,h*.34f,z)));
            }
            for(int i=0;i<_steam!.Multimesh.InstanceCount;i++) {
                float z=((i/3+.5f)/4f-.5f)*(length-.54f);
                _steam.Multimesh.SetInstanceTransform(i,new(Basis.Identity,new(Spine(z,salt),.10f,z)));
            }
            _vapour!.SetShaderParameter("salt",salt*.19f);
            _birth=still?1:.03f; SetBirth();
        }
        if(_style!=(quality,still)) {
            _style=(quality,still); _finish!.SetShaderParameter("travel",still?0f:1f);
            _steam!.Multimesh.VisibleInstanceCount=quality==2?12:9;
            _steam.Visible=!still && recipe is (ContactFinish.Quench or ContactFinish.Fumarole);
            if(still) { _birth=1; SetBirth(); }
        }
        SetProcess(!still && _birth<1);
    }
    private static float Spine(float z,float salt)=>.10f*MathF.Sin(z*2.1f+salt)+.065f*MathF.Sin(z*4.6f-salt*.4f);
    private void SetBirth(){_rock!.Scale=new(1,_birth,1);_finish!.SetShaderParameter("solidified",_birth);}
    public override void _Process(double delta){ _birth=Math.Min(1,_birth+(float)delta*.64f); SetBirth(); if(_birth>=1) SetProcess(false); }
    private void Create()
    {
        _finish=new ShaderMaterial{Shader=GD.Load<Shader>("res://Shaders/element-contact.gdshader")};
        _skin=new MeshInstance3D{Name="Confluence",Mesh=new PlaneMesh{SubdivideWidth=12,SubdivideDepth=68},MaterialOverride=_finish,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off}; AddChild(_skin);
        _basalt=new StandardMaterial3D();
        _rock=Instances("Accretion",new CylinderMesh{Height=1,TopRadius=.77f,BottomRadius=1,RadialSegments=6,Rings=0},_basalt,22);
        _vapour=new ShaderMaterial{Shader=GD.Load<Shader>("res://Shaders/element-vapour.gdshader")};
        _steam=Instances("Steam",new QuadMesh{Size=Vector2.One},_vapour,12); _steam.ExtraCullMargin=1.8f;
    }
    private MultiMeshInstance3D Instances(string name,Mesh mesh,Material material,int count){
        var pack=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,Mesh=mesh,InstanceCount=count};
        var node=new MultiMeshInstance3D{Name=name,Multimesh=pack,MaterialOverride=material,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off}; AddChild(node); return node;
    }
}
