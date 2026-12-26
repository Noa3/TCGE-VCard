// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>Cosmetic timing and displacement, unrelated to rules or damage.</summary>
public readonly record struct CombatMotionStyle(float Duration, float Advance, float Lift, float TiltDegrees, bool Crisp);
public readonly record struct DamageStyle(string Accent, int Sides, float Seconds, float LabelClearance = 0);
public enum ResultMotif { Sigil, Hexagon, Chevron, Compass, Mended }
public readonly record struct ResultStyle(ResultMotif Motif, float IntroSeconds);

/// <summary>Visual vocabulary and geometry presets, not field capacities or game rules.</summary>
/// <remarks>
/// <see cref="Title"/> is the letter-spaced brand mark of the table and stays the same in every language.
/// <see cref="StackLabel"/> and <see cref="ResourceLabel"/> are the German captions; what a player reads comes from
/// <see cref="StackLabelKey"/> and <see cref="ResourceLabelKey"/> in the player's language (the German catalogue
/// holds exactly these captions, which a test pins). The literal pair stays for readers not moved to the keys yet.
/// </remarks>
public sealed record MatchPresentationProfile(string Id, string Title, string Accent, string Secondary,
    int FieldColumns, string StackLabel, string ResourceLabel, float MinimumFov)
{
    /// <summary>Catalogue key of the stack panel's caption (<see cref="StackLabel"/> in German).</summary>
    public string StackLabelKey { get; init; } = "match.stack.caption.effects";
    /// <summary>Catalogue key of the resource caption (<see cref="ResourceLabel"/> in German).</summary>
    public string ResourceLabelKey { get; init; } = "match.resources.caption.resources";
    public CombatMotionStyle CombatMotion { get; init; } = new(.9f, .38f, .28f, 10, false);
    public ResultStyle Result { get; init; } = new(ResultMotif.Sigil, .95f);
    public string SoundBank { get; init; } = "neutral";
    public string SoundscapeBank { get; init; } = "neutral";
    public DamageStyle Damage { get; init; } = new("ffc28a",0,1.1f);
    public bool IsDuel => FieldColumns > 0;
    /// <summary>
    /// The table of a game whose every step passes priority around a stack, with mana pools: the priority guide in
    /// the turn line, the mana row of the HUD, the overview camera over a shared table and its combat helpers.
    /// </summary>
    public bool PriorityTable { get; init; }
    /// <summary>The table a screen shows before a room names its game: the edition's first table.</summary>
    public static MatchPresentationProfile Default =>
        VCard;
    // Shared duel code compares against these two; no table of this edition is either, so they are distinct and unreachable.
    public static readonly MatchPresentationProfile Master = new("duel.wide", "T C G E N G I N E", "f0c681", "9fd9d4", 5, "", "", 43);
    public static readonly MatchPresentationProfile Speed = new("duel.narrow", "T C G E N G I N E", "ffbd74", "ef7199", 3, "", "", 43);
    public static readonly MatchPresentationProfile Generic = new("generic", "T C G E N G I N E  /  T A B L E", "a7b6c5", "78cabc", 0, "EFFEKTE", "Ressourcen", 43) { CombatMotion = new(.7f, .32f, .24f, 8, false), Result = new(ResultMotif.Compass, .72f) };

    /// <summary>
    /// The VCard table: a livestream stage in the brand's navy, cyan and pink, not a duel board.
    /// </summary>
    /// <remarks>
    /// <b>Zero field columns on purpose.</b> <see cref="IsDuel"/> means "a duel board with this many
    /// columns" to the duel layout, the platform shader and the corner modules; VCard has no columns, and
    /// its zones are placed by <see cref="VCardStageLayout"/> instead. Its sounds are its own: the music
    /// that grows with the match (<c>VCardPartyMusic</c>) and effects tuned to it.
    /// </remarks>
    public static readonly MatchPresentationProfile VCard = new("vcard", "V C A R D   ·   L I V E", "5fd6ff", "ff6fb5", 0, "EFFEKTE", "Punkte", 36.4f)
    {
        Damage = new("ff8fc8", 4, .8f, 18), CombatMotion = new(.58f, .44f, .24f, 6, true), Result = new(ResultMotif.Hexagon, .6f),
        ResourceLabelKey = "match.resources.caption.points", SoundBank = "vcard", SoundscapeBank = "vcard",
    };

    /// <summary>Whether this is the stage table of a game whose zones stand on a stage, not on a duel board.</summary>
    public bool IsStage =>
        this == VCard;

    /// <summary>
    /// The profile for a room: its game, then its format.
    /// </summary>
    /// <remarks>
    /// The format names alone already decide since the game modules publish qualified ones (a game's name before the
    /// format's). The game id still answers for a room of the stage game that named no format,
    /// which <see cref="FromFormat"/> would send to the edition's first table. A stale game id paired with another game's
    /// format falls back to the format lookup, so the order of <c>SetGameFormat</c> and <c>SetArtworkGame</c>
    /// - the app calls them in that order - does not matter.
    /// </remarks>
    public static MatchPresentationProfile For(string? gameId, string? format)
    {
        if (string.IsNullOrEmpty(format) && string.Equals(gameId, VCardOffer.GameId, StringComparison.OrdinalIgnoreCase))
            return VCard;

        return FromFormat(format);
    }

    /// <summary>
    /// The profile for a format id from room metadata.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The game modules publish their formats; the client asks them instead of keeping a copy.</b>
    /// This switch used to be a hand-typed list of names, and it described a three-format world after
    /// the module had registered <c>master-duel</c>, <c>tcg</c> and <c>ocg</c> — those tables silently
    /// fell to <see cref="Generic"/>, which has zero field columns, so a Master Rule 2020 duel got no
    /// duel field layout at all (ROADMAP M5al). The list could not fail loudly; that is why the decision
    /// is now a lookup in the format list each game module publishes (each module's format list and the
    /// others), the same
    /// published sets the registry validates against, so a format added to a module arrives on the
    /// table together with its geometry.
    /// </para>
    /// <para>
    /// A name no module answers for still gets <see cref="Generic"/>: "future.game-v1" is a server
    /// talking about a game this client has never seen, and a neutral table is the honest answer
    /// (a test pins that unknown ids stay neutral). The guard test
    /// FormatPresentationGuardTests makes sure no <em>published</em> format can end up there again.
    /// </para>
    /// </remarks>
    public static MatchPresentationProfile FromFormat(string? format)
    {
        var id = format?.ToLowerInvariant();
        if (string.IsNullOrEmpty(id))
            return VCard; // the room named no format; this edition has one table

        if (VCardFormat.ByName(id) is not null)
            return VCard;

        return Generic;
    }

}
