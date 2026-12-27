// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Which song plays, and how one gives way to the next: the way a DJ mixes two records at the same tempo. Pure; it is told
/// the beat and the level and never the match.
/// </summary>
/// <remarks>
/// <para>
/// A song plays to its end, about six minutes, and hands over at its seam. In the bar before it the old song's melody and
/// bass leave while the build-up all songs share swells over its drum; on the seam the new song is complete and the old one
/// gone. So two keys are never heard together.
/// </para>
/// <para>
/// A song does not change while a combat is building up or once the match is over: those moments belong to the match. The
/// change then waits for the next phrase, and the new song joins at the place the old one has reached.
/// </para>
/// </remarks>
public sealed class PartyProgramme
{
    /// <summary>A change that was held up is tried again after this many beats: eight bars, a phrase of every song.</summary>
    public const int PhraseBeats = 32;
    /// <summary>The length of the change in beats, before the seam.</summary>
    public const double MixBeats = 4;
    /// <summary>How loud the shared build-up gets in a change; a combat has it at full strength.</summary>
    public const float Swell = .6f;
    /// <summary>How long before the change the next song may be read from the disk.</summary>
    public const double PrepareBeats = 32;
    /// <summary>The last part of the bar, in which the new song's drum and bass open so that its first beat is whole.</summary>
    private const double OpenBeats = .25;
    /// <summary>How long the build-up rings on after the seam.</summary>
    private const double LeaveBeats = .25;

    private readonly PartyScore _score;
    private readonly bool[] _shared;
    private readonly int _riser;
    private double _seam, _changed = double.NegativeInfinity;
    private bool _agreed;

    public PartyProgramme(PartyScore score, int first)
    {
        _score = score; Song = ((first % score.Songs.Count) + score.Songs.Count) % score.Songs.Count;
        _riser = score.Stems.ToList().IndexOf("riser");
        _shared = score.Stems.Select((_, index) => index >= score.SongStems).ToArray();
        _seam = score.Beats;
    }

    /// <summary>The song that plays; it changes on the seam.</summary>
    public int Song { get; private set; }
    /// <summary>The song that comes after it.</summary>
    public int Next => (Song + 1) % _score.Songs.Count;
    /// <summary>The beat at which the next song takes over if nothing holds it up.</summary>
    public double Seam => _seam;

    /// <summary>True when the next song should be read, so that it is there when the change begins.</summary>
    public bool Prepare(double beat) => _score.Songs.Count > 1 && beat >= _seam - PrepareBeats;
    /// <summary>True from the beginning of the change to its seam: both songs run.</summary>
    public bool Mixing(double beat) => _agreed && beat >= _seam - MixBeats;

    /// <summary>Follows the music. <paramref name="ready"/>: the next song has been read.</summary>
    public void Advance(double beat, PartyLevel level, PartyLevel wanted, bool ready)
    {
        if (!_agreed && beat >= _seam - MixBeats)
        {
            // Decided once, at the beginning of the change. Too late (the machine stood still) means the next phrase.
            if (_score.Songs.Count > 1 && ready && beat < _seam - MixBeats / 2 && !Held(level) && !Held(wanted)) _agreed = true;
            else while (_seam - MixBeats <= beat) _seam += PhraseBeats;
        }
        if (!_agreed || beat < _seam) return;
        Song = Next; _agreed = false; _changed = _seam;
        _seam = (Math.Floor(_seam / _score.Beats) + 1) * _score.Beats; // to the end of the new song
    }

    private static bool Held(PartyLevel level) => level is PartyLevel.Combat or PartyLevel.Finale;

    /// <summary>What a change leaves of a stem's gain: of the song that plays, 1 outside a change.</summary>
    public float Playing(int stem, double beat)
    {
        if (!Mixing(beat) || _shared[stem]) return 1;
        var left = _seam - beat;
        // The melody steps back for three beats and is gone with the bass and the drum in the last one: the gap before the drop.
        return _score.Stems[stem] is "kick" or "bass" ? Ease((left - .5) / .5) : Ease((left - 1) / (MixBeats - 1));
    }

    /// <summary>Of the song that comes in; 0 outside a change.</summary>
    public float Coming(int stem, double beat)
    {
        if (!Mixing(beat) || _shared[stem]) return 0;
        return Ease(1 - (_seam - beat) / OpenBeats);
    }

    /// <summary>What a change adds to a stem of the song that plays: the shared build-up, whatever the level.</summary>
    public float Added(int stem, double beat)
    {
        if (stem != _riser) return 0;
        if (Mixing(beat)) return Swell * Ease(1 - (_seam - beat) / MixBeats * .9);
        return beat >= _changed ? Swell * Ease(1 - (beat - _changed) / LeaveBeats) : 0;
    }

    private static float Ease(double value)
    {
        var part = (float)Math.Clamp(value, 0, 1);
        return part * part * (3 - 2 * part);
    }
}
