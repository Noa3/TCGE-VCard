// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The player-facing names of foil treatments, in the player's language.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="CardFoilTreatment.DisplayName"/> names the treatments in English, and the table showed that name in every
/// language ("Galaxy foil" at a German table). The client names them from its catalogue instead; the English text is the
/// rules module's name, so an English table reads as it did.
/// </para>
/// <para>
/// No Godot types: the managed tests check that every treatment has a text in every catalogue.
/// </para>
/// </remarks>
public static class CardFoilLabels
{
    /// <summary>Every treatment token the rules module can produce, with its catalogue key.</summary>
    public static readonly IReadOnlyDictionary<string, string> Keys = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [CardFoilTreatment.Traditional] = "foil.treatment.traditional",
        [CardFoilTreatment.PreModern] = "foil.treatment.pre_modern",
        [CardFoilTreatment.FromTheVault] = "foil.treatment.from_the_vault",
        [CardFoilTreatment.FoilEtched] = "foil.treatment.foil_etched",
        [CardFoilTreatment.Surge] = "foil.treatment.surge",
        [CardFoilTreatment.Galaxy] = "foil.treatment.galaxy",
        [CardFoilTreatment.Textured] = "foil.treatment.textured",
        [CardFoilTreatment.Confetti] = "foil.treatment.confetti",
        [CardFoilTreatment.Fracture] = "foil.treatment.fracture",
    };

    /// <summary>The treatment's name through <paramref name="text"/>; empty for an unknown treatment, as the module's name is.</summary>
    public static string Name(string? treatment, Func<string, string> text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return treatment is not null && Keys.TryGetValue(treatment, out var key) ? text(key) : string.Empty;
    }
}
