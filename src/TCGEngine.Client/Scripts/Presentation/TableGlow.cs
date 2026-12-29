// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>What a lit card is telling the player. Derived from the same flags the card face draws.</summary>
public enum GlowState { None, Actionable, Selected, Target, Hover }

/// <summary>
/// Light around table cards that can be clicked. Draws only; it never receives input or decides anything.
/// </summary>
/// <remarks>
/// The outline lives in screen space on purpose: a card's own canvas is clipped at its edge, so a halo
/// drawn there could never leave the card, and a second 3D light per permanent would cost a pass each.
/// </remarks>
public partial class TableGlow : Control
{
    public static readonly Color ActionColor = new("6ff0d2");
    public static readonly Color SelectedColor = new("ffd77a");
    public static readonly Color TargetColor = new("ff9d5c");

    // Reused from frame to frame: the light follows moving cards, so it is rebuilt on every one of them.
    private readonly List<Vector2[]> _loops = new();
    private readonly List<GlowState> _states = new();
    private int _count;
    private double _time;

    public bool ReducedMotion { get; set; }

    /// <summary>How strong the light around a card that can act is; 1 is the thin line.</summary>
    public float Weight { get; set; } = 1;
    public int Count => _count;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetProcess(false);
    }

    public void Begin() => _count = 0;

    /// <param name="corners">Four screen corners in drawing order.</param>
    public void Add(ReadOnlySpan<Vector2> corners, GlowState state)
    {
        if (state == GlowState.None || corners.Length != 4) return;
        if (_count == _loops.Count) { _loops.Add(new Vector2[6]); _states.Add(state); }
        CloseLoop(corners, _loops[_count]); _states[_count] = state;
        _count++;
    }

    public void Commit()
    {
        SetProcess(_count > 0 && !ReducedMotion);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        _time += delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var pulse = Pulse(_time, ReducedMotion);
        for (var index = 0; index < _count; index++) DrawLoop(this, _loops[index], _states[index], pulse, Weight);
    }

    /// <summary>A slow breath between dim and full; constant when motion is reduced.</summary>
    public static float Pulse(double time, bool reduced) =>
        reduced ? 1f : .62f + .38f * (.5f + .5f * Mathf.Sin((float)time * 3.4f));

    /// <summary>Repeats the first two corners so the last joint is drawn like the others.</summary>
    /// <param name="loop">Six points, owned and reused by the caller.</param>
    public static void CloseLoop(ReadOnlySpan<Vector2> corners, Vector2[] loop)
    {
        loop[0] = corners[0]; loop[1] = corners[1]; loop[2] = corners[2]; loop[3] = corners[3];
        loop[4] = corners[0]; loop[5] = corners[1];
    }

    public static Color ColorOf(GlowState state) => state switch
    {
        GlowState.Selected => SelectedColor,
        GlowState.Target => TargetColor,
        GlowState.Hover => new Color("d5ecff"),
        _ => ActionColor,
    };

    /// <summary>Layered outline: three soft passes and one crisp edge, shared by the hand and the board.</summary>
    /// <param name="weight">Widens the light of a playable card; the other states keep their width.</param>
    public static void DrawLoop(CanvasItem canvas, Vector2[] loop, GlowState state, float pulse, float weight = 1)
    {
        if (state == GlowState.None) return;
        // A target is an answer to an open question: it glows as strongly as a lit zone.
        if (state == GlowState.Target) weight = Math.Max(weight, 1.7f);
        else if (state != GlowState.Actionable) weight = 1;
        var color = ColorOf(state);
        // Hover brackets are deliberately distinct from actionability. A target gets the
        // same shape plus its warm halo, so it is identifiable without colour alone.
        if (state is GlowState.Hover or GlowState.Target)
        {
            for (var i = 0; i < 4; i++)
            {
                var corner = loop[i];
                var width = state == GlowState.Target ? 3f : 1.65f;
                canvas.DrawLine(corner, corner.Lerp(loop[(i + 3) % 4], .18f), color, width, true);
                canvas.DrawLine(corner, corner.Lerp(loop[i + 1], .18f), color, width, true);
            }
            if (state == GlowState.Hover) return;
        }
        // A chosen card holds a steady light; only an invitation breathes.
        var strength = state == GlowState.Selected ? 1f : pulse;
        canvas.DrawPolyline(loop, color with { A = .09f * strength }, 20 * Mathf.Sqrt(weight), true);
        canvas.DrawPolyline(loop, color with { A = .17f * strength }, 12 * Mathf.Sqrt(weight), true);
        canvas.DrawPolyline(loop, color with { A = .34f * strength }, 6 * weight, true);
        canvas.DrawPolyline(loop, color with { A = .55f + .45f * strength }, state == GlowState.Selected ? 3.2f : 2.4f * weight, true);
    }
}
