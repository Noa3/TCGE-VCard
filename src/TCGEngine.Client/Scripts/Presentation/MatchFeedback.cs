// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>Bounded, presentation-only feedback. Call only after an authorized state change.</summary>
public partial class MatchFeedback : Control
{
    private sealed record Pulse(Vector2 Origin, string Text, Color Color, bool Still)
    {
        public float Age { get; set; }
    }
    private readonly List<Pulse> _pulses = new();
    public int ActiveCount => _pulses.Count;
    public void Emit(Vector2 origin, string text, Color color, bool reducedMotion)
    {
        if (_pulses.Count == 24) _pulses.RemoveAt(0);
        _pulses.Add(new Pulse(origin, text, color, reducedMotion));
        SetProcess(true);
    }
    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; SetProcess(false); }
    public override void _Process(double delta)
    {
        foreach (var pulse in _pulses) pulse.Age += (float)delta;
        _pulses.RemoveAll(p => p.Age >= 1.6f);
        QueueRedraw();
        if (_pulses.Count == 0) SetProcess(false);
    }
    public override void _Draw()
    {
        foreach (var pulse in _pulses)
        {
            var t = pulse.Age / 1.6f;
            var color = pulse.Color with { A = 1 - Mathf.SmoothStep(.55f, 1f, t) };
            var at = pulse.Origin - new Vector2(0, pulse.Still ? 0 : t * 32);
            if (pulse.Text.Length > 0)
            {
                DrawString(ThemeDB.FallbackFont, at + Vector2.One * 2, pulse.Text, fontSize: 26, modulate: new Color(0, 0, 0, color.A));
                DrawString(ThemeDB.FallbackFont, at, pulse.Text, fontSize: 26, modulate: color);
            }
            else if (!pulse.Still)
                DrawArc(at, 15 + t * 38, 0, Mathf.Tau, 48, color with { A = (1 - t) * .75f }, 2, true);
        }
    }
}
