// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The player's own card lists on disk: one folder per game, one JSON file per list.
/// </summary>
/// <remarks>
/// <para>
/// <b>Files a player can pass on.</b> A list is a small text file in the shape the rules module reads, so
/// sending a list to a friend is sending that file, and a file dropped into the folder shows up as a list.
/// </para>
/// <para>
/// <b>Nothing is hidden or repaired.</b> A file that cannot be read as a list is listed with the reason and
/// left as it is; the player decides whether to fix or delete it.
/// </para>
/// </remarks>
public sealed class DeckCardListStore
{
    /// <summary>Lists read per game; a folder holding more shows the first ones by file name.</summary>
    public const int MaxFiles = 200;

    /// <summary>Largest list file that is read.</summary>
    public const int MaxFileBytes = 1 << 20;

    private const string Extension = ".json";
    private readonly string _root;

    public DeckCardListStore(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        _root = Path.GetFullPath(root);
    }

    /// <summary>One list file. <see cref="List"/> is missing when the file could not be read as a list.</summary>
    /// <param name="Problem">Why the file is no list, as the reader said it; <c>null</c> for a list.</param>
    /// <param name="TooLarge">The file was not read because of its size.</param>
    public sealed record Entry(string GameId, string Path, DeckCardList? List, string? Problem, bool TooLarge = false)
    {
        /// <summary>The list's own name, or the file's when the list has none or could not be read.</summary>
        public string Name => List?.Name is { Length: > 0 } name && !string.IsNullOrWhiteSpace(name) ? name : System.IO.Path.GetFileName(Path);
    }

    /// <summary>The folder that holds the lists of one game.</summary>
    public string FolderFor(string gameId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameId);
        if (!gameId.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_'))
            throw new ArgumentException("A game id names its own folder and holds only letters, digits, '-' and '_'.", nameof(gameId));
        return Path.Combine(_root, gameId.ToLowerInvariant());
    }

    /// <summary>The lists of one game, by name. Looking creates no folder.</summary>
    public IReadOnlyList<Entry> Lists(string gameId)
    {
        var folder = FolderFor(gameId);
        if (!Directory.Exists(folder)) return Array.Empty<Entry>();
        return Directory.EnumerateFiles(folder)
            .Where(path => string.Equals(Path.GetExtension(path), Extension, StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.Ordinal).Take(MaxFiles)
            .Select(path => Read(gameId, path))
            .OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase).ThenBy(entry => entry.Path, StringComparer.Ordinal)
            .ToArray();
    }

    private static Entry Read(string gameId, string path)
    {
        try
        {
            if (new FileInfo(path).Length > MaxFileBytes)
                return new Entry(gameId, path, null, "The file exceeds the supported size.", TooLarge: true);
            return new Entry(gameId, path, DeckCardList.FromJson(File.ReadAllText(path)), null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or DecoderFallbackException)
        {
            return new Entry(gameId, path, null, ex.Message);
        }
    }

    /// <summary>
    /// Writes a list. Without a path it becomes a new file named after the list; with the path of an entry it
    /// replaces that file.
    /// </summary>
    /// <exception cref="ArgumentException">The path is not a list file of this game's folder.</exception>
    public Entry Save(string gameId, DeckCardList list, string? path = null)
    {
        ArgumentNullException.ThrowIfNull(list);
        var folder = FolderFor(gameId);
        if (path is not null && !DeckFileNames.IsFileIn(folder, path, Extension))
            throw new ArgumentException("A list is saved in the folder of its game.", nameof(path));
        Directory.CreateDirectory(folder);
        var target = path is null ? DeckFileNames.Free(folder, DeckFileNames.Stem(list.Name, "list"), Extension) : Path.GetFullPath(path);
        DeckFileWriter.Write(target, list.ToJson());
        return new Entry(gameId, target, list, null);
    }

    /// <summary>Removes the file of an entry.</summary>
    /// <exception cref="ArgumentException">The entry does not name a list file of its game's folder.</exception>
    public void Delete(Entry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (!DeckFileNames.IsFileIn(FolderFor(entry.GameId), entry.Path, Extension))
            throw new ArgumentException("Only a list file of this store is deleted.", nameof(entry));
        File.Delete(entry.Path);
    }
}
