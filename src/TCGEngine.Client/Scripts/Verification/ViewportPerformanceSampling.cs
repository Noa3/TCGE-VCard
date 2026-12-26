// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Verification;

/// <summary>Shared native counters for settled synthetic and actually played table samples.</summary>
internal static class ViewportPerformanceSampling
{
    public const string ProcessMonitorScope = "last-reported-one-second-maximum-not-per-frame";
    public static async Task<Dictionary<string, double[]>> CaptureAsync(Node owner, SubViewport arena, int samples,
        FrameTimingDiagnostics? diagnostics = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(samples);
        var names = new[] { "frameMs", "arenaCpuMs", "arenaGpuMs", "rootCpuMs", "rootGpuMs", "setupCpuMs",
            "processMs", "draws", "videoBytes", "textureBytes", "staticBytes" };
        var raw = names.ToDictionary(name => name, _ => new double[samples]);
        var arenaRid = arena.GetViewportRid();
        var rootRid = owner.GetViewport().GetViewportRid();
        await owner.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var previous = diagnostics?.ReadBoundary(0) ?? Time.GetTicksUsec();
        for (var i = 0; i < samples; i++)
        {
            await owner.ToSignal(owner.GetTree(), SceneTree.SignalName.ProcessFrame);
            diagnostics?.RecordProcess(i);
            await owner.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var now = diagnostics?.ReadBoundary(i + 1) ?? Time.GetTicksUsec();
            raw["frameMs"][i] = (now - previous) / 1000d;
            previous = now;
            raw["arenaCpuMs"][i] = RenderingServer.ViewportGetMeasuredRenderTimeCpu(arenaRid);
            raw["arenaGpuMs"][i] = RenderingServer.ViewportGetMeasuredRenderTimeGpu(arenaRid);
            raw["rootCpuMs"][i] = RenderingServer.ViewportGetMeasuredRenderTimeCpu(rootRid);
            raw["rootGpuMs"][i] = RenderingServer.ViewportGetMeasuredRenderTimeGpu(rootRid);
            raw["setupCpuMs"][i] = RenderingServer.GetFrameSetupTimeCpu();
            // Godot main.cpp publishes the previous interval maximum about once per second.
            // Keep its real values, but never interpret this held monitor as current-frame CPU.
            raw["processMs"][i] = Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000;
            raw["draws"][i] = Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
            raw["videoBytes"][i] = Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed);
            raw["textureBytes"][i] = Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed);
            raw["staticBytes"][i] = Performance.GetMonitor(Performance.Monitor.MemoryStatic);
        }
        return raw;
    }

    public static object Summarize(double[] values)
    {
        if (values.Length == 0 || values.Any(value => !double.IsFinite(value) || value < 0))
            throw new ArgumentException("Performance samples must be nonempty, finite and nonnegative.", nameof(values));
        var ordered = values.Order().ToArray();
        return new { mean = values.Average(), p50 = ordered[(int)Math.Ceiling(values.Length * .50) - 1],
            p95 = ordered[(int)Math.Ceiling(values.Length * .95) - 1],
            p99 = ordered[(int)Math.Ceiling(values.Length * .99) - 1], min = ordered[0], max = ordered[^1] };
    }
}
