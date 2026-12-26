// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System;
using System.Collections.Generic;
using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>Tabletop cast miniatures. Origin is the sole, +Z the approach; dimensions are local metres.</summary>
internal static class EmblemMonumentArt
{
    // Main-thread factory. Reuse the complete casting, never a mounted node. A key cannot
    // pin a retired renderer resource; only the named forms become cache keys.
    private static readonly Dictionary<string, WeakReference<ArrayMesh>> Castings = new();

    public static Node3D Build(string motif)
    {
        string key = motif?.Trim().ToLowerInvariant() switch
        {
            "city" => "city", "bastion" => "bastion", "brazier" => "brazier", "archive" => "archive",
            "grove" => "grove", "crypt" => "crypt", "forge" => "forge", "spire" => "spire",
            "crown" => "crown", "lantern" => "lantern", _ => "seal"
        };
        if (!Castings.TryGetValue(key, out var weak) || !weak.TryGetTarget(out var mesh) || !GodotObject.IsInstanceValid(mesh))
        {
            var s = new Sculpt();
            switch (key)
            {
                case "city": City(s); break;
                case "bastion": Bastion(s); break;
                case "brazier": Brazier(s); break;
                case "archive": Archive(s); break;
                case "grove": Grove(s); break;
                case "crypt": Crypt(s); break;
                case "forge": Forge(s); break;
                case "spire": Spire(s); break;
                case "crown": Crown(s); break;
                case "lantern": Lantern(s); break;
                default: Seal(s); break;
            }
            mesh = s.Cast();
            Castings[key] = new(mesh);
        }
        return new MeshInstance3D { Name = "Monument_" + key, Mesh = mesh };
    }

    // Warm limestone, mineral blue-green, and hammered gold recur across the set.
    private enum Finish { Basalt, Jade, Turquoise, Sand, Ivory, Bark, Leaf, Moss, Lacquer, Slate, Iron, Bronze, Gold, Amber, Ember }
    private static readonly string[] Inks = { "283940", "206663", "43afa1", "c99864", "f6dfab", "744633", "307d45", "8cba55", "aa493e", "707d82", "51616d", "b47743", "f3bf58", "ffbe4e", "ee622e" };
    private static readonly Color[] Colors = Array.ConvertAll(Inks, x => new Color(x));
    private const Finish B = Finish.Basalt, J = Finish.Jade, T = Finish.Turquoise, S = Finish.Sand,
        I = Finish.Ivory, G = Finish.Gold, A = Finish.Amber, C = Finish.Bronze;

    // Widths/depths are full extents. Every architectural course has clipped corners.
    private static void City(Sculpt s)
    {
        s.Block(B,0,0,0,1.58f,.96f,.075f);
        s.Block(S,0,.075f,0,1.53f,.92f,.075f,.96f);
        for (int k=0;k<3;k++)
        {
            float w=.99f-k*.19f, d=.69f-k*.14f, y=.15f+k*.13f, z=-.06f-k*.035f;
            s.Block(k==1?J:S,0,y,z,w,d,.105f,.90f);
            s.Block(k==1?G:I,0,y+.105f,z,w*.96f,d*.96f,.025f);
        }
        // A rising central causeway hides the terrace fronts only along its own width.
        for(int i=0;i<8;i++)
        {
            float y=.15f+.049f*i,z=.436f-i*.052f;
            s.Block(i%2==0?I:S,0,.14f,z,.244f,.063f,y+.025f-.14f);
        }
        s.Block(J,0,.54f,-.14f,.47f,.32f,.19f,.91f);
        for(int i=-1;i<=1;i++) s.Block(A,i*.118f,.565f,.021f,.051f,.023f,.112f);
        s.Block(G,0,.73f,-.14f,.50f,.35f,.038f);
        s.Block(I,0,.768f,-.14f,.36f,.24f,.059f,.73f);
        // Pierced bronze aureole: its gap is actual sky, not a dark painted circle.
        s.Halo(G,0,.946f,-.14f,.206f,.177f,.044f,24);
        s.Coin(C,0,.946f,-.14f,.138f,.066f,20);
        s.Coin(A,0,.946f,-.096f,.110f,.038f,20);
        for(int j=0;j<8;j++)
        {
            float a=j*Mathf.Tau/8;
            s.Segment(G,new(Mathf.Cos(a)*.132f,.946f+Mathf.Sin(a)*.132f,-.14f),new(Mathf.Cos(a)*.216f,.946f+Mathf.Sin(a)*.216f,-.14f),.011f,.016f,4);
        }
        foreach(int side in new[]{-1,1}) for(int row=0;row<2;row++)
        {
            float x=side*(row==0?.611f:.59f),z=row==0?.20f:-.28f,h=row==0?.245f:.39f;
            s.Block(J,x,.15f,z,.232f,.22f,h,.79f);
            s.Block(A,x,.19f,z+.097f,.048f,.029f,h-.08f);
            s.Block(I,x,.15f+h,z,.255f,.238f,.045f);
            s.Block(G,x,.195f+h,z,.19f,.17f,.10f,.29f);
        }
    }

