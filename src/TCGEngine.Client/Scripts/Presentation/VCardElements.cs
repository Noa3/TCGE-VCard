// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The colours of the eight VCard elements, as hex strings so pure presentation code and tests can use them.
/// </summary>
/// <remarks>
/// The names are the catalogue's (Water, Fire, Grass, Electric, Platinum, Chaos, Divine, Neutral). The
/// colours follow the printed cards - Water's sky blue frame, Fire's ember red - and say only which element a
/// disclosed card prints; strengths, weaknesses and bonuses stay with the rules module.
/// </remarks>
public static class VCardElements
{
    /// <summary>Pale frame stock, frame accent and glow colour of an element, or null for an unknown name.</summary>
    public static (string Surface, string Accent, string Glow)? Of(string? element) => element?.ToLowerInvariant() switch
    {
        "water" => ("cfe6f7", "2f86cc", "3fa6ef"),
        "fire" => ("f6d6cb", "c8482c", "f2603f"),
        "grass" => ("d3ecd5", "3c9a52", "55c46a"),
        "electric" => ("f6ebbf", "c29a14", "f2c531"),
        "platinum" => ("e6eaf0", "7f8c9c", "b9c4d2"),
        "chaos" => ("e2d4f6", "7240c4", "9a5cf0"),
        "divine" => ("f7efd6", "b9962f", "f5e2a0"),
        "neutral" => ("e3e6ea", "6f7a86", "9aa3ad"),
        _ => null,
    };

    /// <summary>The element a disclosed VCard card prints (its type list carries it), or null.</summary>
    public static string? ElementOf(CardView card) => card.Types.FirstOrDefault(type => Of(type) is not null);
}
