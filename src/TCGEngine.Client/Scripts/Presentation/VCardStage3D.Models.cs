// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The VCard stage's finished assets: the models of <c>Assets/VCardStage</c>, their materials, and the fitting of a pad
/// to the size the layout asks for.
/// </summary>
/// <remarks>
/// <para>
/// Shapes and surfaces are made in Blender by the art build, which stays with the private sources; this file only loads them.
/// A model's material slots say what covers them: <c>Set</c> the baked sheet, <c>Top</c> the pads' tops, <c>Screen</c> an
/// LED picture, <c>Led</c> and <c>Glass</c> the light and the glass of a spot's frame.
/// </para>
/// <para>
/// <b>Sizes.</b> A pad is modelled at the size in <c>sizes.json</c>. <see cref="Fitted"/> cuts it in nine: the corners
/// keep their form, only the straight stretches between them grow or shrink. A layout that moves a little needs no new
/// model, a larger change one run of the build script.
/// </para>
/// </remarks>
public partial class VCardStage3D
{
    private const string AssetFolder = "res://Assets/VCardStage/";
    private readonly Dictionary<string, Mesh> _models = new();
    private readonly Dictionary<(string Model, Vector2 Grow), Mesh> _fitted = new();
    private ShaderMaterial? _setMaterial, _topMaterial, _headMaterial, _wallMaterial;

    /// <summary>The mesh of a model file; loaded once.</summary>
    private Mesh Model(string name)
    {
        if (_models.TryGetValue(name, out var known)) return known;
        var path = AssetFolder + "models/" + name + ".glb";
        var scene = Asset<PackedScene>(path).Instantiate();
        var mesh = (scene as MeshInstance3D ?? scene.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().FirstOrDefault())?.Mesh;
        scene.Free();
        return _models[name] = mesh ?? throw new System.IO.FileNotFoundException("The stage model holds no mesh.", path);
    }

    /// <summary>
    /// A file of the stage. One that is missing or was never imported (a Git LFS pointer instead of its model, say) is named
    /// in the exception; <see cref="ArenaTable.SetPresentation"/> then plays on the plain table.
    /// </summary>
    private static T Asset<T>(string path) where T : Resource =>
        (ResourceLoader.Exists(path) ? ResourceLoader.Load(path) as T : null) ?? throw new System.IO.FileNotFoundException("A file of the VCard stage cannot be loaded.", path);

    /// <summary>A material of the stage: this node's own copy, so its light can move without touching the shared file.</summary>
    private ShaderMaterial StageMaterial(string name) => Own((ShaderMaterial)Asset<ShaderMaterial>(AssetFolder + "materials/" + name + ".tres").Duplicate());

    private void LoadMaterials()
    {
        _setMaterial = StageMaterial("set"); _topMaterial = StageMaterial("tops"); _headMaterial = StageMaterial("head");
        _headMaterial.SetShaderParameter("near_tone", _near); _headMaterial.SetShaderParameter("far_tone", _far);
        _wallMaterial = Own(new ShaderMaterial { Shader = Asset<Shader>("res://Shaders/vcard-led-wall.gdshader") });
    }

    /// <summary>Covers a model's slots; <paramref name="screen"/> is the picture on its Screen face, the side walls' by default.</summary>
    private void Dress(MeshInstance3D piece, Material? screen = null)
    {
        for (var i = 0; i < piece.Mesh.GetSurfaceCount(); i++)
            piece.SetSurfaceOverrideMaterial(i, Slot(piece.Mesh, i) switch
            {
                "Top" => _topMaterial, "Screen" => screen ?? _wallMaterial, _ => _setMaterial,
            });
        piece.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
    }

    private static string Slot(Mesh mesh, int surface) => mesh.SurfaceGetMaterial(surface)?.ResourceName ?? "";

    /// <summary>
    /// The models as the stage uses them, measured and grown beforehand. Measuring reads the
    /// model back from the graphics card, and the game waits until that has finished everything it was given: in the software-drawn
    /// Android emulator thirty of forty-five seconds, at every match. What the file does not hold is measured here as before.
    /// </summary>
    internal const string FittedPath = AssetFolder + "fitted.res";
    private const string HalvesName = "halves";

    /// <summary>Set by the check that writes the file: nothing is taken from it, and everything measured is collected.</summary>
    internal static (Dictionary<string, Vector2> Halves, Dictionary<string, Mesh> Meshes)? Collecting { get; set; }

    /// <summary>What the stages of this run had to measure because the file does not hold it; empty when file, models and layout belong together.</summary>
    internal static IReadOnlyCollection<string> Measured => _measured;
    private static readonly HashSet<string> _measured = new(StringComparer.Ordinal);

    /// <summary>How often a stage of this run found something in the file, for checks.</summary>
    internal static int FoundReady { get; private set; }

    private Dictionary<string, Mesh>? _readyMeshes;
    private readonly Dictionary<string, Vector2> _halves = new(StringComparer.Ordinal);