    private static void Bastion(Sculpt s)
    {
        s.Block(B,0,0,0,1.44f,.66f,.10f);
        foreach(int side in new[]{-1,1})
        {
            float x=side*.46f;
            s.Block(J,x,.1f,0,.43f,.59f,.54f,.83f);
            s.Block(I,x,.64f,0,.47f,.62f,.095f);
            foreach(float dx in new[]{-.15f,.15f}) foreach(float z in new[]{-.20f,.20f})
                s.Block(S,x+dx,.735f,z,.15f,.18f,.14f,.9f);
            s.Block(B,x,.33f,.259f,.068f,.044f,.19f);
        }
        // A through gate below the skybridge, with a single hanging pennant.
        s.Block(S,0,.42f,0,.61f,.35f,.18f); s.Block(G,0,.60f,0,.64f,.40f,.044f);
        s.Profile(Finish.Lacquer,.202f,.035f,(-.101f,.62f),(.101f,.62f),(.101f,.43f),(0,.35f),(-.101f,.43f));
    }

    private static void Brazier(Sculpt s)
    {
        s.Round(B,0,0,0,.40f,.28f,.12f,8); s.Round(C,0,.12f,0,.24f,.15f,.26f,8);
        s.Round(J,0,.38f,0,.21f,.465f,.20f,10); s.Round(G,0,.58f,0,.474f,.47f,.055f,10);
        s.Round(B,0,.635f,0,.422f,.39f,.022f,10);
        // Three bent, faceted tongues, each with a different lean and shoulder.
        for(int i=-1;i<=1;i++)
        {
            float x=i*.18f, y=i==0?1.155f:(i<0?.98f:1.035f), z=i==0?-.05f:.05f;
            s.Stem(Finish.Ember,new(x,.65f,z),new(x+.055f,.79f,z),.14f,.108f,6);
            s.Stem(i==0?A:Finish.Ember,new(x+.055f,.79f,z),new(x-.072f,y,z-.035f),.108f,.004f,6);
        }
    }

    private static void Archive(Sculpt s)
    {
        // An open concertina atlas on a sloping jade lectern. Outer leaves lift;
        // the spine runs downhill towards the viewer, not across the book.
        s.Block(B,0,0,0,.86f,.69f,.095f); s.Block(J,0,.095f,-.04f,.48f,.43f,.38f,.75f);
        s.Block(G,0,.475f,-.04f,.53f,.46f,.055f);
        for(int side=-1;side<=1;side+=2) for(int panel=0;panel<2;panel++)
        {
            float x0=side*panel*.295f,x1=side*(panel+1)*.295f;
            float h0=panel==0?.55f:.675f,h1=panel==0?.675f:.705f;
            Vector3 P(float t,float z,float lift)=>new(Mathf.Lerp(x0,x1,t),Mathf.Lerp(h0,h1,t)-.47f*z+lift,z);
            void Leaf(Finish f,float t0,float t1,float front,float back,float lift,float thick)=>s.Slab(f,new[]{P(t0,front,lift),P(t1,front,lift),P(t1,back,lift),P(t0,back,lift)},new(0,-thick,0));
            Leaf(Finish.Lacquer,0,1,.349f,-.349f,0,.064f); Leaf(I,.008f,.984f,.322f,-.322f,.042f,.041f);
            for(int line=0;line<3;line++) Leaf(panel==0?J:C,.16f,.81f-line*.1f,-.18f+line*.12f,-.204f+line*.12f,.047f,.004f);
        }
        s.Profile(G,.335f,.03f,(-.037f,.444f),(.037f,.444f),(.037f,.337f),(0,.30f),(-.037f,.337f));
    }

