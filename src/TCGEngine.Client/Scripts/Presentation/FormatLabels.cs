// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The one place that maps a format id to the localization key naming it on a shelf.
/// </summary>
/// <remarks>
/// <para>
/// <b>The mapping is derived from the modules' published sets, not from a list of names here.</b>
/// A list of names here once fell behind the formats registered later, which then printed their raw id in the
/// lobby. A name is looked up where names are authoritative: each game module's own format list. A format a
/// module publishes therefore has a label key by construction, and the only thing that can still be missing is
/// the key inside the locale catalogues, which the catalogue tests check in all five languages.
/// </para>
/// <para>
/// The key shape is the established one: the id with its dashes replaced by underscores, under
/// <c>lobby.format.</c>. Each game builds its keys from its own literal start, so an edition's catalogue keeps
/// only the names of the formats it carries.
/// </para>
/// </remarks>
public static class FormatLabels
{
    /// <summary>
    /// The localization key naming this format, or null when no game module publishes a format of
    /// that name — an id the client has never seen, which the lobby keeps printing literally.
    /// </summary>
    public static string? LabelKey(string? formatId)
    {
        var id = formatId?.ToLowerInvariant();
        if (string.IsNullOrEmpty(id))
            return null;

        var key = id.Replace('-', '_');
        if (VCardFormat.ByName(id) is not null && key.StartsWith("vcard_", StringComparison.Ordinal))
            return "lobby.format.vcard_" + key["vcard_".Length..];
        return null;
    }

    /// <summary>
    /// The order a player reads the formats in: each game's formats as a group, in the order the games registered,
    /// with a game's most-asked formats first. Within a group the server's own order stays.
    /// </summary>
    public static string[] Shelved(IEnumerable<string> formats) => formats.Distinct().OrderBy(Shelf).ToArray();

    private static int Shelf(string id)
    {
        if (VCardFormat.ByName(id) is not null) return 3;
        return 5;
    }


}
