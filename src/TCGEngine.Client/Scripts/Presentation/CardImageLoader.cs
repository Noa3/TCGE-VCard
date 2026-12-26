// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;
using IOFile = System.IO.File;
using IOPath = System.IO.Path;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Where card illustrations live for a player, and which ones are there.
/// </summary>
/// <remarks>
/// <para>
/// <b>Beside the client, not in the Godot user folder.</b> That is the requirement, and it is
/// also what makes a portable installation work: a client on a USB stick downloads its pictures
/// onto the stick, and a second machine with the same stick has the same library. The Godot user
/// folder would put them in AppData, tied to one account on one machine, and a player who
/// reinstalls loses every picture they downloaded.
/// </para>
/// <para>
/// <b>The fallback exists and is not silent.</b> A client running from the editor, or from a
/// directory the player cannot write to - Program Files without administrator rights is the
/// common case - cannot create a folder next to itself. The fallback is the Godot user folder,
/// and it is reported, because a player who cannot find their pictures will look in the wrong
/// place rather than where the library says they are.
/// </para>
/// <para>
/// <b>One folder per game.</b> The store is constructed with a game id, so the pictures of one game and
/// those of another never share a directory and a file name collision between two games with
/// different card names cannot happen.
/// </para>
/// </remarks>
public static class CardImageLoader
{
    /// <summary>The folder name, below the client's own directory.</summary>
    public const string FolderName = "card-images";

    private static string? _root;
    private static string? _reportedFallback;
    private static readonly object RootPreparationGate = new();

    /// <summary>
    /// The library folder for one game, created if it does not exist.
    /// </summary>
    /// <param name="gameId">The game's registry id, (one lowercase word).</param>
    public static string RootFor(string gameId)
        => IOPath.Combine(CaptureRootPreparation()(), gameId);

    /// <summary>Capture engine-only path facts now; run the returned filesystem preparation on a worker.</summary>
    internal static Func<string> CaptureRootPreparation()
    {
        var cached = Volatile.Read(ref _root);
        if (!string.IsNullOrWhiteSpace(cached)) return () => cached;
        var executable = OS.HasFeature("editor") ? null : OS.GetExecutablePath();
        var fallback = ProjectSettings.GlobalizePath($"user://{FolderName}");
        return CaptureRootPreparation(() =>
        {
            var beside = executable is null ? null : Core.CardImageLibrary.BesideExecutable(executable);
            var candidate = beside ?? fallback;
            if (beside is null) Directory.CreateDirectory(candidate);
            return (candidate, beside is null ? candidate : null);
        });
    }

    internal static Func<string> CaptureRootPreparation(Func<(string Root, string? Fallback)> prepare)
    {
        ArgumentNullException.ThrowIfNull(prepare);
        return () =>
        {
            var current = Volatile.Read(ref _root);
            if (!string.IsNullOrWhiteSpace(current)) return current;
            // The downloader and artwork reader must not race on the same portable write-probe file.
            lock (RootPreparationGate)
            {
                current = Volatile.Read(ref _root);
                if (!string.IsNullOrWhiteSpace(current)) return current;
                var candidate = prepare();
                // Publish diagnostics before the root; failed preparation publishes neither.
                Volatile.Write(ref _reportedFallback, candidate.Fallback);
                Volatile.Write(ref _root, candidate.Root);
                return candidate.Root;
            }
        };
    }

    /// <summary>
    /// Why the library is not next to the client, or null when it is.
    /// </summary>
    /// <remarks>
    /// <b>Only meaningful after <see cref="RootFor"/> has run.</b> The answer depends on whether
    /// the client's own directory turned out to be writable, and that is not known until the
    /// first call. Asking earlier returns null - not because the folder is writable, but because
    /// nobody has tried yet - and a caller that reads it too early concludes there is no problem.
    /// </remarks>
    /// <remarks>
    /// A one-line answer the client can put in a dialog, in the player's language. Returning the path rather
    /// than a bool means the message can name the folder, which is the only thing a player can act on.
    /// Call it on the scene thread; a worker passes <see cref="FallbackFolder"/> on and lets the dialog word it.
    /// </remarks>
    public static string? FallbackReason =>
        FallbackFolder is { } folder ? UiLocalization.Text("images.storage_fallback", folder) : null;

    /// <summary>The folder the library fell back to (a path, supplied data), or null when it is beside the client.</summary>
    public static string? FallbackFolder => Volatile.Read(ref _reportedFallback);

    /// <summary>
    /// The client's own directory, or null when there is none that can be written to.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Tested by writing, not by checking permissions. "Can I write here" has four answers on
    /// Windows depending on the folder's flags, the process token and the UAC state, and only
    /// one of them is the answer that matters: does a file appear.
    /// </para>
    /// <para>
    /// <c>OS.GetExecutablePath</c> returns the running binary. A Godot export has one; running from
    /// the editor does not, and the editor binary is in the installation folder, which is exactly
    /// the case where a probe would succeed and the real thing should not be attempted. So the
    /// editor gets <c>false</c> from the command line and falls back.
    /// </para>
    /// </remarks>
    /// <summary>
    /// The folder beside the running client, or null when the client folder cannot be written to.
    /// </summary>
    /// <remarks>
    /// The path rule itself is in <see cref="Core.CardImageLibrary.BesideExecutable"/> and has no
    /// Godot in it, so it can be tested without an export. What is left here is the two Godot
    /// facts: the editor has no client folder, and the fallback needs Godot's user directory.
    /// </remarks>
    public static string? BesideClient()
    {
        if (OS.HasFeature("editor"))
            return null;

        return Core.CardImageLibrary.BesideExecutable(OS.GetExecutablePath());
    }

    /// <summary>
    /// Loads one illustration as a Godot texture, or null when it is not there.
    /// </summary>
    /// <remarks>
    /// <see cref="CardImageStore.Find"/> first, so the lookup respects the manifest rather than
    /// guessing at a file name. A picture on disk that the manifest does not know is one the
    /// store was told about and then edited around; the manifest is the authority, and this
    /// returns null for it rather than a picture that may be out of date.
    /// </remarks>
    public static Texture2D? Load(CardImageStore store, CardImageKey key)
    {
        ArgumentNullException.ThrowIfNull(store);

        var eintrag = store.Find(key);

        if (eintrag is null)
            return null;

        // Image.LoadFromFile liefert null statt zu werfen, wenn die Datei fehlt - was nach einem
        // Spine-Snapshot passieren kann, in dem der Spieler sie geloescht hat.
        var bild = Image.LoadFromFile(eintrag.Path);

        if (bild is null)
            return null;

        return ImageTexture.CreateFromImage(bild);
    }

}
