// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>The light a version of a card is shown with. The names are ours and say what the light does.</summary>
public enum VCardHoloLook
{
    /// <summary>The print as it is.</summary>
    None = 0,

    /// <summary>One soft sheen that crosses the print (rare).</summary>
    Gloss = 1,

    /// <summary>Broad bands of rainbow light (ultra rare).</summary>
    Bands = 2,

    /// <summary>Stars and hexagon flakes in two depths (secret rare).</summary>
    Glitter = 3,

    /// <summary>Facets that split the light (Paradox).</summary>
    Shards = 4,

    /// <summary>A warm gold shimmer with a lit rim (World).</summary>
    Gold = 5,
}

/// <summary>One version of a card a player may pick for a deck: a playable printing and the light it is shown with.</summary>
/// <param name="Finish">The value a copy carries for it (<see cref="CardFinish.IsVersion"/>).</param>
/// <param name="Printing">The printing of the catalogue it stands for.</param>
/// <param name="Look">Its light; <see cref="VCardHoloLook.None"/> for a version that differs by its picture only.</param>
public sealed record VCardVersion(string Finish, VCardPrinting Printing, VCardHoloLook Look);

/// <summary>
/// The versions of a VCard card a deck can hold: the playable printings the catalogue lists, beside the ordinary copy.
/// </summary>
/// <remarks>
/// <para>
/// <b>Offered is what the catalogue lists as playable</b>, by rarity and edition. No god rare, box topper or promo: the
/// source marks those as not playable. A card has few versions - most have one rarity in one or two editions, a Support of
/// the later sets also a secret rare, a card of the Paradox set also a Paradox printing.
/// </para>
/// <para>
/// <b>The light is ours.</b> The catalogue names a printing's rarity and picture and says nothing about how the real card
/// looks in the hand. Which light a rarity gets is this game's choice (<see cref="LookOfRarity"/>), not a copy of a foil.
/// </para>
/// <para>
/// <b>Cosmetic.</b> The ordinary copy is what a deck without a choice holds, whatever rarity its card is printed in.
/// </para>
/// </remarks>
public static class VCardVersions
{
    /// <summary>The end of a version's name that says "first edition".</summary>
    public const string FirstEditionMark = ".1st";

    /// <summary>The light a rarity of the catalogue is shown with.</summary>
    public static VCardHoloLook LookOfRarity(string? rarity) => rarity switch
    {
        "RARE" => VCardHoloLook.Gloss,
        "ULTRA_RARE" => VCardHoloLook.Bands,
        "SECRET_RARE" => VCardHoloLook.Glitter,
        "PARADOX" => VCardHoloLook.Shards,
        "WORLD" => VCardHoloLook.Gold,
        _ => VCardHoloLook.None,
    };

    /// <summary>
    /// The light of a copy with this finish, read from the finish alone, so a table needs no catalogue to draw it. None
    /// for an ordinary copy, another game's finish and a version of a newer build this one does not know.
    /// </summary>
    public static VCardHoloLook LookOf(string? finish) => LookOfRarity(RarityOf(finish));

    /// <summary>The catalogue's rarity a finish names (<c>ULTRA_RARE</c>), or null for a finish that is no version.</summary>
    public static string? RarityOf(string? finish) =>
        NameOf(finish) is { } name ? (IsFirst(name) ? name[..^FirstEditionMark.Length] : name).Replace('-', '_').ToUpperInvariant() : null;

    /// <summary>Whether a finish names a first-edition printing.</summary>
    public static bool IsFirstEdition(string? finish) => NameOf(finish) is { } name && IsFirst(name);

    /// <summary>The versions this card exists in beside its ordinary copy, in the catalogue's order of rarity, unlimited first.</summary>
    public static IReadOnlyList<VCardVersion> Of(VCardCard card)
    {
        ArgumentNullException.ThrowIfNull(card);
        var face = VCardArtwork.FaceFor(card);
        var versions = new List<VCardVersion>();
        foreach (var printing in card.Printings.Where(printing => printing.Playable)
                     .OrderBy(printing => LookOfRarity(printing.Rarity)).ThenBy(printing => printing.Edition == "firstEdition"))
        {
            var look = LookOfRarity(printing.Rarity);
            // The picture an ordinary copy shows, without a light of its own: that is the ordinary copy.
            if (look == VCardHoloLook.None && printing.Art == face?.Art) continue;
            var finish = CardFinish.VersionPrefix + printing.Rarity.ToLowerInvariant().Replace('_', '-')
                + (printing.Edition == "firstEdition" ? FirstEditionMark : string.Empty);
            if (CardFinish.IsVersion(finish) && versions.All(version => version.Finish != finish))
                versions.Add(new VCardVersion(finish, printing, look));
        }
        return versions;
    }

    /// <summary>The version of this card a finish names, or null when the card has none of that name.</summary>
    public static VCardVersion? Find(VCardCard card, string? finish) => Of(card).FirstOrDefault(version => version.Finish == finish);

    /// <summary>
    /// The collector number a version's own picture is stored under: the card's number and the version's name
    /// (<c>228.secret-rare</c>), or null for a finish that is no version.
    /// </summary>
    public static string? ImageNumber(string? collectorNumber, string? finish) =>
        NameOf(finish) is { } name && !string.IsNullOrEmpty(collectorNumber) ? collectorNumber + "." + name : null;

    /// <summary>The key of a version's own picture where the catalogue has one that differs from the card's usual picture; null otherwise.</summary>
    public static CardImageKey? OwnPicture(VCardCard card, string? finish) =>
        Find(card, finish) is { Printing.Art: { } art } && art != VCardArtwork.UrlFor(card) && ImageNumber(card.CollectorNumber, finish) is { } number
            ? new CardImageKey(card.Name, card.SetCode, number) : null;

    /// <summary>The address of the picture stored under a collector number, plain or with a version's name; null when there is none.</summary>
    public static string? UrlFor(VCardCard card, string collectorNumber)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(collectorNumber);
        var dot = collectorNumber.IndexOf('.');
        return dot < 0 ? VCardArtwork.UrlFor(card) : Find(card, CardFinish.VersionPrefix + collectorNumber[(dot + 1)..])?.Printing.Art;
    }

    private static string? NameOf(string? finish) => CardFinish.IsVersion(finish) ? finish![CardFinish.VersionPrefix.Length..] : null;

    private static bool IsFirst(string name) => name.EndsWith(FirstEditionMark, StringComparison.Ordinal);
}
