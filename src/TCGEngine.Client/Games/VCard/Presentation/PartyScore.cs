// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json;

namespace TCGEngine.Client.Presentation;

/// <summary>A short piece of music for one event, played on the beat over the running music.</summary>
public enum PartyCue { None, PointWon, PointLost, Victory, Defeat }

/// <summary>All the music is told about the match: how far the party has come, and the event that just happened.</summary>
public readonly record struct PartyMoment(PartyLevel Level, PartyCue Cue = PartyCue.None);

/// <summary>
/// The written side of the VCard music (<c>party.json</c>, made together with the sound files by
/// the music build): the beat grid, how loud each stem plays at each level, and how strong the bass
/// and the whole sound are at every moment of the files, so the light follows what is really in them.
/// </summary>
/// <remarks>
/// Pure (no Godot types). Beats are counted from the beginning of the music and may be any number; a song that is held on repeats.
/// All songs have the same grid, the same length and the same stems, so one can take over from another on any beat.
/// </remarks>
public sealed class PartyScore
{
    /// <summary>One sting: silent for <paramref name="LeadBeats"/>, then the event exactly on the beat.</summary>
    public sealed record Sting(string Name, int LeadBeats, int EventBeats, int Beats, float[] Levels, float[] Bass);

    public required double Tempo { get; init; }
    public required int Beats { get; init; }
    public required int BeatsPerBar { get; init; }
    public required int ValuesPerBeat { get; init; }
    /// <summary>The names of every stem: first the ones each song brings itself, then the ones all songs share.</summary>
    public required IReadOnlyList<string> Stems { get; init; }
    /// <summary>How many of <see cref="Stems"/> belong to the song; the others are the same files under every song.</summary>
    public required int SongStems { get; init; }
    /// <summary>The songs, by the name of their folder.</summary>
    public required IReadOnlyList<string> Songs { get; init; }
    public required IReadOnlyList<Sting> Stings { get; init; }
    private float[][][] _levels = [];
    private Dictionary<PartyLevel, float[]> _gains = [];
    private float _fullBass = 1, _fullEnergy = 1;
    private int _kick, _bass;

    public double SecondsPerBeat => 60 / Tempo;
    public double LoopSeconds => Beats * SecondsPerBeat;

    /// <summary>How loud each stem plays at a level, 0 to 1, in the order of <see cref="Stems"/>.</summary>
    public ReadOnlySpan<float> Gains(PartyLevel level) => _gains[level];

    public Sting? Of(PartyCue cue) => cue switch
    {
        PartyCue.PointWon => Stings.First(sting => sting.Name == "point-won"),
        PartyCue.PointLost => Stings.First(sting => sting.Name == "point-lost"),
        PartyCue.Victory => Stings.First(sting => sting.Name == "victory"),
        PartyCue.Defeat => Stings.First(sting => sting.Name == "defeat"),
        _ => null,
    };

    public static PartyScore Read(Stream json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var own = root.GetProperty("song_stems").EnumerateArray().Select(name => name.GetString()!).ToArray();
        var shared = root.GetProperty("shared_stems").EnumerateArray().ToArray();
        var songs = root.GetProperty("songs").EnumerateArray().ToArray();
        string[] names = [.. own, .. shared.Select(stem => stem.GetProperty("name").GetString()!)];
        var gains = Enum.GetValues<PartyLevel>().ToDictionary(level => level,
            level => root.GetProperty("levels").GetProperty(level.ToString()).EnumerateArray().Select(gain => gain.GetSingle()).ToArray());
        var values = root.GetProperty("beats").GetInt32() * root.GetProperty("values_per_beat").GetInt32();
        var score = new PartyScore
        {
            Tempo = root.GetProperty("tempo").GetDouble(), Beats = root.GetProperty("beats").GetInt32(),
            BeatsPerBar = root.GetProperty("beats_per_bar").GetInt32(), ValuesPerBeat = root.GetProperty("values_per_beat").GetInt32(),
            Stems = names, SongStems = own.Length, Songs = songs.Select(song => song.GetProperty("name").GetString()!).ToArray(),
            Stings = root.GetProperty("stings").EnumerateArray().Select(sting => new Sting(sting.GetProperty("name").GetString()!,
                sting.GetProperty("lead_beats").GetInt32(), sting.GetProperty("event_beats").GetInt32(), sting.GetProperty("beats").GetInt32(),
                Unpack(sting, "top", "levels"), Unpack(sting, "bass_top", "bass_levels"))).ToArray(),
            _levels = songs.Select(song => song.GetProperty("stems").EnumerateArray().Concat(shared).Select(stem => Unpack(stem, "top", "levels")).ToArray()).ToArray(), _gains = gains,
            _fullBass = root.GetProperty("full_bass").GetSingle(), _fullEnergy = root.GetProperty("full_energy").GetSingle(),
            _kick = Array.IndexOf(names, "kick"), _bass = Array.IndexOf(names, "bass"),
        };
        if (score._levels.Length == 0 || score._levels.Any(song => song.Length != names.Length || song.Any(row => row.Length != values))
            || gains.Values.Any(row => row.Length != names.Length))
            throw new InvalidDataException("The party score's envelopes or level rows do not fit its stems.");
        return score;
    }

    private static float[] Unpack(JsonElement owner, string top, string values)
    {
        var scale = owner.GetProperty(top).GetSingle() / 255f;
        return Convert.FromHexString(owner.GetProperty(values).GetString()!).Select(value => value * scale).ToArray();
    }

    /// <summary>
    /// The strength of the bass (drum and bass line) and of everything together at a beat, 0 to 1, for a song's stems at the
    /// given gains and a sting that began at <paramref name="stingBeat"/>.
    /// </summary>
    public (float Bass, float Energy) Strength(double beat, IReadOnlyList<float> gains, Sting? sting = null, double stingBeat = 0, int song = 0)
    {
        var levels = _levels[song];
        var place = Wrap(beat, Beats) * ValuesPerBeat;
        float low = 0, all = 0;
        for (var index = 0; index < levels.Length; index++)
        {
            if (gains[index] <= 0) continue;
            var level = gains[index] * At(levels[index], place, true);
            all += level * level;
            if (index == _kick || index == _bass) low += level * level;
        }
        if (sting is not null)
        {
            var inside = (beat - stingBeat + sting.LeadBeats) * ValuesPerBeat;
            var level = At(sting.Levels, inside, false); var bass = At(sting.Bass, inside, false);
            all += level * level; low += bass * bass;
        }
        return (Math.Clamp(MathF.Sqrt(low) / _fullBass, 0, 1), Math.Clamp(MathF.Sqrt(all) / _fullEnergy, 0, 1));
    }

    private static float At(float[] values, double place, bool around)
    {
        if (!around && (place < 0 || place >= values.Length - 1)) return 0;
        var first = (int)place; var part = (float)(place - first);
        return values[first % values.Length] * (1 - part) + values[(first + 1) % values.Length] * part;
    }

    /// <summary>A position inside the piece, for any position since the music began.</summary>
    public static double Wrap(double value, double length)
    {
        var inside = value % length;
        return inside < 0 ? inside + length : inside;
    }
}
