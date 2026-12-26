// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Games.VCard;

/// <summary>
/// The four decks this module deals, and the two first lists it keeps for replays.
/// </summary>
/// <remarks>
/// <para>
/// <b>Assembled from the catalogue, and it says so.</b> The official preconstructed lists are printed on paper and not
/// published as data, so these are fifty-card decks built from the shipped catalogue to the format's own rules: exactly
/// fifty cards (5.1.0.1), at most two Elements counting Mascots, VTubers and Worlds (5.1.1.1), three copies of each VT,
/// Support and World and two of each Mascot (5.1.1.3, 5.1.1.4), and at least one Power Level 8 VTuber (5.1.0.2).
/// </para>
/// <para>
/// <b>The whole game in every deck.</b> The four starter decks (<see cref="Starters"/>) each hold three full evolution
/// lines - the same VTuber at Power Level 8, 9 and 10, linked by the catalogue's evolution link, which is what 4.1.1.3b-d
/// and 4.1.1.3h ask for - two more Power Level 8 VTubers, a World, two Mascots and Supports for the deck's plan. Only
/// cards the effect reader reads completely are in them. Their balance is measured, not guessed: the bot against itself
/// over every pairing in both seat orders (tools/VCardBotStrength --balance).
/// </para>
/// <para>
/// <b>One element each.</b> Water, Fire, Grass and Divine: the first three are neighbours on the elemental ring (Water
/// beats Fire, Fire beats Grass), Divine has no weakness at all. The Fire and Grass decks carry their element's Shield
/// against the element above them.
/// </para>
/// <para>
/// <b>The two first lists stay.</b> <see cref="WaterId"/> and <see cref="FireId"/> - twelve Power Level 8 VTubers each and
/// nothing to evolve - stay byte for byte as they were and loadable by id, because replays, tests and wire fixtures name
/// them. No screen offers them any more.
/// </para>
/// <para>
/// <b>Pinned by id, not derived.</b> A list built by querying the catalogue would move with every data pull, and a starter
/// deck that silently changes is a replay that no longer reproduces.
/// </para>
/// </remarks>
public static class VCardStarterDecks
{
    /// <summary>The deck id a lobby and a deck file use for the first Water list (kept for replays; not offered).</summary>
    public const string WaterId = "water-rising-tide";

    /// <summary>The deck id a lobby and a deck file use for the first Fire list (kept for replays; not offered).</summary>
    public const string FireId = "fire-ember-court";

    /// <summary>The deck id of the Water starter deck <see cref="TidecallerWater"/>.</summary>
    public const string WaterTideId = "water-tidecaller";

    /// <summary>The deck id of the Fire starter deck <see cref="WildfireFire"/>.</summary>
    public const string FireWildfireId = "fire-wildfire";

    /// <summary>The deck id of the Grass starter deck <see cref="OvergrowthGrass"/>.</summary>
    public const string GrassOvergrowthId = "grass-overgrowth";

    /// <summary>The deck id of the Divine starter deck <see cref="AscensionDivine"/>.</summary>
    public const string DivineAscensionId = "divine-ascension";

    /// <summary>The starter decks a player is offered, in the order they are shown; the first two are the defaults of a quick match.</summary>
    public static IReadOnlyList<string> Starters { get; } = [WaterTideId, FireWildfireId, GrassOvergrowthId, DivineAscensionId];

    /// <summary>Every deck this module deals, by id: the four starters and the two first lists.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<(string Id, int Count)>> Decks() =>
        new Dictionary<string, IReadOnlyList<(string Id, int Count)>>(StringComparer.Ordinal)
        {
            [WaterId] = Water(),
            [FireId] = Fire(),
            [WaterTideId] = TidecallerWater(),
            [FireWildfireId] = WildfireFire(),
            [GrassOvergrowthId] = OvergrowthGrass(),
            [DivineAscensionId] = AscensionDivine(),
        };

