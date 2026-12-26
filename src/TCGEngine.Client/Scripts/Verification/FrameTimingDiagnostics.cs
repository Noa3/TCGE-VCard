// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Verification;

/// <summary>Opt-in harness telemetry, not an uninstrumented performance benchmark.</summary>
internal sealed class FrameTimingDiagnostics
{
    private static long _nextTraceWindow;
    private readonly long _traceWindow = System.Threading.Interlocked.Increment(ref _nextTraceWindow);
    public readonly record struct Counters(int Gen0, int Gen1, int Gen2, long PauseTicks, int Thread);
    public readonly record struct Boundary(ulong BeforeUsec, Counters Before, ulong TickUsec,
        Counters After, ulong AfterUsec);
    public readonly record struct Frame(ulong ProcessUsec, ulong ControlStartUsec, ulong ControlEndUsec);

    public string Control { get; }
    public Boundary[] Boundaries { get; }
    public Frame[] Frames { get; }

    public FrameTimingDiagnostics(int samples, string control)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(samples);
        if (control is not ("observe" or "sleep-control" or "gc-control"))
            throw new ArgumentException("Unknown frame diagnostic control.", nameof(control));
        Control = control;
        Boundaries = new Boundary[samples + 1];
        Frames = new Frame[samples];
    }

    private static Counters ReadCounters() => new(GC.CollectionCount(0), GC.CollectionCount(1),
        GC.CollectionCount(2), GC.GetTotalPauseDuration().Ticks, System.Environment.CurrentManagedThreadId);

    public ulong ReadBoundary(int index)
    {
        // Bracket the exact wall boundary. GC counters are cumulative, not atomic
        // per-frame CPU time; neighbouring brackets deliberately overlap.
        var begin = Time.GetTicksUsec();
        var before = ReadCounters();
        var tick = Time.GetTicksUsec();
        var after = ReadCounters();
        var end = Time.GetTicksUsec();
        Boundaries[index] = new Boundary(begin, before, tick, after, end);
        FrameTraceEvents.Log.Boundary(_traceWindow, index, (long)tick);
        return tick;
    }

    public void RecordProcess(int index)
    {
        var process = Time.GetTicksUsec();
        ulong begin = 0, end = 0;
        if (index == 60 && Control != "observe")
        {
            begin = Time.GetTicksUsec();
            if (Control == "sleep-control") System.Threading.Thread.Sleep(40);
            else GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
            end = Time.GetTicksUsec();
        }
        Frames[index] = new Frame(process, begin, end);
    }
}
