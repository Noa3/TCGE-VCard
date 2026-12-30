// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client;

/// <summary>
/// <c>-- --pipeline-log</c>: prints every frame that made the graphics driver build pipelines or took longer than a tenth of a second,
/// with the nodes that joined the tree just before it. Tells which effect stops the picture the first time it is shown.
/// </summary>
public partial class PipelineLog : Node
{
    private static readonly RenderingServer.RenderingInfo[] Sources =
    [
        RenderingServer.RenderingInfo.PipelineCompilationsCanvas, RenderingServer.RenderingInfo.PipelineCompilationsMesh,
        RenderingServer.RenderingInfo.PipelineCompilationsSurface, RenderingServer.RenderingInfo.PipelineCompilationsDraw,
        RenderingServer.RenderingInfo.PipelineCompilationsSpecialization,
    ];

    private readonly ulong[] _seen = new ulong[5];
    private readonly Queue<(ulong At, string Name)> _joined = new();
    private ulong _last;

    internal static bool Wanted => OS.GetCmdlineUserArgs().Contains("--pipeline-log");

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always; _last = Time.GetTicksMsec();
        GetTree().NodeAdded += node =>
        {
            if (node is not (GeometryInstance3D or Light3D or CanvasItem { Material: not null })) return;
            _joined.Enqueue((Time.GetTicksMsec(), node.GetClass() + ":" + (node.GetParent()?.Name ?? "") + "/" + node.Name));
        };
    }

    public override void _Process(double delta)
    {
        var now = Time.GetTicksMsec(); var took = now - _last; _last = now;
        var fresh = new ulong[5]; ulong all = 0;
        for (var i = 0; i < 5; i++) { var count = RenderingServer.GetRenderingInfo(Sources[i]); fresh[i] = count - _seen[i]; _seen[i] = count; all += fresh[i]; }
        while (_joined.TryPeek(out var old) && now - old.At > took + 300) _joined.Dequeue();
        if (all == 0 && took < 100) return;
        GD.Print($"PIPES {now} ms frame {took} canvas {fresh[0]} mesh {fresh[1]} surface {fresh[2]} draw {fresh[3]} special {fresh[4]} after: "
            + string.Join(", ", _joined.Select(node => node.Name).Distinct().Take(14)));
    }
}