    private static void Grove(Sculpt s)
    {
        s.Round(B,0,0,0,.40f,.425f,.09f,9); s.Round(Finish.Moss,0,.09f,0,.39f,.26f,.072f,9);
        var fork=new Vector3(.045f,.53f,0);
        s.Stem(Finish.Bark,new(-.085f,.13f,0),fork,.17f,.093f,7);
        for(int i=0;i<5;i++)
        {
            float a=i*Mathf.Tau/5+.42f; var dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            s.Stem(Finish.Bark,dir*.315f+Vector3.Up*.10f,new(-.056f,.34f,0),.061f,.071f,5);
            var crown=new Vector3(dir.X*.41f,.78f+.06f*Mathf.Cos(2*a),dir.Z*.235f);
            s.Stem(Finish.Bark,fork-Vector3.Up*.09f,crown,.087f,.064f,6);
            s.Canopy(crown,.28f,.20f,i%2==0?Finish.Leaf:J);
        }
        s.Stem(Finish.Bark,fork,new(-.06f,.95f,-.04f),.089f,.056f,6);
        s.Canopy(new(-.06f,.985f,-.04f),.30f,.212f,Finish.Moss);
    }

    private static void Crypt(Sculpt s)
    {
        // Corbelled vault above a projecting stone bier. The deep jamb shadows
        // and the horizontal sarcophagus distinguish it from the open bastion.
        s.Block(B,0,0,0,1.14f,.90f,.11f); s.Block(J,0,.11f,-.255f,.9f,.21f,.49f,.89f);
        foreach(int side in new[]{-1,1})
        {
            s.Block(B,side*.386f,.11f,-.07f,.24f,.45f,.42f,.87f);
            s.Block(C,side*.35f,.53f,-.07f,.30f,.46f,.075f);
            s.Block(J,side*.28f,.605f,-.07f,.39f,.44f,.083f);
        }
        s.Block(B,0,.688f,-.07f,.94f,.50f,.10f,.8f);
        s.Block(J,0,.788f,-.07f,.71f,.38f,.13f,.52f);
        s.Coin(G,0,.75f,.195f,.073f,.048f,8);
        s.Block(S,0,.11f,.18f,.42f,.50f,.13f,.90f); s.Block(I,0,.24f,.18f,.48f,.54f,.09f,.77f);
        s.Block(C,0,.33f,.18f,.066f,.39f,.015f);
    }

    private static void Forge(Sculpt s)
    {
        s.Block(B,0,0,0,1.32f,.72f,.095f);
        // Glowing tuyere and a tall kiln to the rear. The anvil's long horn
        // is cast as a wedge with a heel and waisted foot, rather than a block.
        s.Round(Finish.Lacquer,.39f,.095f,-.12f,.267f,.234f,.41f,8);
        s.Round(B,.39f,.505f,-.12f,.25f,.126f,.25f,8);
        s.Round(C,.39f,.755f,-.12f,.145f,.145f,.063f,8);
        s.Block(A,.39f,.171f,.107f,.205f,.055f,.18f);
        for(int i=-1;i<=1;i++) s.Block(Finish.Iron,.39f+i*.060f,.171f,.142f,.018f,.022f,.182f);
        s.Block(Finish.Bark,-.18f,.095f,.08f,.55f,.44f,.21f,.92f);
        s.Block(C,-.18f,.305f,.08f,.49f,.40f,.05f);
        s.Block(Finish.Iron,-.18f,.355f,.08f,.44f,.34f,.15f,.56f);
        s.Profile(Finish.Iron,.08f,.29f,(-.71f,.663f),(-.29f,.685f),(.14f,.685f),(.14f,.566f),(-.08f,.492f),(-.31f,.492f),(-.52f,.558f));
        s.Block(I,-.09f,.685f,.08f,.45f,.29f,.025f);
    }

