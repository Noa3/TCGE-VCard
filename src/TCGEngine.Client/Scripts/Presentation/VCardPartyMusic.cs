// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Plays the VCard music: all stems of the piece in one voice, so they cannot drift apart, the stings in a second one, and
/// the beat for whoever wants to follow it (<see cref="Beat"/>). It is told a level and an event, never a card.
/// </summary>
/// <remarks>
/// <para>
/// <b>One voice.</b> The stems are the streams of one <see cref="AudioStreamSynchronized"/>: the mixer starts, reads and
/// loops them together, block by block, so a level only changes their gains.
/// </para>
/// <para>
/// <b>The stings sit on the beat to the sample.</b> A new voice starts with the mixer's next block, not on a beat. Every
/// sting file therefore begins with one silent beat, and the voice starts as far inside it as the next beat is still away
/// (measured with the mixer held, <see cref="AudioServer.Lock"/>).
/// </para>
/// <para>
/// <b>Silent clock.</b> With the music at zero or the sound muted nothing plays, but the beat, the levels and the baked
/// envelope go on, so the show on the stage does not stop. When the music is turned up again it joins at the clock's place.
/// </para>
/// </remarks>
public partial class VCardPartyMusic : Node
{
    /// <summary>The soundscape bank this music belongs to; the folder holds the stems, the stings and the hall's ambience.</summary>
    public const string Bank = "vcard";
    public const string Folder = "res://Assets/Audio/Soundscape/vcard/";
    private const string ScoreResource = "TCGEngine.Client.VCardParty.json";
    /// <summary>Largest change of one stem's gain in a frame: after a long frame a blend takes longer instead of clicking.</summary>
    private const float LargestStep = .3f;
    private const float Silence = -80;
    /// <summary>An Ogg stream decodes this far ahead (AudioStreamPlaybackResampled works in blocks of 128 frames) and reports the place it has decoded to.</summary>
    private const double DecodedAhead = 128 / 44100.0;

    private static readonly Lazy<PartyScore> Shared = new(() =>
    {
        using var stream = typeof(VCardPartyMusic).Assembly.GetManifestResourceStream(ScoreResource)
            ?? throw new InvalidOperationException("The VCard party score is not embedded.");
        return PartyScore.Read(stream);
    });
    /// <summary>The piece's grid, levels and envelopes.</summary>
    public static PartyScore Score => Shared.Value;
    private static readonly bool Logs = ClientPreferences.IsVisualCheck || OS.GetCmdlineUserArgs().Contains("--party-log");

    private readonly AudioStreamPlayer _loop = new() { Name = "Stems", Bus = "Master", MaxPolyphony = 1 };
    private readonly AudioStreamPlayer _sting = new() { Name = "Sting", Bus = "Master", MaxPolyphony = 1 };
    private readonly PartyClock _clock = new(Score.LoopSeconds);
    private readonly PartyConductor _conductor = new(Score);
    private readonly float[] _applied = new float[Score.Stems.Count];
    private readonly Dictionary<PartyCue, AudioStreamOggVorbis> _stings = new();
    private AudioStreamSynchronized? _stems;
    private bool _begun, _missing, _moving;
    private float _volume;
    private double _latency;
    private ulong _last, _latencyAsked;
    private PartyLevel _logged;
    private PartyCue _playing;
    private double _playingBeat;

    /// <summary>The level that sounds now.</summary>
    public PartyLevel Level => _conductor.Level;
    /// <summary>Voices that play now: the stems count as one.</summary>
    public int ActiveCount => (_loop.Playing ? 1 : 0) + (_sting.Playing ? 1 : 0);
    public int TotalStarted { get; private set; }
    /// <summary>How many stings have been started, for checks.</summary>
    public int StingsStarted { get; private set; }
    /// <summary>The gains given to the stems, in the order of the score, for checks.</summary>
    public IReadOnlyList<float> Gains => _applied;
    internal AudioStreamPlayer StemsPlayer => _loop;
    internal AudioStreamPlayer StingPlayer => _sting;

