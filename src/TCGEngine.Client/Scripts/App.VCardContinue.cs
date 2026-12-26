// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Presentation;
using TCGEngine.Core;

namespace TCGEngine.Client;

public partial class App
{
    private PlayerView? _forcedMomentView;

    /// <summary>
    /// Answers, after a short pause, a moment that leaves the player nothing to decide: a VCard phase that offers only
    /// "continue" (<see cref="VCardPhaseAutomation"/>), and an empty combat step of a game that has them, in which passing
    /// is all the player could do, while the player's setting asks for it (<see cref="CombatAutoPass"/>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// The pause lets the phase banner be seen. The offer is sent only if no newer view arrived meanwhile, so a view that
    /// changed under the timer (the server moved on, the player left) sends nothing.
    /// </para>
    /// <para>
    /// The combat pass goes through the screen (<see cref="MatchScreen.PassEmptyCombatStep"/>): it checks the moment once
    /// more, sends nothing while the player has something selected or a command of the same view is under way, and locks
    /// the rail until the server answers. Scripted <c>--visual-check</c> runs keep sending every pass themselves unless
    /// they ask for the automatic one with <c>--combat-auto-pass</c>, so the checks written before it still see exactly
    /// the commands they send.
    /// </para>
    /// </remarks>
    private void ContinueEmptyVCardPhase(PlayerView view)
    {
        _forcedMomentView = view;
        if (VCardPhaseAutomation.ForcedContinue(view, _model.Room.GameId) is { } offer)
        {
            GetTree().CreateTimer(.4).Timeout += () =>
            {
                // The timer outlives a freed application: test the object before asking it anything.
                if (!IsInstanceValid(this) || !ReferenceEquals(_forcedMomentView, view) || !IsInsideTree() || _matchScreen is null) return;
                _forcedMomentView = null;
                Aktion(offer.Action);
            };
            return;
        }
        if (_matchScreen is not { } screen || IsVisualCheck && !OS.GetCmdlineUserArgs().Contains("--combat-auto-pass")
            || CombatAutoPass.Pass(view, _model.Room.GameId, screen.SkipsEmptyCombatSteps) is null) return;
        GetTree().CreateTimer(.4).Timeout += () =>
        {
            if (!IsInstanceValid(this) || !ReferenceEquals(_forcedMomentView, view) || !IsInsideTree() || !ReferenceEquals(_matchScreen, screen)
                || !IsInstanceValid(screen) || screen.IsQueuedForDeletion()
                || _pendingMatchGameplay is { } sent && ReferenceEquals(sent.View, view)) return;
            if (screen.PassEmptyCombatStep(view)) _forcedMomentView = null;
        };
    }
}
