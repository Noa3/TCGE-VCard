// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Security.Cryptography;
using System.Text.Json;

namespace TCGEngine.Core;

/// <summary>
/// One card's illustration on disk, addressed the way every image provider addresses it.
/// </summary>
/// <remarks>
/// <para>
/// <b>Set code plus collector number, never the printed name alone.</b> One card name exists in
/// dozens of printings with different artwork, and a folder per name would keep whichever one
/// happened to be downloaded first. The pair identifies an edition, and an edition is what an
/// image provider has.
/// </para>
/// <para>
/// <b>The name travels anyway, for the file on disk.</b> A folder named "Card Name (SET)" is
/// readable to a person looking for it, and the collector number is what makes it unambiguous
/// to a machine.
/// </para>
/// </remarks>
/// <param name="CardName">The printed card name.</param>
/// <param name="SetCode">The set code, as the provider spells it.</param>
/// <param name="CollectorNumber">The collector number within that set.</param>
public readonly record struct CardImageKey(string CardName, string SetCode, string CollectorNumber)
{
    /// <summary>
    /// A stable key for a dictionary, a file name or a manifest row.
    /// </summary>
    /// <remarks>
    /// <b>Built from the fields, not from a hash of them.</b> A hash would be shorter and would
    /// need a reverse lookup to tell a player which picture they are looking at. Here the key is
    /// readable, and readable is what a directory of five thousand entries needs to be.
    /// </remarks>
    public string Key =>
        $"{Sanitize(CardName)} ({Sanitize(CollectorNumber)}) [{Sanitize(SetCode)}]";

    /// <summary>
    /// Strips what a file name may not contain, so one awkward card name cannot break a download.
    /// </summary>
    /// <remarks>
    /// Replaces rather than rejects. "Vraska, Grad of Awe" is a real card, and refusing to store
    /// it over a comma would mean the engine has no picture for it at all - which is exactly the
    /// failure a fallback illustration exists to prevent.
    /// </remarks>
    public static string Sanitize(string text) =>
        string.Concat(text.Select(c =>
            char.IsLetterOrDigit(c) || c is '-' or '_' or ' ' ? c : '_'));
}

/// <summary>
/// A file on disk that is a card's illustration.
/// </summary>
/// <remarks>
/// <para>
/// <b>Size and format, because "the file is there" is not the question.</b> A twelve-byte HTML
/// error page saved under a card's name is a file, and drawing it produces a grey rectangle with no
/// way to tell a broken image from a missing one. The bytes are checked when they arrive, so a
/// provider that answers every request with an error is caught on the first card rather than
/// after three thousand.
/// </para>
/// <para>
/// <b>The checksum answers "did this change".</b> Providers re-encode images when they feel like it,
/// and a client that re-downloads on every start spends its whole data allowance on the first
/// launch and does nothing useful afterwards.
/// </para>
/// </remarks>
/// <param name="Key">Which card this is the picture of.</param>
/// <param name="Path">Where the file is.</param>
/// <param name="Size">How many bytes it is.</param>
/// <param name="Checksum">What the bytes hash to, for comparison against a fresh download.</param>
public sealed record CardImage(CardImageKey Key, string Path, long Size, string Checksum)
{
    /// <summary>
    /// The printing's presentation treatment (<c>foil</c> or <c>etched</c>), or empty for an
    /// ordinary printing.
    /// </summary>
    /// <remarks>
    /// An additive member with a default, so the positional constructor and the deconstruction that
    /// older call sites use keep working unchanged. Only values recognized by
    /// <see cref="CardFinish.Sanitize"/> are ever stored here.
    /// </remarks>
    public string Finish { get; init; } = "";

    /// <summary>
    /// The printing's named foil treatment (<c>traditional</c>, <c>surge</c>, ...), or empty. Only
    /// values recognized by <see cref="CardFoilTreatment.Sanitize"/> are ever stored here. Additive,
    /// so old call sites are unaffected.
    /// </summary>
    public string FoilTreatment { get; init; } = "";

    /// <summary>
    /// The printing's image-layout class (<c>normal</c>, <c>full-art</c>, <c>special</c>), or empty.
    /// Only values recognized by <see cref="CardArtLayout.Sanitize"/> are ever stored here.
    /// </summary>
    public string ArtLayout { get; init; } = "";

    /// <summary>Whether the printing's art is textless, as verified from metadata.</summary>
    public bool Textless { get; init; }
    public string Artist { get; init; } = "";

    /// <summary>The smallest plausible PNG for a card illustration.</summary>
    public const long MinimumSize = 512;

