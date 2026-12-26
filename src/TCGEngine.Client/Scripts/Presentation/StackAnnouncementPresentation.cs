// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Formats only a current server-published instruction, never rules text or private card details.</summary>
public static class StackAnnouncementPresentation
{
    public static string DrawLabel(PlayerView view, StackView item, Func<string, object[], string> text)
    {
        ArgumentNullException.ThrowIfNull(view); ArgumentNullException.ThrowIfNull(item); ArgumentNullException.ThrowIfNull(text);
        if (item.AnnouncedDraw is null || item.Id.Value <= 0 || view.Stack is null || view.Players is null
            || view.Stack.Count(row => row.Id == item.Id) != 1 || !view.Stack.Any(row => ReferenceEquals(row, item))) return "";
        var draw = item.AnnouncedDraw;
        var players = view.Players.Where(player => player.Id == draw.Player).Take(2).ToArray();
        if (draw.Count <= 0 || !draw.Player.IsValid || players.Length != 1 || players[0].HasLost
            || string.IsNullOrWhiteSpace(players[0].DisplayName)) return text("match.stack.draw_unavailable", []);
        return text("match.stack.announced_draw", [players[0].DisplayName, draw.Player.Value, draw.Count]);
    }
}
