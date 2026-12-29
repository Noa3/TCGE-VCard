// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private const string AttentionSound = "res://Assets/Audio/Shared/turn.wav";
    private bool _attentionAudioSuppressed;
    private AudioStream? _attentionStream;

    /// <summary>Whether the player has this window in front of them; replaced in checks.</summary>
    internal Func<bool>? TableIsWatched { get; set; }

    /// <summary>
    /// Calls the player: the task bar when the window is not in front, and a sound when the own turn begins. A question or
    /// priority is on the screen anyway, so it is only heard by somebody who is looking at another window.
    /// </summary>
    internal void NotifyOwnTurn(PlayerView? previous, PlayerView current, ClientPreferences preferences)
    {
        // A recording's turns are history, not a call to act.
        if (_replayMode || !preferences.TurnNotifications || !TurnAttentionPolicy.ShouldNotify(previous, current)) return;
        var windowId = GetWindow().GetWindowId();
        var watched = TableIsWatched?.Invoke() ?? DisplayServer.WindowIsFocused(windowId);
        if (!watched) DisplayServer.WindowRequestAttention(windowId);
        if (watched && !TurnAttentionPolicy.OwnTurnBegins(previous, current)) return;
        if (_attentionAudioSuppressed || preferences.Muted || preferences.Volume <= 0 || preferences.EffectsVolume <= 0) return;
        // The turn is announced when the last combat has been shown, and called out together with that.
        if (VCardShowPlaying) { AfterVCardShow(() => { if (IsInsideTree() && _view is { Outcome: null } now && now.ActivePlayer == now.Viewer) PlayAttention(preferences); }); return; }
        PlayAttention(preferences);
    }

    private void PlayAttention(ClientPreferences preferences)
    {
        if (_attentionAudioSuppressed) return;
        var player = GetNode<AudioStreamPlayer>("TurnAttentionSound");
        if (player.Stream is null)
        {
            _attentionStream?.Dispose();
            // This screen's own copy: another match may still be using the cached one when this one disposes of it.
            _attentionStream = ResourceLoader.Load<AudioStream>(MatchAudio.Preferred(_audio.Bank + "/turn.wav", AttentionSound), cacheMode: ResourceLoader.CacheMode.Ignore);
            player.Stream = _attentionStream;
        }
        player.VolumeDb = MatchAudio.VoiceLevel(preferences.EffectsVolume);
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