    /// <summary>
    /// Whether these bytes are a PNG, by signature rather than by extension.
    /// </summary>
    /// <remarks>
    /// <b>The signature, because the extension is what the downloader asked for.</b> A server that
    /// answers with an error page under the name ".png" is the normal failure, not the exotic one,
    /// and a check on the name would pass it.
    /// </remarks>
    public static bool IsPng(byte[] bytes) =>
        bytes.Length >= 8
        && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47
        && bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A;

    /// <summary>The checksum a stored file is compared against.</summary>
    public static string Compute(byte[] bytes) =>
        Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}

/// <summary>
/// What is on disk for one game: which cards have an illustration, and which are known not to.
/// </summary>
/// <remarks>
/// <para>
/// <b>A manifest, not a scan.</b> Walking a directory of five thousand files at every draw is a
/// directory walk per card per frame; reading one file at startup is one read. The manifest also
/// answers a question a directory cannot - which cards were known and simply have no picture,
/// which is what tells the downloader what is worth asking for.
/// </para>
/// <para>
/// <b>One folder per game, and the game id is the name.</b> A "card" means nothing across games: a
/// card from one game and a card from another share a collector number more often than anyone
/// would like. The subfolder is not tidiness, it is what keeps two different pictures under two
/// different names.
/// </para>
/// <para>
/// <b>The root sits beside the built client, not inside it.</b> A game update replaces the program
/// folder and everything in it, and pictures the player downloaded are not something an update
/// should be able to delete.
/// </para>
/// </remarks>
public sealed class CardImageStore
{
    private readonly Dictionary<string, CardImage> _images = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _missing = new(StringComparer.OrdinalIgnoreCase);

    // One lock for the two sets: the background picture feed saves on its own thread while the scene reads.
    private readonly object _gate = new();

    // Every store of the process that writes a manifest takes this one, so two stores over one folder (the feed and a
    // download dialog) never interleave their read-merge-write of the file.
    private static readonly object ManifestGate = new();

    /// <summary>Creates a store rooted at the given path, for one game.</summary>
    /// <param name="root">The folder holding one subfolder per game.</param>
    /// <param name="gameId">Which game this store is for.</param>
    public CardImageStore(string root, string gameId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentException.ThrowIfNullOrWhiteSpace(gameId);

        GameId = gameId;
        Root = Path.Combine(root, CardImageKey.Sanitize(gameId));
    }

    /// <summary>Which game this store belongs to.</summary>
    public string GameId { get; }

    /// <summary>Where this game's pictures live.</summary>
    public string Root { get; }

    /// <summary>Where this game's manifest lives.</summary>
    public string ManifestPath => Path.Combine(Root, "manifest.json");

    /// <summary>How many illustrations are on disk.</summary>
    public int Count { get { lock (_gate) return _images.Count; } }

    /// <summary>
    /// The picture for a card, or null when there is none and nothing has been asked yet.
    /// </summary>
    public CardImage? Find(CardImageKey key) { lock (_gate) return _images.GetValueOrDefault(key.Key); }

    /// <summary>Whether a card has been looked for and not found.</summary>
    /// <remarks>
    /// Kept apart from "not looked for" because the two answer different questions to the
    /// downloader: the first is a card to ask the provider about, the second is a card to leave
    /// alone. Confusing them means asking for a card the provider does not have on every start.
    /// </remarks>
    public bool IsMissing(CardImageKey key) { lock (_gate) return _missing.Contains(key.Key); }

    /// <summary>Records that a card has no illustration, so it is not asked for again this session.</summary>
    public void MarkMissing(CardImageKey key) { lock (_gate) _missing.Add(key.Key); }

