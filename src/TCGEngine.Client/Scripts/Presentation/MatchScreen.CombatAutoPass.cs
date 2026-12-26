// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The pass the client sends for the player in an empty combat step (<see cref="CombatAutoPass"/>).
/// </summary>
/// <remarks>
/// <para>
/// The application decides when: a short pause after the view arrived (the game's own continue step), so the turn guide can be read.
/// This screen decides whether the moment is still the one that was seen - the same view, nothing selected, no card menu or
/// aim open, nothing under way - and sends the received pass offer through the path a click on the main button takes. The
/// rail is then locked until the server answers, so a click in the same moment cannot send a second pass.
/// </para>
/// <para>
/// Each automatic pass is written into the event history (<see cref="MatchHistory.NoteAutomaticPass"/>), where the player
/// reads what happened at the table and where the note names the setting that turns it off.
/// </para>
/// </remarks>
public partial class MatchScreen
{
    /// <summary>The player's setting: whether the client may pass for them in an empty combat step.</summary>
    public bool SkipsEmptyCombatSteps => _preferences.SkipEmptyCombatSteps;

    /// <summary>How many passes this screen sent for the player on its own; checks read it.</summary>
    public int AutomaticPasses { get; private set; }

    /// <summary>
    /// Sends the received pass of <paramref name="view"/> for the player when it is still the current view, the player is
    /// not in the middle of something, and passing is still all they could do. Returns whether it sent.
    /// </summary>
    public bool PassEmptyCombatStep(PlayerView view)
    {
        if (!ReferenceEquals(_view, view) || _sending || _pending is not null || _cardFilter is not null
            || _presence?.WaitingForReconnect == true || _tableMode && (_aim is not null || ActionRingOpen)
            || CombatAutoPass.Pass(view, _artworkGameId, _preferences.SkipEmptyCombatSteps) is not { } pass) return false;
        AutomaticPasses++;
        if (CombatAutoPass.StepKey(view.PhaseStep) is { } step) _historyPanel.NoteAutomaticPass(view, step);
        Submit(pass);
        return true;
    }
}
