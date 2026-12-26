// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System;
using System.Collections.Generic;
using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>Static bank miniatures. X follows the bank; the mounting plane is Y = 0.</summary>
internal static class DistrictLandmark
{
    public static ArrayMesh Build(int kind, int seed, float life, float strength, float snow, bool night)
    {
        var b = new Builder(seed, life, strength, snow);
        switch (kind)
        {
            case 1: b.Plains(); break;
            case 2: b.Wastes(); break;
            case 3: b.Hive(); break;
            case 4: b.Village(night); break;
            case 5: b.Tron(); break;
            case 6: b.Foundry(); break;
            case 7: b.Aether(); break;
            case 8: b.Aqueduct(); break;
            case 9: b.Void(); break;
        }
        return b.ToMesh();
    }

    private sealed class Builder
    {
        private readonly List<Vector3> _points = new(), _normals = new();
        private readonly List<Color> _colors = new();
        private readonly float _life, _strength, _snow, _height, _shift;
        private uint _state;
        private static Color Ink(string rgb) => new Color(rgb).SrgbToLinear();
        private static readonly Color Chalk = Ink("e3dcc5"), Flint = Ink("83838a"), Carbon = Ink("3c3846"),
            Bone = Ink("e3cda4"), Silver = Ink("adbfc4"), Iron = Ink("515967"), Turf = Ink("839554"),
            Reed = Ink("af965b"), Gold = Ink("edc46c"), Copper = Ink("b46944"), Brass = Ink("ce9c5d"),
            Verdigris = Ink("57958a"), Slate = Ink("4b5468"), Timber = Ink("513a33"), Lime = Ink("c4ae93"),
            Glass = Ink("54b5bf"), Glint = Ink("bbf5e9"), Violet = Ink("9c78ad"), Snow = Ink("f1f5f8");

        public Builder(int seed, float life, float strength, float snow)
        {
            _state = unchecked((uint)seed * 2654435761u);
            _life = (Math.Clamp(life, -1, 1) + 1) * .5f;
            _strength = Math.Clamp(strength, 0, 1);
            _snow = Math.Clamp(snow, 0, 1);
            _height = (.76f + .24f * _strength) * Range(.95f, 1);
            _shift = Range(-.015f, .015f);
        }

        private float Range(float lo, float hi)
        {
            _state = unchecked(_state * 1664525u + 1013904223u);
            return lo + (hi - lo) * ((_state >> 8) / 16777216f);
        }

        private static Vector3 P(float x, float y, float z) => new(x, y, z);
        private Vector3 Mount(Vector3 p) => new(p.X + _shift, p.Y * _height, p.Z);

        private void Face(Vector3 a, Vector3 b, Vector3 c, Color paint)
        {
            a = Mount(a); b = Mount(b); c = Mount(c);
            var n = (c - a).Cross(b - a).Normalized(); // Godot clockwise, after height scaling.
            float settle = Math.Clamp((n.Y - .12f) * 1.2f, 0, 1);
            var color = paint.Lerp(Snow, settle * _snow * .92f);
            _points.Add(a); _points.Add(b); _points.Add(c);
            _normals.Add(n); _normals.Add(n); _normals.Add(n);
            _colors.Add(color); _colors.Add(color); _colors.Add(color);
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color ink)
        { Face(a,b,c,ink); Face(a,c,d,ink); }

        // All section loops are clockwise looking back along their direction of travel.
        private void Cap(Vector3[] ring, Color ink, bool reverse = false)
        {
            for (int i = 1; i < ring.Length - 1; i++)
                Face(ring[0], ring[reverse ? i+1 : i], ring[reverse ? i : i+1], ink);
        }

        private void Band(Vector3[] a, Vector3[] b, Color ink)
        {
            for (int i = 0; i < a.Length; i++)
            {
                int j = (i+1) % a.Length;
                Quad(a[i], a[j], b[j], b[i], ink);
            }
        }

        private void Solid(Vector3[] a, Vector3[] b, Color ink)
        { Cap(a,ink,true); Band(a,b,ink); Cap(b,ink); }

        private static Vector3[] Rect(Vector3 p, float w, float d) => new[] {
            p+P(-w,0,-d), p+P(w,0,-d), p+P(w,0,d), p+P(-w,0,d) };

