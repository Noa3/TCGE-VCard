// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Scene-owned, bounded one-shot audio. No queues, rule inference or private-card inputs.</summary>
public partial class MatchAudio : Node
{
    private sealed class Voice
    {
        public AudioStreamPlayer Player = null!;
        public MatchSoundCue Cue;
    }
    private readonly List<Voice> _voices = new();
    /// <summary>One sound, or several of a kind that take turns, so that ten cards in a row do not make the same noise ten times.</summary>
    private readonly Dictionary<MatchSoundKind, AudioStream[]> _streams = new();
    private readonly Dictionary<MatchSoundKind, int> _turn = new();
    private const int LargestVariant = 4;
    internal const string StudioFolder = "res://Assets/Audio/Studio/";
    private readonly Dictionary<MatchSoundKind, ulong> _next = new();
    private readonly HashSet<MatchSoundKind> _missing = new();
    private string _bank = "neutral";
    private float _level = .7f;
    private bool _muted, _suppressed;
    private static readonly MatchSoundKind[] WarmOrder =
        [MatchSoundKind.Arrival, MatchSoundKind.Reveal, MatchSoundKind.Stack, MatchSoundKind.Attack, MatchSoundKind.Block,
         MatchSoundKind.CoinToss, MatchSoundKind.CoinLand, MatchSoundKind.CoinCrit, MatchSoundKind.CoinMiss];
    private int _warmIndex;
    public int ActiveCount => _voices.Count(v => v.Player.Playing);
    public int TotalStarted { get; private set; }
    /// <summary>Every sound the moment it starts, for checks.</summary>
    internal event Action<MatchSoundCue>? Heard;
    public const int VoiceLimit = 4;
    /// <summary>Milliseconds between two sounds of a kind: cards that land together sound like one.</summary>
    private const ulong Apart = 180;
    public string Bank => _bank;

    public override void _Ready()
    {
        for (var i = 0; i < VoiceLimit; i++)
        {
            var player = new AudioStreamPlayer { Name = "Voice" + i, MaxPolyphony = 1, Bus = "Master", VolumeDb = -12 };
            AddChild(player); _voices.Add(new Voice { Player = player });
        }
        ScheduleWarmup();
    }
    private void ScheduleWarmup() => SetProcess(!_muted && !_suppressed && _warmIndex < WarmOrder.Length);

    public override void _Process(double delta)
    {
        // Warm only this table's local cues, one per frame. A cue can still play on demand.
        if (!_muted && !_suppressed && _warmIndex < WarmOrder.Length) Streams(WarmOrder[_warmIndex++]);
        ScheduleWarmup();
    }
    public void SetProfile(MatchPresentationProfile profile)
    {
        if (_bank == profile.SoundBank) return;
        ReleaseStreams(); _bank = profile.SoundBank; _missing.Clear();
        _warmIndex = 0; ScheduleWarmup();
    }
    public void SetPreferences(ClientPreferences preferences)
    {
        _level = float.IsFinite(preferences.EffectsVolume) ? Math.Clamp(preferences.EffectsVolume, 0, 1) : .7f;
        _muted = preferences.Muted || !float.IsFinite(preferences.Volume) || preferences.Volume <= 0 || _level <= 0;
        foreach (var voice in _voices) voice.Player.VolumeDb = VoiceLevel(_level);
        if (_muted) Stop();
        ScheduleWarmup();
    }
    /// <summary>The volume of every single sound of a match at an effects setting (0 to 1), so none stands out of the others.</summary>
    public static float VoiceLevel(float effects) => -12 + Mathf.LinearToDb(Math.Clamp(effects, .0001f, 1));
    public void Suppress() { _suppressed = true; Stop(); ScheduleWarmup(); }
    public void Stop()
    {
        foreach (var voice in _voices) voice.Player.Stop();
        _next.Clear();
    }
    /// <param name="withPicture">True for a cue whose moment the picture brings later, through <see cref="PlayNow"/>.</param>
    public void Apply(PlayerView view, PublicPresentationDelta delta, MatchPresentationProfile profile, Func<MatchSoundCue, bool>? withPicture = null)
    {
        SetProfile(profile);
        foreach (var voice in _voices)
            if (voice.Player.Playing && !MatchSoundCues.StillPublic(voice.Cue, view)) voice.Player.Stop();
        if (delta.IsBaseline) { Stop(); return; }
        if (_muted || _suppressed || view.Outcome is not null) return;
        var now = Time.GetTicksMsec();
        foreach (var cue in MatchSoundCues.Select(delta))
        {
            if (withPicture?.Invoke(cue) == true || !MatchSoundCues.StillPublic(cue, view) || now < _next.GetValueOrDefault(cue.Kind)) continue;
            var voice = _voices.FirstOrDefault(v => !v.Player.Playing);
            // A confirmed block or attack can displace a cosmetic cue, never the reverse.
            if (voice is null && cue.Kind is (MatchSoundKind.Block or MatchSoundKind.Attack))
                voice = _voices.FirstOrDefault(v => v.Cue.Kind is MatchSoundKind.Arrival or MatchSoundKind.Reveal or MatchSoundKind.Stack);
            if (voice is null) continue;
            var stream = Stream(cue.Kind);
            if (stream is null) continue;
            if (voice.Player.Playing) voice.Player.Stop();
            voice.Cue = cue; voice.Player.Stream = stream;
            // Local variation only; keep the timing and pitch of combat cues stable. A table's own sounds are tuned to its music.
            voice.Player.PitchScale =
                _bank != VCardPartyMusic.Bank &&
                cue.Kind is MatchSoundKind.Arrival or MatchSoundKind.Reveal
                ? 0.98f + System.Random.Shared.NextSingle() * 0.04f : 1f;
            voice.Player.Play();
            _next[cue.Kind] = now + Apart; TotalStarted++; Heard?.Invoke(cue);
        }
    }
    /// <summary>A sound whose moment the picture decides, not the view that brought it.</summary>
    public void PlayNow(MatchSoundCue cue)
    {
        var now = Time.GetTicksMsec();
        var kind = Streams(cue.Kind) is null && MatchSoundCues.Fallback(cue.Kind) is { } other ? other : cue.Kind;
        if (_muted || _suppressed || now < _next.GetValueOrDefault(kind)) return;
        var voice = _voices.FirstOrDefault(v => !v.Player.Playing);
        // Several coins fill every voice; the answer to the throw displaces the oldest of them.
        if (voice is null && cue.Kind is MatchSoundKind.CoinCrit or MatchSoundKind.CoinMiss)
            voice = _voices.Where(v => v.Cue.Kind is MatchSoundKind.CoinToss or MatchSoundKind.CoinLand).MaxBy(v => v.Player.GetPlaybackPosition());
        if (voice is null || Stream(kind) is not { } stream) return;
        _next[kind] = now + Apart;
        voice.Cue = cue; voice.Player.Stream = stream; voice.Player.PitchScale = 1; voice.Player.Play();
        TotalStarted++; Heard?.Invoke(cue);
    }

