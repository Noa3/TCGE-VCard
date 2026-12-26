// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using System.Text;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The player's own deck folder: the decks the workshop lists, opens and saves without asking for a path.
/// </summary>
/// <remarks>
/// <para>
/// <b>Plain deck lists in one folder.</b> Every deck is the text file the editor has always written, so a deck
/// saved here can be mailed, pasted or imported into a room exactly like one saved anywhere else, and a list
/// copied into the folder shows up as a deck.
/// </para>
/// <para>
/// <b>Read with the engine's own parser.</b> Name, format and size on a tile come from
/// <see cref="DeckList.ParseText"/>; whether a deck is legal is asked of its format's deck source by whoever
/// shows the tile, not decided here.
/// </para>
/// </remarks>
public sealed class DeckLibrary
{
    /// <summary>Decks read from the folder; one holding more shows the first ones by file name.</summary>
    public const int MaxFiles = 500;

    /// <summary>Longest deck text that is read: what a room's server takes for one deck.</summary>
    public const int MaxDeckChars = 100_000;

    private const string Extension = ".txt";
    private readonly IDeckFolderStore _store;

    /// <summary>The deck folder as a directory.</summary>
    public DeckLibrary(string root) : this(new FileSystemDeckFolderStore(root))
    {
    }

    /// <summary>The deck folder in another store, such as a folder the player granted on Android.</summary>
    public DeckLibrary(IDeckFolderStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    /// <summary>The folder the decks are kept in, as the player is shown it.</summary>
    public string Root => _store.DisplayRoot;

    /// <summary>Where the files are kept.</summary>
    public IDeckFolderStore Store => _store;

    /// <summary>One deck file as a tile shows it.</summary>
    /// <param name="Problem">Why the file does not read as a deck list, as the reader said it; <c>null</c> when it does.</param>
    /// <param name="TooLarge">The file was not read because of its size.</param>
    /// <param name="FileName">The file's name in the folder; <see cref="Path"/> is not a file-system path in every store.</param>
    public sealed record Entry(string Path, string Name, string FormatName, int Cards, DateTime ModifiedUtc, string? Problem, bool TooLarge = false,
        string? FileName = null);

    /// <summary>Whether the folder holds a deck file at all, asked without reading one.</summary>
    public bool HasDecks() => _store.Exists() && _store.Files().Any(file => IsDeckFile(file.FileName));

    /// <summary>The decks of the folder, the one changed last first. Looking creates no folder.</summary>
    public IReadOnlyList<Entry> Entries()
    {
        if (!_store.Exists()) return Array.Empty<Entry>();
        return _store.Files()
            .Where(file => IsDeckFile(file.FileName))
            .OrderBy(file => file.Path, StringComparer.Ordinal).Take(MaxFiles)
            .Select(Describe)
            .OrderByDescending(entry => entry.ModifiedUtc).ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.Path, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>Whether a deck file of this folder is at <paramref name="path"/> now.</summary>
    public bool Holds(string? path) => path is not null && _store.Holds(path, Extension) && _store.FileExists(path);

    private static bool IsDeckFile(string fileName) =>
        string.Equals(Path.GetExtension(fileName), Extension, StringComparison.OrdinalIgnoreCase);

    private Entry Describe(DeckFolderFile file)
    {
        var path = file.Path;
        var fileName = file.FileName;
        var modified = file.ModifiedUtc;
        try
        {
            if (file.Length > MaxDeckChars * 4L + 4)
                return new Entry(path, fileName, "", 0, modified, "The file exceeds the supported size.", TooLarge: true, FileName: fileName);
            var text = DeckFolderStores.Decode(_store.ReadAllBytes(path));
            if (text.Length > MaxDeckChars)
                return new Entry(path, fileName, "", 0, modified, "The file exceeds the supported size.", TooLarge: true, FileName: fileName);
            var parsed = DeckList.ParseText(text, Path.GetFileNameWithoutExtension(fileName));
            return new Entry(path, parsed.Name.Length > 0 ? parsed.Name : fileName, parsed.Format, parsed.Total, modified,
                parsed.Warnings.Count > 0 ? string.Join("; ", parsed.Warnings) : null, FileName: fileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DecoderFallbackException or OverflowException)
        {
            return new Entry(path, fileName, "", 0, modified, ex.Message, FileName: fileName);
        }
    }

    /// <summary>A deck file is larger than a deck text may be. A screen names this in the player's language.</summary>
    public sealed class FileTooLargeException(string message) : IOException(message);

    /// <summary>The text of a deck of this folder.</summary>
    /// <exception cref="ArgumentException">The entry does not name a deck file of this folder.</exception>
    /// <exception cref="FileTooLargeException">The file is larger than a deck text may be.</exception>
    public string Read(Entry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return Read(entry.Path);
    }

    /// <summary>The text a deck file of this folder holds now.</summary>
    /// <exception cref="ArgumentException">The path is not a deck file of this folder.</exception>
    /// <exception cref="FileTooLargeException">The file is larger than a deck text may be.</exception>
    public string Read(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (!_store.Holds(path, Extension))
            throw new ArgumentException("Only a deck file of this folder is read.", nameof(path));
        if (_store.Length(path) > MaxDeckChars * 4L + 4)
            throw new FileTooLargeException("Deck file exceeds the supported byte limit.");
        var text = DeckFolderStores.Decode(_store.ReadAllBytes(path));
        return text.Length <= MaxDeckChars ? text : throw new FileTooLargeException("Deck text exceeds the supported character limit.");
    }

    /// <summary>
    /// Writes a deck text. Without a path it becomes a new file named after the deck; with the path of a deck
    /// of this folder it replaces that deck.
    /// </summary>
    /// <returns>The path written.</returns>
    /// <exception cref="ArgumentException">The path is not a deck file of this folder.</exception>
    public string Save(string? path, string name, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (path is not null && !_store.Holds(path, Extension))
            throw new ArgumentException("A deck is saved in the deck folder.", nameof(path));
        var target = path ?? _store.CreateFree(DeckFileNames.Stem(name, "deck"), Extension);
        _store.Write(target, text);
        return target;
    }

    /// <summary>Writes a second deck with the same cards under another name, and leaves the first as it is.</summary>
    /// <returns>The path of the copy.</returns>
    public string Duplicate(Entry entry, string name) => Save(null, name, Renamed(Read(entry), name));

    /// <summary>Removes the file of a deck.</summary>
    /// <exception cref="ArgumentException">The entry does not name a deck file of this folder.</exception>
    public void Delete(Entry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (!_store.Holds(entry.Path, Extension))
            throw new ArgumentException("Only a deck file of this folder is deleted.", nameof(entry));
        _store.Delete(entry.Path);
    }

    /// <summary>
    /// A deck text with its name replaced and every other character kept. A text without a name line gets one
    /// in front.
    /// </summary>
    public static string Renamed(string text, string name)
    {
        ArgumentNullException.ThrowIfNull(text);
        // A deck name is one line: line breaks and tabs in it would start another header or card line.
        var clean = string.Join(' ', new string((name ?? string.Empty).Select(character => char.IsControl(character) ? ' ' : character).ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (clean.Length == 0) clean = "Deck";
        var start = 0;
        while (start < text.Length)
        {
            var newline = text.IndexOf('\n', start);
            var end = newline < 0 ? text.Length : newline;
            var content = text.AsSpan(start, end - start).TrimEnd('\r');
            if (content.TrimStart().StartsWith("NAME:", StringComparison.OrdinalIgnoreCase))
                return string.Concat(text.AsSpan(0, start), "NAME: " + clean, text.AsSpan(start + content.Length));
            if (newline < 0) break;
            start = newline + 1;
        }
        return "NAME: " + clean + "\n" + text;
    }
}
