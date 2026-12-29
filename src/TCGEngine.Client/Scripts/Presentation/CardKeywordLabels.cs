// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Labels authorized current keywords without parsing printed text or attachment rules.</summary>
public static class CardKeywordLabels
{
    public static string Describe(CardView? card, Func<string, object[], string> text)
    {
        if (card is null || card.Keywords.Count == 0) return "";
        // VCard's effect tags read as lines of their own (type and meaning, support, lock), never as raw keys.
        if (VCardEffectPresentation.Read(card) is { } vcard)
        {
            var lines = VCardEffectPresentation.Describe(vcard, text).ToList();
            var others = string.Join(" · ", OtherNames(card, text));
            if (others.Length > 0) lines.Add(text("match.inspection.current_keywords", new object[] { others }));
            return string.Join("\n", lines);
        }
        return text("match.inspection.current_keywords", new object[] { string.Join(" · ", OtherNames(card, text, true)) });
    }

    /// <summary>
    /// The labels a held card shows: only current keywords its own text does not print ("Trample" is on the card already)
    /// and only those with a name in the player's language - an engine token without one ("tap") is the board's business.
    /// </summary>
    public static string HandNames(CardView? card, Func<string, object[], string> text)
    {
        if (card is null || card.Keywords.Count == 0) return "";
        var printed = card.OracleText ?? "";
        return string.Join(" · ", card.Keywords
            .Where(keyword => !printed.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            .Select(keyword => (Keyword: keyword, Label: Names(card with { Keywords = [keyword] }, text)))
            .Where(pair => pair.Label.Length > 0 && !string.Equals(pair.Label, pair.Keyword, StringComparison.Ordinal)
                && !printed.Contains(pair.Label, StringComparison.OrdinalIgnoreCase))
            .Select(pair => pair.Label));
    }

    /// <summary>True when a card surface has a keyword label to draw (a game's "supported" tag alone has none).</summary>
    public static bool HasLabels(CardView? card) => Names(card, (key, _) => key).Length > 0;

    /// <summary>Short labels for a card surface; unknown current tokens remain verbatim, a game's own tags read as badges.</summary>
    public static string Names(CardView? card, Func<string, object[], string> text)
    {
        if (card is null || card.Keywords.Count == 0) return "";
        if (VCardEffectPresentation.Read(card) is { } vcard)
            return string.Join(" · ", VCardEffectPresentation.SurfaceLabels(vcard, text).Concat(OtherNames(card, text)));
        return string.Join(" · ", OtherNames(card, text));
    }


    private static IEnumerable<string> OtherNames(CardView card, Func<string, object[], string> text, bool withPosition = false)
    {
        var names = card.Keywords.Where(keyword => !VCardEffectPresentation.IsVCardKey(keyword) && !IsUnlabelled(keyword, withPosition))
            .Select(keyword => keyword switch
        {
            "flying" => text("match.keyword.flying", Array.Empty<object>()),
            "reach" => text("match.keyword.reach", Array.Empty<object>()),
            "vigilance" => text("match.keyword.vigilance", Array.Empty<object>()),
            "haste" => text("match.keyword.haste", Array.Empty<object>()),
            "trample" => text("match.keyword.trample", Array.Empty<object>()),
            "plainswalk" => text("match.keyword.plainswalk", Array.Empty<object>()),
            "islandwalk" => text("match.keyword.islandwalk", Array.Empty<object>()),
            "swampwalk" => text("match.keyword.swampwalk", Array.Empty<object>()),
            "mountainwalk" => text("match.keyword.mountainwalk", Array.Empty<object>()),
            "forestwalk" => text("match.keyword.forestwalk", Array.Empty<object>()),
            _ => keyword,
        });
        return names;
    }

    /// <summary>A keyword a game sets for its own bookkeeping, never shown as a label.</summary>
    private static bool IsUnlabelled(string keyword, bool withPosition = false) =>
        false;
}
