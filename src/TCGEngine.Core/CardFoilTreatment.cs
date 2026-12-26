// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using System.Text.Json;

namespace TCGEngine.Core;

/// <summary>
/// The named foil treatments a printing can carry, and the one rule for reading them out of the
/// card-data metadata the provider already fetched to verify the printing's identity.
/// </summary>
/// <remarks>
/// <para>
/// <b>Treatment, not finish.</b> <see cref="CardFinish"/> says whether a printing was offered in
/// foil or etched at all; this says <i>which</i> foil. The two are separate fields on purpose: the
/// raw finish stays exactly as the provider verified it, and a treatment is a further, optional
/// label derived from the same per-printing metadata. A treatment is never inferred from a card's
/// name, its rarity, or anything else that is not per-printing evidence of the card data.
/// </para>
/// <para>
/// <b>Only after identity and finish.</b> <see cref="FromMetadata"/> returns nothing unless the
/// finish is already a verified treatment (<see cref="CardFinish.Foil"/> or
/// <see cref="CardFinish.Etched"/>). It never makes up a finish, so it can only ever refine a
/// finish the provider has already confirmed.
/// </para>
/// <para>
/// <b>Fail closed.</b> A special foil promo type this code has no token for - any
/// <c>promo_types</c> entry ending in <c>foil</c>, or one of the known non-suffixed foil
/// treatments - yields no treatment rather than being mislabelled as an ordinary foil. Only when
/// the metadata is generic (a plain foil or etched printing with no special treatment evidence) is
/// the ordinary label supplied.
/// </para>
/// </remarks>
public static class CardFoilTreatment
{
    /// <summary>No verified treatment, or a treatment this code cannot name.</summary>
    public const string None = "";

    /// <summary>The ordinary foil treatment.</summary>
    public const string Traditional = "traditional";

    /// <summary>A foil on the pre-Modern (old) frame, from that era.</summary>
    public const string PreModern = "pre-modern";

    /// <summary>A foil from a From the Vault set.</summary>
    public const string FromTheVault = "from-the-vault";

    /// <summary>The etched-foil treatment.</summary>
    public const string FoilEtched = "foil-etched";

    /// <summary>A surge foil.</summary>
    public const string Surge = "surge";

    /// <summary>A galaxy foil.</summary>
    public const string Galaxy = "galaxy";

    /// <summary>A textured foil.</summary>
    public const string Textured = "textured";

    /// <summary>A confetti foil.</summary>
    public const string Confetti = "confetti";

    /// <summary>A fracture foil.</summary>
    public const string Fracture = "fracture";

    /// <summary>Every token this code can produce, and the whole set a caller may store.</summary>
    private static readonly string[] Supported =
    [
        Traditional, PreModern, FromTheVault, FoilEtched, Surge, Galaxy, Textured, Confetti, Fracture,
    ];

    /// <summary>
    /// The special foil <c>promo_types</c> entries this code names, in the order they win when a
    /// printing somehow carries more than one. Values are the exact lowercase tokens the card data
    /// emits (<c>galaxyfoil</c>, <c>surgefoil</c>, <c>confettifoil</c>, <c>fracturefoil</c>,
    /// <c>textured</c>) - measured against the live API, not guessed.
    /// </summary>
    private static readonly (string Promo, string Token)[] SpecialFoilPromos =
    [
        ("fracturefoil", Fracture),
        ("confettifoil", Confetti),
        ("galaxyfoil", Galaxy),
        ("surgefoil", Surge),
        ("textured", Textured),
    ];

    /// <summary>The special foil promo types this code does name, for the fail-closed check below.</summary>
    private static readonly HashSet<string> MappedFoilPromos =
        new(SpecialFoilPromos.Select(p => p.Promo), StringComparer.Ordinal);

    /// <summary>
    /// Known foil treatments the card data spells without a <c>foil</c> suffix, so an explicit one still
    /// fails closed instead of reading as an ordinary foil.
    /// </summary>
    private static readonly string[] UnmappedSpecialFoilPromos =
    [
        "oilslick", "doublerainbow", "gilded", "neonink", "stepandcompleat",
        "embossed", "metal", "plastic",
    ];

