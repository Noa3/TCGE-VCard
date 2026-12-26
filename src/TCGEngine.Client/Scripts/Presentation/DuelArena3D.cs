// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>Original procedural arena artwork. Contains no game objects or rules.</summary>
public partial class DuelArena3D : Node3D
{
    private readonly List<Resource> _resources = new();
    private ShaderMaterial? _surface;
    private string _profile = "";
    public int Generation { get; private set; }

    public void Configure(MatchPresentationProfile profile)
    {
        if (_profile == profile.Id) return;
        _profile = profile.Id; Generation++;
        foreach (var child in GetChildren()) { RemoveChild(child); child.QueueFree(); }
        foreach (var resource in _resources) resource.Dispose();
        _resources.Clear();
        var accent = new Color(profile.Accent); var secondary = new Color(profile.Secondary);
        var speed = profile == MatchPresentationProfile.Speed;
        var dark = Own(new StandardMaterial3D { AlbedoColor = new Color(speed ? "27232b" : "172131"), Metallic = .7f, Roughness = .45f });
        var rim = Own(new StandardMaterial3D { AlbedoColor = accent.Darkened(.4f), EmissionEnabled = true,
            Emission = accent, EmissionEnergyMultiplier = .55f, Metallic = .6f, Roughness = .35f });
        var box = Own(new BoxMesh { Size = Vector3.One });
        void Bar(string name, Vector3 position, Vector3 scale, Material material, float yaw = 0) =>
            AddChild(new MeshInstance3D { Name = name, Mesh = box, MaterialOverride = material, Position = position, Scale = scale, Rotation = new Vector3(0, yaw, 0) });
        AddChild(new MeshInstance3D { Name = "Platform", Mesh = Own(BeveledPlatform()), MaterialOverride = dark });
        _surface = Own(new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/duel-platform.gdshader") });
        _surface.SetShaderParameter("accent", accent); _surface.SetShaderParameter("secondary", secondary);
        _surface.SetShaderParameter("speed_layout", speed ? 1f : 0f);
        var plane = Own(new PlaneMesh { Size = new Vector2(22, 14) });
        AddChild(new MeshInstance3D { Name = "Surface", Mesh = plane, MaterialOverride = _surface, Position = new Vector3(0, .001f, 0) });
        foreach (var sign in new[] { -1, 1 })
        {
            Bar("EdgeHousing" + sign, new Vector3(sign * 11.22f, .05f, 0), new Vector3(.52f, .26f, 12.4f), dark);
            Bar("EndHousing" + sign, new Vector3(0, .05f, sign * 7.18f), new Vector3(19.8f, .26f, .5f), dark);
            for (var segment = 0; segment < 5; segment++)
            {
                Bar("Edge" + sign + "_" + segment, new Vector3(sign * 11.12f, .19f, (segment - 2) * 2.45f), new Vector3(.06f, .035f, 1.8f), rim);
                Bar("End" + sign + "_" + segment, new Vector3((segment - 2) * 3.8f, .19f, sign * 7.08f), new Vector3(2.8f, .035f, .07f), rim);
            }
            for (var i = 0; i < (speed ? 4 : 6); i++)
            {
                var z = (i - (speed ? 1.5f : 2.5f)) * (speed ? 2.5f : 1.8f);
                Bar("Fin" + sign + "_" + i, new Vector3(sign * 11.7f, -.06f, z),
                    new Vector3(speed ? 1.2f : .7f, .36f, speed ? .5f : 1.15f), dark, speed ? sign * .5f : 0);
                Bar("FinLight" + sign + "_" + i, new Vector3(sign * 11.7f, .13f, z),
                    new Vector3(speed ? 1f : .5f, .035f, .055f), rim, speed ? sign * .5f : 0);
            }
        }
        // The faster format has an unmistakable narrow center and directional chevrons.
        if (speed)
            foreach (var side in new[] { -1, 1 })
                foreach (var direction in new[] { -1, 1 })
                    Bar("Chevron" + side + "_" + direction, new Vector3(side * 5.6f, .028f, direction * .6f),
                        new Vector3(.045f, .035f, 1.4f), rim, direction * side * .65f);
    }

    public void SetState(bool reduced, int quality, bool nearPriority)
    {
        _surface?.SetShaderParameter("motion", reduced || quality == 0 ? 0f : 1f);
        _surface?.SetShaderParameter("near_priority", nearPriority ? 1f : 0f);
    }

    /// <summary>The arena's bevelled housing; a game's own stage stands on the same one.</summary>
    internal static ArrayMesh BeveledPlatform()
    {
        using var tool = new SurfaceTool(); tool.Begin(Mesh.PrimitiveType.Triangles);
        Vector3[] Ring(float x, float z, float y) => new[] {
            new Vector3(-x + .65f, y, -z), new Vector3(x - .65f, y, -z), new Vector3(x, y, -z + .65f), new Vector3(x, y, z - .65f),
            new Vector3(x - .65f, y, z), new Vector3(-x + .65f, y, z), new Vector3(-x, y, z - .65f), new Vector3(-x, y, -z + .65f) };
        var rings = new[] { Ring(11.15f, 7.15f, 0), Ring(11.45f, 7.45f, -.18f), Ring(11.45f, 7.45f, -.55f), Ring(11.1f, 7.1f, -.74f) };
        void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
        {
            if ((b - a).Cross(c - a).Dot(normal) > 0) (b, c) = (c, b);
            foreach (var point in new[] { a, b, c }) { tool.SetNormal(normal); tool.AddVertex(point); }
        }
        for (var i = 0; i < 8; i++)
        {
            var next = (i + 1) % 8;
            Triangle(Vector3.Zero, rings[0][i], rings[0][next], Vector3.Up);
            for (var level = 0; level < rings.Length - 1; level++)
            {
                var a = rings[level][i]; var b = rings[level][next];
                var c = rings[level + 1][next]; var d = rings[level + 1][i];
                var normal = (b - a).Cross(d - a).Normalized();
                if (normal.Dot(new Vector3(a.X, 0, a.Z)) < 0) normal = -normal;
                Triangle(a, b, c, normal); Triangle(a, c, d, normal);
            }
        }
        return tool.Commit();
    }

    private T Own<T>(T resource) where T : Resource { _resources.Add(resource); return resource; }
    public override void _ExitTree() { foreach (var resource in _resources) resource.Dispose(); _resources.Clear(); }
}
