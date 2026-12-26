// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Brief open HUD rims: no card coverage, text fill, input capture or unconfirmed damage.</summary>
public partial class PlayerDamageVfx : Control
{
    private sealed class Pulse(long amount) { public readonly long Amount = amount; public double Age; }
    private readonly Dictionary<PlayerId, Pulse> _active = new();
    private readonly Dictionary<PlayerId, Rect2> _drawn = new();
    private readonly List<PlayerId> _retired = new(6);
    private readonly PlayerDamageTracker _tracker = new();
    private Func<PlayerId, Rect2?>? _anchor;
    private int _budget = 6;
    private Color _accent;
    private const double Duration = .7;
    public IReadOnlyList<PlayerDamagePulse> ActiveDamage => _active.Select(pair => new PlayerDamagePulse(pair.Key, pair.Value.Amount)).ToArray();
    public IReadOnlyDictionary<PlayerId, Rect2> DrawnBounds => _drawn;
    public int TotalStarted { get; private set; }
    public override void _Ready() => SetProcess(false);
    public override void _Notification(int what)
    {
        // Visibility changes must retire cues even while an ancestor suspends frame processing.
        if (what == NotificationVisibilityChanged && IsInsideTree() && !IsVisibleInTree()) Clear();
    }
    public void Configure(Func<PlayerId, Rect2?> anchor) => _anchor = anchor;

    public void Apply(PlayerView view, bool baseline, MatchPresentationProfile profile)
    {
        var damage = _tracker.Observe(view, baseline);
        if (_tracker.ResetPresentation) Clear();
        _accent = new Color(profile.Accent).Lerp(new Color(1, .18f, .12f), .65f);
        if (_budget == 0 || !IsVisibleInTree()) { Clear(); return; }
        RetireInvalid(0);
        foreach (var hit in damage)
            if (_anchor?.Invoke(hit.Player) is { Size.X: > 8, Size.Y: > 8 }
                && (_active.ContainsKey(hit.Player) || _active.Count < _budget))
            { _active[hit.Player] = new(hit.Amount); TotalStarted++; }
        SetProcess(_active.Count > 0); QueueRedraw();
    }

    public void SetPreferences(int quality, bool reduced)
    {
        var budget = reduced || quality <= 0 ? 0 : quality == 1 ? 4 : 6;
        if (_budget != budget) Clear();
        _budget = budget;
    }

    /// <summary>Retain the watermark so re-enabling graphics never replays suppressed hits.</summary>
    public void Clear() { _active.Clear(); _drawn.Clear(); SetProcess(false); QueueRedraw(); }
    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || _budget == 0) { Clear(); return; }
        RetireInvalid(Math.Max(0, delta)); SetProcess(_active.Count > 0); QueueRedraw();
    }

    private void RetireInvalid(double delta)
    {
        _retired.Clear();
        foreach (var pair in _active)
        {
            pair.Value.Age += delta;
            if (pair.Value.Age >= Duration || _anchor?.Invoke(pair.Key) is not { Size.X: > 8, Size.Y: > 8 }) _retired.Add(pair.Key);
        }
        foreach (var player in _retired) { _active.Remove(player); _drawn.Remove(player); }
    }

    public override void _Draw()
    {
        _drawn.Clear();
        foreach (var pair in _active)
        {
            if (_anchor?.Invoke(pair.Key) is not { Size.X: > 8, Size.Y: > 8 } rect) continue;
            var color = _accent; color.A = .95f * MathF.Sin(MathF.PI * (float)(pair.Value.Age / Duration));
            var rim = rect.Grow(-2); var length = MathF.Min(16, MathF.Min(rim.Size.X, rim.Size.Y) * .25f);
            Corner(rim.Position, 1, 1); Corner(new(rim.End.X, rim.Position.Y), -1, 1);
            Corner(rim.End, -1, -1); Corner(new(rim.Position.X, rim.End.Y), 1, -1);
            _drawn[pair.Key] = rect;
            void Corner(Vector2 point, int x, int y)
            {
                DrawLine(point, point + new Vector2(x * length, 0), color, 3, true);
                DrawLine(point, point + new Vector2(0, y * length), color, 3, true);
            }
        }
    }

    public override void _ExitTree() { _active.Clear(); _drawn.Clear(); _tracker.Reset(); _anchor = null; }
}
