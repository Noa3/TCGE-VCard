// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text;

namespace TCGEngine.Client.Presentation;

/// <summary>Commits the existing deck serialization without truncating the destination.</summary>
/// <remarks>Commits one directory entry; hard-linked aliases retain the previous file.</remarks>
public static class DeckFileWriter
{
    public static void Write(string path, string text)
        => Write(path, text, beforeCommit: null);

    // A per-call boundary lets filesystem integration tests establish a competing destination
    // deterministically. The public writer has no mutable global hook or scheduling dependency.
    internal static void Write(string path, string text, Action? beforeCommit)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(text);
        var destination = Path.GetFullPath(path);
        if (new FileInfo(destination).LinkTarget is not null)
            throw new IOException("Das Speicherziel ist eine Verknüpfung. Bitte die tatsächliche Deckdatei auswählen.");
        var exists = File.Exists(destination);
        if (exists && File.GetAttributes(destination).HasFlag(FileAttributes.ReadOnly))
            throw new UnauthorizedAccessException("Die Deckdatei ist schreibgeschützt und wurde nicht verändert.");
        UnixFileMode? previousMode = !OperatingSystem.IsWindows() && exists ? File.GetUnixFileMode(destination) : null;
        // Reject malformed Unicode instead of committing silently changed deck names.
        var bytes = new UTF8Encoding(false, true).GetBytes(text);
        var candidate = Path.Combine(Path.GetDirectoryName(destination)!, ".tcg-deck-" + Guid.NewGuid().ToString("N") + ".partial");
        var owned = false;
        Exception? failure = null;
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
            // Keep incomplete candidates private even when the destination directory is shared.
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using (var stream = new FileStream(candidate, options))
            {
                owned = true;
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            if (!OperatingSystem.IsWindows() && previousMode is { } mode) File.SetUnixFileMode(candidate, mode);
            beforeCommit?.Invoke();
            // Same-directory replacement preserves old readers and never falls back to truncation.
            // Preserve the initial intent: a newly appearing destination is not overwrite consent.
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
                    throw new AggregateException($"Deck save failed: {failure.Message} Temporary file cleanup failed: {cleanupFailure.Message}", failure, cleanupFailure);
                }
            }
        }
    }
}
