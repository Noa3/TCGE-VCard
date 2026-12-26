// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>A sunken stone map with one lit chamber, not a row of nine sequential levels.</summary>
internal static class UndercityRelief
{
    private static readonly Vector2[] Chambers=[new(0,-.34f), new(-.34f,-.16f),new(.34f,-.16f),new(-.62f,.04f),new(0,.04f),new(.62f,.04f),new(-.32f,.26f),new(.32f,.26f),new(0,.44f)];
    private static readonly (int,int)[] Passages=[(0,1),(0,2),(1,3),(1,4),(2,4),(2,5),(3,6),(4,6),(4,7),(5,7),(6,8),(7,8)];
    internal static Node3D Cast(int room)
    {
        // Flat-shaded face colours share one draw surface; raised rooms use a diamond silhouette.
        using var st=new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        var stone=new Color("314449"); var brass=new Color("ac9059"); var dark=new Color("586967"); var light=new Color("ffda85");
        void Tri(Vector3 a,Vector3 b,Vector3 c,Color tint) { var n=(c-a).Cross(b-a).Normalized(); foreach(var p in new[]{a,b,c}) { st.SetColor(tint); st.SetNormal(n); st.AddVertex(p); } }
        void Pad(Vector2 center,float y,float rx,float rz,float h,int sides,Color color,float phase=0) {
            Vector3 Point(int i,float scale,float height) { float a=i*Mathf.Tau/sides+phase; return new(center.X+rx*scale*Mathf.Cos(a),height,center.Y+rz*scale*Mathf.Sin(a)); }
            for(int i=0;i<sides;++i) { var a=Point(i,1,y); var b=Point(i+1,1,y); var c=Point(i,.88f,y+h); var d=Point(i+1,.88f,y+h);
                Tri(new(center.X,y+h,center.Y),c,d,color); Tri(a,b,c,color.Darkened(.22f)); Tri(b,d,c,color.Darkened(.22f)); }
        }
        Pad(new(0,.05f),0,.91f,.64f,.12f,8,stone);
        foreach(var (from,to) in Passages) { var a=Chambers[from]; var b=Chambers[to]; var d=(b-a).Orthogonal().Normalized()*.016f;
            Vector3 P(Vector2 p)=>new(p.X,.126f,p.Y); Tri(P(a+d),P(b+d),P(b-d),brass); Tri(P(a+d),P(b-d),P(a-d),brass); }
        for(int i=0;i<Chambers.Length;i++) { bool selected=i+1==room; Pad(Chambers[i],.13f,selected?.115f:.079f,selected?.095f:.067f,selected?.16f:.037f,4,selected?light:dark); }
        var mesh=st.Commit(); mesh.SurfaceSetMaterial(0,new StandardMaterial3D {VertexColorUseAsAlbedo=true,Roughness=.8f,CullMode=BaseMaterial3D.CullModeEnum.Disabled});
        return new MeshInstance3D {Name="Dungeon",Mesh=mesh};
    }
}