    /// <summary>
    /// The debut of the modern card frame (Eighth Edition, 2003-07-28). A foil on the old frame released
    /// before this date is pre-Modern; a retro-frame reprint released after it is not.
    /// </summary>
    private static readonly DateOnly ModernFrameDebut = new(2003, 7, 28);

    /// <summary>The player-facing label for a treatment token, or empty for an unknown one.</summary>
    public static string DisplayName(string? treatment) => treatment switch
    {
        Traditional => "Traditional foil",
        PreModern => "Pre-Modern foil",
        FromTheVault => "From the Vault",
        FoilEtched => "Foil-etched",
        Surge => "Surge foil",
        Galaxy => "Galaxy foil",
        Textured => "Textured foil",
        Confetti => "Confetti foil",
        Fracture => "Fracture foil",
        _ => string.Empty,
    };

    /// <summary>
    /// The treatment to store, given a value that came from a manifest or a caller and the raw
    /// finish it belongs to.
    /// </summary>
    /// <remarks>
    /// <b>An explicit unknown never becomes traditional.</b> When <paramref name="treatment"/> is a
    /// supported token it is kept; when it is a non-empty value this code does not recognize it is
    /// dropped to nothing rather than silently falling back to the ordinary foil label. Null means
    /// legacy/absent metadata; explicit empty is a refused classification that must remain empty.
    /// </remarks>
    public static string Sanitize(string? treatment, string finish)
    {
        if (finish is not (CardFinish.Foil or CardFinish.Etched)) return None;
        // Missing legacy metadata may fall back. Explicit empty means classification refused,
        // and must survive fetch -> save -> reload without becoming Traditional foil.
        if (treatment is null) return FromFinish(finish);
        return Supported.Contains(treatment, StringComparer.Ordinal) ? treatment : None;
    }

    /// <summary>
    /// The treatment a verified printing carries, from the per-printing metadata and the raw
    /// finish, or nothing when none can be verified.
    /// </summary>
    /// <param name="metadata">The card object the card data returned for this exact printing.</param>
    /// <param name="finish">The raw finish already verified from the same object's <c>finishes</c> array.</param>
    public static string FromMetadata(JsonElement metadata, string finish)
    {
        // Only a printing already verified as foil or etched can carry a foil treatment. No finish,
        // no treatment - the rule never invents one for a card that was offered plain.
        if (metadata.ValueKind != JsonValueKind.Object) return None;
        if (finish != CardFinish.Foil && finish != CardFinish.Etched) return None;

        if (metadata.TryGetProperty("promo_types", out var promos) && promos.ValueKind != JsonValueKind.Null)
        {
            // Malformed evidence fails closed: a promo_types that is not an array of strings cannot
            // be trusted to say "no special treatment".
            if (promos.ValueKind != JsonValueKind.Array) return None;

            var offered = new List<string>(promos.GetArrayLength());
            foreach (var entry in promos.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.String) return None;
                offered.Add(entry.GetString()!);
            }

            // An explicit foil treatment this code cannot name fails the whole read, exactly as an
            // unrecognized finishes entry does: a surge foil beside an unmapped special token is
            // still not something this code can honestly label, so it yields nothing.
            foreach (var promo in offered)
                if (IsUnmappedSpecialFoil(promo)) return None;

            foreach (var (promo, token) in SpecialFoilPromos)
                if (offered.Contains(promo, StringComparer.Ordinal)) return token;
        }

        if (finish == CardFinish.Etched) return FoilEtched;

        // finish == foil from here on. A named product beats the era label; the era label beats the
        // generic one.
        if (string.Equals(Text(metadata, "set_type"), "from_the_vault", StringComparison.Ordinal))
            return FromTheVault;

        if (IsPreModern(metadata)) return PreModern;

