// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Shows a freshly built table to the graphics driver piece by piece, behind the loading screen.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why.</b> A driver builds a pipeline for every kind of surface when it is drawn for the first time, and the engine waits for it.
/// Drawn all at once, the stage stops the picture for as long as all of them take together: seconds on a PC, minutes on a phone,
/// and a picture that stands still for a minute looks like a crash. On phones whose driver cannot take the engine's prepared
/// pipelines (Adreno 6xx with the compiler EV031.32.02, for example the Galaxy A52 5G) nothing is built ahead in the background either.
/// </para>
/// <para>
/// <b>How.</b> Everything the table shows is taken out of the camera's sight before its first frame and given back kind by kind, as
/// many at once as the device manages in a moment. The loading screen moves in between and says how far it is. Meanwhile the table
/// is drawn small: a pipeline does not depend on the size of the picture.
/// </para>
/// </remarks>
internal static class TableReveal
{
    private static ArenaTable? _fresh;

    /// <summary>Steps and milliseconds of the last table, for measurements.</summary>
    internal static (int Kinds, int Steps, double Longest, double Whole) Last { get; private set; }

    internal static void Built(ArenaTable table) => _fresh = table;

    /// <summary>Shows the table that was built since the last call; returns at once when there is none.</summary>
    internal static async Task Play(LoadingCurtain curtain)
    {
        var table = _fresh; _fresh = null;
        if (table is null || !GodotObject.IsInstanceValid(table) || !table.IsInsideTree() || DisplayServer.GetName() == "headless") return;
        // For a comparison of the two ways on one build.
        if (OS.GetCmdlineUserArgs().Contains("--table-at-once")) return;
        var hidden = new List<(GeometryInstance3D Part, uint Layers)>();
        var kinds = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        foreach (var node in table.FindChildren("*", nameof(GeometryInstance3D), true, false))
        {
            if (node is not GeometryInstance3D part || part.Layers == 0 || !part.IsVisibleInTree()) continue;
            var kind = Kind(part);
            if (!kinds.TryGetValue(kind, out var parts)) kinds.Add(kind, parts = []);
            parts.Add(hidden.Count); hidden.Add((part, part.Layers)); part.Layers = 0;
        }
        var whole = Time.GetTicksUsec(); var steps = 0; double longest = 0;
        try
        {
            table.DrawnSmall = true;
            var order = kinds.Values.ToArray(); var batch = GraphicsTier.LeastStep(order.Length);
            for (var shown = 0; shown < order.Length;)
            {
                if (!GodotObject.IsInstanceValid(table) || !table.IsInsideTree() || !curtain.IsInsideTree()) return;
                var until = Math.Min(order.Length, shown + batch); var drawn = until - shown;
                for (; shown < until; shown++) foreach (var index in order[shown]) Back(hidden[index]);
                curtain.SetProgress((float)shown / order.Length, true);
                var from = Time.GetTicksUsec();
                await curtain.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                var took = (Time.GetTicksUsec() - from) / 1000.0; longest = Math.Max(longest, took); steps++;
                if (PipelineLog.Wanted) GD.Print(FormattableString.Invariant($"[Table] step {steps}: {took:0} ms, ")
                    + string.Join(", ", order[(shown - drawn)..shown].Select(kind => hidden[kind[0]].Part is { } part && GodotObject.IsInstanceValid(part) ? $"{part.GetParent()?.Name}/{part.Name} x{kind.Count}" : "gone")));
                batch = GraphicsTier.NextStep(batch, took, order.Length);
                // The loading screen is drawn with the next frame: one turn of the loop between two steps keeps it alive.
                await curtain.ToSignal(curtain.GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
        finally
        {
            foreach (var part in hidden) Back(part);
            if (GodotObject.IsInstanceValid(table)) table.DrawnSmall = false;
            Last = (kinds.Count, steps, longest, (Time.GetTicksUsec() - whole) / 1000.0);
            GD.Print(FormattableString.Invariant($"[Table] {Last.Kinds} kinds of surface shown in {Last.Steps} steps, {Last.Whole:0} ms, longest {Last.Longest:0} ms"));
        }

        static void Back((GeometryInstance3D Part, uint Layers) part)
        {
            // Whatever set the layers meanwhile knows better.
            if (GodotObject.IsInstanceValid(part.Part) && part.Part.Layers == 0) part.Part.Layers = part.Layers;
        }
    }

    /// <summary>Parts of the same kind need the same pipelines: the shader, the vertices' layout and whether a shadow is cast.</summary>
    private static string Kind(GeometryInstance3D part)
    {
        var mesh = part switch
        {
            MeshInstance3D { Mesh: { } own } => own,
            MultiMeshInstance3D { Multimesh.Mesh: { } many } => many,
            GpuParticles3D { DrawPass1: { } particle } => particle,
            _ => null,
        };
        var words = new System.Text.StringBuilder(part.GetClass()).Append(part.CastShadow == GeometryInstance3D.ShadowCastingSetting.Off ? '-' : '+');
        if (mesh is null) return words.Append(part.MaterialOverride?.GetRid().Id ?? 0).ToString();
        for (var surface = 0; surface < mesh.GetSurfaceCount(); surface++)
        {
            var material = part.MaterialOverride ?? (part as MeshInstance3D)?.GetActiveMaterial(surface) ?? mesh.SurfaceGetMaterial(surface);
            words.Append('|').Append(material is ShaderMaterial { Shader: { } shader } ? shader.GetRid().Id : material?.GetRid().Id ?? 0)
                .Append(':').Append(mesh is ArrayMesh array ? (long)array.SurfaceGetFormat(surface) : -1);
        }
        return words.Append(part.MaterialOverlay is { } overlay ? "/" + overlay.GetRid().Id : "").ToString();
    }
}