    private Dictionary<string, Mesh> ReadyMeshes()
    {
        if (_readyMeshes is not null) return _readyMeshes;
        _readyMeshes = new(StringComparer.Ordinal);
        if (Collecting is not null || !ResourceLoader.Exists(FittedPath) || ResourceLoader.Load(FittedPath) is not MeshLibrary file) return _readyMeshes;
        foreach (var item in file.GetItemList()) _readyMeshes[file.GetItemName(item)] = file.GetItemMesh(item);
        foreach (var (key, half) in file.GetMeta(HalvesName).AsGodotDictionary<string, Vector2>()) _halves[key] = half;
        return _readyMeshes;
    }

    /// <summary>A mesh for the file: its surfaces keep only the names of their slots, the stage gives them its own materials.</summary>
    private static ArrayMesh Kept(Mesh mesh)
    {
        var kept = new ArrayMesh();
        for (var i = 0; i < mesh.GetSurfaceCount(); i++)
        {
            kept.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, mesh.SurfaceGetArrays(i));
            kept.SurfaceSetMaterial(i, new StandardMaterial3D { ResourceName = Slot(mesh, i) });
        }
        return kept;
    }

    internal static bool Collect { set => Collecting = value ? (new(StringComparer.Ordinal), new(StringComparer.Ordinal)) : null; }

    /// <summary>Writes what was collected.</summary>
    internal static Error WriteFitted(string path)
    {
        var file = new MeshLibrary(); var halves = new Godot.Collections.Dictionary<string, Vector2>(); var number = 0;
        foreach (var (key, half) in Collecting!.Value.Halves.OrderBy(entry => entry.Key, StringComparer.Ordinal)) halves[key] = half;
        foreach (var (key, mesh) in Collecting.Value.Meshes.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            file.CreateItem(number); file.SetItemName(number, key); file.SetItemMesh(number++, mesh);
        }
        file.SetMeta(HalvesName, halves);
        return ResourceSaver.Save(file, path, ResourceSaver.SaverFlags.Compress);
    }

    /// <summary>Half the size of the part of a model a slot covers, seen from above.</summary>
    private Vector2 HalfOf(string model, string slot)
    {
        ReadyMeshes(); var key = model + "/" + slot;
        if (_halves.TryGetValue(key, out var known)) { FoundReady++; return known; }
        _measured.Add(key);
        var half = _halves[key] = MeasuredHalf(Model(model), slot);
        if (Collecting is { } all) all.Halves[key] = half;
        return half;
    }

    private static Vector2 MeasuredHalf(Mesh mesh, string slot)
    {
        for (var i = 0; i < mesh.GetSurfaceCount(); i++)
        {
            if (Slot(mesh, i) != slot) continue;
            var half = Vector2.Zero;
            foreach (var point in mesh.SurfaceGetArrays(i)[(int)Mesh.ArrayType.Vertex].AsVector3Array())
                half = new Vector2(Math.Max(half.X, Mathf.Abs(point.X)), Math.Max(half.Y, Mathf.Abs(point.Z)));
            return half;
        }
        return Vector2.Zero;
    }

    /// <summary>
    /// A model grown by <paramref name="grow"/> on every side (x, z) without touching its corners: a point further out
    /// than <paramref name="half"/> less <paramref name="corner"/> moves as it is, the stretch between is spread.
    /// </summary>
    private Mesh Fitted(string name, Vector2 half, float corner, Vector2 grow)
    {
        grow = new Vector2(Mathf.Snapped(grow.X, .002f), Mathf.Snapped(grow.Y, .002f));
        if (grow.Abs() is { X: < .012f, Y: < .012f }) return Model(name);
        if (_fitted.TryGetValue((name, grow), out var known)) return known;
        var key = FormattableString.Invariant($"{name} {grow.X:0.000} {grow.Y:0.000}");
        if (ReadyMeshes().TryGetValue(key, out var ready)) { FoundReady++; return _fitted[(name, grow)] = ready; }
        _measured.Add(key);
        var source = Model(name);
        var made = Own(new ArrayMesh());
        var inner = new Vector2(Math.Max(.05f, half.X - corner), Math.Max(.05f, half.Y - corner));
        static float Move(float at, float inner, float grow) =>
            Mathf.Abs(at) >= inner ? at + Mathf.Sign(at) * grow : at * (inner + grow) / inner;
        for (var i = 0; i < source.GetSurfaceCount(); i++)
        {
            var arrays = source.SurfaceGetArrays(i);
            var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            for (var p = 0; p < points.Length; p++)
                points[p] = new Vector3(Move(points[p].X, inner.X, grow.X), points[p].Y, Move(points[p].Z, inner.Y, grow.Y));
            arrays[(int)Mesh.ArrayType.Vertex] = points;
            made.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            made.SurfaceSetMaterial(i, source.SurfaceGetMaterial(i));
        }
        if (Collecting is { } all) all.Meshes[key] = Kept(made); // a copy: this one goes with its stage
        return _fitted[(name, grow)] = made;
    }

    private void ForgetModels()
    {
        _models.Clear(); _fitted.Clear(); _halves.Clear(); _readyMeshes = null;
        _setMaterial = _topMaterial = _headMaterial = _wallMaterial = null;
    }
}
