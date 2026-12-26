// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public sealed record AttachmentRelations(CardView? Host, IReadOnlyList<CardView> Members);
public sealed record AttachmentPage(int Index, int PageCount, int TotalMembers, IReadOnlyList<CardView> Members)
{
    public bool HasPrevious => Index > 0;
    public bool HasNext => Index + 1 < PageCount;
}

/// <summary>Describes supplied links from the current filtered view; never infers attachment rules.</summary>
public static class AttachmentPresentation
{
    public const int PageSize = 8;

    public static AttachmentPage Page(AttachmentRelations relations, int requestedPage)
    {
        var count = relations.Members.Count;
        if (count == 0) return new(0, 0, 0, Array.Empty<CardView>());
        var last = (count - 1) / PageSize;
        var index = Math.Clamp(requestedPage, 0, last);
        return new(index, last + 1, count, relations.Members.Skip(index * PageSize).Take(PageSize).ToArray());
    }

    private static Dictionary<CardInstanceId, CardView> DisclosedBattlefieldCards(PlayerView view)
    {
        var disclosed = CardDamageTracker.DisclosedCards(view);
        var battlefield = view.Zones.Where(zone => zone.Zone.Kind == ZoneKind.Battlefield)
            .SelectMany(zone => zone.Cards).Select(card => card.Id).ToHashSet();
        return view.AllKnownCards.Where(card => disclosed.Contains(card.Id) && battlefield.Contains(card.Id))
            .GroupBy(card => card.Id).Where(group => group.Count() == 1).ToDictionary(group => group.Key, group => group.Single());
    }

    public static AttachmentRelations Resolve(PlayerView view, CardInstanceId selected)
    {
        var cards = DisclosedBattlefieldCards(view);
        if (!cards.TryGetValue(selected, out var current)) return new(null, Array.Empty<CardView>());
        var target = current.AttachedTo is { } host && host != selected && cards.TryGetValue(host, out var candidate) ? candidate : null;
        var members = cards.Values.Where(card => card.Id != selected && card.AttachedTo == selected)
            .OrderBy(card => card.Id.Value).ToArray();
        return new(target, members);
    }

    public static IReadOnlyList<CardRefView> OrderSector(PlayerView view, IReadOnlyList<CardRefView> sector)
    {
        var items = sector.ToArray();
        if (items.Length < 2 || items.Select(card => card.Id).Distinct().Count() != items.Length) return items;
        var references = items.ToDictionary(card => card.Id);
        var cards = DisclosedBattlefieldCards(view);
        var parents = new Dictionary<CardInstanceId, CardInstanceId>();
        foreach (var reference in items)
            if (reference.Revealed && cards.TryGetValue(reference.Id, out var card) && card.AttachedTo is { } host
                && host != card.Id && references.TryGetValue(host, out var hostReference) && hostReference.Revealed
                && cards.TryGetValue(host, out var target) && card.Controller is { } controller && target.Controller == controller)
                parents.Add(card.Id, host);
        if (parents.Count == 0) return items;
        var roots = new Dictionary<CardInstanceId, CardInstanceId>();
        foreach (var reference in items)
        {
            var current = reference.Id;
            var path = new List<CardInstanceId>();
            var seen = new HashSet<CardInstanceId>();
            while (!roots.ContainsKey(current) && parents.TryGetValue(current, out var next))
            {
                // A malformed cycle cannot choose an arbitrary grouping host or recurse forever.
                if (!seen.Add(current)) return items;
                path.Add(current); current = next;
            }
            var root = roots.TryGetValue(current, out var knownRoot) ? knownRoot : current;
            roots[current] = root;
            foreach (var id in path) roots[id] = root;
        }
        var ordered = new List<CardRefView>(items.Length);
        foreach (var group in items.GroupBy(card => roots[card.Id]))
        {
            ordered.Add(references[group.Key]);
            ordered.AddRange(group.Where(card => card.Id != group.Key));
        }
        return ordered;
    }

    public static string Describe(PlayerView view, CardInstanceId selected, Func<string, object[], string> text)
    {
        var relations = Resolve(view, selected);
        var lines = new List<string>();
        if (relations.Host is { } target)
            lines.Add(text("match.attachments.host", new object[] { target.Name }));
        var members = relations.Members;
        if (members.Count > 0)
        {
            lines.Add(text("match.attachments.heading", new object[] { members.Count }));
            foreach (var member in members.Take(PageSize))
            {
                var controllers = view.Players.Where(player => player.Id == member.Controller).ToArray();
                var controller = controllers.Length == 1 ? controllers[0].DisplayName
                    : text("match.attachments.unknown_controller", Array.Empty<object>());
                lines.Add(text("match.attachments.member", new object[] { member.Name, controller }));
            }
            if (members.Count > PageSize)
                lines.Add(text("match.attachments.more", new object[] { members.Count - PageSize }));
        }
        return lines.Count == 0 ? string.Empty : "\n\n" + string.Join("\n", lines);
    }
}
