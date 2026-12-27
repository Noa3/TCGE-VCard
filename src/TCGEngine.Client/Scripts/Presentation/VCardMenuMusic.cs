// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The song of the VCard edition's menus. It plays through the entry menu, the lobby and the deck workshop, steps back
/// when a table is shown, which has its own music, and goes on where it was when the player returns.
/// </summary>
public partial class VCardMenuMusic : Node
{
    public const string Song = "res://Assets/Audio/Menu/vcard/menu.ogg";
    private const double FadeIn = 1.6, FadeOut = .9;
    private readonly AudioStreamPlayer _player = new() { Name = "Song", Bus = "Master", MaxPolyphony = 1 };
    /// <summary>By the same setting and scale as a table's music (<see cref="MatchSoundscape.PartyVolume"/>), so nothing jumps between the two.</summary>
    private float _volume;
    private float _part;
    private double _resume;
    private bool _missing;

    /// <summary>0 while a table is shown, 1 in the menus; between them while it fades.</summary>
    public float Part => _part;
    public bool Playing => _player.Playing;

    public override void _Ready()
    {
        AddChild(_player); ProcessMode = ProcessModeEnum.Always;
        _volume = MatchSoundscape.PartyVolume(ClientPreferences.Load());
        ClientPreferences.Applied += Apply;
    }

    private void Apply(ClientPreferences preferences) => _volume = MatchSoundscape.PartyVolume(preferences);

    public override void _Process(double delta)
    {
        var wanted = _volume > 0 && !MatchScreen.AnyShown;
        // A frame that took long (a table being built) must not swallow the fade.
        _part = Mathf.MoveToward(_part, wanted ? 1 : 0, (float)(Math.Min(delta, .05) / (wanted ? FadeIn : FadeOut)));
        if (_part <= 0 || _volume <= 0)
        {
            if (!_player.Playing) return;
            _resume = _player.GetPlaybackPosition(); _player.Stop();
            return;
        }
        if (!_player.Playing && !Start()) return;
        _player.VolumeDb = Mathf.LinearToDb(Math.Max(.00001f, _volume * _part * _part));
    }

    private bool Start()
    {
        if (_missing) return false;
        if (_player.Stream is null)
        {
            var song = ResourceLoader.Exists(Song) ? ResourceLoader.Load<AudioStreamOggVorbis>(Song) : null;
            if (song is null) { _missing = true; GD.PushWarning("Missing menu music: " + Song); return false; }
            song.Loop = true; song.LoopOffset = 0; _player.Stream = song;
        }
        _player.VolumeDb = -80; _player.Play((float)_resume);
        return true;
    }

    public override void _ExitTree()
    {
        ClientPreferences.Applied -= Apply;
        _player.Stop(); _player.Stream = null;
    }
}
