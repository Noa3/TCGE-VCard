// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System;
using System.Collections.Generic;
using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>A seat-local crown: X along the bank, Y up from the mounting plane.</summary>
internal static class BiomeLandmark
{
    private enum Biome { Cloud, Shoal, Fen, Vent, Grove, Stone }

    public static ArrayMesh Build(EnvironmentWeights weights, float vitality, int seed) => Build(weights,vitality,seed,out _);

    public static ArrayMesh Build(EnvironmentWeights weights, float vitality, int seed, out Vector3? vent)
    {
        float[] shares = { weights.White, weights.Blue, weights.Black, weights.Red, weights.Green };
        float total = weights.Total;
        var first = Biome.Stone;
        var second = Biome.Stone;
        if (total > 0)
        {
            for (int i = 0; i < shares.Length; i++)
            {
                shares[i] /= total;
                if (shares[i] <= 0) continue;
                if (first == Biome.Stone || shares[i] > shares[(int)first])
                {
                    second = first;
                    first = (Biome)i;
                }
                else if (second == Biome.Stone || shares[i] > shares[(int)second]) second = (Biome)i;
            }
        }

        var crown = new Crown(seed, Math.Clamp(total, 0f, 1f), Math.Clamp(vitality, -1f, 1f));
        float direction = crown.Range(-1, 1) < 0 ? -1 : 1;
        bool duet = second != Biome.Stone && shares[(int)second] >= .28f * shares[(int)first];
        float counter = duet ? shares[(int)second] / shares[(int)first] : 0;
        // Two headlands face each other across a low saddle. A tie gets two full motifs,
        // not a coin flip. Smaller echoes keep the ends broken rather than rectangular.
        crown.Site(first, -.42f * direction, .035f, 1f, duet ? second : first);
        crown.Site(duet ? second : first, .55f * direction, -.055f,
            duet ? .65f + .31f * counter : .72f, first);
        crown.Site(first == Biome.Vent ? Biome.Stone : first, -.88f * direction, -.10f, .43f, duet ? second : first);
        if (total >= .49f)
            crown.Site(duet ? second : first, .94f * direction, .09f, .39f, first);
        vent=crown.Vent;
        return crown.ToMesh();
    }

    private sealed class Crown
    {
        private readonly List<Vector3> _vertices = new();
        private readonly List<Vector3> _normals = new();
        private readonly List<Color> _colors = new();
        private readonly float _density, _life;
        private uint _state;
        private Vector3 _offset, _scale;
        public Vector3? Vent { get; private set; }

        // Palettes are specified in sRGB. StandardMaterial3D's default vertex input is linear.
        private static Color Ink(string hex) => new Color(hex).SrgbToLinear();
        private static readonly Color Shale = Ink("555661"), Slate = Ink("878993"), Moss = Ink("719255");
        private static readonly Color Bark = Ink("78583d"), Leaf = Ink("397558"), Bud = Ink("91b957");
        private static readonly Color Basalt = Ink("513e40"), Clinker = Ink("a15641"), Ember = Ink("ffad48");
        private static readonly Color Peat = Ink("574754"), Mire = Ink("395458"), Rush = Ink("8d9965");
        private static readonly Color Sand = Ink("d9be93"), Shadow = Ink("959eb2"), Pearl = Ink("fff1d7");
        private static readonly Color Reef = Ink("507589"), Water = Ink("358aab"), Foam = Ink("dcf4ef");

        public Crown(int seed, float density, float life)
        {
            _state = unchecked((uint)seed);
            _density = density;
            _life = (life + 1f) * .5f;
        }

        public float Range(float low, float high)
        {
            // The high 24 bits fit exactly in a float; zero and negative seeds are valid.
            _state = unchecked(_state * 1664525u + 1013904223u);
            return low + (high - low) * ((_state >> 8) / 16777216f);
        }

