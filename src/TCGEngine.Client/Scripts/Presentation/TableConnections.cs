// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public enum TableLinkKind { Attack, Block, Target, Attachment }
public readonly record struct TableEndpoint(CardInstanceId? Card = null, PlayerId? Player = null);
public enum TableLinkState { Confirmed, Planned }
public readonly record struct TableLink(TableEndpoint From, TableEndpoint To, TableLinkKind Kind, TableLinkState State = TableLinkState.Confirmed);

/// <summary>Relationships already published by the server, never a targeting rule engine.</summary>
public static class TableConnections
{
    public static IReadOnlyList<TableLink> FromView(PlayerView view, LegalAction? selected = null, CardInstanceId? inspected = null, int attachmentPage = 0)
    {
        var board = view.Zones.Where(z => TableLayout.IsBoard(z.Zone.Kind)).SelectMany(z => z.Cards)
            .DistinctBy(r => r.Id).ToDictionary(r => r.Id);
        var links = new List<TableLink>();
        var conflicts = TableLayout.ConflictingBoardIdentities(view);
        var state = TableLinkState.Planned;
        void Add(TableEndpoint from, TableEndpoint to, TableLinkKind kind)
        {
            bool Exists(TableEndpoint e) => e.Card is { } c
                ? board.ContainsKey(c) && (state == TableLinkState.Planned || !conflicts.Contains(c))
                : e.Player is { } p && view.Players.Any(v => v.Id == p);
            if (Exists(from) && Exists(to) && from != to) links.Add(new(from, to, kind, state));
        }
        if (selected is not null && view.LegalActions.Any(a => ReferenceEquals(a, selected)))
        {
            var action = selected.Action;
            switch (action)
            {
                case DeclareAttackersAction attack:
                    foreach (var card in attack.Attackers) Add(new(Card: card), new(Player: attack.Defender), TableLinkKind.Attack);
                    break;
                case DeclareBlockersAction block:
                    foreach (var pair in block.Assignments) Add(new(Card: pair.Blocker), new(Card: pair.Attacker), TableLinkKind.Block);
                    break;
                case AssignCombatDamageAction damage:
                    Add(new(Card: damage.Attacker), new(Player: damage.Defender), TableLinkKind.Attack);
                    break;
                case PlayCardAction play:
                    foreach (var target in play.Targets) Add(board.ContainsKey(play.Card) ? new(Card: play.Card) : new(Player: play.Player), new(Card: target), TableLinkKind.Target);
                    break;
                case ActivateAbilityAction ability:
                    foreach (var target in ability.Targets) Add(new(Card: ability.Card), new(Card: target), TableLinkKind.Target);
                    break;
            }
        }
        // A contemplated action must not erase the server's current combat/stack relationships.
        state = TableLinkState.Confirmed;
        {
            foreach (var card in view.AllKnownCards)
            {
                if (!board.TryGetValue(card.Id, out var reference) || !reference.Revealed || !reference.IsAttacking) continue;
                // A face-down target is a place both seats see, known to its owner or to nobody; an open one must be known.
                if (card.AttackedCard is { } target && board.TryGetValue(target, out var targetRef)
                    && (!targetRef.Revealed || view.AllKnownCards.Any(known => known.Id == target)))
                    Add(new(Card: card.Id), new(Card: target), TableLinkKind.Attack);
                else if (card.AttackedCard is null && card.DefendingPlayer is { } defender)
                    Add(new(Card: card.Id), new(Player: defender), TableLinkKind.Attack);
                foreach (var blocker in card.BlockedBy) Add(new(Card: blocker), new(Card: card.Id), TableLinkKind.Block);
            }
            foreach (var entry in view.Stack)
                foreach (var target in entry.Targets.Where(t => t.Revealed))
                    Add(new(Player: entry.Controller), new(Card: target.Id), TableLinkKind.Target);
        }
        if (inspected is { } id)
        {
            var relations = AttachmentPresentation.Resolve(view, id);
            if (relations.Host is { } host) Add(new(Card: id), new(Card: host.Id), TableLinkKind.Attachment);
            foreach (var member in AttachmentPresentation.Page(relations, attachmentPage).Members)
                Add(new(Card: member.Id), new(Card: id), TableLinkKind.Attachment);
        }
        return links.Distinct().ToArray();
    }
}
