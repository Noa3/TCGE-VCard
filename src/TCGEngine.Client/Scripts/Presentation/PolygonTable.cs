// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>Bounded procedural presentation mesh. Rebuilt only when seat count changes.</summary>
public partial class PolygonTable : Node3D
{
    public int Sides { get; private set; }
    public int Generation { get; private set; }
    private readonly Dictionary<string, ArrayMesh> _meshes = new();

    public void Configure(int sides, Material surface, Material water)
    {
        _ = TableGeometry.Apothem(sides);
        GetNode<MeshInstance3D>("Surface").MaterialOverride = surface;
        GetNode<MeshInstance3D>("Water").MaterialOverride = water;
        if (Sides == sides) return;
        Sides = sides; Generation++;
        var radius = TableGeometry.Radius(sides);
        var sideTexture = (GetNode<MeshInstance3D>("Body").MaterialOverride as StandardMaterial3D)?.AlbedoTexture;
        var textureSize = sideTexture?.GetSize() ?? Vector2.One;
        var textureAspect = textureSize.X > 0 && textureSize.Y > 0 ? textureSize.X / textureSize.Y : 1;
        var top = TableGeometry.Outline(sides, .85f);
        Build("Surface", tool => {
            // Indexed planar fan with enough samples to displace the visible playing surface.
            const int rings = 40;
            var first = 0;
            for (var sector = 0; sector < sides; sector++)
            {
                var a = At(top[sector], 0); var b = At(top[(sector + 1) % sides], 0);
                if (a.Cross(b).Y > 0) (a,b) = (b,a);
                int Index(int row, int col) => first + row * (row + 1) / 2 + col;
                for (int row = 0; row <= rings; row++)
                for (int col = 0; col <= row; col++)
                {
                    var p = (a * (row-col) + b * col) / rings;
                    tool.SetNormal(Vector3.Up); tool.SetTangent(new Plane(Vector3.Right,-1)); tool.SetUV(Planar(p)); tool.AddVertex(p);
                }
                void Face(int x, int y, int z) { tool.AddIndex(x); tool.AddIndex(y); tool.AddIndex(z); }
                for (int row = 0; row < rings; row++)
                for (int col = 0; col <= row; col++)
                {
                    Face(Index(row,col),Index(row+1,col),Index(row+1,col+1));
                    if (col < row) Face(Index(row,col),Index(row+1,col+1),Index(row,col+1));
                }
                first += (rings+1)*(rings+2)/2;
            }
        });
        Build("Body", tool => {
            Band(tool, .85f, 0, 0, .15f);
            Band(tool, 0, .15f, 0, -.6f);
            Band(tool, 0, -.6f, .22f, -.8f);
            var bottom = TableGeometry.Outline(sides, .22f);
            for (var i = 0; i < sides; i++) Triangle(tool, new Vector3(0, -.8f, 0), At(bottom[i], -.8f), At(bottom[(i + 1) % sides], -.8f), Vector3.Down);
        });
        Build("Rim", tool => {
            Band(tool, .10f, .17f, .23f, .17f, Colors.White);
            Band(tool, .69f, .055f, .81f, .055f, Colors.White);
            CentreInlay(tool);
        });
        Build("Water", tool => Band(tool, .32f, .13f, .57f, .13f));

        void Build(string name, Action<SurfaceTool> fill)
        {
            using var tool = new SurfaceTool(); tool.Begin(Mesh.PrimitiveType.Triangles); fill(tool);
            var mesh = tool.Commit();
            GetNode<MeshInstance3D>(name).Mesh = mesh;
            if (_meshes.Remove(name, out var old)) old.Dispose();
            _meshes.Add(name, mesh);
        }

        void Band(SurfaceTool tool, float insetA, float heightA, float insetB, float heightB, Color? tint = null)
        {
            var a = TableGeometry.Outline(sides, insetA); var b = TableGeometry.Outline(sides, insetB);
            var vertical = Mathf.IsEqualApprox(insetA, insetB) && !Mathf.IsEqualApprox(heightA, heightB);
            var perimeter = System.Numerics.Vector2.Distance(a[0], a[1]) * sides;
            // Whole repeats close the perimeter seam; texture aspect preserves equal texel density.
            var repeats = Math.Max(1, MathF.Round(perimeter / 3));
            var uvHeight = Math.Abs(heightB - heightA) * repeats / perimeter * textureAspect;
            for (var i = 0; i < sides; i++)
            {
                var j = (i + 1) % sides;
                var pa = At(a[i], heightA); var pb = At(a[j], heightA);
                var pc = At(b[j], heightB); var pd = At(b[i], heightB);
                var outward = new Vector3(a[i].X + a[j].X, 0, a[i].Y + a[j].Y).Normalized();
                var normal = (outward * Math.Abs(heightB - heightA) + Vector3.Up * Math.Abs(insetB - insetA)).Normalized();
                if (vertical)
                {
                    var u0 = i * repeats / sides; var u1 = (i + 1) * repeats / sides;
                    Triangle(tool, pa, pb, pc, normal, new Vector2(u0, 0), new Vector2(u1, 0), new Vector2(u1, uvHeight));
                    Triangle(tool, pa, pc, pd, normal, new Vector2(u0, 0), new Vector2(u1, uvHeight), new Vector2(u0, uvHeight));
                }
                else { Triangle(tool, pa, pb, pc, normal, tint: tint); Triangle(tool, pa, pc, pd, normal, tint: tint); }
            }
        }

        void CentreInlay(SurfaceTool tool)
        {
            // Frame the existing medallion (radius 2.201), inside even the three-seat field frames.
            // Batch the floor relief with the brass rim; no extra mesh or independent motion.
            const float height = .008f;
            var patina = new Color(.46f, .51f, .48f);
            var brass = new Color(.93f, .89f, .78f);
            var count = sides * 4;
            var step = MathF.Tau / count;
            for (var i = 0; i < count; i++)
            {
                var angle = (i - 2) * step; // Every fourth joint bisects two adjacent seats.
                var start = angle + .026f;
                var end = angle + step - .026f;
                Strip(2.36f, 2.75f, start, end, patina);
                Strip(2.75f, 2.87f, start, end, brass);
                if (i % 4 != 0) continue;
                var tip = Point(3.34f, angle);
                var inner = Point(2.98f, angle);
                var left = Point(3.11f, angle - step * .26f);
                var right = Point(3.11f, angle + step * .26f);
                Triangle(tool, inner, left, tip, Vector3.Up, tint: patina);
                Triangle(tool, inner, tip, right, Vector3.Up, tint: brass);
            }

            Vector3 Point(float distance, float heading) => new(-MathF.Sin(heading) * distance, height, MathF.Cos(heading) * distance);

            void Strip(float inner, float outer, float start, float end, Color tint)
            {
                var a = Point(inner, start); var b = Point(outer, start);
                var c = Point(outer, end); var d = Point(inner, end);
                Triangle(tool, a, b, c, Vector3.Up, tint: tint);
                Triangle(tool, a, c, d, Vector3.Up, tint: tint);
            }
        }

        void Triangle(SurfaceTool tool, Vector3 a, Vector3 b, Vector3 c, Vector3 normal,
            Vector2? uvA = null, Vector2? uvB = null, Vector2? uvC = null, Color? tint = null)
        {
            var ta = uvA ?? Planar(a); var tb = uvB ?? Planar(b); var tc = uvC ?? Planar(c);
            // Godot front faces use clockwise winding; normals still point outward.
            if ((b - a).Cross(c - a).Dot(normal) > 0) { (b, c) = (c, b); (tb, tc) = (tc, tb); }
            foreach (var (point, uv) in new[] { (a, ta), (b, tb), (c, tc) })
            {
                tool.SetNormal(normal);
                tool.SetUV(uv);
                if (tint is { } color) tool.SetColor(color);
                tool.AddVertex(point);
            }
        }

        Vector2 Planar(Vector3 point) => new Vector2(point.X, point.Z) / (radius * 2) + Vector2.One * .5f;
    }

    private static Vector3 At(System.Numerics.Vector2 point, float height) => new(point.X, height, point.Y);

    public override void _ExitTree()
    {
        foreach (var pair in _meshes) { GetNode<MeshInstance3D>(pair.Key).Mesh = null; pair.Value.Dispose(); }
        _meshes.Clear();
    }
}
