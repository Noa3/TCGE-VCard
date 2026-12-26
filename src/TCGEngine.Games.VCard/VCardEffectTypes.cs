// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TCGEngine.Games.VCard;

/// <summary>Rule 4.4.0.1: the four Effect Types a card's effect can have.</summary>
public enum VCardEffectType
{
    /// <summary>4.4.3.1: triggers when the card is played from hand onto the board.</summary>
    Snap = 0,

    /// <summary>4.4.2.4: triggers when the card is Locked (a Main Phase turn action, 6.2.2.2g).</summary>
    Lock = 1,

    /// <summary>4.4.1: triggers while the card is on the board and its printed condition is met.</summary>
    Passive = 2,

    /// <summary>4.4.4: triggers on play and again at the end of the After Combat Phase.</summary>
    Echo = 3,
}

/// <summary>Rule 4.1.3.1: the three Support subtypes.</summary>
public enum VCardSupportSubtype
{
    /// <summary>4.1.3.4: resolves the moment it is played, then is discarded.</summary>
    Boost = 0,

    /// <summary>4.1.3.5: stays attached to a VTuber; may carry VTuber effect types (4.1.3.5b).</summary>
    Ally = 1,

    /// <summary>4.1.3.6: conditional, played at Reinforcement Speed (4.6.3), also on the opponent's turn.</summary>
    Reinforcement = 2,
}

/// <summary>What the label plate of one card says, as read from the publisher's card image.</summary>
/// <param name="CardId">The card identity.</param>
/// <param name="Labels">The plate's words: an Effect Type for VTubers and Mascots, the subtype for Supports, none for Worlds.</param>
/// <param name="Method">How it was read: <c>ocr</c>, <c>plate-colour+ocr</c>, <c>plate-colour</c>, <c>errata</c>, <c>none-printed</c>.</param>
/// <param name="TextPrefix">An Effect Type the card writes into its own text ("Lock:"), or null.</param>
/// <param name="TextClass">
/// For a card whose text the catalogue could only classify as <c>maybe-rule</c>: the reviewed decision, <c>rule</c> or
/// <c>flavour</c> (tools/vcard/text-class-decisions.json, made from the printed card). Null for every other card.
/// </param>
public sealed record VCardCardLabel(string CardId, IReadOnlyList<string> Labels, string Method, string? TextPrefix,
    string? TextClass = null);

/// <summary>
/// The printed label of every rule card - the data behind each card's Effect Type (4.1.1.2d) and Support subtype
/// (4.1.3.1) - loaded from the embedded <c>Data/vcard-effect-types.json</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why a second data file.</b> The card database the catalogue comes from carries the effect text but almost
/// never its type; the type is a gold label printed on the art. <c>tools/vcard/extract_effect_types.py</c> reads
/// it from the publisher's images (tesseract on the located plate; the Support subtype by the plate's colour,
/// confirmed by OCR), applies a reviewed errata ledger for the twelve cards it cannot read confidently, and
/// writes this file. It is generated, never hand-edited; <c>--check</c> regenerates it and diffs.
/// </para>
/// <para>
/// <b>Bound to one catalogue.</b> The file names the catalogue <c>dataVersion</c> it was read against, and loading
/// it next to another catalogue throws: a label read for one card text must not silently type another.
/// </para>
/// </remarks>
public sealed class VCardEffectTypes
{
    private const string ResourceName = "TCGEngine.Games.VCard.Data.vcard-effect-types.json";

    private readonly Dictionary<string, VCardCardLabel> _byId;

    private VCardEffectTypes(IReadOnlyList<VCardCardLabel> cards, string contentHash, string catalogueDataVersion, string fileSha256)
    {
        Cards = cards;
        ContentHash = contentHash;
        CatalogueDataVersion = catalogueDataVersion;
        FileSha256 = fileSha256;
        _byId = cards.ToDictionary(card => card.CardId, StringComparer.Ordinal);
    }

    /// <summary>Every labelled card, in id order.</summary>
    public IReadOnlyList<VCardCardLabel> Cards { get; }

    /// <summary>The generator's own hash over its entries, e.g. <c>vcard-fx-9bc9d8c32e11</c>.</summary>
    public string ContentHash { get; }

    /// <summary>The catalogue <c>dataVersion</c> these labels were read against.</summary>
    public string CatalogueDataVersion { get; }

    /// <summary>SHA-256 of the embedded file's bytes, so a test can pin the exact file.</summary>
    public string FileSha256 { get; }

    /// <summary>The label of one card, or null for a card without rule text.</summary>
    public VCardCardLabel? Find(string cardId) => _byId.GetValueOrDefault(cardId);

    /// <summary>Loads the embedded label file.</summary>
    public static VCardEffectTypes Load()
    {
        var assembly = typeof(VCardEffectTypes).Assembly;
        using var stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidDataException(
                $"The VCard effect-type resource '{ResourceName}' is missing; the build must embed Data/vcard-effect-types.json.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return Parse(memory.ToArray());
    }

    /// <summary>Parses a label document. Public so a test can hand it a malformed one.</summary>
    public static VCardEffectTypes Parse(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);

        FileShape? file;
        try
        {
            file = JsonSerializer.Deserialize<FileShape>(bytes);
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"The VCard effect-type file is not valid JSON: {error.Message}", error);
        }