    /// <summary>The beat as it is heard now, at the tempo of the files.</summary>
    public StageBeat Beat
    {
        get
        {
            if (!_begun) return default;
            var beat = _clock.Heard / Score.SecondsPerBeat;
            var (bass, energy) = Score.Strength(beat, _applied, Score.Of(_playing), _playingBeat);
            return new StageBeat(beat, (float)Score.Tempo, bass, energy, _conductor.Level);
        }
    }

    /// <summary>The place in the piece the mixer continues at with its next block; a little below zero just after the seam.</summary>
    internal double Position => _loop.GetPlaybackPosition() - DecodedAhead;

    public override void _Ready()
    {
        AddChild(_loop); AddChild(_sting);
        _last = Time.GetTicksUsec();
    }

    /// <summary>
    /// Takes what the match says. <paramref name="baseline"/>: the first view, a rejoined match or a jump in a replay - the
    /// music is at that level at once and plays no sting for what happened before.
    /// </summary>
    public void Give(PartyMoment moment, bool baseline)
    {
        var beat = _clock.Mixed / Score.SecondsPerBeat;
        if (!_begun || baseline)
        {
            var first = !_begun; _begun = true;
            _conductor.Begin(moment.Level); _playing = PartyCue.None; _sting.Stop();
            if (first) { _clock.Reset(); _last = Time.GetTicksUsec(); _conductor.Gains.ToArray().CopyTo(_applied, 0); }
            Log(beat, $"starts at {moment.Level}"); _logged = moment.Level;
            if (first) Reconcile();
            return;
        }
        var wanted = _conductor.Wanted;
        _conductor.Give(moment, beat);
        if (wanted != moment.Level || moment.Cue != PartyCue.None)
            Log(beat, $"asked for {moment.Level}" + (moment.Cue == PartyCue.None ? "" : $" with {moment.Cue} on beat {_conductor.CueBeat:0}"));
    }

    /// <summary>The music's volume after every setting (0 to 1); at 0 the voices stop at once and the clock runs on.</summary>
    public void SetVolume(float volume)
    {
        if (volume == _volume) return;
        _volume = volume; Reconcile();
    }

    private void Reconcile()
    {
        if (!_begun || !IsInsideTree()) return;
        if (_volume <= 0) { if (_loop.Playing || _sting.Playing) { _loop.Stop(); _sting.Stop(); } return; }
        _loop.VolumeDb = _sting.VolumeDb = Mathf.LinearToDb(Math.Max(.00001f, _volume));
        if (_loop.Playing || !Load()) return;
        ApplyGains(1);
        AskLatency(true);
        _loop.Play((float)_clock.Resume(_latency)); TotalStarted++;
    }

    private bool Load()
    {
        if (_stems is not null) return true;
        if (_missing) return false;
        var began = Time.GetTicksUsec();
        var stems = new AudioStreamSynchronized { StreamCount = Score.Stems.Count };
        for (var index = 0; index < Score.Stems.Count; index++)
        {
            if (Read(Score.Stems[index]) is not { } stream) { _missing = true; stems.Dispose(); return false; }
            stream.Loop = true; stream.LoopOffset = 0;
            stems.SetSyncStream(index, stream);
        }
        foreach (var cue in new[] { PartyCue.PointWon, PartyCue.PointLost, PartyCue.Victory, PartyCue.Defeat })
            if (Read(Score.Of(cue)!.Name) is { } stream) { stream.Loop = false; _stings[cue] = stream; }
        _stems = stems; _loop.Stream = stems;
        Array.Fill(_applied, -1f); // every gain is written once to the new streams
        Log(_clock.Mixed / Score.SecondsPerBeat, $"loaded in {(Time.GetTicksUsec() - began) / 1000.0:0.0} ms");
        return true;
    }

    private static AudioStreamOggVorbis? Read(string name)
    {
        var path = Folder + name + ".ogg";
        // The compressed files are shared between two matches; this match changes only its own copy of the loop flag.
        var stream = ResourceLoader.Exists(path) ? ResourceLoader.Load<AudioStreamOggVorbis>(path, cacheMode: ResourceLoader.CacheMode.Ignore) : null;
        if (stream is null) GD.PushWarning("Missing party music: " + path + " - the match goes on with the beat alone.");
        return stream;
    }

