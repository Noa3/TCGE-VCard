// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The VCard show in time with the music: once a frame the stage asks for the beat and hands it to its shaders, which
/// bounce the audience, turn the light rig, breathe the beams and drive the level bars, the screens and the rail light.
/// </summary>
/// <remarks>
/// <see cref="StageRhythm"/> smooths what the clock reports and keeps the lights from flickering; without a clock, or at
/// tempo 0, the shaders keep the stage's own calm motion. What the music does never depends on the player's hidden cards:
/// the party level is made of public facts by whoever gives the beat, and the winner's colour comes from the result.
/// </remarks>
public partial class VCardStage3D
{
    private static readonly StringName BeatName = "beat", MoodName = "mood", ShowName = "show", FinaleName = "finale";
    private readonly StageRhythm _rhythm = new();
    private ShaderMaterial[] _beatMaterials = [];
    private bool _beatShown;
    private Color _finaleTone = Colors.White;
    private bool _finaleKnown;

    /// <summary>Asked once a frame for the music's beat; null while nothing gives one.</summary>
    public Func<StageBeat>? BeatSource { get; set; }

    /// <summary>What the stage makes of the beat now, for checks.</summary>
    public StageRhythm Rhythm => _rhythm;

    private void ConnectBeat()
    {
        _beatMaterials = new[] { _floor, _setMaterial, _topMaterial, _headMaterial, _wallMaterial, _screen }.OfType<ShaderMaterial>().Concat(_houseMaterials).ToArray();
        TellBeat();
    }

    private void FollowBeat(double delta)
    {
        _rhythm.Advance(delta, BeatSource?.Invoke() ?? default);
        // At rest every value was told already.
        if (_rhythm.AtRest && _beatShown) return;
        TellBeat();
        _beatShown = _rhythm.AtRest;
    }

    private void TellBeat()
    {
        var mood = _rhythm.Mood;
        // In the flash of a combat the lights already jump once; the bass does not add to it.
        var bass = _rhythm.Bass * (1 - .8f * Math.Max(_flashNear, _flashFar)) * (1 - _finaleDark);
        Variant beat = new Vector4((float)_rhythm.Position, _rhythm.Lead, bass, _rhythm.Energy);
        Variant dance = new Vector4(mood.Sticks, mood.Hop, mood.Swing, mood.Colour);
        // The finale of the show darkens the house and gives the beams and screens to the winner, over what the music says.
        Variant show = new Vector4(Math.Max(mood.Beams, _finaleBeams), mood.House * (1 - .85f * _finaleDark), mood.Focus, mood.Whole);
        Variant finale = new Vector4(_finaleTone.R, _finaleTone.G, _finaleTone.B, _finaleKnown ? Math.Max(mood.Finale, _finaleTaken) : 0);
        foreach (var material in _beatMaterials)
        {
            material.SetShaderParameter(BeatName, beat); material.SetShaderParameter(MoodName, dance);
            material.SetShaderParameter(ShowName, show); material.SetShaderParameter(FinaleName, finale);
        }
    }

    /// <summary>The finale wears the winner's colour; a draw keeps both.</summary>
    private void ReadFinale(PlayerView view)
    {
        var side = VCardStageCues.WinnerSide(view);
        _finaleKnown = side != 0;
        if (side != 0) _finaleTone = (side > 0 ? _near : _far).SrgbToLinear();
    }

    /// <summary>Motion was switched off: the calm stage, standing.</summary>
    private void StillBeat()
    {
        _rhythm.Reset(); TellBeat(); _beatShown = true;
    }

    private void ForgetBeat() { _beatMaterials = []; _beatShown = false; }
}