        if (file?.Cards is null || file.Cards.Count == 0)
            throw new InvalidDataException("The VCard effect-type file holds no cards.");
        if (string.IsNullOrWhiteSpace(file.ContentHash) || string.IsNullOrWhiteSpace(file.CatalogueDataVersion))
            throw new InvalidDataException("The VCard effect-type file carries no contentHash or catalogueDataVersion.");

        var cards = new List<VCardCardLabel>(file.Cards.Count);
        foreach (var row in file.Cards)
        {
            if (string.IsNullOrWhiteSpace(row.Id))
                throw new InvalidDataException("A VCard effect-type entry has no id.");
            if (row.TextClass is not (null or RuleClass or FlavourClass))
                throw new InvalidDataException($"The VCard effect-type entry '{row.Id}' has the unknown text class '{row.TextClass}'.");
            cards.Add(new VCardCardLabel(row.Id, row.Labels ?? [], row.Method ?? string.Empty, row.TextPrefix, row.TextClass));
        }

        return new VCardEffectTypes(
            cards,
            file.ContentHash,
            file.CatalogueDataVersion,
            Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
    }

    /// <summary>Throws when these labels were read against another catalogue than <paramref name="catalogue"/>.</summary>
    public void RequireMatches(VCardCatalog catalogue)
    {
        ArgumentNullException.ThrowIfNull(catalogue);
        if (!string.Equals(CatalogueDataVersion, catalogue.DataVersion, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"vcard-effect-types.json was read against catalogue '{CatalogueDataVersion}', but the catalogue is "
                + $"'{catalogue.DataVersion}'. Regenerate it with tools/vcard/extract_effect_types.py.");
        }
    }

    /// <summary>
    /// The Effect Type a card's printed effect triggers by, or null when the card has none the rules can name.
    /// </summary>
    /// <remarks>
    /// VTubers and Mascots: the printed label (4.1.1.2d). Worlds: Passive, because 4.1.4.4 says so and no World
    /// prints a label (measured on all 42). Supports: none here - a Boost resolves on play by its subtype
    /// (4.1.3.4a), and an Ally's types are written into its text (4.1.3.5b) and read per section by the reader.
    /// </remarks>
    public VCardEffectType? EffectTypeOf(VCardCard card)
    {
        ArgumentNullException.ThrowIfNull(card);

        if (card.Kind == VCardCardKind.World)
            return VCardEffectType.Passive;

        if (card.Kind is not (VCardCardKind.Vt or VCardCardKind.Mascot))
            return null;

        var labels = Find(card.Id)?.Labels ?? [];
        return labels.Count == 1 && Enum.TryParse<VCardEffectType>(labels[0], ignoreCase: false, out var type)
            ? type
            : null;
    }

    /// <summary>The Support subtype printed on the card (4.1.3.1), or null for every other kind.</summary>
    public VCardSupportSubtype? SubtypeOf(VCardCard card)
    {
        ArgumentNullException.ThrowIfNull(card);
        if (card.Kind != VCardCardKind.Support)
            return null;

        var labels = Find(card.Id)?.Labels ?? [];
        return labels.Count == 1 && Enum.TryParse<VCardSupportSubtype>(labels[0], ignoreCase: false, out var subtype)
            ? subtype
            : null;
    }

    /// <summary>The reviewed text class <c>rule</c> (tools/vcard/text-class-decisions.json).</summary>
    public const string RuleClass = "rule";

    /// <summary>The reviewed text class <c>flavour</c>.</summary>
    public const string FlavourClass = "flavour";

    /// <summary>
    /// What a card's printed text is, with the review of the <c>maybe-rule</c> cards applied: a maybe-rule card whose
    /// printed card shows an effect is <see cref="VCardTextKind.Rule"/>, one that shows flavour text is
    /// <see cref="VCardTextKind.Flavor"/>; a maybe-rule card without a decision stays <see cref="VCardTextKind.MaybeRule"/>.
    /// Every other card keeps the catalogue's class.
    /// </summary>
    public VCardTextKind TextKindOf(VCardCard card)
    {
        ArgumentNullException.ThrowIfNull(card);
        if (card.TextKind != VCardTextKind.MaybeRule)
            return card.TextKind;

        return Find(card.Id)?.TextClass switch
        {
            RuleClass => VCardTextKind.Rule,
            FlavourClass => VCardTextKind.Flavor,
            _ => VCardTextKind.MaybeRule,
        };
    }

    private sealed class FileShape
    {
        [JsonPropertyName("formatVersion")] public string? FormatVersion { get; init; }
        [JsonPropertyName("catalogueDataVersion")] public string? CatalogueDataVersion { get; init; }
        [JsonPropertyName("contentHash")] public string? ContentHash { get; init; }
        [JsonPropertyName("cards")] public List<Row>? Cards { get; init; }
    }

    private sealed class Row
    {
        [JsonPropertyName("id")] public string? Id { get; init; }
        [JsonPropertyName("labels")] public List<string>? Labels { get; init; }
        [JsonPropertyName("method")] public string? Method { get; init; }
        [JsonPropertyName("textPrefix")] public string? TextPrefix { get; init; }
        [JsonPropertyName("textClass")] public string? TextClass { get; init; }
    }
}
