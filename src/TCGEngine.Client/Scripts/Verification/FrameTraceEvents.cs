// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Diagnostics.Tracing;

namespace TCGEngine.Client.Verification;

/// <summary>Numeric-only alignment markers for an explicitly attached diagnostic trace.</summary>
[EventSource(Name = "TCGEngine-FrameDiagnostics")]
internal sealed class FrameTraceEvents : EventSource
{
    public static readonly FrameTraceEvents Log = new();
    private FrameTraceEvents() { }

    [Event(1, Level = EventLevel.Informational)]
    public void Boundary(long window, long index, long tick)
    {
        // The typed overload avoids allocating an object array for each marker.
        if (IsEnabled()) WriteEvent(1, window, index, tick);
    }
}