    private static void Spire(Sculpt s)
    {
        s.Round(B,0,0,0,.41f,.37f,.12f,6); s.Round(G,0,.12f,0,.34f,.32f,.046f,6);
        s.Round(J,0,.166f,0,.275f,.132f,.68f,5); s.Round(G,0,.846f,0,.144f,.104f,.085f,5);
        s.Round(T,0,.931f,0,.105f,.006f,.253f,5);
        for(int i=0;i<3;i++)
        {
            float a=i*Mathf.Tau/3+.28f; var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            s.Stem(I,d*.284f+Vector3.Up*.16f,d*.31f+Vector3.Up*.39f,.083f,.069f,4);
            s.Stem(G,d*.31f+Vector3.Up*.39f,d*.129f+Vector3.Up*.72f,.069f,.026f,4);
        }
    }

    // Each arch stone spans the thickness of the vault. The projecting keystone
    // and recessed joints are visible from the approach as well as from above.
    private static void Vault(Sculpt s, float z, float spring, float span, float rise,
        float course, float depth, Finish stone, Finish key, int count)
    {
        for (int i=0; i<count; i++)
        {
            bool center=i==count/2;
            float a=i*Mathf.Pi/count, b=(i+1)*Mathf.Pi/count;
            (float,float) Rim(float t, float offset) =>
                ((span+offset)*Mathf.Cos(t), spring+(rise+offset)*Mathf.Sin(t));
            float outer=course+(center?.035f:0);
            s.Profile(center?key:stone,z,depth+(center?.055f:0),
                Rim(a,0),Rim(a+.010f,outer),Rim(b-.010f,outer),Rim(b,0));
        }
    }

    private static void Crown(Sculpt s)
    {
        const float back=-.20f;
        s.Block(B,0,0,0,1.46f,.90f,.075f);
        s.Block(S,0,.075f,0,1.38f,.84f,.065f,.95f);
        foreach (int side in new[]{-1,1})
        {
            float x=side*.48f;
            s.Block(J,x,.14f,back,.24f,.32f,.245f,.86f);
            s.Block(I,x,.385f,back,.265f,.355f,.075f);
            // Low gilded armrests reach forwards from the open throne back.
            s.Block(J,side*.31f,.14f,.15f,.105f,.39f,.145f);
            s.Block(G,side*.31f,.285f,.15f,.122f,.41f,.038f);
        }
        s.Block(C,0,.14f,.10f,.58f,.48f,.070f);
        s.Block(Finish.Lacquer,0,.210f,.11f,.54f,.44f,.048f,.93f);
        Vault(s,back,.46f,.40f,.204f,.12f,.22f,I,G,7);

        // A wearable coronet, not an embossed crown icon. Each leaf has a folded
        // ridge and flares away from the empty centre; the valleys reach the band.
        const int leaves=6;
        const float crownZ=-.008f;
        Vector3 Oval(float a, float scale, float y) =>
            new(.475f*scale*Mathf.Cos(a),y,crownZ+.335f*scale*Mathf.Sin(a));
        for (int i=0; i<leaves; i++)
        {
            float a=i*Mathf.Tau/leaves, b=(i+1)*Mathf.Tau/leaves, m=(a+b)*.5f;
            void Band(Finish f, float y, float h, float outer) => s.Slab(f,
                new[]{Oval(a,outer,y),Oval(b,outer,y),Oval(b,.84f,y),Oval(a,.84f,y)},Vector3.Up*h);
            Band(G,.777f,.039f,1.035f);
            Band(C,.816f,.090f,1);
            Band(G,.906f,.031f,1.035f);
            var left=Oval(a,1,.932f); var right=Oval(b,1,.932f);
            var ridge=Oval(m,1.04f,1.003f);
            var tip=Oval(m,1.39f,i%3==1?1.26f:1.215f);
            var inset=new Vector3(-.055f*Mathf.Cos(m),0,-.055f*Mathf.Sin(m));
            s.Slab(G,new[]{left,ridge,tip},inset);
            s.Slab(G,new[]{ridge,right,tip},inset);
            s.Slab(G,new[]{left,right,ridge},inset);
        }
        // Opposed garnets make the near and far approaches equally finished.
        foreach (int side in new[]{-1,1})
            s.Coin(Finish.Lacquer,0,.862f,crownZ+side*.294f,.057f,.026f,4);
    }