        // Width and depth are half extents. Two independent section centres allow shear.
        private void Block(Vector3 a, Vector3 b, float w, float d, float u, float v, Color ink) =>
            Solid(Rect(a,w,d),Rect(b,u,v),ink);

        private void Box(float x,float z,float bottom,float top,float w,float d,Color ink) =>
            Block(P(x,bottom,z),P(x,top,z),w,d,w,d,ink);

        private static Vector3[] Oval(Vector3 p, float w, float d, int sides, float phase = 0)
        {
            var r = new Vector3[sides];
            for (int i=0;i<sides;i++)
            {
                float t = phase + MathF.Tau*i/sides;
                r[i] = p + P(w*MathF.Cos(t),0,d*MathF.Sin(t));
            }
            return r;
        }

        private void Spike(Vector3[] baseRing, Vector3 tip, Color ink)
        {
            Cap(baseRing,ink,true);
            for(int i=0;i<baseRing.Length;i++) Face(baseRing[i],baseRing[(i+1)%baseRing.Length],tip,ink);
        }

        private void Rod(Vector3 a, Vector3 b, float r, float end, Color ink, int sides=4)
        {
            var t=(b-a).Normalized();
            var u=t.Cross(Math.Abs(t.Z)<.85f ? Vector3.Back : Vector3.Right).Normalized();
            var v=u.Cross(t);
            var lo=new Vector3[sides]; var hi=new Vector3[sides];
            for(int i=0;i<sides;i++)
            {
                float angle=MathF.Tau*i/sides;
                var radial=u*MathF.Cos(angle)+v*MathF.Sin(angle);
                lo[i]=a+r*radial; hi[i]=b+end*radial;
            }
            if(end==0) Spike(lo,b,ink); else Solid(lo,hi,ink);
        }

        public ArrayMesh ToMesh()
        {
            var mesh=new ArrayMesh();
            if(_points.Count==0) return mesh;
            using var arrays=new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            using var vertices=(Variant)_points.ToArray();
            using var normals=(Variant)_normals.ToArray();
            using var colors=(Variant)_colors.ToArray();
            arrays[(int)Mesh.ArrayType.Vertex]=vertices;
            arrays[(int)Mesh.ArrayType.Normal]=normals;
            arrays[(int)Mesh.ArrayType.Color]=colors;
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
            return mesh;
        }

        public void Plains()
        {
            var sod = Reed.Lerp(Turf,_life);
            var foot = Oval(P(-.56f,0,-.06f),.56f,.29f,7);
            var seam = Oval(P(-.61f,.18f,-.08f),.50f,.26f,7);
            var lip = Oval(P(-.58f,.25f,-.07f),.49f,.25f,7);
            var crown = Oval(P(-.58f,.29f,-.07f),.45f,.22f,7);
            Band(foot,seam,Chalk); Band(seam,lip,Flint.Lerp(Chalk,.50f)); Band(lip,crown,Chalk); Cap(crown,sod);
            // Two stands share the same wind: one on the scarp and one rooted in the lower field.
            for(int i=0;i<12+(int)(6*_strength);i++)
            {
                bool high=i%3==0;
                float x=high ? Range(-.82f,-.39f) : Range(-.03f,.89f);
                float z=high ? Range(-.14f,-.01f) : Range(-.19f,.22f);
                var p=P(x,high ? .29f : 0,z);
                float h=Range(.19f,.34f);
                for(int j=-1;j<=1;j++)
                {
                    var root=p+P(j*.015f,0,0);
                    Spike(Oval(root,.029f,.014f,3),root+P(.055f+j*.067f,h*(j==0?1:.71f),j*.04f),sod);
                }
                if(i%2!=0) continue;
                var joint=p+P(.025f,h+.045f,0);
                var ear=joint+P(.069f,.049f,.014f);
                Rod(p+P(0,.008f,0),joint,.012f,.009f,Reed,3);
                Rod(joint,ear,.009f,.024f,Gold,4);
                Rod(ear,ear+P(.10f,-.029f,.02f),.028f,0,Gold.Lerp(Reed,.23f));
            }
        }

