// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Verification;

/// <summary>Opt-in passive phase observer. Never accepts input or records its text/payload.</summary>
public partial class EscapeInputProbe : Node
{
    private readonly List<string> _phases = new();
    public IReadOnlyList<string> Phases => _phases;

    public void Observe(string phase, InputEvent input)
    {
        if (input is InputEventKey { Keycode: Key.Escape, Pressed: true, Echo: false } && _phases.Count < 16)
            _phases.Add(phase);
    }

    public override void _Input(InputEvent input) => Observe("input", input);
    public override void _UnhandledKeyInput(InputEvent input) => Observe("unhandled-key", input);
    public override void _UnhandledInput(InputEvent input) => Observe("unhandled", input);
}