    private static void Lantern(Sculpt s)
    {
        const float gate=0, lamp=0;
        const Finish iron=Finish.Iron;
        // Independent pier soles leave air under the lantern's drop finial.
        foreach (int side in new[]{-1,1})
        {
            float x=side*.565f;
            s.Block(B,x,0,-.035f,.40f,.79f,.115f,.94f);
            s.Block(iron,x,.115f,gate,.32f,.50f,.075f);
            s.Block(Finish.Slate,x,.19f,gate,.275f,.425f,.20f,.92f);
            s.Block(iron,x,.390f,gate,.248f,.39f,.158f);
            s.Block(B,x,.548f,gate,.315f,.455f,.082f);
        }
        Vault(s,gate,.63f,.47f,.425f,.173f,.185f,Finish.Slate,iron,9);
        s.Block(iron,0,1.095f,gate,.105f,.17f,.068f);
        s.Halo(C,0,1.014f,lamp,.075f,.044f,.060f,12);

        // Hexagonal coach lamp. The upper glass bevel is deliberately broad:
        // even a steep view sees luminous glass, not just an opaque iron roof.
        const int ribs=6;
        s.Round(C,0,.165f,lamp,.018f,.095f,.10f,ribs);
        s.Round(iron,0,.265f,lamp,.095f,.22f,.085f,ribs);
        s.Round(C,0,.35f,lamp,.225f,.215f,.038f,ribs);
        s.Round(A,0,.388f,lamp,.198f,.287f,.371f,ribs);
        s.Round(A,0,.759f,lamp,.287f,.149f,.102f,ribs);
        s.Round(iron,0,.861f,lamp,.17f,.069f,.068f,ribs);
        s.Round(C,0,.929f,lamp,.078f,.054f,.046f,ribs);
        for (int i=0; i<ribs; i++)
        {
            float a=i*Mathf.Tau/ribs;
            Vector3 Rib(float r,float y) => new(r*Mathf.Cos(a),y,lamp+r*Mathf.Sin(a));
            var foot=Rib(.205f,.375f); var shoulder=Rib(.293f,.760f);
            s.Stem(iron,foot,shoulder,.027f,.030f,5);
            s.Stem(iron,shoulder,Rib(.150f,.867f),.030f,.022f,5);
        }
    }

    private static void Seal(Sculpt s)
    {
        s.Block(B,0,0,0,.84f,.49f,.084f); s.Block(C,0,.084f,0,.65f,.34f,.132f,.73f);
        s.Halo(G,0,.556f,0,.425f,.316f,.16f,8);
        s.Halo(J,0,.556f,.083f,.392f,.346f,.035f,8);
        // A suspended rhombus held on its two tips, with open side apertures.
        s.Profile(C,0,.11f,(0,.186f),(.185f,.556f),(0,.926f),(-.185f,.556f));
        s.Profile(T,.067f,.055f,(0,.328f),(.137f,.556f),(0,.784f),(-.137f,.556f));
        s.Coin(G,0,.556f,.104f,.057f,.035f,8);
    }

    private sealed class Sculpt
    {
        // Batch by optical finish, not by architectural part. One renderer per casting.
        private readonly List<Vector3>[] positions = { new(), new(), new() }, normals = { new(), new(), new() };
        private readonly List<Color>[] colors = { new(), new(), new() };