        public void Wastes()
        {
            Color fracture=Flint.Lerp(Violet,.35f*_life);
            for(int i=0;i<4;i++)
            {
                float x=-.87f+.55f*i, z=i%2==0 ? -.09f : .10f;
                float size=i==1 ? 1 : Range(.58f,.81f);
                float h=.33f*size, w=.22f*size, phase=Range(.2f,.7f);
                var p=P(x,h+.065f,z);
                var rim=Oval(p,w,w*.82f,4,phase);
                var cut=Oval(p+P(.016f,.042f,0),w*.84f,w*.69f,4,phase);
                // The lower point hangs clear of the plinth; both cut planes are closed.
                for(int j=0;j<4;j++) Face(rim[(j+1)%4],rim[j],p+P(-.06f,-h*.76f,0),j%2==0?Carbon:Flint);
                Band(rim,cut,fracture); Cap(cut,fracture);
                var offset=P(.035f,.036f+.049f*_strength,-.017f);
                Spike(Oval(p+P(.016f,.042f,0)+offset,w*.84f,w*.69f,4,phase),p+offset+P(.065f,h*.88f,-.02f),Chalk);
                var tablet=P(x,0,z);
                Solid(Oval(tablet,.245f,.18f,5),Oval(tablet+P(0,.065f,0),.22f,.15f,5),Carbon);
                // Broken chevron incised in pale mineral on the tablet face.
                var k=tablet+P(0,.066f,0);
                Quad(k+P(-.098f,0,-.008f),k+P(.005f,0,.042f),k+P(0,0,.057f),k+P(-.11f,0,.002f),Silver);
                Quad(k+P(.005f,0,.042f),k+P(.079f,0,-.027f),k+P(.086f,0,-.015f),k+P(0,0,.057f),Silver);
            }
        }

        public void Hive()
        {
            var shell=Flint.Lerp(Silver,.35f+.65f*_life);
            // A hollow thorax: sickle ribs spring from paired feet and comb back into a keel.
            int count=5+(int)(2*_strength);
            for(int i=0;i<count;i++)
            {
                float t=(float)i/(count-1), x=-.94f+1.75f*t;
                float swell=MathF.Sin(MathF.PI*t), h=.28f+.32f*swell, span=.19f+.14f*swell;
                foreach(int side in new[]{-1,1})
                {
                    var foot=Oval(P(x,0,side*span),.075f,.047f,4);
                    var elbow=Oval(P(x+.023f,.60f*h,side*(span+.015f)),.10f,.052f,4);
                    var knuckle=Oval(P(x+.11f,.90f*h,side*.14f),.082f,.052f,4);
                    var arch=Oval(P(x+.15f,h,side*.018f),.047f,.030f,4);
                    Band(foot,elbow,shell); Band(elbow,knuckle,Bone); Band(knuckle,arch,shell); Cap(arch,Bone);
                }
                Spike(Oval(P(x+.15f,h-.025f,0),.075f,.053f,4),P(x+.26f,h+.11f+.06f*swell,-.02f),Bone);
                if(i>0)
                {
                    float last=t-1f/(count-1);
                    Rod(P(-.79f+1.75f*last,.28f+.32f*MathF.Sin(MathF.PI*last),0),P(x+.15f,h,0),.045f,.043f,shell);
                }
            }
        }

        private void House(float x,float z,float w,float d,float h,Color window)
        {
            var stucco=Lime.Lerp(Chalk,.28f*_life);
            Box(x,z,0,h,w,d,stucco);
            Box(x,z,.025f,.064f,w+.006f,d+.006f,Timber);
            Box(x,z,h-.046f,h,w+.01f,d+.01f,Timber);
            // Extruded gable with a crooked ridge and overhanging slate eaves.
            Vector3[] Gable(float depth) => new[]{P(x-w-.034f,h,depth),P(x+.025f,h+w*.98f,depth),P(x+w+.034f,h,depth)};
            var back=Gable(z-d-.034f); var front=Gable(z+d+.034f);
            Cap(back,stucco,true); Band(back,front,Slate); Cap(front,stucco);
            foreach(int side in new[]{-1,1})
            {
                float face=z+side*d;
                // Flush facade details need only their exposed face; the wall supplies the back.
                void Panel(float cx,float w2,float y0,float y1,float reveal,Color color)
                {
                    float depth=face+side*reveal;
                    Quad(P(cx-side*w2,y0,depth),P(cx-side*w2,y1,depth),
                        P(cx+side*w2,y1,depth),P(cx+side*w2,y0,depth),color);
                }
                for(int j=-1;j<=1;j++)
                    Panel(x+j*(w-.015f),.013f,.05f,h-.03f,.004f,Timber);
                foreach(int j in new[]{-1,1})
                {
                    float cx=x+j*w*.48f;
                    Panel(cx,.039f,.10f,h-.064f,.005f,Timber);
                    Panel(cx,.028f,.115f,h-.077f,.007f,window);
                }
            }
            if(_strength>.43f) Box(x-w*.60f,z-d*.24f,h+.03f,h+w*.86f,.035f,.041f,Carbon);
        }

