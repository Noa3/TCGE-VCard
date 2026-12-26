// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Verification;

/// <summary>One owned capture write, with explicit owner-thread completion and no dropped work.</summary>
internal sealed class SinglePendingCaptureWriter
{
    private Task? _pending;
    private string? _name;
    private bool _draining;

    public int Queued { get; private set; }
    public int Completed { get; private set; }
    public int Failed { get; private set; }
    public bool HasPendingWrite => _pending is not null;

    // Queue/Drain are serialized by the fixture owner. Only the supplied write
    // runs on the worker; it must own its detached image and touch no scene/GPU state.
    public void Queue(string name, Action write)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(write);
        if (_pending is not null) throw new InvalidOperationException("Drain the previous capture before taking another snapshot.");
        _name = name;
        _pending = Task.Run(write);
        Queued++;
    }

    public async Task<string?> DrainAsync()
    {
        if (_draining) throw new InvalidOperationException("Capture completion already has an owner.");
        if (_pending is null) return null;
        var pending = _pending;
        var name = _name;
        _draining = true;
        try
        {
            await pending;
            Completed++;
            return name;
        }
        catch
        {
            Failed++;
            throw;
        }
        finally
        {
            _pending = null;
            _name = null;
            _draining = false;
        }
    }
}
