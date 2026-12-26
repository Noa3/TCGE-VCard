// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Table mode at a table where each attacking creature may attack a player of its own (CR 802.3 - the attack multiple
/// players option of a free-for-all or Team vs. Team table of three or more; also a team's combined attack, CR 805.10b).
/// </summary>
/// <remarks>
/// <para>
/// A creature's round buttons are its received single attacks, one per opponent and one per attackable permanent an opponent
/// controls, each named for what it attacks. Unlike the one-defender table, an open draft does not hide the other
/// defenders: every creature keeps its own target, and the draft is sent as one declaration that names the player of
/// each creature (<see cref="AttackDeclarationPlan"/> with per-creature targets). A drafted creature offers exactly one way
/// back. The classic action list is untouched and keeps every received offer as a row.
/// </para>
/// <para>
/// Whether the table works this way is read from the received offers (<see cref="AttackDeclarationPlan.OffersSeveralDefenders"/>),
/// never from a list of formats; the server validates the whole declaration again.
/// </para>
/// </remarks>
public partial class MatchScreen
{
    /// <summary>Whether this view's attacks are drafted with a target per creature.</summary>
    private bool SplitAttackTable(PlayerView view) => PriorityCombatDraft(view) && AttackDeclarationPlan.OffersSeveralDefenders(view);

    /// <summary>The received single attacks of this creature, in the server's order, when the table drafts per creature.</summary>
    private LegalAction[] SplitAttackSingles(PlayerView view, CardInstanceId card) => !SplitAttackTable(view)
        ? Array.Empty<LegalAction>()
        : view.LegalActions.Where(offer => AttackDeclarationPlan.IsSingle(view, offer)
            && ((DeclareAttackersAction)offer.Action).Attackers[0] == card).ToArray();

    /// <summary>The creature's attack buttons at a per-creature table: one per target, or one way back once drafted.</summary>
    private void AddSplitAttackItems(PlayerView view, CardInstanceId card, IReadOnlyList<LegalAction> singles, List<(RingItem Item, Action Press)> result)
    {
        if (singles.Count == 0) return;
        var plan = _attackPlan is { Count: > 0 } current && current.IsCurrent(view) ? current : null;
        if (plan?.Choices.FirstOrDefault(choice => ((DeclareAttackersAction)choice.Action).Attackers[0] == card) is { } drafted)
        {
            result.Add((Item(CardActionKind.StopAttack, card, drafted, UiLocalization.Text("match.table.ring.stop_attack")),
                () => ToggleAttack(view, drafted)));
            return;
        }
        foreach (var single in singles)
        {
            var captured = single;
            result.Add((Item(CardActionKind.Attack, card, single, SplitAttackCaption(view, (DeclareAttackersAction)single.Action)),
                () => ToggleAttack(view, captured)));
        }
    }

    /// <summary>"Attack Gast", or "Attack <permanent> (Gast)" for a permanent an opponent controls.</summary>
    private string SplitAttackCaption(PlayerView view, DeclareAttackersAction single)
    {
        var (player, walker) = AttackDeclarationPlan.TargetOf(single);
        var name = view.Players.FirstOrDefault(entry => entry.Id == player)?.DisplayName ?? "";
        if (walker is not { } permanent) return UiLocalization.Text("match.table.ring.attack_player", name);
        var walkerName = _known.TryGetValue(permanent, out var known) ? known.Name : UiLocalization.Text("match.action.unknown_source");
        return UiLocalization.Text("match.table.ring.attack_walker", walkerName, name);
    }

    /// <summary>The hint while a per-creature draft attacks more than one player.</summary>
    private bool SplitAttackHint(AttackDeclarationPlan attack, Godot.Label hint)
    {
        if (attack.DefenderCount < 2) return false;
        hint.Text = UiLocalization.Text("match.table.hint.attack_split", attack.Count, attack.DefenderCount);
        return true;
    }
}
