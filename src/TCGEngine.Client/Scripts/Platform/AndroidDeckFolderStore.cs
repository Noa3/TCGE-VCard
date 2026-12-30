// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text;
using Godot;
using TCGEngine.Client.Presentation;

namespace TCGEngine.Client.Platform;

/// <summary>
/// A deck folder the player granted on Android through the Storage Access Framework.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why SAF.</b> Since Android 11 an app cannot read files other apps put into shared storage (a deck exported
/// on a PC and copied over USB, a <c>.txt</c> from a messenger) without either "All files access", which Google
/// reserves for file managers and which grants every folder, or the system folder picker. The picker
/// (<c>ACTION_OPEN_DOCUMENT_TREE</c>, shown by Godot's native file dialog in <c>OpenDir</c> mode) lets the player
/// choose exactly one folder; the app then holds read and write access to that folder only, and keeps it across
/// restarts once it takes the persistable permission. That is the permission this class works with.
/// </para>
/// <para>
/// <b>How the files are reached.</b> Godot 4.8's <see cref="FileAccess"/> opens a document URI directly (reading,
/// writing, truncating), so reads and writes go through it. Godot's <see cref="DirAccess"/> cannot list a tree
/// URI, and nothing in Godot creates or deletes a document by URI, so listing, creating and deleting call the
/// Android framework through <see cref="JavaClassWrapper"/>: <c>DocumentsContract</c> and <c>ContentResolver</c>,
/// framework classes that every device has (no AndroidX class is relied on; the template's copy may be shrunk).
/// </para>
/// <para>
/// <b>Paths.</b> A file's path is its document URI as Android gives it. <see cref="Holds"/> accepts only URIs this
/// store listed or created, so a URI from anywhere else is refused before it is touched.
/// </para>
/// </remarks>
public sealed class AndroidDeckFolderStore : IDeckFolderStore
{
    private const string DirectoryMime = "vnd.android.document/directory";
    private static readonly string[] ChildColumns =
        { "document_id", "_display_name", "mime_type", "_size", "last_modified" };

    private readonly string _treeUri;
    private readonly HashSet<string> _known = new(StringComparer.Ordinal);

    public AndroidDeckFolderStore(string treeUri)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(treeUri);
        _treeUri = treeUri;
    }

    /// <summary>The tree URI the player granted.</summary>
    public string TreeUri => _treeUri;

    public string DisplayRoot => DisplayName(_treeUri);

    /// <summary>The folder as a player recognises it: <c>Documents/Decks</c> for a folder of the device's own storage.</summary>
    public static string DisplayName(string treeUri)
    {
        var id = Uri.UnescapeDataString(treeUri.Split("/tree/", 2) is { Length: 2 } parts ? parts[1].Split('/')[0] : treeUri);
        id = Uri.UnescapeDataString(id);
        return id.StartsWith("primary:", StringComparison.Ordinal) ? "/" + id["primary:".Length..] : id;
    }

    public bool Exists()
    {
        try { return AndroidSaf.IsUsableTree(_treeUri); }
        catch (IOException) { return false; }
    }

    public IReadOnlyList<DeckFolderFile> Files()
    {
        var files = new List<DeckFolderFile>();
        foreach (var row in AndroidSaf.Children(_treeUri, ChildColumns))
        {
            if (string.Equals(row[2] as string, DirectoryMime, StringComparison.Ordinal)) continue;
            var path = AndroidSaf.DocumentUri(_treeUri, (string)row[0]!);
            var modified = row[4] is long millis && millis > 0 ? DateTime.UnixEpoch.AddMilliseconds(millis) : DateTime.MinValue;
            files.Add(new DeckFolderFile(path, row[1] as string ?? "", row[3] is long size ? size : -1, modified));
        }
        lock (_known)
        {
            _known.Clear();
            foreach (var file in files) _known.Add(file.Path);
        }
        return files;
    }

    public bool Holds(string path, string extension)
    {
        if (string.IsNullOrEmpty(path)) return false;
        lock (_known)
        {
            if (!_known.Contains(path)) return false;
        }
        return Uri.UnescapeDataString(path).EndsWith(extension, StringComparison.OrdinalIgnoreCase);
    }

    public bool FileExists(string path) => Godot.FileAccess.FileExists(path);

    public long Length(string path)
    {
        using var file = Open(path, Godot.FileAccess.ModeFlags.Read);
        return (long)file.GetLength();
    }

    public byte[] ReadAllBytes(string path)
    {
        using var file = Open(path, Godot.FileAccess.ModeFlags.Read);
        return file.GetBuffer((long)file.GetLength());
    }

    public string CreateFree(string stem, string extension)
    {
        var taken = new HashSet<string>(Files().Select(file => file.FileName), StringComparer.OrdinalIgnoreCase);
        var name = stem + extension;
        for (var number = 2; taken.Contains(name); number++) name = $"{stem} ({number}){extension}";
        var path = AndroidSaf.CreateDocument(_treeUri, "text/plain", name);
        lock (_known) _known.Add(path);
        return path;
    }

    public void Write(string path, string text)
    {
        // Same refusal of malformed text as the desktop writer. A document provider has no atomic replace, so
        // the bytes are written in place and read back; a mismatch is reported instead of claimed as saved.
        var bytes = new UTF8Encoding(false, true).GetBytes(text);
        using (var file = Open(path, Godot.FileAccess.ModeFlags.Write))
        {
            file.StoreBuffer(bytes);
            file.Flush();
        }
        if (!ReadAllBytes(path).AsSpan().SequenceEqual(bytes))
            throw new IOException("The deck folder did not keep what was written. The deck may be incomplete there.");
    }

    public void Delete(string path)
    {
        AndroidSaf.DeleteDocument(path);
        lock (_known) _known.Remove(path);
    }

    private static Godot.FileAccess Open(string path, Godot.FileAccess.ModeFlags mode) =>
        Godot.FileAccess.Open(path, mode)
        ?? throw new IOException($"The deck folder could not open the file ({Godot.FileAccess.GetOpenError()}).");
}

