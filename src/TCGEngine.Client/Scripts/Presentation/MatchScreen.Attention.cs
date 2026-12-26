// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private bool _attentionAudioSuppressed;
    private AudioStreamWav? _attentionStream;

    internal void NotifyOwnTurn(PlayerView? previous, PlayerView current, ClientPreferences preferences)
    {
        // A recording's turns are history, not a call to act.
        if (_replayMode || !preferences.TurnNotifications || !TurnAttentionPolicy.ShouldNotify(previous, current)) return;
        var windowId = GetWindow().GetWindowId();
        if (!DisplayServer.WindowIsFocused(windowId)) DisplayServer.WindowRequestAttention(windowId);
        if (_attentionAudioSuppressed || preferences.Muted || preferences.Volume <= 0 || preferences.EffectsVolume <= 0) return;
        var player = GetNode<AudioStreamPlayer>("TurnAttentionSound");
        if (player.Stream is null)
        {
            const int rate = 22050;
            var data = new byte[rate / 3 * 2];
            for (var i = 0; i < data.Length / 2; i++)
            {
                var t = (double)i / rate;
                var frequency = t < .15 ? 660 : 880;
                var envelope = Math.Sin(Math.PI * i / (data.Length / 2));
                var sample = (short)(Math.Sin(t * 2 * Math.PI * frequency) * 5000 * envelope);
                data[2 * i] = (byte)sample; data[2 * i + 1] = (byte)(sample >> 8);
            }
            _attentionStream?.Dispose();
            _attentionStream = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Data = data };
            player.Stream = _attentionStream;
        }
        player.VolumeDb = Mathf.LinearToDb(Math.Clamp(preferences.EffectsVolume, .0001f, 1));
        player.Play();
    }

    private void ReleaseAttentionAudio()
    {
        var stream = _attentionStream; _attentionStream = null;
        if (stream is null) return;
        var player = GetNodeOrNull<AudioStreamPlayer>("TurnAttentionSound");
        if (player is not null && ReferenceEquals(player.Stream, stream))
        {
            player.Stop(); player.Stream = null;
        }
        stream.Dispose();
    }
}
