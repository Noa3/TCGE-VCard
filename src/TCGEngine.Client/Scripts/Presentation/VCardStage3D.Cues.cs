// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The light of the VCard set answering the game: the stage of the seat whose turn it is is brighter, a Backstage
/// slot's dressing-room lamp is on while a VTuber waits there, and the combat moment flashes the winner's stage
/// (both on a complete tie) with beams across the floor and the World's screen.
/// </summary>
/// <remarks>
/// Read from the view by <see cref="VCardStageCues"/>; the set decides nothing. The flash and the audience's cheer after
/// it decay in the frame callback, which also carries the beat and the floor's answers; reduced motion and the lowest
/// quality stop the callback, and with it the shader motion (beams, moving heads, light sticks, LED pixels).
/// </remarks>
public partial class VCardStage3D
{
    private static readonly StringName MotionName = "motion", FlashName = "flash",
        NearTurnName = "near_turn", FlashNearName = "flash_near", FlashFarName = "flash_far",
        CheerNearName = "cheer_near", CheerFarName = "cheer_far", MirrorName = "mirror",
        LampsNearName = "lamps_near", LampsFarName = "lamps_far";
    private bool _reduced;
    private int _quality = 2;
    private bool _nearTurn = true;
    private bool _turnKnown;
    private float _flashNear, _flashFar, _flashHold, _cheerNear, _cheerFar;

    /// <summary>How long the combat moment stays at full light before it fades, in seconds.</summary>
    private const float FlashHold = .5f;
    private PlayerView? _cueView;

    /// <summary>True while the viewer's stage is lit as the one whose turn it is, for checks.</summary>
    public bool NearStageLit => _nearTurn;

    /// <summary>How many combat moments the stage has shown, and which stages the last one lit, for checks.</summary>
    public int CombatMoments { get; private set; }
    public (bool Near, bool Far) LastCombatMoment { get; private set; }

    /// <summary>Whether the lamp of a Backstage slot is on (side +1 the viewer's, -1 the opponent's), for checks.</summary>
    public bool LampLit(int side, int slot) => _lamps.TryGetValue((side, slot), out var bulbs) && ReferenceEquals(bulbs[0].MaterialOverride, _lampOn);

    public void SetState(bool reduced, int quality, bool nearPriority)
    {
        _reduced = reduced; _quality = quality;
        var motion = reduced || quality == 0 ? 0f : 1f;
        foreach (var material in new[] { _floor, _screen, _setMaterial, _topMaterial, _headMaterial, _wallMaterial }) material?.SetShaderParameter(MotionName, motion);
        _floor?.SetShaderParameter(MirrorName, quality == 0 ? 0f : 1f);
        HouseParameter(MotionName, motion);
        ApplyHouseQuality();
        ApplyWorldQuality();
        // Before the first view the stage follows the input seat, as the duel arena does.
        if (!_turnKnown) ApplyTurn(nearPriority);
        if (motion == 0)
        {
            if (_flashNear > 0 || _flashFar > 0 || _cheerNear > 0 || _cheerFar > 0) { _flashNear = _flashFar = _cheerNear = _cheerFar = 0; ApplyFlash(); }
            StillBeat(); StillAnswers();
        }
        PrepareWater();
        RestyleSigns();
        UpdateProcess();
    }

    /// <summary>True while anything on the stage may move.</summary>
    private bool Moves => !_reduced && _quality > 0 && _floor is not null;

    /// <summary>Takes the turn, the Backstage lamps and the combat moment from a view the screen applied.</summary>
    public void ApplyView(PlayerView view)
    {
        if (_floor is null || ReferenceEquals(view, _cueView)) return;
        var before = _cueView;
        _cueView = view;
        _turnKnown = true;
        ApplyStatuses(before, view);
        ApplyTurn(VCardStageCues.NearTurn(view));
        var opponent = view.Players.FirstOrDefault(player => player.Id != view.Viewer)?.Id;
        var near = VCardStageCues.BackstageTaken(view, view.Viewer);
        var far = opponent is { } foe ? VCardStageCues.BackstageTaken(view, foe) : new bool[VCardStageLayout.BackstageSlots];
        SetLamps(1, near); SetLamps(-1, far);
        _floor.SetShaderParameter(LampsNearName, Lamps(near));
        _floor.SetShaderParameter(LampsFarName, Lamps(far));

        var (flashNear, flashFar) = VCardStageCues.Combat(before, view);
        if (flashNear || flashFar)
        {
            CombatMoments++; LastCombatMoment = (flashNear, flashFar);
            // A combat the show fights out lights the winner's stage at the blow (Strike), not with the view.
            if (!_reduced && _quality > 0 && !HoldsCombat)
            {
                if (flashNear) _flashNear = _cheerNear = 1;
                if (flashFar) _flashFar = _cheerFar = 1;
                _flashHold = FlashHold;
                ApplyFlash();
            }
        }
        ReadFinale(view);
    }