        return Traditional;
    }

    /// <summary>Whether a promo type names a foil treatment this code has no token for.</summary>
    private static bool IsUnmappedSpecialFoil(string promo) =>
        (promo.EndsWith("foil", StringComparison.Ordinal) && !MappedFoilPromos.Contains(promo)) ||
        UnmappedSpecialFoilPromos.Contains(promo, StringComparer.Ordinal);

    /// <summary>
    /// Whether the printing is a genuine pre-Modern foil: old frame and a verified release date
    /// before the modern frame existed. A retro-frame reprint has the old frame but a recent date,
    /// so it is deliberately not pre-Modern.
    /// </summary>
    private static bool IsPreModern(JsonElement metadata)
    {
        var frame = Text(metadata, "frame");
        if (frame is not ("1993" or "1997")) return false;

        var released = Text(metadata, "released_at");
        if (released is null) return false;
        if (!DateOnly.TryParseExact(released, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date))
            return false;

        return date < ModernFrameDebut;
    }

    /// <summary>The ordinary label for a raw finish, or nothing for an unverified one.</summary>
    private static string FromFinish(string finish) =>
        finish == CardFinish.Foil ? Traditional
        : finish == CardFinish.Etched ? FoilEtched
        : None;

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}

/// <summary>
/// The image-layout class a printing's art is drawn in, read from the same verified per-printing
/// metadata as <see cref="CardFoilTreatment"/> and carried through the same pipeline.
/// </summary>
/// <remarks>
/// <para>
/// <b>Three outcomes, no guessing.</b> <see cref="Normal"/> is the ordinary bordered card;
/// <see cref="FullArt"/> is a normal-layout printing whose art runs to the edge
/// (<c>full_art</c> true or a borderless border); <see cref="Special"/> is any of the card data's other
/// explicit layouts (split, transform, saga, battle, adventure and the rest). A layout this code
/// does not know, or metadata with no layout at all, yields nothing rather than a default.
/// </para>
/// <para>
/// <b>Never from name or rarity.</b> Only <c>layout</c>, <c>full_art</c> and <c>border_color</c>
/// decide this; a card that merely looks special is not classified as such.
/// </para>
/// </remarks>
public static class CardArtLayout
{
    /// <summary>No verified layout, or one this code cannot name.</summary>
    public const string None = "";

    /// <summary>An ordinary card with a bordered, boxed-in illustration.</summary>
    public const string Normal = "normal";

    /// <summary>A normal-layout printing whose illustration is full-bleed or borderless.</summary>
    public const string FullArt = "full-art";

    /// <summary>Any other explicit layout of the card data: split, transform, saga, battle, and so on.</summary>
    public const string Special = "special";

    /// <summary>Every layout value the card data has that is not the ordinary one.</summary>
    private static readonly HashSet<string> SpecialLayouts = new(StringComparer.Ordinal)
    {
        "split", "flip", "transform", "modal_dfc", "meld", "leveler", "class", "case", "saga",
        "adventure", "mutate", "prototype", "battle", "planar", "scheme", "vanguard", "token",
        "double_faced_token", "emblem", "augment", "host", "art_series", "reversible_card",
    };

    /// <summary>The layout class a verified printing carries, or nothing when it cannot be told.</summary>
    public static string FromMetadata(JsonElement metadata)
    {
        if (metadata.ValueKind != JsonValueKind.Object) return None;

        var layout = Text(metadata, "layout");
        if (layout is null) return None;

        if (string.Equals(layout, "normal", StringComparison.Ordinal))
        {
            var fullArt = metadata.TryGetProperty("full_art", out var fa) && fa.ValueKind == JsonValueKind.True;
            var borderless = string.Equals(Text(metadata, "border_color"), "borderless", StringComparison.Ordinal);
            return fullArt || borderless ? FullArt : Normal;
        }

        return SpecialLayouts.Contains(layout) ? Special : None;
    }

    /// <summary>Keeps only a known layout class, so a stored value cannot become one the code cannot read.</summary>
    public static string Sanitize(string? layout) =>
        layout is Normal or FullArt or Special ? layout : None;

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
