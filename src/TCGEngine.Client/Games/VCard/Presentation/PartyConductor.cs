// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Decides when the music changes: a new level begins on the next bar and blends over half a bar, a sting begins on the
/// next beat. Pure; the beat comes from outside, so the same rules hold for the audible music and for the silent clock.
/// </summary>
/// <remarks>
/// <para>
/// Only the level that is wanted when the bar begins counts. A level that came and went between two bars is never heard,
/// and the music never falls behind the match with a queue of old changes.
/// </para>
/// <para>
/// <b>Two exceptions, both for the ear.</b> When a combat is over, the drum and the bass open in the last sixteenth
/// before the bar, so the bar's first beat has its full weight (the release the build-up was for) instead of fading in.
/// And the end of the match does not wait for the bar: the loops leave within a beat while the closing sting begins, or
/// both would be heard on top of each other; the calm afterglow follows on the first bar after the sting's event.
/// </para>
/// </remarks>
public sealed class PartyConductor
{
    /// <summary>Half a bar.</summary>
    public const double BlendBeats = 2;
    /// <summary>The sixteenth before the bar in which the bass comes back after a combat.</summary>
    public const double ReleaseBeats = .25;
    /// <summary>How fast the loops leave under the closing sting.</summary>
    public const double ClosingBeats = 1;
    /// <summary>How long the afterglow takes to come up.</summary>
    public const double AfterglowBeats = 4;
    /// <summary>A sting is not promised for a beat closer than this; it takes the one after it.</summary>
    public const double StingMargin = .08;

    private readonly PartyScore _score;
    private readonly float[] _from, _to, _now;
    private readonly bool[] _low;
    private readonly float[] _releaseFrom;
    private double _blendStart, _blendLength = 1;
    private double _release = double.NaN, _closing = double.NaN, _afterglow = double.NaN;
    private long _bar = long.MinValue;
    private PartyLevel _wanted;

    public PartyConductor(PartyScore score)
    {
        _score = score;
        var count = score.Stems.Count;
        _from = new float[count]; _to = new float[count]; _now = new float[count]; _releaseFrom = new float[count];
        _low = score.Stems.Select(name => name is "kick" or "bass").ToArray();
        Begin(PartyLevel.Warmup);
    }

    /// <summary>The level that sounds now (it changes on the bar, not when it is asked for).</summary>
    public PartyLevel Level { get; private set; }
    /// <summary>The level the match asks for.</summary>
    public PartyLevel Wanted => _wanted;
    /// <summary>The gain of every stem now, 0 to 1.</summary>
    public IReadOnlyList<float> Gains => _now;
    /// <summary>The sting that is due or sounding, and the beat its event falls on.</summary>
    public PartyCue Cue { get; private set; }
    public double CueBeat { get; private set; }

    /// <summary>Starts at a level at once and without a sting: a new match, a rejoined one, a jump in a replay.</summary>
    public void Begin(PartyLevel level)
    {
        Level = _wanted = level; Cue = PartyCue.None;
        _release = _closing = _afterglow = double.NaN; _bar = long.MinValue;
        _score.Gains(level).CopyTo(_now); _now.CopyTo(_from, 0); _now.CopyTo(_to, 0);
        _blendStart = double.NegativeInfinity; _blendLength = 1;
    }

    /// <summary>Takes what the match says now; <paramref name="beat"/> is where the music is.</summary>
    public void Give(PartyMoment moment, double beat)
    {
        var closing = moment.Level == PartyLevel.Finale && _wanted != PartyLevel.Finale;
        _wanted = moment.Level;
        if (moment.Cue == PartyCue.None) return;
        Cue = moment.Cue; CueBeat = Math.Floor(beat + StingMargin) + 1;
        if (closing) _closing = CueBeat;
    }

    /// <summary>Moves the sting to the next beat; the player calls it when it came too late for the promised one.</summary>
    public void Postpone(double beat)
    {
        if (Cue == PartyCue.None) return;
        var next = Math.Floor(beat + StingMargin) + 1;
        if (next <= CueBeat) return;
        if (_closing == CueBeat) _closing = next;
        CueBeat = next;
    }

    /// <summary>Follows the music to a beat and works out every stem's gain there.</summary>
    public void Advance(double beat)
    {
        if (beat >= _closing)
        {
            Level = PartyLevel.Finale; _release = double.NaN;
            var length = _score.Of(Cue)?.EventBeats ?? 0;
            _afterglow = Math.Ceiling((_closing + length) / _score.BeatsPerBar) * _score.BeatsPerBar;
            Blend(default, _closing, ClosingBeats); _closing = double.NaN;
        }
        if (beat >= _afterglow)
        {
            Blend(_score.Gains(PartyLevel.Finale), _afterglow, AfterglowBeats); _afterglow = double.NaN;
        }
        var bar = (long)Math.Floor(beat / _score.BeatsPerBar);
        var ending = !double.IsNaN(_closing) || !double.IsNaN(_afterglow);
        if (_bar == long.MinValue) _bar = bar;
        if (bar > _bar)
        {
            _bar = bar;
            if (_wanted != Level && !ending)
            {
                var after = Level; Level = _wanted;
                var start = bar * (double)_score.BeatsPerBar;
                // After a long pause of the caller the bar line lies far back; the blend then starts here, not in the past.
                if (beat - start > BlendBeats) start = beat;
                Blend(_score.Gains(Level), start, BlendBeats);
                if (after == PartyLevel.Combat) Open();
            }
            _release = double.NaN;
        }
        else if (Level == PartyLevel.Combat && _wanted != PartyLevel.Combat && !ending && double.IsNaN(_release)
            && (bar + 1) * _score.BeatsPerBar - beat <= ReleaseBeats)
        {
            _release = beat; _now.CopyTo(_releaseFrom, 0);
        }
        var part = Ease((beat - _blendStart) / _blendLength);
        for (var index = 0; index < _now.Length; index++) _now[index] = _from[index] + (_to[index] - _from[index]) * part;
        if (double.IsNaN(_release)) return;
        var line = (_bar + 1) * (double)_score.BeatsPerBar; var opened = Ease((beat - _release) / Math.Max(.01, line - _release));
        var next = _score.Gains(_wanted);
        for (var index = 0; index < _now.Length; index++)
            if (_low[index]) _now[index] = _releaseFrom[index] + (next[index] - _releaseFrom[index]) * opened;
    }

    /// <summary>The bass is at its new gain from the bar line on.</summary>
    private void Open()
    {
        for (var index = 0; index < _now.Length; index++) if (_low[index]) _from[index] = _to[index];
    }

    private void Blend(ReadOnlySpan<float> to, double start, double length)
    {
        _now.CopyTo(_from, 0);
        if (to.IsEmpty) Array.Clear(_to); else to.CopyTo(_to);
        _blendStart = start; _blendLength = length;
    }

    private static float Ease(double value)
    {
        var part = (float)Math.Clamp(value, 0, 1);
        return part * part * (3 - 2 * part);
    }
}
