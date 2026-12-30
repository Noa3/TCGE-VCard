// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Numerics;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// A sheet of water over the VCard deck: a height field that obeys the damped wave equation, stirred by the pointer and
/// pushed by what happens on the table. The floor's hexagons read its height and slope (<c>vcard-answers.gdshaderinc</c>).
/// </summary>
/// <remarks>
/// <para>
/// <b>Time.</b> The field runs in fixed steps of <see cref="Step"/> seconds, whatever the frame rate; the pointer's way
/// between two frames is followed step by step, so a stroke stirs the same water at 30 and at 144 frames a second. A long
/// frame is not caught up: at most <see cref="MostStepsAFrame"/> steps run, the rest of the time is dropped.
/// </para>
/// <para>
/// <b>Stirring.</b> A moving pointer pushes the water down along its way in proportion to its speed, which leaves a wake
/// behind a fast stroke; a pointer at rest rings a few small ripples that die down after some seconds. A finger that
/// touches the table lets a drop fall. A card that lands and a combat push the water by themselves.
/// </para>
/// <para>
/// <b>Edge and sleep.</b> The edge reflects, and a damped band before it makes the reflection soft. When nothing moves any
/// more the field is set to rest and sleeps: no step runs and no picture changes until it is stirred again.
/// </para>
/// <para>Pure: no Godot types. Nothing here allocates after construction.</para>
/// </remarks>
public sealed class StageWater
{
    /// <summary>Seconds of one step.</summary>
    public const double Step = 1 / 60d;

    /// <summary>The most steps one frame runs; a longer frame drops the rest of its time.</summary>
    public const int MostStepsAFrame = 6;

    /// <summary>No height or speed of the water goes past this.</summary>
    public const float Limit = 4;

    /// <summary>Table units a second a wave runs.</summary>
    public const float Speed = 3.2f;

    // A weak pull back to the level: without it water the pointer pushed down would stay down for good, since the edge keeps it in.
    private const float Level = 4f;
    private const float Damping = 1.5f, EdgeDamping = 9f, EdgeCells = 5;
    private const float Stir = 11f, StirRadius = .32f, FastestPointer = 30f;
    private const float RestRipple = 2.4f, RestRadius = .22f, RestHertz = 1.7f, RestFade = 1.6f, Drop = .35f;
    // Below half a step of the picture nothing shows; the speed then lifts no lamp within a step either.
    private const float PointerSpeedCap = 1.1f;
    private const float StillHeight = 4e-4f, StillSpeed = .03f;

    private readonly float[] _height, _speed, _damping;
    private readonly byte[] _texels;
    private double _time, _owed;
    private Vector2? _pointer, _stepPointer;
    private double _pointerSince, _restingSince;
    private Vector2 _frameFrom; private double _frameFromAt;
    private bool _pointerKnown;