    /// <summary>
    /// Writes an illustration and returns where it landed.
    /// </summary>
    /// <remarks>
    /// The bytes are checked before anything is written, because a rejected download that has already
    /// overwritten the last good copy leaves the player with nothing rather than with something old.
    /// </remarks>
    /// <exception cref="InvalidDataException">The bytes are not a usable PNG.</exception>
    ///
    /// <param name="finish">
    /// The printing's verified presentation treatment, or empty. Optional, so the two-argument call
    /// an ordinary printing makes keeps working.
    /// </param>
    /// <param name="foilTreatment">
    /// The verified named foil treatment, or empty. When empty the ordinary label is derived from
    /// <paramref name="finish"/> (foil to <c>traditional</c>, etched to <c>foil-etched</c>) as a
    /// backward fallback; an explicit unknown value is dropped rather than mislabelled.
    /// </param>
    /// <param name="artLayout">The verified image-layout class, or empty.</param>
    /// <param name="textless">Whether the printing's art is textless.</param>
    public string Save(
        CardImageKey key,
        byte[] bytes,
        string finish = "",
        string? foilTreatment = null,
        string artLayout = "",
        bool textless = false,
        string artist = "")
    {
        ArgumentNullException.ThrowIfNull(bytes);

        if (!CardImage.IsPng(bytes))
            throw new InvalidDataException($"Image for '{key.Key}' is not a PNG.");

        if (bytes.Length < CardImage.MinimumSize)
            throw new InvalidDataException(
                $"Image for '{key.Key}' is {bytes.Length} bytes, below the "
                + $"{CardImage.MinimumSize} a card illustration cannot be.");

        Directory.CreateDirectory(Root);

        var path = Path.Combine(Root, key.Key + ".png");

        // Write to a temporary file and then move it. An interrupted download would otherwise leave
        // half a file under a card's name, and the next session would take it for complete - because
        // the file exists.
        // A deterministic .tmp name may belong to another writer or point outside the cache.
        // Own one exclusively created sibling and clean up only that entry on failed publication.
        var temp = Path.Combine(Root, ".tcg-image-pixels-" + Guid.NewGuid().ToString("N") + ".partial");
        var owned = false;
        Exception? failure = null;
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                owned = true;
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
            owned = false;
        }
        catch (Exception error)
        {
            failure = error;
            throw;
        }
        finally
        {
            if (owned)
            {
                try { File.Delete(temp); }
                catch (Exception cleanupFailure) when (failure is not null)
                {
                    // Keep a double filesystem failure inside the downloader's existing per-image IO boundary.
                    // Unexpected/programming exceptions still propagate as the original aggregate category.
                    if ((failure is IOException or UnauthorizedAccessException) && (cleanupFailure is IOException or UnauthorizedAccessException))
                        throw new IOException("Image publication and temporary-file cleanup both failed.", new AggregateException(failure, cleanupFailure));
                    throw new AggregateException("Image save and temporary-file cleanup both failed.", failure, cleanupFailure);
                }
            }
        }

        var saved = new CardImage(key, path, bytes.Length, CardImage.Compute(bytes))
        {
            Finish = CardFinish.Sanitize(finish),
            FoilTreatment = CardFoilTreatment.Sanitize(foilTreatment, finish),
            ArtLayout = CardArtLayout.Sanitize(artLayout),
            Textless = textless,
            Artist = SanitizeArtist(artist),
        };
        lock (_gate)
        {
            _images[key.Key] = saved;
            _missing.Remove(key.Key);
        }