        public void Site(Biome kind, float x, float z, float size, Biome neighbor)
        {
            _offset = new(x + Range(-.025f, .025f), 0, z + Range(-.025f, .025f));
            _scale = new(size, size * (.70f + .30f * _density) * Range(.91f, 1f), size);
            switch (kind)
            {
                case Biome.Grove: Grove(neighbor == Biome.Shoal); break;
                case Biome.Vent: Volcano(); break;
                case Biome.Fen: Fen(); break;
                case Biome.Cloud: CloudBank(neighbor == Biome.Shoal); break;
                case Biome.Shoal: Shoal(neighbor); break;
                default: Shelf(Vector3.Zero, .48f, .28f, .18f + .08f * _life, Shale, Slate); break;
            }
        }

        private void Grove(bool island)
        {
            if (island) Shelf(Vector3.Zero, .51f, .35f, .045f, Reef, Water);
            Shelf(Vector3.Zero, .42f, .27f, .13f, island ? Reef : Bark, Moss);
            for (int i = 0; i < (_density >= .55f ? 3 : 2); i++)
            {
                float x = i == 0 ? -.09f : i == 1 ? .19f : -.26f;
                var foot = new Vector3(x, .09f, i == 0 ? -.05f : .065f);
                float h = Range(.50f, .59f) * (i == 0 ? 1 : .72f);
                var fork = foot + new Vector3(.025f, h * .49f, 0);
                var head = foot + new Vector3(Range(-.055f, .025f), h, .014f);
                var bough = fork + new Vector3(.12f, h * (.14f + .18f * _life), -.024f);
                Twig(foot, fork, .048f, .033f, Bark);
                Twig(fork, head, .034f, .016f, Bark);
                Twig(fork, bough, .033f, .016f, Bark);
                float r = (.13f + .060f * _life) * (i == 0 ? 1 : .80f);
                Lobe(head, r, .94f * r, .91f * r, Leaf, Leaf.Lerp(Bud, .63f));
                Lobe(bough, r * .84f, r * .65f, r * .79f, Leaf, Bud);
            }
        }

        private void Volcano()
        {
            var p = new Vector3(-.06f, 0, -.03f);
            float h = Range(.63f, .77f);
            float phase = Range(0, MathF.Tau);
            var baseRing = Ring(p, .42f, .28f, 9, phase);
            var neck = Ring(p + new Vector3(.06f, h * .49f, 0), .235f, .18f, 9, phase);
            var rim = Ring(p + new Vector3(.095f, h, .018f), .22f, .18f, 9, phase);
            var throat = Ring(p + new Vector3(.095f, h, .018f), .146f, .115f, 9, phase);
            for (int i = 0; i < rim.Length; i++)
            {
                float notch = Range(-.055f, .045f);
                rim[i].Y += notch;
                throat[i].Y += notch - .016f;
            }
            var mouth = p + new Vector3(.09f, h - .11f + .058f * _life, .014f);
            Vent ??= _offset + mouth * _scale;
            var hearth = Ring(mouth, .104f, .080f, 9, phase);
            Lid(baseRing, p, Basalt, bottom: true);
            Band(baseRing, neck, Basalt); Band(neck, rim, Basalt.Lerp(Clinker, .38f));
            Band(rim, throat, Clinker); Band(throat, hearth, Basalt);
            Lid(hearth, p + new Vector3(.09f, h - .12f + .058f * _life, .014f), Ember);
            // Stepped basalt organ pipes against the broad foot, clear of the mouth.
            for (int i = 0; i < 3; i++)
                Shelf(new Vector3(.19f + .083f * i, 0, .105f - .085f * i), .108f, .094f,
                    (.41f - .08f * i) * (.78f + .22f * _life), Basalt, Clinker);
        }

