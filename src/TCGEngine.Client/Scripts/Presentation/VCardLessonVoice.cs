// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Reads a lesson's current text aloud, when there is a recording of it. The lesson tells it every frame what is shown
/// (<see cref="Follow"/>); a new text ends the old one, and nothing is ever said twice by itself.
/// </summary>
public partial class VCardLessonVoice : Node
{
    private const float FadeSeconds = .12f;
    /// <summary>The recordings all have one loudness (voice.py); beside the music and the cards' sounds they stand at this gain.</summary>
    private const float Level = .95f;
    private readonly AudioStreamPlayer _player = new() { Name = "Voice", Bus = "Master", MaxPolyphony = 1 };
    private string? _line;
    private bool _said, _on;
    private float _gain;
    private bool _ends;

    /// <summary>Raised when the voice begins or ends, for the music that steps back under it.</summary>
    public event Action<bool>? Spoke;
    private bool _told;

    /// <summary>Whether texts are read aloud. Scripted checks stay silent unless they ask for the voice.</summary>
    public bool On => _on;

    /// <summary>True while a text is being read.</summary>
    public bool Speaking => _player.Playing && !_ends;

    /// <summary>The recording that is or was read last, for checks.</summary>
    public string? Line => _line;

    public int Started { get; private set; }

    public override void _Ready()
    {
        AddChild(_player); ProcessMode = ProcessModeEnum.Always;
        _on = ClientPreferences.Load().LessonVoice && (!ClientPreferences.IsVisualCheck || OS.GetCmdlineUserArgs().Contains("--lesson-voice"));
    }

    public static bool Exists(string? file) => file is not null && ResourceLoader.Exists("res://" + file);

    /// <summary>Switches the voice and remembers it. On: the text that is shown is read at once.</summary>
    public void Switch(bool on)
    {
        _on = on; _said = !on;
        if (!on) End();
        var error = (ClientPreferences.Load() with { LessonVoice = on }).Save();
        if (error != Error.Ok) GD.PushWarning("[Lesson] The voice setting could not be saved: " + error);
    }

    /// <summary>Reads the text that is shown once more, from its beginning.</summary>
    public void Repeat() { if (!_on) return; _said = false; End(); }

    /// <summary>The learner does not want to wait for the end of this text.</summary>
    public void Hush() { _said = true; End(); }

    /// <param name="file">The recording of what the lesson shows now (<see cref="VCardLessonVoiceLine.File"/>), or null for nothing to say.</param>
    /// <param name="seen">Whether the learner can see that text; a text behind a shown combat or the loading curtain waits.</param>
    public void Follow(string? file, bool seen)
    {
        if (file != _line) { _line = file; _said = false; End(); }
        if (_said || !_on || !seen || file is null || _player.Playing) return;
        _said = true;
        if (!Exists(file) || ResourceLoader.Load<AudioStreamOggVorbis>("res://" + file) is not { } words) return;
        words.Loop = false; _player.Stream = words; _gain = 1; _ends = false;
        _player.VolumeDb = Mathf.LinearToDb(Level); _player.Play(); Started++;
    }

    /// <summary>
    /// True while the table should wait for the voice: a page that goes on by itself would cut its own sentence off. Never while the
    /// sound is off, because then nobody hears what would be waited for.
    /// </summary>
    public bool Holds => _on && !AudioServer.IsBusMute(0) && (Speaking || !_said && Exists(_line));

    private void End() { if (_player.Playing) _ends = true; }

    public override void _Process(double delta)
    {
        if (_ends)
        {
            // A cut in the middle of a word clicks; a tenth of a second does not.
            _gain = Mathf.MoveToward(_gain, 0, (float)delta / FadeSeconds);
            _player.VolumeDb = Mathf.LinearToDb(Math.Max(.00001f, Level * _gain));
            if (_gain <= 0) { _player.Stop(); _ends = false; }
        }
        if (Speaking == _told) return;
        _told = Speaking; Spoke?.Invoke(_told);
    }

    public override void _ExitTree() { _player.Stop(); _player.Stream = null; }
}
