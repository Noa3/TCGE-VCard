// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The catalogue key naming a phase or step, by the name a rules module publishes in <c>PlayerView.Phase</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>By name, not by game.</b> The history and the turn panel see the phase string only, and the modules' names
/// mean the same thing wherever two games share one ("Draw" is drawing, "End Phase" closes the turn). A step name
/// with a meaning of its own in one game has its own key, and <see cref="IsOwnStepName"/> keeps it from being read
/// into another game's turn.
/// </para>
/// <para>
/// <b>Unknown names stay as sent.</b> A module that adds a phase shows its English name until it gets a key here;
/// nothing is guessed. The names are the ones the modules publish today (each module's <c>Phases</c> list and
/// turn-name function); each game's names stand under its own symbol.
/// </para>
/// </remarks>
public static class PhaseLabels
{
    public static string? Key(string? raw) => raw switch
    {
        "Draw" => "match.turn.phase.draw",
        "Setup" => "match.turn.phase.setup",
        // Rule 6.2.0.1; the Reveal Phase opens each player's first turn (6.1.1.6), "Setup" is 6.1.1.
        "Start of Turn" => "match.turn.phase.vcard_start",
        "Reveal" => "match.turn.phase.vcard_reveal",
        "Turn End" => "match.turn.phase.vcard_end",
        "Main" => "match.turn.phase.vcard_main",
        _ => null,
    };

    /// <summary>
    /// Step names with a meaning of their own in one game. Another game's turn panel shows such a name as sent
    /// rather than reading that meaning into it (TurnStatusPresentationTests pins it).
    /// </summary>
    public static bool IsOwnStepName(string? raw) =>
        false;

    /// <summary>The phase in the reader's language, or the name as sent when no key knows it.</summary>
    public static string Text(string? raw, Func<string, object[], string> text) =>
        Key(raw) is { } key ? text(key, []) : raw ?? string.Empty;
}
