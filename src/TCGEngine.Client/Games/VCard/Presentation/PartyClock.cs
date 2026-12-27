// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Where the music is, in seconds since it began, as the ear hears it: smooth between two frames, never backwards, and
/// running on through the seam of the loop. Without audible music it simply counts on at the same tempo.
/// </summary>
/// <remarks>
/// The mixer works in blocks, so the position it reports stands still and jumps. The clock runs with real time and is
/// drawn towards the measured position; a clock that is ahead slows down (at most to half speed) instead of turning back.
/// </remarks>
public sealed class PartyClock
{
    /// <summary>A gap this large (seconds) is not smoothed: the machine stood still, and the music did not.</summary>
    public const double Jump = .25;
    private const double Pull = 8;
    /// <summary>How far before its starting place a voice's first position may lie, and what still counts as the beginning of the file (seconds).</summary>
    private const double Early = .02;
    private readonly double _loop;
    private double _lap, _stream, _latency;
    private bool _waiting;

    public PartyClock(double loopSeconds) => _loop = loopSeconds;

    /// <summary>Seconds of music heard since it began.</summary>
    public double Heard { get; private set; }
    /// <summary>Seconds of music the mixer has worked on: what is given to it now is heard this much later than <see cref="Heard"/>.</summary>
    public double Mixed => Heard + _latency;
    /// <summary>True once the mixer has taken up the music; until then the position it reports means nothing.</summary>
    public bool Joined => !_waiting;

    public void Reset() { Heard = 0; _lap = 0; _stream = 0; _latency = 0; _waiting = false; }

    /// <summary>The position inside the file at which music that becomes audible now has to start, so that the beat goes on.</summary>
    public double Resume(double latency)
    {
        _latency = Math.Max(0, latency);
        var place = PartyScore.Wrap(Heard + _latency, _loop);
        _lap = Math.Round((Heard + _latency - place) / _loop); _stream = place; _waiting = true;
        return place;
    }

    /// <summary>The music's position since it began for a position inside the file, without moving the clock.</summary>
    public double Unwrap(double stream) => (_lap + (stream < _stream - _loop / 2 ? 1 : 0)) * _loop + stream;

    /// <summary>A silent step: real time passes, nothing is measured.</summary>
    public void Tick(double seconds)
    {
        _latency = 0; _waiting = false; Heard += Math.Max(0, seconds);
    }

    /// <summary>A step with audible music: the file position, the time since the mixer's last block and its output latency.</summary>
    public void Tick(double seconds, double stream, double sinceMix, double latency)
    {
        if (_waiting)
        {
            // A voice begins with the mixer's next block. Before that it reports the beginning of the file, wherever it was
            // told to start, and that must not be taken for a seam. Any other place is the music itself, however far on: a
            // device that builds the table meanwhile may look at it seconds later for the first time.
            if (stream < Early && stream < _stream - Early) { Heard += Math.Clamp(seconds, 0, Jump); return; }
            _waiting = false;
        }
        if (stream < _stream - _loop / 2) _lap++;
        _stream = stream; _latency = Math.Max(0, latency);
        var measured = _lap * _loop + stream + Math.Max(0, sinceMix) - _latency;
        // The machine may have slept: then real time ran far ahead of the music, and only a little of it counts.
        var step = Math.Clamp(seconds, 0, Jump);
        var error = measured - (Heard + step);
        if (error > Jump) { Heard = measured; return; }
        Heard += step + Math.Max(-.5 * step, error * (1 - Math.Exp(-Pull * step)));
    }
}
