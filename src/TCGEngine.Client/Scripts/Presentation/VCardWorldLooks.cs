// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>One World of the VCard catalogue and the look the stage wears while it is in play.</summary>
/// <param name="Key">The card's set and number (<c>fp-229</c>); the look is <c>Assets/VCardWorlds/looks/&lt;Key&gt;.tres</c>.</param>
public sealed record VCardWorldEntry(string Key, string Name, string Element);

/// <summary>
/// Which World the VCard stage wears, read from the received view alone, and where its look lies. Godot-free, so the
/// managed tests read the same answer the stage does.
/// </summary>
/// <remarks>
/// <para>
/// <b>Only public facts.</b> The look follows the face-up card on the shared World Spot. Hands and decks of the other
/// player are never read; the viewer's own hand only says which looks are worth loading before they are needed
/// (<see cref="WorthLoading"/>).
/// </para>
/// <para>
/// <b>Every World has its own file.</b> The list below is checked against the catalogue by the managed tests: a World
/// the catalogue adds without a look fails there, not on the table.
/// </para>
/// </remarks>
public static class VCardWorldLooks
{
    public const string Folder = "res://Assets/VCardWorlds/";

    /// <summary>The 42 Worlds by key, name and printed element (Neutral for none).</summary>
    public static readonly IReadOnlyList<VCardWorldEntry> All =
    [
        new("aw-213", "Shimmering Depths", "Water"), new("aw-214", "Crystal Cove", "Water"), new("aw-215", "Cosmic Lighthouse", "Electric"),
        new("aw-216", "Power Grid", "Electric"), new("aw-217", "Sacred Grove", "Grass"), new("aw-218", "Spring Path", "Grass"),
        new("aw-219", "Crimson Festival", "Fire"), new("aw-220", "Strombolian Cradle", "Fire"), new("aw-221", "Service Corridor", "Platinum"),
        new("aw-222", "Vaulted Treasury", "Platinum"), new("aw-223", "Grand Quarter", "Neutral"), new("aw-224", "Velvet Concord", "Neutral"),
        new("aw-225", "Sporelit Cavern", "Neutral"), new("aw-226", "Sweet Doughmain", "Neutral"), new("aw-227", "Konbini", "Neutral"),
        new("dc-241", "Jade Reflection", "Water"), new("dc-242", "Neon Clawcade", "Electric"), new("dc-243", "Morning Wood", "Grass"),
        new("dc-244", "Charred Dominion", "Fire"), new("dc-245", "Chestplate Chamber", "Platinum"), new("dc-246", "Holy Grail", "Divine"),
        new("dc-247", "Guilded Paradox", "Divine"), new("dc-248", "Stream Room", "Chaos"), new("dc-249", "Goon Cave", "Chaos"),
        new("dc-250", "A Kitchen", "Neutral"), new("dc-251", "Shitposters HQ", "Neutral"), new("fp-229", "Sunken City", "Water"),
        new("fp-230", "Kitty Pool", "Water"), new("fp-231", "The Atrium", "Grass"), new("fp-232", "Waifu Gardens", "Grass"),
        new("fp-233", "Molten Outlet", "Fire"), new("fp-234", "The Fire Place", "Fire"), new("fp-235", "Cyber City", "Electric"),
        new("fp-236", "County Fair", "Electric"), new("fp-237", "Lab", "Platinum"), new("fp-238", "Station 8008-S", "Platinum"),
        new("fp-239", "Art Block", "Chaos"), new("fp-240", "Withered Hollow", "Chaos"), new("fp-241", "Artist Alley", "Divine"),
        new("fp-242", "Golden Gates", "Divine"), new("fp-243", "Cosplay Closet", "Neutral"), new("fp-244", "WIP", "Neutral"),
    ];

    /// <summary>The eight looks every World builds on, one per element and the neutral one.</summary>
    public static readonly IReadOnlyList<string> Bases = ["water", "electric", "grass", "fire", "platinum", "divine", "chaos", "neutral"];

