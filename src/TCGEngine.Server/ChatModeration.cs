// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Server;

/// <summary>Communication-only state; never consulted by game-action authorization.</summary>
public sealed class ChatModeration
{
    private readonly object _gate = new();
    private readonly TimeProvider _clock;
    private int _strikes;
    private DateTimeOffset? _until;
    public ChatModeration(TimeProvider? clock = null) => _clock = clock ?? TimeProvider.System;

    public bool TrySend(bool severe, out string? notice)
    {
        lock (_gate)
        {
            var now = _clock.GetUtcNow();
            if (_until is { } end)
            {
                if (now < end)
                {
                    notice = $"Communication suspended: {Math.Ceiling((end - now).TotalMinutes)} minutes remaining (60-minute suspension).";
                    return false;
                }
                _until = null; _strikes = 0;
            }
            notice = null;
            if (!severe) return true;
            if (++_strikes == 2)
                notice = "Warning: another severe violation causes a 60-minute communication suspension.";
            if (_strikes < 3) return true;
            _until = now.AddMinutes(60);
            notice = "Communication suspended for 60 minutes. Playing and reading remain available.";
            return false;
        }
    }
}