    /// <summary>A studio's sound where this build has it, otherwise the repository's own.</summary>
    internal static string Preferred(string studioFile, string own) => ResourceLoader.Exists(StudioFolder + studioFile) ? StudioFolder + studioFile : own;

    private AudioStream? Stream(MatchSoundKind kind)
    {
        if (Streams(kind) is not { } streams) return null;
        var turn = _turn.GetValueOrDefault(kind); _turn[kind] = (turn + 1) % streams.Length;
        return streams[turn];
    }

    /// <summary>The bank's file for a kind and its further ones, <c>arrival.wav</c>, <c>arrival-2.wav</c> and so on.</summary>
    private AudioStream[]? Streams(MatchSoundKind kind)
    {
        if (_streams.TryGetValue(kind, out var streams)) return streams;
        if (_missing.Contains(kind)) return null;
        var file = $"{_bank}/{MatchSoundCues.FileName(kind)}.wav";
        // Sounds from a studio's library may be played by the game but not handed out as files: a build that has them
        // prefers them, the repository's own sounds stand in everywhere else.
        var path = Preferred(file, "res://Assets/Audio/" + file);
        if (!ResourceLoader.Exists(path))
        {
            _missing.Add(kind);
            if (!MatchSoundCues.IsCoin(kind)) GD.PushWarning("Missing presentation audio: " + path);
            return null;
        }
        // A different match may overlap this one: never dispose its cached stream wrapper.
        var first = ResourceLoader.Load<AudioStream>(path, cacheMode:ResourceLoader.CacheMode.Ignore);
        if (first is null) { _missing.Add(kind); return null; }
        var found = new List<AudioStream> { first };
        for (var variant = 2; variant <= LargestVariant; variant++)
        {
            var other = path[..^4] + "-" + variant + ".wav";
            if (!ResourceLoader.Exists(other) || ResourceLoader.Load<AudioStream>(other, cacheMode:ResourceLoader.CacheMode.Ignore) is not { } more) break;
            found.Add(more);
        }
        streams = found.ToArray(); _streams.Add(kind, streams); return streams;
    }
    private void ReleaseStreams()
    {
        Stop();
        foreach (var voice in _voices) voice.Player.Stream = null;
        foreach (var streams in _streams.Values) foreach (var stream in streams) stream.Dispose();
        _streams.Clear(); _turn.Clear();
    }
    public override void _ExitTree() => ReleaseStreams();
}