        public void Village(bool night)
        {
            Color pane=night ? Ink("ffbe57") : Ink("596873");
            House(-.78f,.055f,.245f,.16f,.265f,pane);
            House(-.32f,-.135f,.16f,.12f,.23f,pane);
            House(.79f,.065f,.26f,.16f,.29f,pane);
            const float x=.18f,z=-.045f;
            Block(P(x,0,z),P(x,.435f,z),.17f,.15f,.124f,.115f,Flint);
            Box(x,z,.432f,.54f,.146f,.137f,Timber);
            foreach(int sign in new[]{-1,1})
            {
                float face=z+sign*.14f;
                var dial=P(x,.48f,face);
                Rod(dial,dial+P(0,0,sign*.007f),.052f,.052f,Bone,8);
                var hand=dial+P(0,0,sign*.009f);
                Rod(hand,hand+P(-.026f,.018f,0),.005f,.004f,Timber);
                Rod(hand,hand+P(.007f,.036f,0),.005f,.003f,Timber);
                foreach(int j in new[]{-1,1}) Box(x+j*.107f,z+sign*.093f,.538f,.682f,.014f,.014f,Timber);
            }
            Solid(Oval(P(x,.56f,z),.066f,.066f,7),Oval(P(x,.65f,z),.032f,.032f,7),Brass);
            Box(x,z,.646f,.682f,.023f,.021f,Timber);
            Spike(Rect(P(x,.68f,z),.171f,.151f),P(x,.845f,z),Slate);
        }

        public void Tron()
        {
            Color current=Verdigris.Lerp(Glint,_life);
            Box(0,0,.10f,.15f,.88f,.063f,Iron);
            Box(0,0,.15f,.164f,.88f,.039f,current);
            // Draft stack: shouldered octagon, dark throat and a flared jacket.
            const float x=-.76f;
            var shoe=Oval(P(x,0,0),.215f,.208f,8);
            var waist=Oval(P(x,.31f,0),.115f,.111f,8);
            var rim=Oval(P(x,.52f,0),.16f,.15f,8);
            var bore=Oval(P(x,.52f,0),.114f,.108f,8);
            Band(shoe,waist,Iron); Band(waist,rim,Silver); Band(rim,bore,Brass);
            var well=Oval(P(x,.455f,0),.097f,.092f,8);
            Band(bore,well,Carbon); Cap(well,Carbon);
            // Lattice mast: the through-space beneath the lantern remains open.
            for(int i=0;i<4;i++)
            {
                float sx=(i&1)==0?-1:1, sz=(i&2)==0?-1:1;
                var foot=P(sx*.212f,.018f,sz*.152f); var head=P(sx*.068f,.57f,sz*.068f);
                Rod(foot,head,.029f,.021f,Iron);
                Rod(foot.Lerp(head,.25f),P(-sx*.096f,.45f,sz*.085f),.016f,.015f,Brass,3);
            }
            Box(0,0,.56f,.61f,.106f,.10f,Carbon);
            Solid(Oval(P(0,.60f,0),.079f,.078f,6),Oval(P(0,.728f,0),.054f,.055f,6),current);
            Spike(Oval(P(0,.725f,0),.077f,.073f,6),P(0,.842f,0),Silver);
            // Twin busbars straddle a slot on the third, fork-crowned transformer.
            Block(P(.77f,0,0),P(.77f,.30f,0),.205f,.166f,.151f,.133f,Iron);
            foreach(int s in new[]{-1,1})
                Block(P(.77f+s*.091f,.29f,0),P(.77f+s*.145f,.60f+.048f*s,0),.064f,.115f,.041f,.081f,Silver);
            for(int i=0;i<2+(int)(_strength*2);i++)
                Box(.77f,0,.07f+i*.060f,.09f+i*.060f,.20f-i*.01f,.166f,Brass);
        }

