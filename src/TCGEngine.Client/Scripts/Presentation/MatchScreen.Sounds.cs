// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Card sounds at the moment the picture shows them. The view that brings a card arrives before the card has flown to its
/// place, before it has turned over and before a combat has been fought out on the screen: such a sound waits for its picture.
/// </summary>
/// <remarks>Without movement there is nothing to wait for, and <see cref="MatchAudio.Apply"/> plays the sound with the view.</remarks>
public partial class MatchScreen
{
    /// <summary>Cards that came onto the table with the view being applied.</summary>
    private readonly HashSet<CardInstanceId> _arrivals = new();
    /// <summary>Those of them that are still in the air.</summary>
    private readonly HashSet<CardInstanceId> _soundsInFlight = new();
    /// <summary>Cards that are about to turn face up.</summary>
    private readonly HashSet<CardInstanceId> _soundsTurning = new();

    /// <summary>Before the flights start, so that each can carry its sound.</summary>
    private void ReadArrivals(PublicPresentationDelta changes)
    {
        _arrivals.Clear();
        if (changes.IsBaseline) { _soundsInFlight.Clear(); _soundsTurning.Clear(); return; }
        _soundsTurning.RemoveWhere(id => !_cards.ContainsKey(id));
        _arrivals.UnionWith(changes.Cards.Where(cue => cue.Kind == BoardCueKind.Arrival).Select(cue => cue.Card));
        // On the live stage a card that is laid face down is seen by both players, so both hear it.
        _arrivals.UnionWith(_stageLandings.Keys);
    }

    /// <summary>After the flights have started: plays what no movement carries.</summary>
    private void PlayCardSounds(PlayerView view, PublicPresentationDelta changes)
    {
        _audio.Apply(view, changes, _presentation, cue => cue.Card is { } card && cue.Kind switch
        {
            MatchSoundKind.Arrival => _soundsInFlight.Contains(card),
            MatchSoundKind.Reveal => _soundsTurning.Contains(card),
            _ => false,
        });
        if (!changes.IsBaseline && _arrivals.Any(id => _stageLandings.ContainsKey(id) && !_soundsInFlight.Contains(id))) _audio.PlayNow(new(MatchSoundKind.Arrival));
    }

    /// <summary>A card touches the table at the end of its flight.</summary>
    private void SoundLanding(CardInstanceId id)
    {
        if (!_soundsInFlight.Remove(id) || !IsInsideTree() || _view is not { Outcome: null }) return;
        _audio.PlayNow(new(MatchSoundKind.Arrival));
    }

    /// <summary>A card falls face up.</summary>
    private void SoundTurning(CardInstanceId id)
    {
        if (!_soundsTurning.Remove(id) || !IsInsideTree() || _view is not { Outcome: null }) return;
        _audio.PlayNow(new(MatchSoundKind.Reveal));
    }
}