        private void Fen()
        {
            Shelf(Vector3.Zero, .51f, .32f, .057f, Peat, Mire);
            var knee = new Vector3(-.075f, .25f, -.035f);
            for (int i = 0; i < 4; i++)
            {
                float a = i * MathF.Tau / 4 + .24f;
                var foot = new Vector3(knee.X + .29f * MathF.Cos(a), .037f, knee.Z + .19f * MathF.Sin(a));
                var elbow = foot.Lerp(knee, .46f) + Vector3.Up * .095f;
                Twig(foot, elbow, .040f, .029f, Peat);
                Twig(elbow, knee, .030f, .048f, Peat);
            }
            var fork = knee + new Vector3(.072f, .18f, -.027f);
            Twig(knee, fork, .067f, .048f, Peat);
            Twig(fork, fork + new Vector3(-.12f, .19f, .03f), .045f, .014f, Bark);
            Twig(fork, fork + new Vector3(.105f, .055f + .14f * _life, -.07f), .040f, .012f, Peat);
            for (int i = 0; i < 5; i++)
            {
                var root = new Vector3(.19f + Range(-.055f, .055f), .046f, .09f + Range(-.045f, .045f));
                var tip = root + new Vector3(Range(-.12f, .14f), Range(.19f, .36f) * (.67f + .47f * _life), Range(-.08f, .08f));
                Twig(root, tip, .020f, .006f, Rush);
                if (i % 2 == 0) Twig(tip, tip + Vector3.Up * .062f, .017f, .011f, Bark);
            }
        }

        private void CloudBank(bool coastal)
        {
            Shelf(Vector3.Zero, .47f, .28f, coastal ? .21f : .14f, coastal ? Sand : Shadow, Sand);
            // Low shadow shelf with offset billows, not a row of equally sized spheres.
            Lobe(new Vector3(-.06f, .22f, -.03f), .33f, .125f, .21f, Shadow, Pearl);
            Lobe(new Vector3(-.14f, .32f, -.06f), .225f, .19f + .105f * _life, .18f, Shadow, Pearl);
            Lobe(new Vector3(.11f, .285f, .045f), .195f, .145f, .165f, Shadow, Pearl);
            Lobe(new Vector3(.33f, .18f, .035f), .135f, .095f, .115f, Shadow, Pearl);
        }

        private void Shoal(Biome neighbor)
        {
            Shelf(Vector3.Zero, .52f, .34f, .070f, Reef, Water);
            bool coast = neighbor == Biome.Cloud;
            Shelf(new Vector3(-.12f, .035f, -.065f), .29f, .17f, Range(.32f, .47f), coast ? Sand : Reef,
                coast ? Pearl : neighbor == Biome.Grove ? Moss : Slate);
            Shelf(new Vector3(.20f, .036f, -.09f), .135f, .115f, .21f, coast ? Sand : Reef, coast ? Pearl : Slate);
            // A curling breaker in cross-section: long backslope, thin foam lip, steep face.
            Vector3[] previous = null!;
            for (int i = 0; i <= 6; i++)
            {
                float t = i / 6f;
                float arch = MathF.Sin(MathF.PI * t);
                float x = -.40f + .81f * t, z = .12f + .075f * arch;
                float h = .085f + (.07f + .13f * _life) * arch;
                Vector3[] section = { new(x, .052f, z - .085f), new(x, .052f, z + .048f),
                    new(x, h - .020f, z + .050f), new(x, h, z + .022f) };
                if (i > 0)
                    for (int j = 0; j < 4; j++)
                    {
                        int k = (j + 1) % 4;
                        Quad(previous[j], previous[k], section[k], section[j], j == 2 ? Foam : Water);
                    }
                if (i == 0) Lid(section, (section[0] + section[2]) * .5f, Water, bottom: true);
                if (i == 6) Lid(section, (section[0] + section[2]) * .5f, Water);
                previous = section;
            }
        }

        // Horizontal contours in increasing XZ angle run clockwise when seen from above.
        // One phase per solid keeps profiles aligned; independent radial variation breaks symmetry.
        private Vector3[] Ring(Vector3 center, float rx, float rz, int n, float phase)
        {
            var ring = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float a = phase + MathF.Tau * i / n, r = Range(.90f, 1f);
                ring[i] = center + new Vector3(rx * r * MathF.Cos(a), 0, rz * r * MathF.Sin(a));
            }
            return ring;
        }

