// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Which formats of a game build a deck by the same rules. Formats whose key is the same need no choice in the workshop,
/// and a deck of one is as good as a deck of the other.
/// </summary>
/// <remarks>
/// The key comes from the game's own format data (<see cref="GameKey"/>), never from a name. An empty key means that
/// nothing is known, so two formats of such a game always count as different.
/// </remarks>
public static partial class DeckRulesKeys
{
    /// <summary>A game fills in the deck rules of one of its formats: equal keys, equal rules.</summary>
    static partial void GameKey(string format, ref string key);

    /// <summary>The deck-rules key of a format, or empty when the game says none.</summary>
    public static string Of(string? format)
    {
        var key = "";
        if (!string.IsNullOrWhiteSpace(format)) GameKey(format.Trim(), ref key);
        return key;
    }

    /// <summary>Whether a deck of the one format is a deck of the other: the same name, or the same known rules.</summary>
    public static bool Share(string? first, string? second) =>
        string.Equals(first?.Trim(), second?.Trim(), StringComparison.OrdinalIgnoreCase)
        || Of(first) is { Length: > 0 } key && string.Equals(key, Of(second), StringComparison.Ordinal);

    /// <summary>Whether every one of these formats has the same, known deck rules (an empty list has none to choose from).</summary>
    public static bool AllShare(IEnumerable<string> formats)
    {
        var keys = formats.Select(Of).Distinct(StringComparer.Ordinal).ToArray();
        return keys.Length == 1 && keys[0].Length > 0;
    }
}
