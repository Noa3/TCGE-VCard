// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text;
using System.Text.RegularExpressions;

namespace TCGEngine.Client.Presentation;

/// <summary>The format line of a deck text: the one a room compares with its own format.</summary>
public static partial class DeckFormatLine
{
    [GeneratedRegex("^FORMAT:[^\\r\\n]*", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex Line();

    /// <summary>The same deck text under another format name; a text that names none gets the line first.</summary>
    public static string With(string text, string formatName)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentException.ThrowIfNullOrWhiteSpace(formatName);
        var line = Line();
        return line.IsMatch(text) ? line.Replace(text, "FORMAT: " + formatName, 1)
            : new StringBuilder().Append("FORMAT: ").Append(formatName).Append('\n').Append(text).ToString();
    }

    /// <summary>The format name a deck text states, or null when it states none.</summary>
    public static string? Stated(string text)
    {
        var match = Line().Match(text ?? "");
        return match.Success ? match.Value["FORMAT:".Length..].Trim() : null;
    }

    /// <summary>
    /// The deck text for a room of this format: unchanged when it names no format or the room's own, else under the room's
    /// name when both formats are built by the same rules. A deck of other rules is left as it is, for the room to refuse.
    /// </summary>
    public static string ForRoom(string text, string? roomFormat)
    {
        if (string.IsNullOrWhiteSpace(roomFormat) || Stated(text) is not { Length: > 0 } stated) return text;
        return !string.Equals(stated, roomFormat.Trim(), StringComparison.OrdinalIgnoreCase) && DeckRulesKeys.Share(stated, roomFormat)
            ? With(text, roomFormat.Trim()) : text;
    }
}
