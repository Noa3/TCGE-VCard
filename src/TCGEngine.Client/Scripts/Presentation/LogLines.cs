// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using System.Text.RegularExpressions;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// A line of the match log as a player may read it, before it is translated: some rules name a player by the match's own
/// number ("P1 tosses for ..."), which says nothing to anybody at the table. After "seat" the number is the seat's own name and stays.
/// </summary>
/// <remarks>The log itself stays as the rules wrote it, because stored matches are compared with it. Godot-free.</remarks>
public static partial class LogLines
{
    public static string Readable(PlayerView view, string line)
    {
        ArgumentNullException.ThrowIfNull(view); ArgumentNullException.ThrowIfNull(line);
        var named = Number().Replace(line, match => int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            && view.Players.FirstOrDefault(player => player.Id.Value == number)?.DisplayName is { Length: > 0 } name ? name : match.Value);
        // The reason of a throw is a sentence of the card with its own full stop: "for Crit: +1 PL to a VT.: heads."
        return Reason().Replace(named, "$1");
    }

    [GeneratedRegex(@"(?<!\bseat )\bP(\d{1,2})\b", RegexOptions.CultureInvariant)]
    private static partial Regex Number();

    [GeneratedRegex(@"\.(: (?:heads|tails)\.)$", RegexOptions.CultureInvariant)]
    private static partial Regex Reason();
}
