// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Numerics;

namespace TCGEngine.Client.Presentation;

/// <summary>How far a wave on the VCard floor carries: a small card, a large one, the two of a combat, a point.</summary>
public enum StageWaveSize { Small, Large, Clash, Point }

/// <summary>One ring running outward over the floor. It is told once; the shader works out where it is now.</summary>
/// <param name="At">The middle in table units (x across, y towards the viewer).</param>
/// <param name="Start">The stage's clock when it starts, in seconds; may lie ahead.</param>
/// <param name="Speed">Table units a second.</param>
/// <param name="Reach">The radius at which it has faded away.</param>
/// <param name="Strength">Light at the start, 1 for a large card's first ring.</param>
/// <param name="Tone">Colour as a hex string.</param>
/// <param name="Echo">One of the weaker rings that follow a card's first one.</param>
public readonly record struct StageWave(Vector2 At, double Start, float Speed, float Reach, float Strength, string Tone, bool Echo = false)
{
    public double End => Start + Reach / Speed;
}

/// <summary>
/// The rings on the VCard stage's floor: at most <see cref="Limit"/> at a time.
/// </summary>
/// <remarks>
/// A card's first ring starts at once - an answer never waits for the music. When every place is in use it takes that of an
/// echo, and of the oldest first ring only when no echo is left. The two echoes start on the next beats, and only where a
/// place is free: a table full of new cards shows one ring for each of them rather than three for a few. How fast a ring
/// runs follows the tempo.
/// </remarks>
public sealed class StageWaves
{
    public const int Limit = 8;

    /// <summary>An echo this close to the first ring would only blur it; it takes the beat after.</summary>
    private const double ClosestEcho = .35;

    private readonly StageWave?[] _waves = new StageWave?[Limit];

    /// <summary>The rings by place; null where none has run yet. Finished ones stay until their place is needed.</summary>
    public IReadOnlyList<StageWave?> All => _waves;

    /// <summary>Rises with every change of the list, so a drawer uploads it only then.</summary>
    public int Version { get; private set; }

    /// <summary>When the last ring has faded.</summary>
    public double Until { get; private set; } = double.NegativeInfinity;

    /// <summary>A landed card: one ring now and, with <paramref name="echoes"/>, two weaker ones on the next two beats.</summary>
    public void Land(Vector2 at, StageWaveSize size, string tone, double now, double beatSeconds, double untilBeat, bool echoes)
    {
        var first = Ring(at, size, tone, now, beatSeconds, 1);
        Put(first, now, replace: true);
        if (!echoes) return;
        var next = untilBeat < ClosestEcho * beatSeconds ? untilBeat + beatSeconds : untilBeat;
        Put(Ring(at, size, tone, now + next, beatSeconds, .50f) with { Echo = true }, now, replace: false);
        Put(Ring(at, size, tone, now + next + beatSeconds, beatSeconds, .28f) with { Echo = true }, now, replace: false);
    }

    /// <summary>One ring by itself, now or at a moment ahead.</summary>
    public void Single(Vector2 at, StageWaveSize size, string tone, double now, double beatSeconds, double delay = 0, float strength = 1) =>
        Put(Ring(at, size, tone, now + delay, beatSeconds, strength), now, replace: true);

    /// <summary>The rings two live stages send at each other; they meet at the middle line after this many seconds.</summary>
    public static double MeetsAfter(float distance, double beatSeconds) => distance / SpeedOf(StageWaveSize.Clash, beatSeconds);

    public void Clear()
    {
        Array.Clear(_waves); Until = double.NegativeInfinity; Version++;
    }

    private static StageWave Ring(Vector2 at, StageWaveSize size, string tone, double start, double beatSeconds, float strength)
    {
        var (reach, light) = size switch
        {
            StageWaveSize.Large => (7.2f, 1f),
            StageWaveSize.Clash => (4.2f, 1f),
            StageWaveSize.Point => (19f, .68f),
            _ => (3.4f, .72f),
        };
        return new(at, start, SpeedOf(size, beatSeconds), reach, strength * light, tone);
    }

    private static float SpeedOf(StageWaveSize size, double beatSeconds) => (float)(size switch
    {
        StageWaveSize.Large => 3.4, StageWaveSize.Clash => 3.0, StageWaveSize.Point => 5.2, _ => 2.6,
    } / Math.Clamp(beatSeconds, .3, 1));

    private void Put(StageWave wave, double now, bool replace)
    {
        var place = -1; var given = (Echo: false, Start: double.PositiveInfinity);
        for (var i = 0; i < Limit; i++)
        {
            if (_waves[i] is not { } other || other.End <= now) { place = i; break; }
            if (replace && (other.Echo && !given.Echo || other.Echo == given.Echo && other.Start < given.Start)) { given = (other.Echo, other.Start); place = i; }
        }
        if (place < 0) return;
        _waves[place] = wave; Version++;
        Until = Math.Max(Until, wave.End);
    }
}

/// <summary>The way the pointer took over the VCard floor during the last half second, newest first.</summary>
/// <remarks>
/// A fixed row of points with the time each was passed; the shader draws the stretch between two of them and lets it fade.
/// A point with strength 0 ends a stretch: the pointer left the table there.
/// </remarks>
public sealed class StageTrail
{
    public const int Length = 8;

    /// <summary>Seconds the light stays behind the pointer.</summary>
    public const double Fade = .5;

    private const double Every = Fade / (Length - 1.5);
    private const float Closest = .12f;
    private readonly Vector4[] _points = new Vector4[Length];
    private Vector2 _last;

    /// <summary>x and y on the floor, z the stage's clock when the pointer passed, w 1 or 0 for a gap.</summary>
    public ReadOnlySpan<Vector4> Points => _points;

    public double Until { get; private set; } = double.NegativeInfinity;

    /// <summary>Notes where the pointer is, or null when it is not on the table. True when the row changed.</summary>
    public bool Move(Vector2? at, double now)
    {
        var newest = _points[0];
        if (at is not { } point)
        {
            if (newest.W == 0) return false;
            Push(new Vector4(_last, (float)now, 0));
            return true;
        }
        _last = point;
        if (newest.W != 0 && (now - newest.Z < Every || Vector2.Distance(point, new Vector2(newest.X, newest.Y)) < Closest)) return false;
        Push(new Vector4(point, (float)now, 1));
        Until = now + Fade;
        return true;
    }

    public void Clear() { Array.Clear(_points); Until = double.NegativeInfinity; }

    private void Push(Vector4 point)
    {
        for (var i = Length - 1; i > 0; i--) _points[i] = _points[i - 1];
        _points[0] = point;
    }
}