    /// <param name="width">Cells across; the depth follows from <paramref name="half"/> with square cells.</param>
    /// <param name="half">Half the size of the covered part of the table, in table units (x across, y towards the viewer).</param>
    public StageWater(int width, Vector2 half)
    {
        Width = Math.Max(8, width); Half = half;
        Cell = 2 * half.X / Width;
        Height = Math.Max(8, (int)MathF.Round(2 * half.Y / Cell));
        var count = Width * Height;
        _height = new float[count]; _speed = new float[count]; _damping = new float[count];
        _texels = new byte[count * 4];
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                var edge = Math.Min(Math.Min(x, Width - 1 - x), Math.Min(y, Height - 1 - y));
                var band = Math.Clamp(1 - edge / EdgeCells, 0, 1);
                _damping[y * Width + x] = MathF.Exp(-(float)Step * (Damping + EdgeDamping * band * band));
            }
        FillTexels();
        Asleep = true;
    }

    public int Width { get; }
    public int Height { get; }
    public Vector2 Half { get; }

    /// <summary>The size of a cell in table units.</summary>
    public float Cell { get; }

    /// <summary>The picture for the floor: per cell height, slope across and slope towards the viewer, 128 meaning 0; and 255.</summary>
    public byte[] Texels => _texels;

    /// <summary>True when <see cref="Texels"/> changed since the last call that cleared it (<see cref="Taken"/>).</summary>
    public bool Changed { get; private set; }

    /// <summary>Nothing moves: no step runs until the water is stirred.</summary>
    public bool Asleep { get; private set; }

    /// <summary>Steps run since the start, for checks and measurements.</summary>
    public long Steps { get; private set; }

    /// <summary>The highest height or depth on the field now.</summary>
    public float MaxHeight { get; private set; }

    /// <summary>Everything to rest at once (motion switched off).</summary>
    public void Clear()
    {
        Array.Clear(_height); Array.Clear(_speed); _pointer = _stepPointer = null; _pointerKnown = false;
        MaxHeight = 0; _owed = 0; Asleep = true; FillTexels(); Changed = true;
    }

    /// <summary>The drawer took the picture.</summary>
    public void Taken() => Changed = false;

    public float HeightOf(int x, int y) => _height[Math.Clamp(y, 0, Height - 1) * Width + Math.Clamp(x, 0, Width - 1)];

    /// <summary>The height at a point of the table, from the nearest cell.</summary>
    public float HeightAt(Vector2 at)
    {
        var (x, y) = CellOf(at);
        return HeightOf((int)MathF.Round(x), (int)MathF.Round(y));
    }

    /// <summary>The energy in the field: motion plus stretch. Falls while nobody stirs.</summary>
    public double Energy
    {
        get
        {
            double motion = 0, stretch = 0;
            for (var y = 0; y < Height; y++)
                for (var x = 0; x < Width; x++)
                {
                    var i = y * Width + x; var h = _height[i];
                    motion += _speed[i] * _speed[i];
                    if (x + 1 < Width) stretch += Square(_height[i + 1] - h);
                    if (y + 1 < Height) stretch += Square(_height[i + Width] - h);
                }
            double rise = 0;
            foreach (var h in _height) rise += h * (double)h;
            return .5 * motion + .5 * Speed * Speed * stretch / (Cell * Cell) + .5 * Level * rise;
        }
    }

    /// <summary>Lets the time of a frame pass. <paramref name="pointer"/> is where it is on the table now, or null.</summary>
    /// <returns>True when the field moved.</returns>
    public bool Advance(double seconds, Vector2? pointer, bool finger = false)
    {
        if (!double.IsFinite(seconds) || seconds < 0) seconds = 0;
        if (pointer is { } p && (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || MathF.Abs(p.X) > 1e4f || MathF.Abs(p.Y) > 1e4f)) pointer = null;
        var now = _time + _owed + seconds;
        // Where the pointer was at the last frame: each step finds it on the straight way from there to here.
        if (pointer is { } came && !_pointerKnown)
        {
            _pointerKnown = true; _frameFrom = came; _frameFromAt = _time + _owed; _stepPointer = null;
            _pointerSince = _restingSince = now;
            if (finger) Push(came, Drop, .3f);
        }
        if (pointer is null) _pointerKnown = false;
        var moved = pointer is { } here && _pointer is { } there && Vector2.DistanceSquared(here, there) > 1e-8f;
        if (moved) _restingSince = now;
        _pointer = pointer;

        var resting = pointer is not null && now - _restingSince < RestFade * 3;
        if (Asleep && !moved && !resting) { _owed = 0; _time = now; KeepPointer(pointer, now); return false; }
        Asleep = false;

        _owed += seconds;
        var steps = 0;
        while (_owed >= Step - 1e-9 && steps < MostStepsAFrame)
        {
            _owed -= Step; _time += Step; steps++;
            Stirred(pointer, now);
            Run();
            if (Asleep) break;
        }
        if (_owed >= Step) _owed = 0;
        KeepPointer(pointer, now);
        if (steps > 0) { FillTexels(); Changed = true; }
        return steps > 0;
    }

    private void KeepPointer(Vector2? pointer, double now)
    {
        if (pointer is { } p) { _frameFrom = p; _frameFromAt = now; }
    }

    /// <summary>The pointer's push in the step that ends at the field's clock.</summary>
    private void Stirred(Vector2? pointer, double frameAt)
    {
        if (pointer is not { } to) { _stepPointer = null; return; }
        var span = frameAt - _frameFromAt;
        var part = span <= 1e-9 ? 1 : Math.Clamp((_time - _frameFromAt) / span, 0, 1);
        var at = Vector2.Lerp(_frameFrom, to, (float)part);
        if (_stepPointer is { } from)
        {
            var way = at - from; var length = way.Length();
            var speed = MathF.Min(length / (float)Step, FastestPointer);
            if (speed > .05f)
            {
                // Spread along the way, a sample every half radius: the push is the same however the frames cut it.
                var samples = Math.Max(1, (int)MathF.Ceiling(length / (StirRadius * .5f)));
                var each = Stir * speed * (float)Step / samples;
                for (var s = 1; s <= samples; s++) Kick(from + way * (s / (float)samples), -each, StirRadius, speed: true);
            }
        }
        // At rest a few small ripples; they die down, and then the field may sleep under the pointer.
        var rest = (float)(_time - _restingSince);
        // Only once it has stopped: a pointer that moved in this frame is not resting at the frame's last step either.
        if (rest > 1e-6 && rest < RestFade * 3)
        {
            var ring = RestRipple * MathF.Exp(-rest / RestFade) * MathF.Sin(MathF.Tau * RestHertz * (float)(_time - _pointerSince)) * (float)Step;
            if (MathF.Abs(ring) > 1e-6f) Kick(at, ring, RestRadius, speed: true);
        }
        _stepPointer = at;
    }

    /// <summary>A card came down at a point: the water there is pushed up and runs outward.</summary>
    public void Push(Vector2 at, float strength, float radius)
    {
        if (!float.IsFinite(at.X) || !float.IsFinite(at.Y) || !float.IsFinite(strength) || !float.IsFinite(radius)) return;
        Kick(at, Math.Clamp(strength, -Limit, Limit), Math.Clamp(radius, Cell, 3), speed: false);
        Asleep = false;
    }

    /// <summary>A combat's blow: a hard push at a live stage that runs over the whole floor.</summary>
    public void Shock(Vector2 at, float strength) => Push(at, (float.IsFinite(strength) ? strength : 0) * 1.6f, .9f);

    private void Kick(Vector2 at, float amount, float radius, bool speed)
    {
        var (cx, cy) = CellOf(at);
        var reach = radius * 3f / Cell;
        int x0 = Math.Max(0, (int)MathF.Floor(cx - reach)), x1 = Math.Min(Width - 1, (int)MathF.Ceiling(cx + reach));
        int y0 = Math.Max(0, (int)MathF.Floor(cy - reach)), y1 = Math.Min(Height - 1, (int)MathF.Ceiling(cy + reach));
        if (x0 > x1 || y0 > y1) return;
        var spread = 1 / (radius * radius / (Cell * Cell));
        var target = speed ? _speed : _height;
        for (var y = y0; y <= y1; y++)
            for (var x = x0; x <= x1; x++)
            {
                float dx = x - cx, dy = y - cy;
                var i = y * Width + x;
                var q = (dx * dx + dy * dy) * spread;
                // The pointer moves water aside rather than away: down under it, up round it (no water is made or lost),
                // so every stroke lifts crests that run off as rings.
                var push = amount * MathF.Exp(-q) * (speed ? 1 - q : 1);
                // The pointer's push gives way where the water already moves its way: a stroke that turns or comes back
                // sends its energy off as rings instead of digging one hole.
                if (speed && push * target[i] > 0) push *= MathF.Max(0, 1 - MathF.Abs(target[i]) / PointerSpeedCap);
                target[i] = Math.Clamp(target[i] + push, -Limit, Limit);
            }
    }

    private (float X, float Y) CellOf(Vector2 at) => ((at.X + Half.X) / Cell - .5f, (at.Y + Half.Y) / Cell - .5f);

    /// <summary>One step: speed from the curvature, height from the speed (semi-implicit, stable for this wave speed).</summary>
    private void Run()
    {
        Steps++;
        var pull = (float)(Speed * Speed * Step / (Cell * Cell)); var level = (float)(Level * Step);
        int w = Width, h = Height;
        var height = _height; var speed = _speed; var damping = _damping; var step = (float)Step;
        for (var y = 0; y < h; y++)
        {
            var row = y * w; var up = y > 0 ? -w : 0; var down = y < h - 1 ? w : 0;
            for (var x = 0; x < w; x++)
            {
                var i = row + x; var c = height[i];
                // The edge reflects: a missing neighbour is the cell itself.
                var curve = height[x > 0 ? i - 1 : i] + height[x < w - 1 ? i + 1 : i] + height[i + up] + height[i + down] - 4 * c;
                var v = (speed[i] + pull * curve - level * c) * damping[i];
                speed[i] = v > Limit ? Limit : v < -Limit ? -Limit : v;
            }
        }
        float highest = 0, fastest = 0;
        for (var i = 0; i < height.Length; i++)
        {
            var v = speed[i];
            var next = height[i] + v * step;
            next = next > Limit ? Limit : next < -Limit ? -Limit : next;
            height[i] = next;
            var up = next < 0 ? -next : next; if (up > highest) highest = up;
            var fast = v < 0 ? -v : v; if (fast > fastest) fastest = fast;
        }
        MaxHeight = highest;
        if (highest < StillHeight && fastest < StillSpeed && (_pointer is null || _time - _restingSince >= RestFade * 3))
        {
            Array.Clear(_height); Array.Clear(_speed);
            MaxHeight = 0; Asleep = true;
        }
    }

    private void FillTexels()
    {
        int w = Width, h = Height;
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var i = y * w + x; var t = i * 4;
                var across = (x < w - 1 ? _height[i + 1] : _height[i]) - (x > 0 ? _height[i - 1] : _height[i]);
                var along = (y < h - 1 ? _height[i + w] : _height[i]) - (y > 0 ? _height[i - w] : _height[i]);
                _texels[t] = Byte(_height[i] * TexelGain); _texels[t + 1] = Byte(across * TexelGain); _texels[t + 2] = Byte(along * TexelGain); _texels[t + 3] = 255;
            }
    }

    /// <summary>A stroke's crests reach about a tenth of a unit: the picture spreads them over its range.</summary>
    private const float TexelGain = 9;

    private static byte Byte(float value)
    {
        var level = (int)(128.5f + 127 * value);
        return (byte)(level < 0 ? 0 : level > 255 ? 255 : level);
    }
    private static double Square(float value) => value * (double)value;
}