    public override void _Process(double delta)
    {
        var now = Time.GetTicksUsec(); var seconds = (now - _last) / 1e6; _last = now;
        if (!_begun) return;
        if (_loop.Playing)
        {
            AskLatency(false);
            _clock.Tick(seconds, Position, AudioServer.GetTimeSinceLastMix(), _latency);
        }
        else _clock.Tick(seconds);
        var beat = _clock.Mixed / Score.SecondsPerBeat;
        _conductor.Advance(beat);
        ApplyGains(LargestStep);
        StartSting(beat);
        if (_conductor.Level != _logged) { Log(beat, $"{_logged} -> {_conductor.Level}"); _logged = _conductor.Level; }
    }

    private void ApplyGains(float step)
    {
        for (var index = 0; index < _applied.Length; index++)
        {
            var gain = _applied[index] < 0 ? _conductor.Gains[index] : Mathf.MoveToward(_applied[index], _conductor.Gains[index], step);
            if (gain == _applied[index]) continue;
            _applied[index] = gain;
            _stems?.SetSyncStreamVolume(index, gain <= .0001f ? Silence : Mathf.LinearToDb(gain));
        }
    }

    private void StartSting(double beat)
    {
        if (_conductor.Cue == PartyCue.None || _playing == _conductor.Cue && _playingBeat == _conductor.CueBeat) return;
        var due = _conductor.CueBeat;
        if (_loop.Playing && !_clock.Joined) return;
        if (_loop.Playing && _stings.TryGetValue(_conductor.Cue, out var stream))
        {
            var lead = Score.Of(_conductor.Cue)!.LeadBeats * Score.SecondsPerBeat;
            _sting.Stream = stream;
            AudioServer.Lock();
            try
            {
                // With the mixer held, the position is where its next block begins; the sting starts with that block.
                var wait = due * Score.SecondsPerBeat - _clock.Unwrap(Position);
                if (wait > lead) return;
                if (wait < 0) { _conductor.Postpone(beat); return; }
                _sting.Play((float)(lead - wait));
            }
            finally { AudioServer.Unlock(); }
            StingsStarted++; TotalStarted++;
        }
        _playing = _conductor.Cue; _playingBeat = due;
        Log(beat, $"sting {_playing} on beat {due:0}");
    }

    /// <summary>The output latency costs a system call: asked for once a second.</summary>
    private void AskLatency(bool now)
    {
        var time = Time.GetTicksMsec();
        if (!now && time < _latencyAsked) return;
        _latencyAsked = time + 1000; _latency = AudioServer.GetOutputLatency();
    }

    private static void Log(double beat, string what)
    {
        if (Logs) GD.Print($"PARTY: bar {Math.Floor(beat / Score.BeatsPerBar) + 1:0} beat {beat:0.00} {what}");
    }

    /// <summary>
    /// Moves the running music to another owner without a break. Outside the tree its voices are paused, so it is never left
    /// there: a screen that takes long to build is built while the music is somewhere else in the tree.
    /// </summary>
    internal void MoveTo(Node owner)
    {
        _moving = true;
        GetParent()?.RemoveChild(this);
        owner.AddChild(this);
    }

    public override void _EnterTree() => _moving = false;

    public override void _ExitTree()
    {
        if (_moving) return;
        _begun = false;
        foreach (var player in new[] { _loop, _sting }) { player.Stop(); player.Stream = null; }
        if (_stems is { } stems)
        {
            var streams = Enumerable.Range(0, stems.StreamCount).Select(stems.GetSyncStream).ToArray();
            stems.StreamCount = 0; stems.Dispose(); _stems = null;
            foreach (var stream in streams) stream?.Dispose();
        }
        foreach (var stream in _stings.Values) stream.Dispose();
        _stings.Clear();
    }
}
