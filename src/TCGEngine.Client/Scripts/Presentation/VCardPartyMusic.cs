// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Plays the VCard music: all stems of a song in one voice, so they cannot drift apart, the next song in a second one while
/// the two change over, the stings in a third, and the beat for whoever wants to follow it (<see cref="Beat"/>). It is told
/// a level and an event, never a card.
/// </summary>
/// <remarks>
/// <para>
/// <b>One voice.</b> The stems are the streams of one <see cref="AudioStreamSynchronized"/>: the mixer starts, reads and
/// loops them together, block by block, so a level only changes their gains.
/// </para>
/// <para>
/// <b>Two decks.</b> All songs are cut to the same tempo and length (<see cref="PartyProgramme"/>). The next one starts at
/// the very place the old one has reached and takes over at the seam. The clock goes on through it; the match, the stage and
/// the stings never notice that the song has changed.
/// </para>
/// <para>
/// <b>Read beside the match.</b> A song has some ten megabytes. It is read on another thread, the first one too: the clock
/// starts with the table, and the music joins it a moment later at the right place.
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
    /// <summary>The soundscape bank this music belongs to; the folder holds the stems and the stings.</summary>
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

    /// <summary>One song in one voice.</summary>
    private sealed class Deck(string name)
    {
        public readonly AudioStreamPlayer Player = new() { Name = name, Bus = "Master", MaxPolyphony = 1 };
        public readonly float[] Applied = new float[Score.Stems.Count];
        public AudioStreamSynchronized? Stems;
        public Task<AudioStreamOggVorbis?[]>? Reading;
        public int Song = -1;
        public bool Ready => Stems is not null;
    }

    private readonly Deck[] _decks = [new("Stems"), new("NextStems")];
    /// <summary>The deck of the song that plays, and the one the clock listens to; they differ for a beat after a change.</summary>
    private Deck _deck, _heard;
    private Deck Spare => _deck == _decks[0] ? _decks[1] : _decks[0];
    private readonly PartyProgramme _programme;
    private double _changed;
    private readonly AudioStreamPlayer _sting = new() { Name = "Sting", Bus = "Master", MaxPolyphony = 1 };
    private readonly PartyClock _clock = new(Score.LoopSeconds);
    private readonly PartyConductor _conductor = new(Score);
    private readonly Dictionary<PartyCue, AudioStreamOggVorbis> _stings = new();
    private bool _begun, _missing, _moving;
    private float _volume, _asked;
    /// <summary>The menus' song has to be this quiet before a table's music begins, how long that takes to rise, and the longest wait.</summary>
    private const float NearlySilent = .15f;
    private const double RiseSeconds = 1.4, LongestWait = 4;
    private bool _waits;
    private float _entry = 1;
    private double _waited;
    private double _latency;
    private ulong _last, _latencyAsked;
    private PartyLevel _logged;
    private PartyCue _playing;
    private double _playingBeat;

    /// <summary>The level that sounds now.</summary>
    public PartyLevel Level => _conductor.Level;
    /// <summary>Voices that play now: the stems count as one.</summary>
    public int ActiveCount => _decks.Count(deck => deck.Player.Playing) + (_sting.Playing ? 1 : 0);
    /// <summary>The song that plays, by its name in the score.</summary>
    public string Song => Score.Songs[_programme.Song];
    /// <summary>The song a match begins with; null leaves it to chance. For checks and recordings.</summary>
    internal static int? FirstSong { get; set; }
    internal PartyProgramme Programme => _programme;
    public int TotalStarted { get; private set; }
    /// <summary>How many stings have been started, for checks.</summary>
    public int StingsStarted { get; private set; }
    /// <summary>The gains given to the stems, in the order of the score, for checks.</summary>
    public IReadOnlyList<float> Gains => _deck.Applied;
    internal AudioStreamPlayer StemsPlayer => _deck.Player;
    internal AudioStreamPlayer StingPlayer => _sting;

    /// <summary>The beat as it is heard now, at the tempo of the files.</summary>
    public StageBeat Beat
    {
        get
        {
            if (!_begun) return default;
            var beat = _clock.Heard / Score.SecondsPerBeat;
            var (bass, energy) = Score.Strength(beat, _deck.Applied, Score.Of(_playing), _playingBeat, _programme.Song);
            return new StageBeat(beat, (float)Score.Tempo, bass, energy, _conductor.Level);
        }
    }

    /// <summary>The place in the piece the mixer continues at with its next block; a little below zero just after the seam.</summary>
    internal double Position => _heard.Player.GetPlaybackPosition() - DecodedAhead;

    public VCardPartyMusic()
    {
        _deck = _heard = _decks[0];
        _programme = new PartyProgramme(Score, FirstSong ?? System.Random.Shared.Next(Score.Songs.Count));
    }

    public override void _Ready()
    {
        foreach (var deck in _decks) AddChild(deck.Player);
        AddChild(_sting);
        _last = Time.GetTicksUsec();
        if (VCardMenuMusic.Heard > NearlySilent) { _waits = true; _entry = 0; }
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
            if (first) { _clock.Reset(); _last = Time.GetTicksUsec(); _conductor.Gains.ToArray().CopyTo(_deck.Applied, 0); }
            Log(beat, $"starts at {moment.Level} with {Song}"); _logged = moment.Level;
            if (first) Reconcile();
            return;
        }
        var wanted = _conductor.Wanted;
        _conductor.Give(moment, beat);
        if (wanted != moment.Level || moment.Cue != PartyCue.None)
            Log(beat, $"asked for {moment.Level}" + (moment.Cue == PartyCue.None ? "" : $" with {moment.Cue} on beat {_conductor.CueBeat:0}"));
    }

    /// <summary>Moves the clock on while nothing plays; for checks that do not want to wait two minutes for the next song.</summary>
    internal void SkipSilently(double beats) { if (ActiveCount == 0) _clock.Tick(beats * Score.SecondsPerBeat); }

    /// <summary>The music's volume after every setting (0 to 1); at 0 the voices stop at once and the clock runs on.</summary>
    public void SetVolume(float volume) { _asked = volume; Blend(); }

    /// <summary>How far the music has come in after the menus' song, 0 to 1; 1 from the start when none was playing.</summary>
    public float Entry => _entry;

    private void Blend()
    {
        var volume = _asked * _entry * _entry;
        if (volume == _volume) return;
        _volume = volume; Reconcile();
    }

    /// <summary>Lets the menus' song fade out first and then comes in softly. The clock and the show run on meanwhile, the files are read.</summary>
    private void Enter(double seconds)
    {
        if (_entry >= 1) return;
        if (_waits)
        {
            _waited += seconds;
            if (_asked > 0) Prepared(_deck, _programme.Song);
            if (VCardMenuMusic.Heard > NearlySilent && _waited < LongestWait) return;
            _waits = false; _entry = .05f; Blend();
            Log(_clock.Mixed / Score.SecondsPerBeat, $"comes in after the menu's song, now at {VCardMenuMusic.Heard:0.00}, {_waited:0.00} s after the table");
        }
        if (_asked > 0 && !_deck.Player.Playing) return; // its files are still being read
        _entry = Math.Min(1, _entry + (float)(Math.Min(seconds, .1) / RiseSeconds)); Blend();
    }

    private void Reconcile()
    {
        if (!_begun || !IsInsideTree()) return;
        if (_volume <= 0) { if (ActiveCount > 0) { foreach (var deck in _decks) deck.Player.Stop(); _sting.Stop(); } return; }
        var level = Mathf.LinearToDb(Math.Max(.00001f, _volume));
        foreach (var deck in _decks) deck.Player.VolumeDb = level;
        _sting.VolumeDb = level;
        if (_deck.Player.Playing) return;
        // In silence the programme went on; the music comes back with the song that would be playing now.
        if (Spare.Song == _programme.Song) _deck = Spare;
        _heard = _deck; Spare.Player.Stop();
        if (!Prepared(_deck, _programme.Song)) return; // asked again with every frame
        ApplyGains(_clock.Mixed / Score.SecondsPerBeat, 1);
        AskLatency(true);
        _deck.Player.Play((float)_clock.Resume(_latency)); TotalStarted++;
    }

    /// <summary>True when the deck holds the song; otherwise its files are being read. False for good when one is missing: then there is no music at all.</summary>
    private bool Prepared(Deck deck, int song)
    {
        if (_missing) return false;
        if (deck.Song != song)
        {
            Empty(deck); deck.Song = song;
            var paths = Score.Stems.Select((name, index) => Folder + (index < Score.SongStems ? Score.Songs[song] + "/" : "") + name + ".ogg").ToArray();
            deck.Reading = Task.Run(() => paths.Select(Read).ToArray());
        }
        if (_stings.Count == 0)
            foreach (var cue in new[] { PartyCue.PointWon, PartyCue.PointLost, PartyCue.Victory, PartyCue.Defeat })
                if (Read(Folder + Score.Of(cue)!.Name + ".ogg") is { } sting) { sting.Loop = false; _stings[cue] = sting; }
        if (deck.Ready) return true;
        if (deck.Reading is not { IsCompleted: true } reading) return false;
        deck.Reading = null;
        if (reading.IsFaulted || reading.Result.Any(stream => stream is null)) { _missing = true; Discard(reading); return false; }
        var stems = new AudioStreamSynchronized { StreamCount = Score.Stems.Count };
        for (var index = 0; index < Score.Stems.Count; index++)
        {
            var stream = reading.Result[index]!; stream.Loop = true; stream.LoopOffset = 0;
            stems.SetSyncStream(index, stream);
        }
        Array.Fill(deck.Applied, -1f); // every gain is written once to the new streams
        deck.Stems = stems; deck.Player.Stream = stems;
        Log(_clock.Mixed / Score.SecondsPerBeat, $"{Score.Songs[song]} is read");
        return true;
    }

    private static void Empty(Deck deck)
    {
        deck.Player.Stop(); deck.Player.Stream = null;
        if (deck.Reading is { } reading) _ = reading.ContinueWith(Discard, TaskScheduler.Default); // nobody waits for these files any more
        if (deck.Stems is { } stems)
        {
            var streams = Enumerable.Range(0, stems.StreamCount).Select(stems.GetSyncStream).ToArray();
            stems.StreamCount = 0; stems.Dispose();
            foreach (var stream in streams) stream?.Dispose();
        }
        deck.Stems = null; deck.Reading = null; deck.Song = -1;
    }

    private static void Discard(Task<AudioStreamOggVorbis?[]> reading)
    {
        if (reading.IsCompletedSuccessfully) foreach (var stream in reading.Result) stream?.Dispose();
    }

    private static AudioStreamOggVorbis? Read(string path)
    {
        // The compressed files are shared between two matches; this match changes only its own copy of the loop flag.
        var stream = ResourceLoader.Exists(path) ? ResourceLoader.Load<AudioStreamOggVorbis>(path, cacheMode: ResourceLoader.CacheMode.Ignore) : null;
        if (stream is null) GD.PushWarning("Missing party music: " + path + " - the match goes on with the beat alone.");
        return stream;
    }

    public override void _Process(double delta)
    {
        var now = Time.GetTicksUsec(); var seconds = (now - _last) / 1e6; _last = now;
        if (!_begun) return;
        Enter(seconds);
        if (_heard.Player.Playing)
        {
            AskLatency(false);
            _clock.Tick(seconds, Position, AudioServer.GetTimeSinceLastMix(), _latency);
        }
        else _clock.Tick(seconds);
        var beat = _clock.Mixed / Score.SecondsPerBeat;
        _conductor.Advance(beat);
        FollowProgramme(beat);
        if (_volume > 0 && !_deck.Player.Playing) Reconcile();
        ApplyGains(beat, LargestStep);
        StartSting(beat);
        if (_conductor.Level != _logged) { Log(beat, $"{_logged} -> {_conductor.Level}"); _logged = _conductor.Level; }
    }

    /// <summary>Reads the next song in good time, starts it beside the old one and lets it take over at the seam.</summary>
    private void FollowProgramme(double beat)
    {
        var audible = _deck.Player.Playing && _clock.Joined;
        var next = audible && _heard == _deck && _programme.Prepare(beat) && Prepared(Spare, _programme.Next);
        var before = _programme.Song;
        _programme.Advance(beat, _conductor.Level, _conductor.Wanted, !_deck.Player.Playing || next); // in silence nothing has to be read
        if (_programme.Song != before)
        {
            Log(beat, $"song {Score.Songs[before]} -> {Song}"); _changed = beat;
            if (Spare.Player.Playing) _deck = Spare;
            else if (audible) { _deck.Player.Stop(); Reconcile(); } // the music was switched on in the middle of the change
        }
        else if (audible && _programme.Mixing(beat) && !Spare.Player.Playing && Spare.Ready)
        {
            AudioServer.Lock();
            try { Spare.Player.Play((float)Math.Max(0, Position)); }
            finally { AudioServer.Unlock(); }
            TotalStarted++;
        }
        // The old voice is past the seam before the clock turns to the new one: both are then in the same round.
        if (_heard == _deck || beat < _changed + 1 || !_deck.Player.Playing) return;
        var old = _heard; _heard = _deck; Empty(old);
    }

    private void ApplyGains(double beat, float step)
    {
        for (var index = 0; index < Score.Stems.Count; index++)
        {
            var level = _conductor.Gains[index];
            Set(_deck, index, Math.Max(level * _programme.Playing(index, beat), _programme.Added(index, beat)), step);
            if (Spare.Ready) Set(Spare, index, level * _programme.Coming(index, beat), step);
        }
    }

    private static void Set(Deck deck, int index, float wanted, float step)
    {
        var gain = deck.Applied[index] < 0 ? wanted : Mathf.MoveToward(deck.Applied[index], wanted, step);
        if (gain == deck.Applied[index]) return;
        deck.Applied[index] = gain;
        deck.Stems?.SetSyncStreamVolume(index, gain <= .0001f ? Silence : Mathf.LinearToDb(gain));
    }

    private void StartSting(double beat)
    {
        if (_conductor.Cue == PartyCue.None || _playing == _conductor.Cue && _playingBeat == _conductor.CueBeat) return;
        var due = _conductor.CueBeat;
        if (_heard.Player.Playing && !_clock.Joined) return;
        if (_heard.Player.Playing && _stings.TryGetValue(_conductor.Cue, out var stream))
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
        foreach (var deck in _decks) Empty(deck);
        _sting.Stop(); _sting.Stream = null;
        foreach (var stream in _stings.Values) stream.Dispose();
        _stings.Clear();
    }
}