        // Section of an XY wheel at angle t, swept counterclockwise about Z.
        private static Vector3[] WheelSection(Vector3 hub,float t,float inner,float outer,float depth)
        {
            var r=P(MathF.Cos(t),MathF.Sin(t),0); var z=P(0,0,depth);
            return new[]{hub+inner*r-z,hub+outer*r-z,hub+outer*r+z,hub+inner*r+z};
        }

        public void Foundry()
        {
            var patina=Copper.Lerp(Verdigris,.65f*_life);
            var floor=Oval(P(-.34f,0,-.034f),.72f,.30f,8);
            var belt=Oval(P(-.34f,.19f,-.034f),.69f,.27f,8);
            var hip=Oval(P(-.41f,.255f,-.034f),.57f,.23f,8);
            Band(floor,belt,Iron); Band(belt,hip,Copper); Cap(hip,patina);
            Solid(Oval(P(-.44f,.253f,-.034f),.48f,.19f,8),Oval(P(-.49f,.40f,-.034f),.38f,.15f,8),Copper);
            for(int i=0;i<2;i++)
            {
                float x=-.70f+.39f*i, h=.70f-i*.15f;
                Solid(Oval(P(x,.38f,-.03f),.095f,.09f,6),Oval(P(x+.02f,h,-.03f),.064f,.061f,6),patina);
                Solid(Oval(P(x+.02f,h-.06f,-.03f),.08f,.077f,6),Oval(P(x+.02f,h+.014f,-.03f),.08f,.077f,6),Iron);
            }
            var hub=P(.64f,.324f,.126f); const int teeth=12;
            Block(P(.64f,0,-.084f),P(.64f,.34f,-.084f),.265f,.13f,.08f,.084f,Iron);
            Rod(hub+P(0,0,-.25f),hub+P(0,0,.067f),.068f,.067f,Brass,8);
            for(int i=0;i<teeth;i++)
            {
                float a=i*MathF.Tau/teeth, b=(i+1)%teeth*MathF.Tau/teeth;
                Band(WheelSection(hub,a,.228f,.299f,.038f),WheelSection(hub,b,.228f,.299f,.038f),i%3==0?Brass:Copper);
                if(i%2==0) Rod(hub,hub+P(MathF.Cos(a+.14f)*.243f,MathF.Sin(a+.14f)*.243f,0),.023f,.032f,patina);
            }
            for(int i=0;i<3+(int)(3*_strength);i++) Box(-.72f+.16f*i,.207f,.068f,.168f,.026f,.029f,Carbon);
        }

        public void Aether()
        {
            Color teal=Glass.Lerp(Glint,.62f*_life);
            // The glass itself is the winding, not rings painted on a solid cylinder.
            for(int i=0;i<3;i++)
            {
                float x=-.72f+.72f*i,z=i==1?-.10f:.078f;
                float h=i==1?.66f:(i==0?.40f:.46f), radius=i==1?.208f:.16f;
                Solid(Oval(P(x,0,z),radius+.064f,radius+.041f,8),Oval(P(x,.10f,z),radius+.028f,radius+.024f,8),Brass);
                Rod(P(x,.09f,z),P(x,h+.07f,z),.034f,.023f,Verdigris,6);
                float turns=1.5f+_strength*.85f, phase=Range(0,MathF.Tau);
                int steps=(int)MathF.Ceiling(turns*9);
                Vector3[] Section(float t)
                {
                    float angle=phase+MathF.Tau*t*turns;
                    var r=P(MathF.Cos(angle),0,MathF.Sin(angle));
                    var p=P(x,.10f+h*t,z)+r*(radius*(1-.30f*t));
                    return new[]{p-r*.022f+Vector3.Up*.025f,p+r*.022f+Vector3.Up*.025f,
                        p+r*.022f-Vector3.Up*.025f,p-r*.022f-Vector3.Up*.025f};
                }
                var loop=Section(0); Cap(loop,teal,true);
                for(int j=1;j<=steps;j++)
                {
                    var next=Section((float)j/steps);
                    Band(loop,next,j%5==1?teal.Lerp(Glint,.42f):teal); loop=next;
                }
                var end=(loop[0]+loop[2])*.5f;
                Cap(loop,teal); Rod(end,P(x,h+.10f,z),.025f,.026f,Brass);
                Spike(Oval(P(x,h+.068f,z),.055f,.055f,6),P(x,h+.16f,z),Glint);
            }
        }