    private static readonly Dictionary<string, VCardWorldEntry> ByKey = All.ToDictionary(world => world.Key, StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, VCardWorldEntry> ByCardName = All.ToDictionary(world => world.Name, StringComparer.OrdinalIgnoreCase);

    public static string LookPath(string key) => Folder + "looks/" + key + ".tres";
    public static string BasePath(string element) => Folder + "bases/" + element.ToLowerInvariant() + ".tres";

    /// <summary>The World a card is, by its printing (set code and number) or, without one, by its name; null for any other card.</summary>
    public static VCardWorldEntry? Of(string? name, string? setCode = null, string? collectorNumber = null)
    {
        if (!string.IsNullOrWhiteSpace(setCode) && int.TryParse(collectorNumber, out var number)
            && ByKey.TryGetValue(setCode.Trim().ToLowerInvariant() + "-" + number, out var printed)
            && string.Equals(printed.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase)) return printed;
        return name is not null && ByCardName.TryGetValue(name.Trim(), out var named) ? named : null;
    }

    public static VCardWorldEntry? Of(CardView card) => Of(card.Name, card.SetCode, card.CollectorNumber);

    /// <summary>
    /// The World the stage wears: the face-up card lying on the shared World Spot (the last one, if a view ever carries
    /// two), or null while the spot is empty or holds a card the viewer may not see.
    /// </summary>
    public static VCardWorldEntry? InPlay(PlayerView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        foreach (var zone in view.Zones)
        {
            if (zone.Zone.Kind != ZoneKind.WorldZone || zone.Zone.Owner is not null) continue;
            for (var i = zone.Cards.Count - 1; i >= 0; i--)
            {
                var card = zone.Cards[i];
                if (!card.Revealed) continue;
                var known = view.AllKnownCards.FirstOrDefault(candidate => candidate.Id == card.Id);
                var world = known is not null ? Of(known) : Of(card.Name);
                if (world is not null) return world;
            }
        }
        return null;
    }

    /// <summary>
    /// The looks worth loading ahead: the World in play and the Worlds in the viewer's own hand. Nothing of the other
    /// player's hand or deck is read.
    /// </summary>
    public static IReadOnlyList<VCardWorldEntry> WorthLoading(PlayerView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        var wanted = new List<VCardWorldEntry>();
        if (InPlay(view) is { } playing) wanted.Add(playing);
        var known = view.AllKnownCards.GroupBy(card => card.Id).ToDictionary(group => group.Key, group => group.First());
        foreach (var zone in view.Zones.Where(zone => zone.Zone is { Kind: ZoneKind.Hand } && zone.Zone.Owner == view.Viewer))
            foreach (var card in zone.Cards)
                if (card.Revealed && (known.TryGetValue(card.Id, out var data) ? Of(data) : Of(card.Name)) is { } world && !wanted.Contains(world))
                    wanted.Add(world);
        return wanted;
    }
}

/// <summary>What the stage shows a moment into a change of World: how far the lights dipped, where the wave is and how far the new look has taken over.</summary>
/// <param name="Dip">0 lights as they are, 1 at their lowest.</param>
/// <param name="Front">The wave's distance from the World Spot in table units; <see cref="float.PositiveInfinity"/> when there is no wave.</param>
/// <param name="Fade">How far the new look has taken over where the wave has passed (all of it without a wave), 0..1.</param>
/// <param name="Edge">The light of the wave's crest, 0..1.</param>
/// <param name="Swapped">True once the screens and the surroundings belong to the new World.</param>
public readonly record struct VCardWorldMoment(float Dip, float Front, float Fade, float Edge, bool Swapped, bool Done);

/// <summary>
/// The change of World as an event of about one and a half seconds: the lights dip, a wave runs out from the World Spot
/// over floor and crowd and leaves the new venue behind it. With reduced motion a short plain fade; when a player joins,
/// reconnects or seeks a replay the new look stands at once.
/// </summary>
public static class VCardWorldShift
{
    public const double Seconds = 1.5, PlainSeconds = .5;

    /// <summary>How far the wave reaches: past the last row of the house.</summary>
    public const float Reach = 30f;

    /// <summary>The moment <paramref name="elapsed"/> seconds into a change; <paramref name="plain"/> for reduced motion.</summary>
    public static VCardWorldMoment At(double elapsed, bool plain)
    {
        if (plain)
        {
            var fade = (float)Math.Clamp(elapsed / PlainSeconds, 0, 1);
            return new(0, float.PositiveInfinity, Smooth(fade), 0, fade >= .5f, elapsed >= PlainSeconds);
        }
        var t = (float)Math.Max(elapsed, 0);
        // Down in .3 s, held while the wave sets off, up again by the end.
        var dip = t < .3f ? Smooth(t / .3f) : t < .55f ? 1 : 1 - Smooth((t - .55f) / .95f);
        var run = Math.Clamp((t - .25f) / 1.0f, 0, 1);
        var front = run <= 0 ? 0 : Reach * (1 - (1 - run) * (1 - run));
        var edge = run <= 0 ? 0 : (1 - Smooth((t - 1.05f) / .4f)) * Smooth(Math.Min(1, (t - .25f) / .12f));
        var done = t >= Seconds;
        return done ? new(0, float.PositiveInfinity, 1, 0, true, true) : new(dip * .62f, front, 1, edge, t >= .45f, false);
    }

    /// <summary>The look standing, with no event.</summary>
    public static VCardWorldMoment Standing => new(0, float.PositiveInfinity, 1, 0, true, true);

    private static float Smooth(float x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }
}