    /// <summary>A VTuber has entered a live stage: it lights up for a moment and the seat's side of the audience cheers.</summary>
    public void Cheer(bool near)
    {
        if (!Moves) return;
        if (near) { _flashNear = Math.Max(_flashNear, .75f); _cheerNear = 1; } else { _flashFar = Math.Max(_flashFar, .75f); _cheerFar = 1; }
        ApplyFlash();
    }

    private void ApplyTurn(bool nearTurn)
    {
        _nearTurn = nearTurn;
        _floor?.SetShaderParameter(NearTurnName, nearTurn ? 1f : 0f);
        HouseParameter(NearTurnName, nearTurn ? 1f : 0f);
        foreach (var (piece, side) in _lit) piece.SetInstanceShaderParameter(LevelName, side > 0 == nearTurn ? 1f : RestLevel);
    }

    /// <summary>The light of a seat's set pieces while the other seat has the turn.</summary>
    private const float RestLevel = .5f;

    private void SetLamps(int side, bool[] taken)
    {
        for (var slot = 0; slot < taken.Length; slot++)
        {
            if (!_lamps.TryGetValue((side, slot), out var bulbs)) continue;
            var wanted = taken[slot] ? _lampOn : _lampOff;
            if (ReferenceEquals(bulbs[0].MaterialOverride, wanted)) continue;
            foreach (var bulb in bulbs) bulb.MaterialOverride = wanted;
        }
    }

    private static Vector4 Lamps(bool[] taken) =>
        new(taken[0] ? 1 : 0, taken[1] ? 1 : 0, taken[2] ? 1 : 0, taken[3] ? 1 : 0);

    private void ApplyFlash()
    {
        _floor?.SetShaderParameter(FlashNearName, _flashNear);
        _floor?.SetShaderParameter(FlashFarName, _flashFar);
        HouseParameter(FlashNearName, _flashNear); HouseParameter(FlashFarName, _flashFar);
        HouseParameter(CheerNearName, _cheerNear); HouseParameter(CheerFarName, _cheerFar);
        foreach (var (piece, side) in _lit) piece.SetInstanceShaderParameter(FlashName, side > 0 ? _flashNear : _flashFar);
        _screen?.SetShaderParameter(FlashName, Math.Max(_flashNear, _flashFar));
    }

    public override void _Ready() => UpdateProcess();

    public override void _Process(double delta)
    {
        if (_floor is null || !IsVisibleInTree()) return;
        // The World's look loads and changes also where nothing else moves (reduced motion, the lowest quality).
        TickWorld(delta);
        if (!Moves) return;
        _clock += delta;
        FadeFlash((float)delta);
        FollowBeat(delta);
        ShowAnswers((float)delta);
        ShowSigns((float)delta);
    }

    /// <summary>Half a second at full light, then about a second and a half to nothing; the audience goes on a little longer.</summary>
    private void FadeFlash(float delta)
    {
        if (_flashNear == 0 && _flashFar == 0 && _cheerNear == 0 && _cheerFar == 0) return;
        if (_flashHold > 0) { _flashHold -= delta; return; }
        var fade = Mathf.Exp(-2.6f * delta); var calm = Mathf.Exp(-1.1f * delta);
        static float Down(float value, float by) => value * by < .01f ? 0 : value * by;
        _flashNear = Down(_flashNear, fade); _flashFar = Down(_flashFar, fade);
        _cheerNear = Down(_cheerNear, calm); _cheerFar = Down(_cheerFar, calm);
        ApplyFlash();
    }
}