        public void Aqueduct()
        {
            Color leaf=Reed.Lerp(Turf,_life);
            const float z=-.095f, spring=.272f;
            // Two intact bays and the spring of a third. The openings go right through.
            for(int i=0;i<3;i++)
            {
                float x=-.91f+.56f*i;
                Block(P(x,0,z),P(x,spring,z),.093f,.126f,.073f,.097f,Lime);
                Box(x,z,spring-.042f,spring,.103f,.112f,Chalk);
            }
            for(int bay=0;bay<3;bay++)
            {
                float x=-.63f+.56f*bay;
                var hub=P(x,spring,z);
                // Square extrados on complete bays carries the level trough above a curved soffit.
                Vector3[] Voussoir(int step)
                {
                    float t=MathF.PI*(8-step)/8;
                    float outer=.28f/Math.Max(Math.Abs(MathF.Cos(t)),MathF.Sin(t));
                    return WheelSection(hub,t,.204f,outer,.096f);
                }
                var edge=Voussoir(0);
                int end=bay==2?3:8;
                for(int j=1;j<=end;j++)
                {
                    var next=Voussoir(j);
                    // Angle decreases here, so sweep the section backwards.
                    Band(next,edge,j%3==0?Chalk:Lime); edge=next;
                }
                if(bay==2) Cap(edge,Lime,true);
            }
            Box(-.31f,z,.552f,.581f,.60f,.111f,Flint);
            foreach(int side in new[]{-1,1}) Box(-.31f,z+side*.089f,.58f,.632f,.60f,.025f,Chalk);
            // Terraces fall towards the broken end, well in front of the arcade.
            for(int i=0;i<3;i++)
            {
                float x=.43f+.23f*i, y=.22f-i*.052f;
                var root=Oval(P(x,0,.153f),.232f,.174f,6);
                var bed=Oval(P(x,y,.153f),.217f,.163f,6);
                Band(root,bed,Flint); Cap(bed,leaf);
                var p=P(x+.025f,y,.17f);
                var bough=Oval(p+P(0,.095f,0),.078f,.067f,5);
                Band(Oval(p,.029f,.026f,5),bough,leaf);
                Spike(bough,p+P(.018f,.23f+.12f*_strength,0),leaf.Lerp(Verdigris,.24f));
            }
        }

        public void Void()
        {
            var scar=Violet.Lerp(Bone,.46f*_life);
            // A broken almond-shaped aperture, framed in deep purple on the inside.
            // The suspended lintels do not touch the ribs below or each other at their tips.
            foreach(int side in new[]{-1,1})
            {
                for(int i=0;i<3;i++)
                {
                    float z=-.237f+i*.229f, x=side*(.62f+.10f*i);
                    float h=i==1?.53f:(i==0?.39f:.31f);
                    var heel=Rect(P(x-side*.14f,0,z),.126f,.073f);
                    var knee=Rect(P(x+side*.125f,h*.52f,z+.016f),.135f,.066f);
                    var lip=Rect(P(x,h,z-.016f),.091f,.056f);
                    Band(heel,knee,Carbon); Band(knee,lip,Flint); Cap(lip,scar);
                    float gap=.041f+.048f*_strength;
                    var split=Rect(P(x-side*.034f,h+gap,z+.016f),.093f,.055f);
                    var crook=Rect(P(x-side*.16f,h+gap+.11f,z+.032f),.11f,.068f);
                    Cap(split,scar,true); Band(split,crook,Carbon);
                    Spike(crook,P(x-side*(.36f+.075f*(i%2)),h+gap+.17f,z-.033f),scar);
                }
            }
            var waist=Oval(P(.015f,.46f,-.023f),.104f,.075f,4,.40f);
            var tip=P(-.035f,.248f,-.013f);
            for(int i=0;i<4;i++) Face(waist[(i+1)%4],waist[i],tip,Carbon);
            for(int i=0;i<4;i++) Face(waist[i],waist[(i+1)%4],P(.061f,.662f,-.048f),i==1?scar:Carbon);
        }
    }
}
