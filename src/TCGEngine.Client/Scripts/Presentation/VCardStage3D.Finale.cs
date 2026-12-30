// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The VCard set's part in the show of a point and of the match's end: the winner's stage floods with its colour at the
/// blow and a shock runs through the water, and in the finale the house goes dark round the winner, whose colour takes the
/// beams, the heads, the audience and the screens.
/// </summary>
/// <remarks>
/// Only shader values change; nothing is built. The show (<see cref="VCardShowLayer"/>) drives the finale's two values once a
/// frame while it plays and sets them back to zero when it ends, so a skipped show leaves the stage as the music has it.
/// </remarks>
public partial class VCardStage3D
{
    private float _finaleDark, _finaleBeams, _finaleTaken;

    /// <summary>
    /// The screen shows the combat of the views it applies: the flash of a combat waits for <see cref="Strike"/>. Set by the
    /// screen before every view.
    /// </summary>
    public bool HoldsCombat { get; set; }

    /// <summary>How many blows the stage has answered, and the last winner, for checks.</summary>
    public int Strikes { get; private set; }
    public int LastStrike { get; private set; }

    /// <summary>The graphics level the stage is drawn at.</summary>
    public int Quality => _quality;

    /// <summary>How dark the house is for the finale now (0 none, 1 all but the winner), for checks.</summary>
    public float FinaleDark => _finaleDark;

    /// <summary>
    /// The blow of a combat the show fought out: the winner's stage floods with its colour (both on a tie), its side of the
    /// house cheers and a shock runs through the water. <paramref name="last"/> hits harder.
    /// </summary>
    /// <param name="winner">+1 the viewer, -1 the opponent, 0 a complete tie.</param>
    public void Strike(int winner, bool last)
    {
        Strikes++; LastStrike = winner;
        if (!Moves) return;
        if (winner >= 0) _flashNear = _cheerNear = 1;
        if (winner <= 0) _flashFar = _cheerFar = 1;
        _flashHold = last ? FlashHold * 2.4f : FlashHold;
        ApplyFlash();
        Blow(winner, last ? 1.5f : 1.15f);
        if (winner != 0) Point(winner > 0, afterClash: false);
    }

    /// <summary>
    /// The finale: <paramref name="dark"/> takes the light from the house, <paramref name="taken"/> gives beams, heads, audience
    /// and screens the winner's colour. The loser's half rests as in the other seat's turn. Zero for both ends it.
    /// </summary>
    public void Finale(int winner, float dark, float taken)
    {
        if (_floor is null) return;
        dark = Mathf.Clamp(dark, 0, 1); taken = Mathf.Clamp(taken, 0, 1);
        if (Mathf.IsEqualApprox(dark, _finaleDark) && Mathf.IsEqualApprox(taken, _finaleTaken)) return;
        var ending = dark == 0 && taken == 0;
        if (winner != 0 && !ending)
        {
            _finaleTone = (winner > 0 ? _near : _far).SrgbToLinear(); _finaleKnown = true;
            if (_nearTurn != winner > 0) ApplyTurn(winner > 0);
        }
        else if (ending && _cueView is { } view) { ApplyTurn(VCardStageCues.NearTurn(view)); ReadFinale(view); }
        _finaleDark = dark; _finaleTaken = taken; _finaleBeams = taken;
        // The beat stands still where nothing moves; the values are told here then.
        TellBeat(); _beatShown = false;
    }
}
