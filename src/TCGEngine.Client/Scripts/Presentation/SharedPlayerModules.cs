// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>Authored, shared decorative modules; public seat geometry only.</summary>
public partial class SharedPlayerModules : Node3D
{
    private int _configuredSeats = -1;
    private Mesh[]? _authoredMeshes;
    private ArrayMesh[] _sectorMeshes = Array.Empty<ArrayMesh>();

    public void Configure(int seats)
    {
        if (_configuredSeats == seats) return;
        _configuredSeats = seats;
        var shared = seats is >= 3 and <= 6;
        Visible = shared;
        var modules = GetChildren().OfType<Node3D>().ToArray();
        // An edition whose tables are all two-seat duels ships the scene without its modules: nothing to fit.
        if (modules.Length == 0) return;
        var groups = modules.Select(m => m.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().ToArray()).ToArray();
        _authoredMeshes ??= groups[0].Select(m => m.Mesh).ToArray();
        var previous = _sectorMeshes;
        _sectorMeshes = shared ? _authoredMeshes.Select((m, i) => FitSector(m, seats,
            AuthoredTransform(modules[0], groups[0][i]))).ToArray() : Array.Empty<ArrayMesh>();
        for (var i = 0; i < modules.Length; i++)
        {
            for (var j = 0; j < groups[i].Length; j++)
                groups[i][j].Mesh = shared ? _sectorMeshes[j] : _authoredMeshes[j];
            modules[i].Visible = shared && i < seats;
            if (!modules[i].Visible) continue;
            var center = TableGeometry.SeatCenter(seats, i);
            modules[i].Position = new Vector3(center.X, 0, center.Y);
            modules[i].Rotation = new Vector3(0, MathF.Atan2(center.X, center.Y), 0);
        }
        foreach (var mesh in previous) mesh.Dispose();
    }

    private static Transform3D AuthoredTransform(Node3D module, MeshInstance3D mesh)
    {
        // Accumulate authored local transforms without cancelling a previous world pose;
        // re-entry must not introduce position-dependent rounding into the frame geometry.
        var result = mesh.Transform;
        for (var parent = mesh.GetParent(); parent != module; parent = parent.GetParent())
            result = ((parent as Node3D) ?? throw new InvalidOperationException("Frame mesh is outside its authored module.")).Transform * result;
        return result;
    }

    private static ArrayMesh FitSector(Mesh authored, int seats, Transform3D toModule)
    {
        var result = new ArrayMesh();
        var slope = MathF.Tan(MathF.PI / seats);
        var toMesh = toModule.AffineInverse();
        var normalToModule = toModule.Basis.Inverse().Transposed();
        for (var surface = 0; surface < authored.GetSurfaceCount(); surface++)
        {
            using var arrays = authored.SurfaceGetArrays(surface);
            var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            var tangents = arrays[(int)Mesh.ArrayType.Tangent].VariantType == Variant.Type.Nil
                ? Array.Empty<float>() : arrays[(int)Mesh.ArrayType.Tangent].AsFloat32Array();
            for (var i = 0; i < vertices.Length; i++)
            {
                var p = toModule * vertices[i];
                var halfWidth = TableGeometry.FieldHalfWidth(seats, p.Z);
                var inside = Math.Abs(p.X) <= TableGeometry.BattlefieldWidth / 2;
                var dx = inside ? halfWidth / (TableGeometry.BattlefieldWidth / 2) : 1;
                var dz = inside ? p.X * slope / (TableGeometry.BattlefieldWidth / 2) : MathF.Sign(p.X) * slope;
                // Keep the authored stone border thickness, rather than stretching it with
                // the entire field. The original GLB and all three materials stay intact.
                vertices[i] = toMesh * new Vector3(inside ? p.X * dx : MathF.Sign(p.X) * (halfWidth + Math.Abs(p.X) - TableGeometry.BattlefieldWidth / 2), p.Y, p.Z);
                if (normals.Length == vertices.Length)
                {
                    var n = normalToModule * normals[i];
                    normals[i] = (toModule.Basis.Transposed() * new Vector3(n.X / dx, n.Y, n.Z - dz * n.X / dx)).Normalized();
                }
                if (tangents.Length == vertices.Length * 4)
                {
                    var t = toModule.Basis * new Vector3(tangents[i * 4], tangents[i * 4 + 1], tangents[i * 4 + 2]);
                    t = (toMesh.Basis * new Vector3(dx * t.X + dz * t.Z, t.Y, t.Z)).Normalized();
                    tangents[i * 4] = t.X; tangents[i * 4 + 1] = t.Y; tangents[i * 4 + 2] = t.Z;
                }
            }
            arrays[(int)Mesh.ArrayType.Vertex] = vertices;
            arrays[(int)Mesh.ArrayType.Normal] = normals;
            if (tangents.Length > 0) arrays[(int)Mesh.ArrayType.Tangent] = tangents;
            result.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            result.SurfaceSetMaterial(surface, authored.SurfaceGetMaterial(surface));
        }
        return result;
    }

    public override void _ExitTree()
    {
        // A detached node can re-enter. Never let the next Configure capture the fitted
        // meshes as its authored source, nor reuse the previous configuration token.
        if (_authoredMeshes is not null)
            foreach (var module in GetChildren().OfType<Node3D>())
            {
                var meshes = module.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().ToArray();
                for (var i = 0; i < meshes.Length; i++) meshes[i].Mesh = _authoredMeshes[i];
            }
        foreach (var mesh in _sectorMeshes) mesh.Dispose();
        _sectorMeshes = Array.Empty<ArrayMesh>();
        _authoredMeshes = null;
        _configuredSeats = -1;
        Visible = false;
    }
}