        return path;
    }

    /// <summary>Reads the manifest from disk, ignoring anything that is not usable.</summary>
    /// <remarks>
    /// <b>A file listed but gone is dropped, not resurrected.</b> A player who cleared the cache
    /// should get the fallback illustration until the downloader runs again, not a picture that
    /// fails to open at the moment it is drawn.
    /// </remarks>
    public void Load()
    {
        var loaded = ReadManifest();
        lock (_gate)
        {
            _images.Clear();
            foreach (var image in loaded) _images[image.Key.Key] = image;
        }
    }

    /// <summary>The rows of the manifest on disk whose files still exist; empty when it is absent or damaged.</summary>
    private List<CardImage> ReadManifest()
    {
        var found = new List<CardImage>();

        if (!File.Exists(ManifestPath))
            return found;

        List<ManifestRow>? rows;

        try
        {
            rows = JsonSerializer.Deserialize<List<ManifestRow>>(File.ReadAllText(ManifestPath));
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            // A damaged manifest means "I do not know what I have", which is safe: everything is
            // then treated as missing and the downloader asks again.
            return found;
        }

        foreach (var row in rows ?? new List<ManifestRow>())
        {
            // JSON can contain null rows or omit required identity fields despite non-nullable annotations.
            // Skip only the unusable row; never invent a name-only printing from a missing identity.
            if (row is null || row.CardName is null || row.SetCode is null || row.CollectorNumber is null
                || !File.Exists(row.Path))
                continue;

            var key = new CardImageKey(row.CardName, row.SetCode, row.CollectorNumber);

            found.Add(new CardImage(key, row.Path, row.Size, row.Checksum)
            {
                Finish = CardFinish.Sanitize(row.Finish),
                FoilTreatment = CardFoilTreatment.Sanitize(row.FoilTreatment, row.Finish),
                ArtLayout = CardArtLayout.Sanitize(row.ArtLayout),
                Textless = row.Textless,
                Artist = SanitizeArtist(row.Artist),
            });
        }

        return found;
    }

    /// <summary>
    /// Writes the manifest, so the next start knows what is on disk.
    /// </summary>
    /// <remarks>
    /// <b>Refuses to overwrite a populated manifest with an empty one.</b> The in-memory index is
    /// what gets written, and an instance that has just been constructed knows nothing - so a caller
    /// that builds a store, saves pictures, then builds a second store to write the manifest would
    /// quietly replace a good manifest with an empty one. Every picture the player has downloaded
    /// would then be treated as absent, and re-fetched on the next start, forever.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// This store knows no pictures but a manifest with pictures already exists. Call
    /// <see cref="Load"/> first, or keep using the instance that did the saving.
    /// </exception>
    public void SaveManifest()
    {
        if (Count == 0 && File.Exists(ManifestPath) && new FileInfo(ManifestPath).Length > 2)
            throw new InvalidOperationException(
                "Refusing to write an empty manifest over an existing one. Call Load() first, or "
                + "reuse the store that saved the images.");

        SaveManifestUngeprueft();
    }

    /// <summary>Writes whatever this instance knows, without the empty-over-populated guard.</summary>
    private void SaveManifestUngeprueft()
    {
        lock (ManifestGate) WriteManifest();
    }

    private void WriteManifest()
    {
        // What another store over this folder saved since this one loaded stays: a row is only ever added here, so
        // two writers (the background feed and a download dialog) cannot drop each other's pictures.
        List<CardImage> rows;
        lock (_gate)
        {
            foreach (var other in ReadManifest())
                _images.TryAdd(other.Key.Key, other);
            rows = _images.Values.ToList();
        }
        var payload = JsonSerializer.Serialize(
            rows.Select(i => new ManifestRow(
                i.Key.CardName,
                i.Key.SetCode,
                i.Key.CollectorNumber,
                i.Path,
                i.Size,
                i.Checksum,
                CardFinish.Sanitize(i.Finish),
                CardFoilTreatment.Sanitize(i.FoilTreatment, i.Finish),
                CardArtLayout.Sanitize(i.ArtLayout),
                i.Textless, SanitizeArtist(i.Artist))).ToList(),
            new JsonSerializerOptions { WriteIndented = true });
        var destination = ManifestPath;
        // Replacing a link must not silently change an unrelated target or remove the link.
        if (new FileInfo(destination).LinkTarget is not null)
            throw new IOException("The image manifest is a link; use its actual cache location.");
        var exists = File.Exists(destination);
        if (exists && File.GetAttributes(destination).HasFlag(FileAttributes.ReadOnly))
            throw new UnauthorizedAccessException("The image manifest is read-only and was not changed.");
        UnixFileMode? previousMode = !OperatingSystem.IsWindows() && exists ? File.GetUnixFileMode(destination) : null;
        var candidate = Path.Combine(Root, ".tcg-image-manifest-" + Guid.NewGuid().ToString("N") + ".partial");
        var owned = false;
        Exception? failure = null;
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using (var stream = new FileStream(candidate, options))
            {
                owned = true;
                stream.Write(System.Text.Encoding.UTF8.GetBytes(payload));
                stream.Flush(flushToDisk: true);
            }
            if (!OperatingSystem.IsWindows() && previousMode is { } mode) File.SetUnixFileMode(candidate, mode);
            // Publish one same-directory entry; never truncate the accepted file as a fallback.
            if (exists) File.Replace(candidate, destination, null);
            else File.Move(candidate, destination);
            owned = false;
        }
        catch (Exception ex)
        {
            failure = ex;
            throw;
        }
        finally
        {
            if (owned)
            {
                try { File.Delete(candidate); }
                catch (Exception cleanupFailure) when (failure is not null)
                {
                    throw new AggregateException("Image manifest save and temporary-file cleanup both failed.", failure, cleanupFailure);
                }
            }
        }
    }

    /// <summary>One manifest row, flat so the JSON stays a table a person can read and edit.</summary>
    /// <remarks>
    /// <b>The later columns are last and optional.</b> A manifest written before a column existed
    /// omits it, and a default value keeps such a row readable rather than rejecting the whole file:
    /// an empty finish, an empty foil treatment, an empty layout, and a false textless flag all mean
    /// "not recorded", which is the old behaviour.
    /// </remarks>
    private sealed record ManifestRow(
        string CardName,
        string SetCode,
        string CollectorNumber,
        string Path,
        long Size,
        string Checksum,
        string Finish = "",
        string? FoilTreatment = null,
        string ArtLayout = "",
        bool Textless = false,
        string Artist = "");

    public static string SanitizeArtist(string? artist) => artist is { Length: > 0 and <= 256 } && !artist.Any(char.IsControl) ? artist : "";
}