        private void Shelf(Vector3 foot, float rx, float rz, float h, Color wall, Color top)
        {
            float phase = Range(0, MathF.Tau);
            var a = Ring(foot, rx, rz, 7, phase);
            var ledge = foot + new Vector3(.10f * rx, h * .74f, -.07f * rz);
            var b = Ring(ledge, rx * .84f, rz * .88f, 7, phase);
            var peak = ledge + new Vector3(-.15f * rx, h * .26f, 0);
            var c = Ring(peak, rx * .58f, rz * .65f, 7, phase);
            // Rake the bedding plane so even the tiny sea stacks have a recognizable dip.
            for (int i = 0; i < c.Length; i++) c[i].Y += (c[i].X - peak.X) / rx * h * .22f;
            Lid(a, foot, wall, bottom: true); Band(a, b, wall);
            Band(b, c, wall.Lerp(top, .56f)); Lid(c, peak, top);
        }

        private void Lobe(Vector3 p, float rx, float ry, float rz, Color shade, Color light)
        {
            float phase = Range(0, MathF.Tau);
            var waist = Ring(p, rx, rz, 8, phase);
            var cap = Ring(p + Vector3.Up * (.69f * ry), rx * .70f, rz * .70f, 8, phase + .18f);
            Lid(waist, p - Vector3.Up * (.74f * ry), shade, bottom: true);
            Band(waist, cap, shade.Lerp(light, .64f));
            Lid(cap, p + Vector3.Up * ry, light);
        }

        // Rising tapered sections: horizontal cuts keep neighbouring branches easy to join.
        private void Twig(Vector3 foot, Vector3 tip, float r0, float r1, Color color)
        {
            // Arched roots may slope down towards the trunk. Keep the winding bottom-to-top.
            if (foot.Y > tip.Y) { (foot, tip) = (tip, foot); (r0, r1) = (r1, r0); }
            float phase = Range(0, MathF.Tau);
            var a = Ring(foot, r0, r0, 5, phase);
            var b = Ring(tip, r1, r1, 5, phase);
            Lid(a, foot, color, bottom: true); Band(a, b, color); Lid(b, tip, color);
        }

        private void Lid(Vector3[] ring, Vector3 center, Color color, bool bottom = false)
        {
            for (int i = 0; i < ring.Length; i++)
            {
                int j = (i + 1) % ring.Length;
                Face(center, ring[bottom ? j : i], ring[bottom ? i : j], color);
            }
        }

        private void Band(Vector3[] a, Vector3[] b, Color color)
        {
            for (int i = 0; i < a.Length; i++)
            {
                int j = (i + 1) % a.Length;
                Quad(a[i], a[j], b[j], b[i], color);
            }
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            Face(a, b, c, color); Face(a, c, d, color);
        }

        private void Face(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            a = _offset + a * _scale; b = _offset + b * _scale; c = _offset + c * _scale;
            // Godot's front is clockwise. Compute the outward normal *after* the site stretch.
            var n = (c - a).Cross(b - a).Normalized();
            _vertices.Add(a); _vertices.Add(b); _vertices.Add(c);
            _normals.Add(n); _normals.Add(n); _normals.Add(n);
            _colors.Add(color); _colors.Add(color); _colors.Add(color);
        }

        public ArrayMesh ToMesh()
        {
            using var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            using var vertices = (Variant)_vertices.ToArray();
            using var normals = (Variant)_normals.ToArray();
            using var colors = (Variant)_colors.ToArray();
            arrays[(int)Mesh.ArrayType.Vertex] = vertices;
            arrays[(int)Mesh.ArrayType.Normal] = normals;
            arrays[(int)Mesh.ArrayType.Color] = colors;
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return mesh;
        }
    }
}