/// <summary>The Android framework calls the deck folder needs, through Godot's JNI wrapper.</summary>
internal static class AndroidSaf
{
    private const string DirectoryMime = "vnd.android.document/directory";

    private static GodotObject Runtime() => Engine.HasSingleton("AndroidRuntime")
        ? Engine.GetSingleton("AndroidRuntime")
        : throw new IOException("Android runtime plugin is not available.");

    private static GodotObject Resolver()
    {
        var context = Object(Runtime().Call("getApplicationContext"), "getApplicationContext");
        return Object(context.Call("getContentResolver"), "getContentResolver");
    }

    private static JavaClass Class(string name) => JavaClassWrapper.Wrap(name);

    private static GodotObject Uri(string uri) => Object(Class("android.net.Uri").Call("parse", uri), "Uri.parse");

    private static GodotObject Object(Variant value, string what)
    {
        Check(what);
        return value.VariantType == Variant.Type.Object && value.AsGodotObject() is { } result
            ? result
            : throw new IOException($"Android returned nothing for {what}.");
    }

    /// <summary>Turns a Java exception of the last call into an <see cref="IOException"/> with its message.</summary>
    private static void Check(string what)
    {
        var exception = JavaClassWrapper.GetException();
        if (exception is null) return;
        string text;
        try { text = exception.Call("toString").AsString(); }
        catch (Exception) { text = "Java exception"; }
        throw new IOException($"{what}: {text}");
    }

    private static string TreeDocumentId(GodotObject tree)
    {
        var id = Class("android.provider.DocumentsContract").Call("getTreeDocumentId", tree).AsString();
        Check("getTreeDocumentId");
        return id;
    }

    /// <summary>The URI of a document of the tree, the form every other call takes.</summary>
    public static string DocumentUri(string treeUri, string documentId)
    {
        var uri = Object(Class("android.provider.DocumentsContract").Call("buildDocumentUriUsingTree", Uri(treeUri), documentId),
            "buildDocumentUriUsingTree");
        return uri.Call("toString").AsString();
    }

    private static GodotObject TreeRootDocument(string treeUri)
    {
        var tree = Uri(treeUri);
        return Object(Class("android.provider.DocumentsContract").Call("buildDocumentUriUsingTree", tree, TreeDocumentId(tree)),
            "buildDocumentUriUsingTree");
    }

    /// <summary>The rows of a query, each value a string, a long or null in the order of <paramref name="columns"/>.</summary>
    private static List<object?[]> Query(GodotObject uri, string[] columns, int[] longColumns)
    {
        var cursorValue = Resolver().Call("query", uri, columns, default(Variant), default(Variant));
        var cursor = Object(cursorValue, "ContentResolver.query");
        var rows = new List<object?[]>();
        try
        {
            while (cursor.Call("moveToNext").AsBool())
            {
                var row = new object?[columns.Length];
                for (var index = 0; index < columns.Length; index++)
                {
                    if (cursor.Call("isNull", index).AsBool()) continue;
                    row[index] = longColumns.Contains(index)
                        ? cursor.Call("getLong", index).AsInt64()
                        : cursor.Call("getString", index).AsString();
                }
                rows.Add(row);
            }
            Check("Cursor");
        }
        finally
        {
            cursor.Call("close");
        }
        return rows;
    }

