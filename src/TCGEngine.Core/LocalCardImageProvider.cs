// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Security.Cryptography;

namespace TCGEngine.Core;

/// <summary>
/// Card illustrations from a folder the player already has, for a game whose cards have no printing.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why this exists next to the printed-set providers.</b> A provider is asked for a card by name, by
/// set code and by collector number, and that is a question only a published card can answer. The
/// set written for a project has no such card: "Ember Wisp" and "Granite Titan" are written
/// for this project, they have no set code and no collector number, and no service is going to have a
/// picture of them. Asking a printed-set source for one returns nothing, and a dialog that offers to download
/// ninety-nine images out of a hundred is worse than no dialog at all.
/// </para>
/// <para>
/// <b>So a game with its own cards gets its own source, and the dialog is the same one.</b> A player
/// who wants illustrations for those cards puts PNGs in a folder, and this provider finds them. The
/// store, the downloader, the progress count, the budget and the cancellation are unchanged - they
/// never knew where the bytes came from.
/// </para>
/// <para>
/// <b>It never reaches the network.</b> A local folder is the right answer for a card nobody publishes,
/// and a provider that silently went to the internet would be a data exfiltration story in a feature
/// whose whole point is "your pictures stay with you".
/// </para>
/// </remarks>
public sealed class LocalCardImageProvider : ICardImageProvider
{
    private readonly string _root;

    /// <summary>Creates a provider over one folder.</summary>
    /// <param name="root">
    /// The folder holding the pictures. A missing folder is not an error here: the provider is asked
    /// about a card, answers "not offered", and the caller decides what to do about a game that has no
    /// illustrations yet.
    /// </param>
    public LocalCardImageProvider(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        _root = root;
    }

    /// <summary>The folder this provider reads.</summary>
    public string Root => _root;

    /// <inheritdoc/>
    public string Name => $"Local folder ({System.IO.Path.GetFileName(_root.TrimEnd(System.IO.Path.DirectorySeparatorChar))})";

    /// <summary>
    /// Every picture in the folder, by the file name it is filed under.
    /// </summary>
    /// <remarks>
    /// <b>Read once, because a folder scan is the expensive part.</b> A 500-card deck over a folder
    /// of five thousand files would otherwise stat five thousand files five hundred times, and the
    /// downloader's one-card-at-a-time loop is exactly the shape that makes that visible.
    ///
    /// <b>Indexed by the name a file may be found under, in three spellings.</b> A player renaming a
    /// file to "granite_titan.png" and one writing "Granite Titan.png" both mean the same card, and a
    /// provider that only understood one of them would report a card it is looking at as missing.
    /// </remarks>
    public IReadOnlyDictionary<string, string> Index()
    {
        var treffer = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (!System.IO.Directory.Exists(_root))
            return treffer;

        foreach (var pfad in System.IO.Directory.EnumerateFiles(_root, "*.png", SearchOption.AllDirectories))
        {
            var datei = System.IO.Path.GetFileNameWithoutExtension(pfad);

            if (string.IsNullOrWhiteSpace(datei))
                continue;

            // The first spelling wins, so a nested folder cannot shadow a picture at the top level.
            treffer.TryAdd(datei, pfad);
            treffer.TryAdd(datei.Replace('_', ' ').Replace('-', ' '), pfad);
        }

        return treffer;
    }

    /// <inheritdoc/>
    public Task<CardImageFetch?> FetchAsync(
        CardImageKey key, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        cancellation.ThrowIfCancellationRequested();

        var index = Index();

        // A card is addressed by name here, because that is all this set has: no set code, no
        // collector number. The other two are still accepted, because a player who files a picture
        // under the printed name of a card they added to a custom set will have used the collector
        // number, and refusing to look for it would be a rule nobody asked for.
        var kandidaten = new[] { key.CardName, key.CollectorNumber, key.SetCode };

        foreach (var kandidat in kandidaten)
        {
            if (string.IsNullOrWhiteSpace(kandidat))
                continue;

            if (index.TryGetValue(kandidat, out var pfad) is false)
                continue;

            var bytes = System.IO.File.ReadAllBytes(pfad);

            return Task.FromResult<CardImageFetch?>(
                new CardImageFetch(bytes, pfad, Convert.ToHexString(SHA256.HashData(bytes))));
        }

        return Task.FromResult<CardImageFetch?>(null);
    }

    /// <summary>
    /// The cards this provider can serve, so a caller can say what it has before asking.
    /// </summary>
    /// <remarks>
    /// The downloader asks one card at a time and reports per card, so this is for the question a
    /// player asks first: "is it worth opening the dialog at all". A game whose illustrations are
    /// not on this disk is one the dialog should say no to, and say so before offering a button.
    /// </remarks>
    public IReadOnlyList<string> AvailableCardNames() =>
        Index().Keys
            .Where(k => k.Any(char.IsLetter))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
            .ToList();
}
