// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The match screen as a replay shows it: recorded views only, with nothing offered, sent or conceded.
/// </summary>
/// <remarks>
/// <b>Beside the live screen, not instead of it.</b> Everything here is off until <see cref="ReplayMode"/> is set, so a
/// live match and every check that drives one keep exactly the paths they had. The views a replay applies carry no
/// offers or questions (<see cref="ReplayTimeline"/> removes them); this part makes the rest of the screen agree.
/// </remarks>
public partial class MatchScreen
{
    private bool _replayMode;
    private Control? _replayControls;

    /// <summary>
    /// True while the screen shows a recording: the side rail holds the replay's own controls instead of the action
    /// list and the main button, the menu offers no concession and a seat's turn raises no alert.
    /// </summary>
    public bool ReplayMode
    {
        get => _replayMode;
        set
        {
            if (_replayMode == value) return;
            _replayMode = value;
            if (IsNodeReady()) BuildActions();
        }
    }

    /// <summary>Puts the replay's controls into the side rail, right below the turn banner.</summary>
    public void AttachReplayControls(Control controls)
    {
        ArgumentNullException.ThrowIfNull(controls);
        var rail = GetNode<VBoxContainer>("Rail/Content");
        if (_replayControls is { } old && old != controls && IsInstanceValid(old)) old.QueueFree();
        _replayControls = controls;
        if (controls.GetParent() is null) rail.AddChild(controls);
        rail.MoveChild(controls, rail.GetNode<Control>("Turn").GetIndex() + 1);
    }

    /// <summary>
    /// Makes the next applied view a fresh start. A jump in a recording is not a played move, so nothing arrives,
    /// leaves or takes damage on the way, and the event history starts again at the new position.
    /// </summary>
    public void ResetForSeek()
    {
        if (!_replayMode) throw new InvalidOperationException("Only a replay jumps between positions.");
        CloseAltZoom();
        _historyPanel?.Clear();
        _cardEvents?.Clear();
        _publicDepartures?.Clear();
        _tabletopZones?.ClearPilePulses();
        _combatMotion?.Clear();
        _damage?.Clear();
        _lifeGains?.Clear();
        _playerDamage?.Clear();
        _flights?.Finish();
        _eventBaselinePending = true;
        _view = null;
    }

    /// <summary>The replay's rail: no actions, no main button, no decision summary; plaques that describe the table stay.</summary>
    private void BuildReplayRail()
    {
        Empty(_actions);
        foreach (var path in ReplayHiddenRailParts)
            GetNode<Control>(path).Visible = false;
        _primary.Disabled = true;
    }

    private static readonly string[] ReplayHiddenRailParts =
    [
        "Rail/Content/Buttons", "Rail/Content/Scroll", "Rail/Content/PairedTargetSlots",
        "Rail/Content/DecisionSelectionSummary", "Rail/Content/DecisionSelectionProgress", "Rail/Content/Hint",
    ];
}
