// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>
/// The presentation treatments a card illustration can carry, and the one rule for reading them.
/// </summary>
/// <remarks>
/// <para>
/// <b>Two presentations, one source of truth.</b> <see cref="Foil"/> and <see cref="Etched"/> are
/// the only treatments the client draws differently; <c>nonfoil</c> is the ordinary printing and is
/// therefore <see cref="None"/>. The source's per-printing <c>finishes</c> array is the authority,
/// and it describes what a printing was offered in, not which copy a player owns.
/// </para>
/// <para>
/// <b>Fail closed.</b> A missing, malformed or unrecognized entry yields no finish rather than a
/// guess: an unknown value must never be reported as foil, and a legacy boolean or a rarity must
/// never be used to invent one.
/// </para>
/// <para>
/// <b>Etched wins.</b> A printing offered in both foil and etched is stored as etched, because the
/// etched treatment is the more specific of the two.
/// </para>
/// </remarks>
public static class CardFinish
{
    /// <summary>No special treatment: an ordinary printing, or nothing that could be verified.</summary>
    public const string None = "";

    /// <summary>The foil treatment.</summary>
    public const string Foil = "foil";

    /// <summary>The etched-foil treatment, which takes precedence over plain foil.</summary>
    public const string Etched = "etched";

    /// <summary>Every value a recognized finishes list may contain.</summary>
    private static readonly string[] Known = ["nonfoil", Foil, Etched];

    /// <summary>
    /// The presentation a printing source's <c>finishes</c> list denotes, or <see cref="None"/> when the list
    /// is empty or holds anything that is not a recognized treatment.
    /// </summary>
    public static string FromFinishes(IEnumerable<string>? finishes)
    {
        if (finishes is null) return None;

        var etched = false;
        var foil = false;

        foreach (var finish in finishes)
        {
            if (!Known.Contains(finish, StringComparer.Ordinal)) return None;

            if (string.Equals(finish, Etched, StringComparison.Ordinal)) etched = true;
            else if (string.Equals(finish, Foil, StringComparison.Ordinal)) foil = true;
        }

        return etched ? Etched : foil ? Foil : None;
    }

    /// <summary>
    /// Keeps only a recognized presentation value, so a stored or hand-edited finish cannot become
    /// something the client would try to draw.
    /// </summary>
    public static string Sanitize(string? finish) =>
        string.Equals(finish, Etched, StringComparison.Ordinal) ? Etched
        : string.Equals(finish, Foil, StringComparison.Ordinal) ? Foil
        : None;

    /// <summary>What a value starts with that names a version of a card its rules module knows (<see cref="ICopyVersions"/>).</summary>
    public const string VersionPrefix = "version:";

    /// <summary>
    /// Whether this value has the form of a module's version: the prefix and a short name of lower-case letters, digits,
    /// dots and dashes. The form only - which versions a card has is the module's answer.
    /// </summary>
    public static bool IsVersion(string? finish) =>
        finish is not null && finish.Length > VersionPrefix.Length && finish.Length <= 48
        && finish.StartsWith(VersionPrefix, StringComparison.Ordinal)
        && finish.AsSpan(VersionPrefix.Length).IndexOfAnyExcept(VersionLetters) < 0;

    private static readonly System.Buffers.SearchValues<char> VersionLetters =
        System.Buffers.SearchValues.Create("abcdefghijklmnopqrstuvwxyz0123456789.-");

    /// <summary>
    /// What a copy in a match may carry: a foil treatment as <see cref="Sanitize"/> keeps it, or a module's version.
    /// A reader that knows only the first two shows such a copy as an ordinary one.
    /// </summary>
    public static string SanitizeCopy(string? finish) => IsVersion(finish) ? finish! : Sanitize(finish);
}
