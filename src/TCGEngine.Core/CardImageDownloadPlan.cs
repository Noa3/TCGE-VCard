// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Runtime.InteropServices;

namespace TCGEngine.Core;

/// <summary>
/// The pictures a deck needs, and where a portable install should keep them.
/// </summary>
/// <remarks>
/// <para>
/// <b>Beside the client, not in an application folder.</b> That is the requirement and it is also
/// what makes a portable installation work: a client on a USB stick downloads its pictures onto
/// the stick, and a second machine with the same stick has the same library. A per-user cache
/// would put them where a reinstall loses them and where a second copy of the game cannot see
/// them.
/// </para>
/// <para>
/// <b>Tested by writing, not by checking permissions.</b> "Can I write here" has several answers
/// on Windows depending on the folder's flags, the process token and the elevation state, and
/// only one of them is the one that matters: does a file appear. Program Files without
/// administrator rights is the case this exists for, and it fails at the write, not at a
/// permission check.
/// </para>
/// <para>
/// <b>One folder per game.</b> The store is built with a game id, so two games never share a
/// directory and a card name that means different things in two games cannot collide.
/// </para>
/// </remarks>
public static class CardImageLibrary
{
    /// <summary>The folder name, below the client's own directory.</summary>
    public const string FolderName = "card-images";

    /// <summary>
    /// The folder beside a given executable, or null when there is none that can be written to.
    /// </summary>
    /// <param name="executablePath">
    /// The running binary's path, an empty string, or null. All three mean the same thing: there
    /// is no client folder to put anything beside.
    /// </param>
    public static string? BesideExecutable(string? executablePath)
    {
        if (string.IsNullOrEmpty(executablePath))
            return null;

        var ordner = Path.GetDirectoryName(executablePath);

        if (string.IsNullOrEmpty(ordner))
            return null;

        var ordnerBilder = Path.Combine(ordner, FolderName);

        try
        {
            Directory.CreateDirectory(ordnerBilder);

            // Der Schreibtest. Ein Ordner kann existieren und trotzdem nicht beschreibbar sein,
            // und das ist unter Windows der haeufigere Fall.
            var probe = Path.Combine(ordnerBilder, ".write-probe");
            File.WriteAllText(probe, string.Empty);
            File.Delete(probe);

            return ordner;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// The distinct illustrations a deck needs, in deck order and without repeats.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Four copies of one card is one download.</b> This list is the budget the player reads
    /// before agreeing to anything, and a 60-card deck with four copies of one card would say "183
    /// requests" without the deduplication - and a player who believes that number does not press
    /// the button.
    /// </para>
    /// <para>
    /// <b>Deck order, not sorted.</b> The first cards a player looks at are downloaded first, so
    /// a run cancelled after thirty images has the thirty that matter. A sorted list would give
    /// the same thirty every time and none of them might be in play.
    /// </para>
    /// <para>
    /// <b>The whole key, not the name.</b> The same name from two sets is two pictures, and so is
    /// the same set with two collector numbers - that is the entire reason CardImageKey has three
    /// fields.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<CardImageKey> NeededFor(IReadOnlyList<CardImageKey> deckCards)
    {
        ArgumentNullException.ThrowIfNull(deckCards);

        var gesehen = new HashSet<string>(StringComparer.Ordinal);
        var gebraucht = new List<CardImageKey>();

        foreach (var key in deckCards)
        {
            if (gesehen.Add(key.Key))
                gebraucht.Add(key);
        }

        return gebraucht;
    }
}
