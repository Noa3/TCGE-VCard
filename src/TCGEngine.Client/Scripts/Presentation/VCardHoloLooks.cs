// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>Which light a shown card gets, and what its version is called. Free of Godot, so the tests read it as it is.</summary>
public static class VCardHoloLooks
{
    /// <summary>The setting: no light, a quiet one (the default) or all of it.</summary>
    public const int Off = 0, Subtle = 1, Full = 2;

    /// <summary>
    /// The light of a shown card. None for a card back, a card that lies face down (its owner's view names it, the table
    /// still shows that it is hidden), an ordinary copy of a card that exists without foil, the lowest quality and the setting Off.
    /// </summary>
    public static VCardHoloLook Of(CardView? card, bool revealed, int level, int quality) =>
        card is null || !revealed || level <= Off || quality <= 0
        || card.Keywords.Contains(VCardRules.FaceDownTag, StringComparer.Ordinal)
            ? VCardHoloLook.None
            : string.IsNullOrEmpty(card.Finish) ? VCardVersions.LookOfOrdinary(card.SetCode, card.CollectorNumber) : VCardVersions.LookOf(card.Finish);

    /// <summary>How strong the light is, 0 to 1.</summary>
    public static float Strength(int level) => level switch { <= Off => 0, Subtle => .55f, _ => 1 };

    /// <summary>The name of a copy's version in the player's language ("Ultra Rare · First Edition"); empty for an ordinary copy.</summary>
    public static string Name(string? finish, Func<string, string> text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (RarityKey(VCardVersions.RarityOf(finish)) is not { } key) return "";
        var name = VCardVersions.IsHoloOfTwo(finish) ? text(key) + " · " + text("vcard.version.holo") : text(key);
        return VCardVersions.IsFirstEdition(finish) ? name + " · " + text("vcard.version.first_edition") : name;
    }

    private static string? RarityKey(string? rarity) => rarity switch
    {
        "UNCOMMON" => "vcard.version.uncommon",
        "RARE" => "vcard.version.rare",
        "ULTRA_RARE" => "vcard.version.ultra_rare",
        "SECRET_RARE" => "vcard.version.secret_rare",
        "PARADOX" => "vcard.version.paradox",
        "MASCOT" => "vcard.version.mascot",
        "SUPPORT" => "vcard.version.support",
        "WORLD" => "vcard.version.world",
        _ => null,
    };
}