    /// <summary>The documents directly in the granted folder.</summary>
    public static List<object?[]> Children(string treeUri, string[] columns)
    {
        var tree = Uri(treeUri);
        var children = Object(Class("android.provider.DocumentsContract").Call("buildChildDocumentsUriUsingTree", tree, TreeDocumentId(tree)),
            "buildChildDocumentsUriUsingTree");
        return Query(children, columns, new[] { 3, 4 });
    }

    /// <summary>
    /// Whether the app may read the folder and the folder is still a folder. A moved, renamed or deleted folder,
    /// or a permission the player revoked, answers false.
    /// </summary>
    public static bool IsUsableTree(string treeUri)
    {
        var problem = TreeProblem(treeUri);
        if (problem is not null) GD.PushWarning("[DeckFolder] Folder not usable: " + problem);
        return problem is null;
    }

    /// <summary>Why the folder cannot be used, or null when it can. Logged, never shown with the URI.</summary>
    public static string? TreeProblem(string treeUri)
    {
        try
        {
            // Reading the folder itself is the check: without a held permission Android refuses the query
            // (SecurityException), and a moved, renamed or deleted folder has no root document any more. In a
            // new process only a persisted permission is held, so this is also the check that it was kept.
            var rows = Query(TreeRootDocument(treeUri), new[] { "mime_type" }, Array.Empty<int>());
            if (rows.Count != 1) return $"root query returned {rows.Count} rows";
            return string.Equals(rows[0][0] as string, DirectoryMime, StringComparison.Ordinal) ? null : "root is not a directory: " + rows[0][0];
        }
        catch (IOException ex)
        {
            return ex.Message;
        }
    }

    /// <summary>Keeps (or gives back) the folder permission across restarts.</summary>
    public static bool UpdatePersistedPermission(string treeUri, bool persist)
    {
        // Intent.FLAG_GRANT_READ_URI_PERMISSION | Intent.FLAG_GRANT_WRITE_URI_PERMISSION. Called on the resolver
        // directly rather than through AndroidRuntime.updatePersistableUriPermission, so a refusal arrives with
        // Android's own message instead of a bare false.
        const int readWrite = 0x1 | 0x2;
        try
        {
            Resolver().Call(persist ? "takePersistableUriPermission" : "releasePersistableUriPermission", Uri(treeUri), readWrite);
            Check(persist ? "takePersistableUriPermission" : "releasePersistableUriPermission");
            return true;
        }
        catch (IOException ex)
        {
            GD.PushWarning("[DeckFolder] " + ex.Message);
            return false;
        }
    }

    /// <summary>Creates an empty document in the folder and returns its URI.</summary>
    public static string CreateDocument(string treeUri, string mimeType, string displayName)
    {
        var created = Object(Class("android.provider.DocumentsContract")
            .Call("createDocument", Resolver(), TreeRootDocument(treeUri), mimeType, displayName), "createDocument");
        return created.Call("toString").AsString();
    }

    public static void DeleteDocument(string documentUri)
    {
        Class("android.provider.DocumentsContract").Call("deleteDocument", Resolver(), Uri(documentUri));
        Check("deleteDocument");
        // The boolean this static call returns did not reach C# as one on the emulator although the document was
        // gone, so the result is checked by looking for the document instead.
        if (Godot.FileAccess.FileExists(documentUri))
            throw new IOException("The deck folder did not delete the file.");
    }
}

/// <summary>Which folder the player granted, kept in the app's own settings.</summary>
public static class AndroidDeckFolderSetting
{
    private const string File = "user://android-deck-folder.cfg";

    /// <summary>The granted folder of the running app, or null while the app keeps decks in its own storage.</summary>
    public static AndroidDeckFolderStore? Current { get; set; }

    public static string? Load()
    {
        var config = new ConfigFile();
        if (config.Load(File) != Error.Ok) return null;
        var uri = config.GetValue("deck_folder", "tree_uri", "").AsString();
        return uri.StartsWith("content://", StringComparison.Ordinal) ? uri : null;
    }

    public static void Save(string treeUri)
    {
        var config = new ConfigFile();
        config.SetValue("deck_folder", "tree_uri", treeUri);
        var error = config.SaveWhole(File);
        if (error != Error.Ok) throw new IOException("The deck folder choice could not be saved: " + error);
    }
}
