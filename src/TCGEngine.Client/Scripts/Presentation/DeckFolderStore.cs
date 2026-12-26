// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text;

namespace TCGEngine.Client.Presentation;

// Pure C# on purpose: DeckLibrary and its tests run without Godot, and so must the seam they run on.

/// <summary>One file of a deck folder as a listing gives it.</summary>
/// <param name="Path">The store's own name for the file: a file-system path, or an Android document URI.</param>
/// <param name="FileName">The file's name in the folder, with extension.</param>
/// <param name="Length">Size in bytes, or <c>-1</c> when the store cannot say.</param>
/// <param name="ModifiedUtc">Last change, or <see cref="DateTime.MinValue"/> when the store cannot say.</param>
public sealed record DeckFolderFile(string Path, string FileName, long Length, DateTime ModifiedUtc);

/// <summary>
/// Where the deck folder's files live. <see cref="DeckLibrary"/> decides what is a deck and how it is named; a
/// store only lists, reads, writes and deletes files directly in one folder.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why a seam.</b> On a desktop the deck folder is a directory and <see cref="FileSystemDeckFolderStore"/>
/// keeps exactly the behaviour the folder always had. On Android a folder outside the app is reached only
/// through the Storage Access Framework: the player picks it once, the app keeps a permission for that one
/// folder, and its files are document URIs, not paths (<c>Scripts/Platform/AndroidDeckFolderStore.cs</c>).
/// Without this seam every <c>File.*</c> call in the library would fail there.
/// </para>
/// <para>
/// <b>A store never leaves its folder.</b> <see cref="Holds"/> is asked before any read, write or delete of a
/// path a caller hands in, so a path from elsewhere is refused before it is touched.
/// </para>
/// </remarks>
public interface IDeckFolderStore
{
    /// <summary>The folder as the player is shown it.</summary>
    string DisplayRoot { get; }

    /// <summary>Whether the folder exists. Looking creates nothing.</summary>
    bool Exists();

    /// <summary>The files directly in the folder. An absent folder has none.</summary>
    IReadOnlyList<DeckFolderFile> Files();

    /// <summary>Whether <paramref name="path"/> names a file directly in this folder with this extension.</summary>
    bool Holds(string path, string extension);

    /// <summary>Whether a file is at <paramref name="path"/> now.</summary>
    bool FileExists(string path);

    /// <summary>Size of the file in bytes, or <c>-1</c> when the store cannot say.</summary>
    long Length(string path);

    /// <summary>The file's bytes.</summary>
    byte[] ReadAllBytes(string path);

    /// <summary>
    /// Reserves a new file named <paramref name="stem"/><paramref name="extension"/>, or with a number when that
    /// name is taken, and returns its path. The folder is created when it is missing.
    /// </summary>
    string CreateFree(string stem, string extension);

    /// <summary>Writes <paramref name="text"/> (UTF-8, no BOM) to a file of the folder.</summary>
    void Write(string path, string text);

    /// <summary>Removes a file of the folder.</summary>
    void Delete(string path);
}

/// <summary>The deck folder as a directory: what <see cref="DeckLibrary"/> always did.</summary>
public sealed class FileSystemDeckFolderStore : IDeckFolderStore
{
    private readonly string _root;

    public FileSystemDeckFolderStore(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        _root = System.IO.Path.GetFullPath(root);
    }

    public string DisplayRoot => _root;

    public bool Exists() => Directory.Exists(_root);

    public IReadOnlyList<DeckFolderFile> Files()
    {
        if (!Directory.Exists(_root)) return Array.Empty<DeckFolderFile>();
        return Directory.EnumerateFiles(_root).Select(path =>
        {
            long length = -1;
            var modified = DateTime.MinValue;
            try
            {
                var info = new FileInfo(path);
                length = info.Length;
                modified = info.LastWriteTimeUtc;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The library reads the file next and reports what is wrong with it.
            }
            return new DeckFolderFile(path, System.IO.Path.GetFileName(path), length, modified);
        }).ToArray();
    }

    public bool Holds(string path, string extension) => DeckFileNames.IsFileIn(_root, path, extension);

    public bool FileExists(string path) => File.Exists(path);

    public long Length(string path) => new FileInfo(path).Length;

    public byte[] ReadAllBytes(string path) => File.ReadAllBytes(path);

    public string CreateFree(string stem, string extension)
    {
        Directory.CreateDirectory(_root);
        return DeckFileNames.Free(_root, stem, extension);
    }

    public void Write(string path, string text) => DeckFileWriter.Write(System.IO.Path.GetFullPath(path), text);

    public void Delete(string path) => File.Delete(path);
}

/// <summary>Helpers every store shares.</summary>
public static class DeckFolderStores
{
    /// <summary>
    /// A file's text exactly as <see cref="File.ReadAllText(string)"/> reads it: UTF-8 unless a byte order mark
    /// names another encoding, so a deck reads the same from every store.
    /// </summary>
    public static string Decode(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        using var reader = new StreamReader(new MemoryStream(bytes, writable: false), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// Copies the deck files of <paramref name="from"/> that <paramref name="to"/> does not hold under the same
    /// file name. Nothing is overwritten and nothing is removed from <paramref name="from"/>.
    /// </summary>
    /// <returns>How many files were copied.</returns>
    public static int CopyMissing(IDeckFolderStore from, IDeckFolderStore to, string extension)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        if (!from.Exists()) return 0;
        var present = new HashSet<string>(to.Files().Select(file => file.FileName), StringComparer.OrdinalIgnoreCase);
        var copied = 0;
        foreach (var file in from.Files().Where(file => string.Equals(System.IO.Path.GetExtension(file.FileName), extension,
                     StringComparison.OrdinalIgnoreCase)).OrderBy(file => file.FileName, StringComparer.Ordinal))
        {
            if (present.Contains(file.FileName)) continue;
            var text = Decode(from.ReadAllBytes(file.Path));
            var target = to.CreateFree(System.IO.Path.GetFileNameWithoutExtension(file.FileName), extension);
            to.Write(target, text);
            present.Add(file.FileName);
            copied++;
        }
        return copied;
    }
}