        private void Triangle(Finish f, Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
        {
            var normal=(b-a).Cross(c-a);
            if(normal.LengthSquared()<1e-16f) return;
            if(normal.Dot(a-inside)<0) { (b,c)=(c,b); normal=-normal; }
            normal=normal.Normalized();
            int k=f>=A?2:f>=Finish.Iron?1:0;
            // Godot uses clockwise front faces; lighting normals point outward.
            positions[k].Add(a); positions[k].Add(c); positions[k].Add(b);
            for(int i=0;i<3;i++) { normals[k].Add(normal); colors[k].Add(Colors[(int)f]); }
        }

        // Loft between two convex sections with matching vertex order.
        private void Loft(Finish f,Vector3[] a,Vector3[] b)
        {
            Vector3 mid=Vector3.Zero; int n=a.Length;
            for(int i=0;i<n;i++) mid+=a[i]+b[i]; mid/=2*n;
            for(int i=1;i<n-1;i++) { Triangle(f,a[0],a[i],a[i+1],mid); Triangle(f,b[0],b[i],b[i+1],mid); }
            for(int i=0;i<n;i++) { int j=(i+1)%n; Triangle(f,a[i],a[j],b[j],mid); Triangle(f,a[i],b[j],b[i],mid); }
        }
        public void Slab(Finish f,Vector3[] face,Vector3 offset)=>Loft(f,face,Array.ConvertAll(face,p=>p+offset));
        public void Profile(Finish f,float z,float depth,params (float x,float y)[] hull)=>
            Slab(f,Array.ConvertAll(hull,p=>new Vector3(p.x,p.y,z+depth/2)),Vector3.Forward*depth);
        public void Block(Finish f,float x,float y,float z,float w,float d,float h,float taper=1)
        {
            Vector3[] corners={new(-.37f,0,-.5f),new(.37f,0,-.5f),new(.5f,0,-.37f),new(.5f,0,.37f),new(.37f,0,.5f),new(-.37f,0,.5f),new(-.5f,0,.37f),new(-.5f,0,-.37f)};
            var foot=new Vector3(x,y,z); var size=new Vector3(w,1,d);
            Loft(f,Array.ConvertAll(corners,p=>foot+p*size),Array.ConvertAll(corners,p=>foot+Vector3.Up*h+p*size*taper));
        }
        private static Vector3[] Ring(Vector3 center,Vector3 u,Vector3 v,int sides)
        {
            var p=new Vector3[sides];
            for(int i=0;i<sides;i++){float a=i*Mathf.Tau/sides;p[i]=center+u*Mathf.Cos(a)+v*Mathf.Sin(a);}return p;
        }
        public void Round(Finish f,float x,float y,float z,float r,float top,float h,int n)=>Stem(f,new(x,y,z),new(x,y+h,z),r,top,n);
        public void Stem(Finish f,Vector3 a,Vector3 b,float r,float top,int n)=>Loft(f,Ring(a,Vector3.Right*r,Vector3.Back*r,n),Ring(b,Vector3.Right*top,Vector3.Back*top,n));
        public void Segment(Finish f,Vector3 a,Vector3 b,float r,float top,int n)
        {
            var axis=(b-a).Normalized(); var v=Vector3.Back;var u=v.Cross(axis).Normalized();
            Loft(f,Ring(a,u*r,v*r,n),Ring(b,u*top,v*top,n));
        }
        public void Canopy(Vector3 p,float r,float depth,Finish f)
        {
            var waist=Ring(p,Vector3.Right*r,Vector3.Back*depth,7);
            Loft(f,Ring(p-Vector3.Up*.095f,Vector3.Right*r*.40f,Vector3.Back*depth*.40f,7),waist);
            Loft(f,waist,Ring(p+new Vector3(-.034f,.108f,0),Vector3.Right*r*.49f,Vector3.Back*depth*.49f,7));
        }
        public void Coin(Finish f,float x,float y,float z,float r,float depth,int n)=>Slab(f,Ring(new(x,y,z+depth/2),Vector3.Right*r,Vector3.Up*r,n),Vector3.Forward*depth);
        public void Halo(Finish f,float x,float y,float z,float outer,float inner,float depth,int n)
        {
            var p=new Vector3(x,y,z+depth/2);
            var o=Ring(p,Vector3.Right*outer,Vector3.Up*outer,n);var h=Ring(p,Vector3.Right*inner,Vector3.Up*inner,n);
            for(int i=0;i<n;i++){int j=(i+1)%n;Slab(f,new[]{o[i],o[j],h[j],h[i]},Vector3.Forward*depth);}
        }
        public ArrayMesh Cast()
        {
            var mesh=new ArrayMesh();
            for(int i=0;i<3;i++)
            {
                if(positions[i].Count==0) continue;
                using var arrays=new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
                arrays[(int)Mesh.ArrayType.Vertex]=positions[i].ToArray(); arrays[(int)Mesh.ArrayType.Normal]=normals[i].ToArray(); arrays[(int)Mesh.ArrayType.Color]=colors[i].ToArray();
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
                var mat=new StandardMaterial3D { VertexColorUseAsAlbedo=true, VertexColorIsSrgb=true, Roughness=i==1?.36f:.78f, Metallic=i==1?.55f:0 };
                if(i==2){mat.EmissionEnabled=true;mat.Emission=new Color("ff9528");mat.EmissionEnergyMultiplier=.34f;}
                mesh.SurfaceSetMaterial(mesh.GetSurfaceCount()-1,mat);
            }
            return mesh;
        }
    }
}
