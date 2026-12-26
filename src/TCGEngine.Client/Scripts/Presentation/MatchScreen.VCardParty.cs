// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>The match screen's side of the VCard music: it tells the music how far the match has come, and the stage where the beat is.</summary>
public partial class MatchScreen
{
    /// <summary>
    /// Passes a view's level and event on. The end of a match is a new beginning for the table's effects but not for the
    /// music, which ends the show itself; only a first view, a rejoin or a jump in a replay starts it without a sting.
    /// </summary>
    private void ApplyVCardParty(PlayerView? previous, PlayerView view, bool baselinePending)
    {
        if (_presentation != MatchPresentationProfile.VCard) return;
        var before = baselinePending || previous?.Viewer != view.Viewer || view.TurnNumber < previous.TurnNumber ? null : previous;
        _soundscape.GiveParty(PartyLevels.Read(before, view, VCardPointsToWin, VCardFormat.ByName(_gameFormat)?.TurnsPerRound), before is null);
        if (_world.VCardStage is { BeatSource: null } stage) stage.BeatSource = () => _soundscape.Beat;
    }

    /// <summary>
    /// Gives the running music to a new owner, on its way to the result screen; null when none runs. The result can arrive before this screen was shown
    /// the last view; then the music hears of the end here.
    /// </summary>
    internal VCardPartyMusic? HandOverParty(PlayerView final, Godot.Node owner)
    {
        if (_soundscape.Party is null) return null;
        if (!ReferenceEquals(_view, final)) ApplyVCardParty(_view, final, false);
        return _soundscape.HandOverParty(owner);
    }
}