    /// <summary>
    /// The versions a starter deck's copies have by card id, or null for another deck, so that everybody meets holo cards
    /// in the first match.
    /// </summary>
    /// <remarks>
    /// The first two lists: their Supports are secret rares, the only cards of those lists the catalogue prints with a
    /// rarity that has a light. The four starters: every card in the rarity it is printed in, where that rarity has a light
    /// (the Power Level 9 forms rare, the Power Level 10 forms ultra rare, the World a World, the Supports secret rare);
    /// commons, uncommons and Mascots stay ordinary copies. Looks only; the lists stay pinned.
    /// </remarks>
    public static IReadOnlyDictionary<string, string>? Finishes(string deckId) => deckId switch
    {
        WaterId or FireId => SecretRareSupports,
        WaterTideId or FireWildfireId or GrassOvergrowthId or DivineAscensionId => PrintedFinishes[deckId],
        _ => null,
    };

    private static readonly IReadOnlyDictionary<string, string> SecretRareSupports =
        new[] { "vcard:aw-228", "vcard:aw-229", "vcard:aw-230", "vcard:aw-231" }
            .ToDictionary(id => id, _ => "version:secret-rare", StringComparer.Ordinal);

    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> PrintedFinishes =
        new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal)
        {
            [WaterTideId] = new Dictionary<string, string>(StringComparer.Ordinal) { ["vcard:aw-010"] = "version:rare", ["vcard:aw-011"] = "version:ultra-rare", ["vcard:aw-014"] = "version:rare", ["vcard:aw-015"] = "version:ultra-rare", ["vcard:dc-010"] = "version:rare", ["vcard:dc-011"] = "version:ultra-rare", ["vcard:fp-230"] = "version:world", ["vcard:rs-188"] = "version:secret-rare", ["vcard:aw-243"] = "version:secret-rare", ["vcard:fp-255"] = "version:secret-rare", ["vcard:dc-260"] = "version:secret-rare" },
            [FireWildfireId] = new Dictionary<string, string>(StringComparer.Ordinal) { ["vcard:rs-050"] = "version:rare", ["vcard:rs-051"] = "version:ultra-rare", ["vcard:rs-059"] = "version:rare", ["vcard:rs-060"] = "version:ultra-rare", ["vcard:aw-150"] = "version:rare", ["vcard:aw-151"] = "version:ultra-rare", ["vcard:dc-244"] = "version:world", ["vcard:rs-188"] = "version:secret-rare", ["vcard:fp-255"] = "version:secret-rare", ["vcard:aw-243"] = "version:secret-rare" },
            [GrassOvergrowthId] = new Dictionary<string, string>(StringComparer.Ordinal) { ["vcard:dc-030"] = "version:rare", ["vcard:dc-031"] = "version:ultra-rare", ["vcard:aw-106"] = "version:rare", ["vcard:aw-107"] = "version:ultra-rare", ["vcard:aw-110"] = "version:rare", ["vcard:aw-111"] = "version:ultra-rare", ["vcard:aw-217"] = "version:world", ["vcard:fp-255"] = "version:secret-rare", ["vcard:rs-188"] = "version:secret-rare" },
            [DivineAscensionId] = new Dictionary<string, string>(StringComparer.Ordinal) { ["vcard:fp-227"] = "version:rare", ["vcard:fp-228"] = "version:ultra-rare", ["vcard:dc-186"] = "version:rare", ["vcard:dc-187"] = "version:ultra-rare", ["vcard:fp-223"] = "version:rare", ["vcard:fp-224"] = "version:ultra-rare", ["vcard:fp-242"] = "version:world", ["vcard:fp-209"] = "version:paradox", ["vcard:dc-263"] = "version:secret-rare", ["vcard:fp-255"] = "version:secret-rare", ["vcard:dc-259"] = "version:secret-rare", ["vcard:rs-188"] = "version:secret-rare", ["vcard:aw-243"] = "version:secret-rare" },
        };

    /// <summary>
    /// The Water list: twelve Water PL8 VTubers at three copies (36), four Supports at three (12),
    /// one Water Mascot at two (2).
    /// </summary>
    /// <remarks>
    /// Supports are the shared four in both decks. They carry no element in the catalogue - rule
    /// 5.1.1.1 counts only Mascots, VTubers and Worlds - so reusing them does not break the
    /// single-element property of either list.
    /// </remarks>
    public static IReadOnlyList<(string Id, int Count)> Water() =>
    [
        ("vcard:aw-001", 3), // CottontailVA · Vt PL8 · Water
        ("vcard:aw-005", 3), // CyYu (Shark Mode) · Vt PL8 · Water
        ("vcard:aw-009", 3), // Fream · Vt PL8 · Water
        ("vcard:aw-013", 3), // Captain Hannah · Vt PL8 · Water
        ("vcard:aw-017", 3), // Laimu · Vt PL8 · Water
        ("vcard:aw-021", 3), // Poseidon · Vt PL8 · Water
        ("vcard:aw-025", 3), // Rainhoe · Vt PL8 · Water
        ("vcard:aw-029", 3), // Spite · Vt PL8 · Water
        ("vcard:aw-033", 3), // Yenko · Vt PL8 · Water
        ("vcard:aw-037", 3), // Akumi · Vt PL8 · Water
        ("vcard:aw-041", 3), // Yuzu, Lady of the Lake · Vt PL8 · Water
        ("vcard:dc-001", 3), // Aquwa · Vt PL8 · Water
        ("vcard:aw-228", 3), // Press Your Luck · Support
        ("vcard:aw-229", 3), // Pyro Baddie · Support
        ("vcard:aw-230", 3), // Bibimbap · Support
        ("vcard:aw-231", 3), // Brick by Brick · Support
        ("vcard:aw-004", 2), // Fluffer · Mascot · Water
    ];

    /// <summary>
    /// The Fire list: twelve Fire PL8 VTubers at three copies (36), the same four Supports at three
    /// (12), one Fire Mascot at two (2).
    /// </summary>
    public static IReadOnlyList<(string Id, int Count)> Fire() =>
    [
        ("vcard:aw-129", 3), // Campfire Buffpup · Vt PL8 · Fire
        ("vcard:aw-133", 3), // Camila · Vt PL8 · Fire
        ("vcard:aw-137", 3), // ChaChaYourVmom · Vt PL8 · Fire
        ("vcard:aw-141", 3), // Gambler Dya Rikku · Vt PL8 · Fire
        ("vcard:aw-145", 3), // Elly · Vt PL8 · Fire
        ("vcard:aw-149", 3), // Ikumi · Vt PL8 · Fire
        ("vcard:aw-153", 3), // Lucy Pyre · Vt PL8 · Fire
        ("vcard:aw-157", 3), // Nanoless · Vt PL8 · Fire
        ("vcard:aw-161", 3), // Sun Goddess Silvervale · Vt PL8 · Fire
        ("vcard:aw-165", 3), // Vei · Vt PL8 · Fire
        ("vcard:aw-169", 3), // Vexoria the Sun Eater · Vt PL8 · Fire
        ("vcard:dc-041", 3), // FREAM · Vt PL8 · Fire
        ("vcard:aw-228", 3), // Press Your Luck · Support
        ("vcard:aw-229", 3), // Pyro Baddie · Support
        ("vcard:aw-230", 3), // Bibimbap · Support
        ("vcard:aw-231", 3), // Brick by Brick · Support
        ("vcard:aw-132", 2), // Burnt Pup · Mascot · Fire
    ];

    /// <summary>
    /// Tidecaller (Water): Submerge and Undertow the other side's VTubers to keep their Power Level down, while Fream's Coastline and Water Guardian carry three lines up to Power Level 10.
    /// </summary>
    /// <remarks>Three lines Power Level 8 - 9 - 10 at three copies (27), two more Power Level 8 VTubers (6), a World, two Mascots and Supports: 50 cards.</remarks>
    public static IReadOnlyList<(string Id, int Count)> TidecallerWater() =>
    [
        ("vcard:aw-009", 3), // Fream · Vt PL8 · Water
        ("vcard:aw-010", 3), // Fream · Vt PL9 · Water
        ("vcard:aw-011", 3), // Fream · Vt PL10 · Water
        ("vcard:aw-013", 3), // Captain Hannah · Vt PL8 · Water
        ("vcard:aw-014", 3), // Captain Hannah · Vt PL9 · Water
        ("vcard:aw-015", 3), // Captain Hannah · Vt PL10 · Water
        ("vcard:dc-009", 3), // Momote · Vt PL8 · Water
        ("vcard:dc-010", 3), // Momote · Vt PL9 · Water
        ("vcard:dc-011", 3), // Momote · Vt PL10 · Water
        ("vcard:aw-005", 3), // CyYu (Shark Mode) · Vt PL8 · Water
        ("vcard:dc-001", 3), // Aquwa · Vt PL8 · Water
        ("vcard:fp-230", 2), // Kitty Pool · World · Water
        ("vcard:rs-134", 2), // Orca Pup · Mascot · Water
        ("vcard:aw-008", 2), // B (Shark mode) · Mascot · Water
        ("vcard:rs-175", 3), // Water Guardian · Support
        ("vcard:rs-188", 3), // Double Down · Support
        ("vcard:aw-243", 2), // Academic Advisor · Support
        ("vcard:fp-255", 2), // Penalty Shot · Support
        ("vcard:dc-260", 1), // Dreamscape · Support
    ];

    /// <summary>
    /// Wildfire (Fire): Burn the other side's spots and Fuel draws from FeFe and Punkalopi to find each evolution early, with Fire Shields against a Water opponent.
    /// </summary>
    /// <remarks>Three lines Power Level 8 - 9 - 10 at three copies (27), two more Power Level 8 VTubers (6), a World, two Mascots and Supports: 50 cards.</remarks>
    public static IReadOnlyList<(string Id, int Count)> WildfireFire() =>
    [
        ("vcard:rs-049", 3), // FeFe · Vt PL8 · Fire
        ("vcard:rs-050", 3), // FeFe · Vt PL9 · Fire
        ("vcard:rs-051", 3), // FeFe · Vt PL10 · Fire
        ("vcard:rs-058", 3), // Punkalopi · Vt PL8 · Fire
        ("vcard:rs-059", 3), // Punkalopi · Vt PL9 · Fire
        ("vcard:rs-060", 3), // Punkalopi · Vt PL10 · Fire
        ("vcard:aw-149", 3), // Ikumi · Vt PL8 · Fire
        ("vcard:aw-150", 3), // Ikumi · Vt PL9 · Fire
        ("vcard:aw-151", 3), // Ikumi · Vt PL10 · Fire
        ("vcard:rs-052", 3), // Lord Aethelstan · Vt PL8 · Fire
        ("vcard:rs-055", 3), // University Numi · Vt PL8 · Fire
        ("vcard:dc-244", 2), // Charred Dominion · World · Fire
        ("vcard:aw-132", 2), // Burnt Pup · Mascot · Fire
        ("vcard:rs-144", 2), // Bradley · Mascot · Fire
        ("vcard:rs-174", 3), // Fire Guardian · Support
        ("vcard:rs-169", 3), // Fire Shield · Support
        ("vcard:rs-188", 2), // Double Down · Support
        ("vcard:fp-255", 2), // Penalty Shot · Support
        ("vcard:aw-243", 1), // Academic Advisor · Support
    ];

    /// <summary>
    /// Overgrowth (Grass): Decay the other side's VTubers and grow three lines to Power Level 10 under the Sacred Grove, with Grass Shields against a Fire opponent.
    /// </summary>
    /// <remarks>Three lines Power Level 8 - 9 - 10 at three copies (27), two more Power Level 8 VTubers (6), a World, two Mascots and Supports: 50 cards.</remarks>
    public static IReadOnlyList<(string Id, int Count)> OvergrowthGrass() =>
    [
        ("vcard:dc-029", 3), // Kairyu Crocodile · Vt PL8 · Grass
        ("vcard:dc-030", 3), // Kairyu Crocodile · Vt PL9 · Grass
        ("vcard:dc-031", 3), // Kairyu Crocodile · Vt PL10 · Grass
        ("vcard:aw-105", 3), // OniKanzei · Vt PL8 · Grass
        ("vcard:aw-106", 3), // OniKanzei · Vt PL9 · Grass
        ("vcard:aw-107", 3), // OniKanzei · Vt PL10 · Grass
        ("vcard:aw-109", 3), // Porcelainmaid · Vt PL8 · Grass
        ("vcard:aw-110", 3), // Porcelainmaid · Vt PL9 · Grass
        ("vcard:aw-111", 3), // Porcelainmaid · Vt PL10 · Grass
        ("vcard:rs-040", 3), // Silvervale · Vt PL8 · Grass
        ("vcard:fp-058", 3), // Azalea Field Nanoless · Vt PL8 · Grass
        ("vcard:aw-217", 2), // Sacred Grove · World · Grass
        ("vcard:rs-141", 2), // Batsard Cat · Mascot · Grass
        ("vcard:aw-112", 2), // Blockheads · Mascot · Grass
        ("vcard:rs-176", 3), // Grass Guardian · Support
        ("vcard:rs-171", 3), // Grass Shield · Support
        ("vcard:fp-255", 2), // Penalty Shot · Support
        ("vcard:rs-188", 3), // Double Down · Support
    ];

    /// <summary>
    /// Ascension (Divine): A Divine deck with no elemental weakness: Bless its own VTubers and pay off every evolution with Goddess Nephas, Yoclesh, Storyboard and Limón.
    /// </summary>
    /// <remarks>Three lines Power Level 8 - 9 - 10 at three copies (27), two more Power Level 8 VTubers (6), a World, two Mascots and Supports: 50 cards.</remarks>
    public static IReadOnlyList<(string Id, int Count)> AscensionDivine() =>
    [
        ("vcard:fp-226", 3), // Yoclesh · Vt PL8 · Divine
        ("vcard:fp-227", 3), // Yoclesh · Vt PL9 · Divine
        ("vcard:fp-228", 3), // Yoclesh · Vt PL10 · Divine
        ("vcard:dc-185", 3), // Dreamer Vienna · Vt PL8 · Divine
        ("vcard:dc-186", 3), // Dreamer Vienna · Vt PL9 · Divine
        ("vcard:dc-187", 3), // Dreamer Vienna · Vt PL10 · Divine
        ("vcard:fp-222", 3), // Goddess Nephasis · Vt PL8 · Divine
        ("vcard:fp-223", 3), // Goddess Nephasis · Vt PL9 · Divine
        ("vcard:fp-224", 3), // Goddess Nephasis · Vt PL10 · Divine
        ("vcard:dc-197", 3), // Lord Aethelstan · Vt PL8 · Divine
        ("vcard:dc-201", 3), // Luciel · Vt PL8 · Divine
        ("vcard:fp-242", 3), // Golden Gates · World · Divine
        ("vcard:dc-196", 2), // Limón · Mascot · Divine
        ("vcard:fp-209", 2), // Jared · Mascot · Divine
        ("vcard:dc-263", 3), // Divine Guardian · Support
        ("vcard:fp-255", 2), // Penalty Shot · Support
        ("vcard:dc-259", 2), // Storyboard · Support
        ("vcard:rs-188", 2), // Double Down · Support
        ("vcard:aw-243", 1), // Academic Advisor · Support
    ];
}
