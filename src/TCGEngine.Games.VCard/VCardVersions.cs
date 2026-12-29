// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>The foil a copy of a card is shown with. The real cards have two.</summary>
public enum VCardHoloLook
{
    /// <summary>The print as it is.</summary>
    None = 0,

    /// <summary>One smooth rainbow over the whole print inside its dark edge: every holo card but the Paradox ones.</summary>
    Rainbow = 1,

    /// <summary>Angular facets that split the light, strongest behind the figure (Paradox).</summary>
    Shatter = 2,
}

/// <summary>One version of a card a player may pick for a deck: a playable printing and the light it is shown with.</summary>
/// <param name="Finish">The value a copy carries for it (<see cref="CardFinish.IsVersion"/>).</param>
/// <param name="Printing">The printing of the catalogue it stands for.</param>
/// <param name="Look">Its foil; <see cref="VCardHoloLook.None"/> for a version that differs by its picture only.</param>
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
/// <b>The foil follows the real cards.</b> The catalogue names a printing's rarity and picture and says nothing about foil;
/// what is known comes from the collectors' FAQ and photos of cards of all four sets. An Ultra Rare
/// (Power Level 10), a Secret Rare and a Paradox card are only printed as holo; the other kinds exist with and without.
/// So the ordinary copy of a Power Level 10 VTuber already shines (<see cref="LookOfOrdinary(VCardCard)"/>).
/// </para>
/// <para>
/// <b>Cosmetic.</b> The ordinary copy is what a deck without a choice holds, whatever rarity its card is printed in.
/// </para>
/// </remarks>
public static class VCardVersions
{
    /// <summary>The end of a version's name that says "first edition".</summary>
    public const string FirstEditionMark = ".1st";

    /// <summary>
    /// The part of a version's name that says "the holo one", for a rarity whose bare name is its print without foil.
    /// <c>rare</c> and <c>world</c> have always named the holo version here and keep doing so, so that decks and players
    /// of version 1 know them.
    /// </summary>
    public const string HoloMark = ".holo";

    /// <summary>The foil a version named after this rarity alone is shown with.</summary>
    public static VCardHoloLook LookOfRarity(string? rarity) => rarity switch
    {
        "RARE" or "ULTRA_RARE" or "SECRET_RARE" or "WORLD" => VCardHoloLook.Rainbow,
        "PARADOX" => VCardHoloLook.Shatter,
        _ => VCardHoloLook.None,
    };

    /// <summary>Whether real cards of this rarity exist with and without foil.</summary>
    public static bool ExistsBothWays(string? rarity) => rarity is "UNCOMMON" or "RARE" or "MASCOT" or "SUPPORT" or "WORLD";

    /// <summary>The foil of an ordinary copy: a rainbow for a card that is only printed as holo, otherwise none.</summary>
    public static VCardHoloLook LookOfOrdinary(VCardCard? card) =>
        card is not null && VCardArtwork.FaceFor(card)?.Rarity is { } rarity && !ExistsBothWays(rarity) ? LookOfRarity(rarity) : VCardHoloLook.None;

    /// <summary>The same for a card a table shows, which names its set and number instead of the catalogue's card.</summary>
    public static VCardHoloLook LookOfOrdinary(string? setCode, string? collectorNumber) =>
        setCode is not null && collectorNumber is not null && AlwaysHolo.Value.TryGetValue((setCode, collectorNumber), out var look) ? look : VCardHoloLook.None;

    private static readonly Lazy<IReadOnlyDictionary<(string, string), VCardHoloLook>> AlwaysHolo = new(() =>
    {
        var found = new Dictionary<(string, string), VCardHoloLook>();
        foreach (var card in VCardCatalog.Shared.Cards)
            if (card.CollectorNumber is { Length: > 0 } number && LookOfOrdinary(card) is var look and not VCardHoloLook.None) found[(card.SetCode, number)] = look;
        return found;
    });

    /// <summary>
    /// The foil of a copy with this finish, read from the finish alone, so a table needs no catalogue to draw it. None
    /// for an ordinary copy, another game's finish and a version of a newer build this one does not know.
    /// </summary>
    public static VCardHoloLook LookOf(string? finish) =>
        LookOfRarity(RarityOf(finish)) is var look && look == VCardHoloLook.None && IsHoloMarked(finish) && ExistsBothWays(RarityOf(finish))
            ? VCardHoloLook.Rainbow : look;

    /// <summary>Whether a version is the holo one of a card that also exists without foil; its name says so.</summary>
    public static bool IsHoloOfTwo(string? finish) => ExistsBothWays(RarityOf(finish)) && LookOf(finish) != VCardHoloLook.None;

    /// <summary>The catalogue's rarity a finish names (<c>ULTRA_RARE</c>), or null for a finish that is no version.</summary>
    public static string? RarityOf(string? finish) =>
        NameOf(finish) is { } name ? WithoutMarks(name).Replace('-', '_').ToUpperInvariant() : null;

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
            var name = CardFinish.VersionPrefix + printing.Rarity.ToLowerInvariant().Replace('_', '-');
            var edition = printing.Edition == "firstEdition" ? FirstEditionMark : string.Empty;
            // The picture an ordinary copy shows, without a foil of its own: that is the ordinary copy.
            if (look != VCardHoloLook.None || printing.Art != face?.Art) Add(name + edition, printing, look);
            if (look == VCardHoloLook.None && ExistsBothWays(printing.Rarity)) Add(name + HoloMark + edition, printing, VCardHoloLook.Rainbow);
        }
        return versions.OrderBy(version => version.Look).ToArray();

        void Add(string finish, VCardPrinting printing, VCardHoloLook look)
        {
            if (CardFinish.IsVersion(finish) && versions.All(version => version.Finish != finish)) versions.Add(new VCardVersion(finish, printing, look));
        }
    }

    /// <summary>The version of this card a finish names, or null when the card has none of that name.</summary>
    public static VCardVersion? Find(VCardCard card, string? finish) => Of(card).FirstOrDefault(version => version.Finish == finish);

    /// <summary>
    /// The collector number a version's own picture is stored under: the card's number and the version's name
    /// (<c>228.secret-rare</c>), or null for a finish that is no version.
    /// </summary>
    public static string? ImageNumber(string? collectorNumber, string? finish) =>
        NameOf(finish) is { } name && !string.IsNullOrEmpty(collectorNumber) ? collectorNumber + "." + name.Replace(HoloMark, "", StringComparison.Ordinal) : null;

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

    private static bool IsHoloMarked(string? finish) => NameOf(finish) is { } name && (IsFirst(name) ? name[..^FirstEditionMark.Length] : name).EndsWith(HoloMark, StringComparison.Ordinal);

    private static string WithoutMarks(string name)
    {
        if (IsFirst(name)) name = name[..^FirstEditionMark.Length];
        return name.EndsWith(HoloMark, StringComparison.Ordinal) ? name[..^HoloMark.Length] : name;
    }

    private static bool IsFirst(string name) => name.EndsWith(FirstEditionMark, StringComparison.Ordinal);
}
