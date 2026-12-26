// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Presentation only: public game/type/color metadata never changes rules or hidden backs.</summary>
public readonly record struct CardFramePalette(string Surface, string Accent)
{
    public static readonly CardFramePalette Neutral = new("e7dfcc", "9d875f");

    public static CardFramePalette For(string? gameId, CardView? card, bool revealed)
    {
        if (!revealed || card is null) return Neutral;
        return VCard(gameId, card) ?? Neutral;
        var colors = 0;
        foreach (var color in card.Farben)
        {
            if (string.Equals(color, "White", StringComparison.OrdinalIgnoreCase)) colors |= 1;
            else if (string.Equals(color, "Blue", StringComparison.OrdinalIgnoreCase)) colors |= 2;
            else if (string.Equals(color, "Black", StringComparison.OrdinalIgnoreCase)) colors |= 4;
            else if (string.Equals(color, "Red", StringComparison.OrdinalIgnoreCase)) colors |= 8;
            else if (string.Equals(color, "Green", StringComparison.OrdinalIgnoreCase)) colors |= 16;
        }
        return colors switch {
            0 => new("dad9d0", "777e80"),
            1 => new("ece4ca", "a39364"),
            2 => new("c7d9e2", "527b98"),
            4 => new("d5d0dc", "756482"),
            8 => new("e6c6b4", "a35b49"),
            16 => new("c5d8c2", "527950"),
            _ => new("e6d3a5", "a48742"),
        };
    }

    /// <summary>
    /// VCard frames as the printed cards colour them: silver stock washed with the element, indigo for a
    /// Support and gold for a World. Null for any other game.
    /// </summary>
    private static CardFramePalette? VCard(string? gameId, CardView card)
    {
        if (!string.Equals(gameId, "vcard", StringComparison.Ordinal)) return null;
        if (card.Types.Contains("Support", StringComparer.Ordinal)) return new("dcd8f4", "6e63d8");
        if (card.Types.Contains("World", StringComparer.Ordinal)) return new("efe3c2", "b48a2c");
        var element = VCardElements.Of(VCardElements.ElementOf(card));
        return element is null ? new("dfe5ec", "7d8a99") : new(element.Value.Surface, element.Value.Accent);
    }
}
