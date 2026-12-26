// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>
/// A directory of finished replays, kept to a chosen size.
/// <para>
/// Two things live here that the rest of the project used to do by hand: writing a replay at the end
/// of a match, and keeping only the most recent ones. The cap exists because "save every match" is not
/// free - a replay is the full action history of a game, so a client that played a hundred matches a
/// day would fill a disk with files nobody will open, and a disk that fills is how a save silently
/// stops happening.
/// </para>
/// <para>
/// Deletion is oldest-first by the time the file was written, not by name. A replay's name carries the
/// lobby and the seed, and neither sorts chronologically.
/// </para>
/// </summary>
public sealed class ReplayArchive
{
    private const string Extension = ".json";

    private readonly string _directory;
    private readonly int _keep;

    /// <summary>Creates an archive over a directory, keeping the given number of the newest replays.</summary>
    /// <param name="directory">Where replays are written. Created if it does not exist.</param>
    /// <param name="keep">How many to keep. Zero means keep nothing, which is a valid choice.</param>
    public ReplayArchive(string directory, int keep)
    {
        // A blank directory is allowed, and means "nowhere to write". A room that has not been told
        // where replays go is a normal state - it is told later - and refusing to be constructed would
        // make the room's replay settings depend on the order they arrive in. Every write then reports
        // that there is nowhere to go, which is the answer a caller can act on.
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentOutOfRangeException.ThrowIfNegative(keep);

        _directory = directory;
        _keep = keep;
    }

    public string Directory => _directory;

    /// <summary>How many replays this archive keeps. Zero means replays are not kept at all.</summary>
    public int Keep => _keep;

    /// <summary>
    /// Writes a replay and returns where it went, or null when the archive keeps nothing.
    /// </summary>
    /// <remarks>
    /// The name carries the lobby and the seed: the lobby so a human can tell whose game this was, and
    /// the seed because it is the only thing that makes two replays of the same matchline different
    /// files, and also what a reader needs to reproduce the run.
    /// </remarks>
    public string? Save(MatchReplay replay, string lobbyId, out string? error)
    {
        ArgumentNullException.ThrowIfNull(replay);
        error = null;

        if (_keep == 0)
            return null;

        try
        {
            System.IO.Directory.CreateDirectory(_directory);

            return Write(ReplayJson.Serialize(replay), PathFor(lobbyId, replay.Seed), out error);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Reported, never thrown. A finished match is still a match the players played, and a
            // client that dies because a folder is read-only loses the game as well as the file.
            error = $"The replay could not be saved: {e.Message}";
            return null;
        }
    }

    /// <summary>
    /// Where a replay for this lobby and seed would be written, without writing it.
    /// </summary>
    /// <remarks>
    /// Separate from the save because a caller may have to *promise* a path before it has the file -
    /// a finished match is offered to a client, and the client is told where it would go. Computing
    /// the name in one place keeps that promise and the eventual file the same name.
    /// </remarks>
    public string PathFor(string lobbyId, ulong seed) =>
        Path.Combine(_directory, $"{Sanitise(lobbyId)}-{seed:x16}{Extension}");

    /// <summary>
    /// Writes already-serialised replay text to a path this archive chose, then trims.
    /// </summary>
    /// <param name="json">The serialised replay.</param>
    /// <param name="path">The path, from <see cref="PathFor"/>.</param>
    /// <param name="error">Why it could not be written, or null.</param>
    /// <returns>The path, or null when the write failed.</returns>
    public string? Write(string json, string path, out string? error)
    {
        error = null;

        try
        {
            System.IO.Directory.CreateDirectory(_directory);

            // Written under a temporary name and moved into place, so a reader listing the directory
            // never sees half a replay. A client lists replays while a match is being written.
            var temporary = path + ".partial";
            File.WriteAllText(temporary, json);
            File.Move(temporary, path, overwrite: true);

            Trim();
            return path;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Reported, never thrown. A finished match is still a match the players played, and a
            // client that dies because a folder is read-only loses the game as well as the file.
            error = $"The replay could not be saved: {e.Message}";
            return null;
        }
    }

    /// <summary>
    /// Deletes the oldest replays until no more than <see cref="Keep"/> remain.
    /// </summary>
    /// <returns>How many files were removed, so a caller can say what happened rather than guessing.</returns>
    public int Trim()
    {
        if (_keep == 0 || string.IsNullOrWhiteSpace(_directory))
            return 0;

        try
        {
            var files = new System.IO.DirectoryInfo(_directory)
                .EnumerateFiles($"*{Extension}")
                // A replay-looking filename alone does not authorize deleting unrelated or unreadable data.
                .Where(f => IsReplayFile(f.Name) && Load(f.Name) is not null)
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .ThenByDescending(f => f.Name, StringComparer.Ordinal)
                .ToList();

            var removed = 0;

            for (var i = _keep; i < files.Count; i++)
            {
                // One failure does not stop the trim. A directory full of replays is not a reason to
                // leave every one of them because one of them is locked.
                try
                {
                    files[i].Delete();
                    removed++;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // A locked file stays; the next trim will try it again.
                }
            }

            return removed;
        }
        catch (Exception e) when (e is DirectoryNotFoundException or IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    /// <summary>
    /// The replays in this directory, newest first.
    /// </summary>
    /// <remarks>
    /// Names and sizes only. A replay holds both players' complete action history, so listing one
    /// here would hand out game records to anything that can reach the directory.
    /// </remarks>
    public IReadOnlyList<ReplayFileInfo> List()
    {
        if (string.IsNullOrWhiteSpace(_directory))
            return Array.Empty<ReplayFileInfo>();

        try
        {
            if (!System.IO.Directory.Exists(_directory))
                return Array.Empty<ReplayFileInfo>();

            return new System.IO.DirectoryInfo(_directory)
                .EnumerateFiles($"*{Extension}")
                // Nur, was auch ein Replay IST. Dieser Ordner stand einmal neben den Kontendateien,
                // und "alle .json im Verzeichnis" lieferte accounts.json mit aus - im Index und,
                // ueber /replays/{name}, als vollstaendige Datei: Name, Salt und Hash jedes Kontos,
                // an jeden, der die Endpunkte abfragt. Kein Passwort, aber die Grundlage fuer einen
                // Offline-Angriff darauf.
                //
                // Der Filter ist deshalb kein Zufallsschutz, sondern eine Grenze: was kein Replay
                // ist, hat in einem Replay-Archiv nichts verloren, egal wie es heisst.
                .Where(f => IsReplayFile(f.Name) && Load(f.Name) is not null)
                .Select(f => new ReplayFileInfo(f.Name, f.Length, f.LastWriteTimeUtc))
                .OrderByDescending(f => f.WrittenAt)
                .ThenBy(f => f.Name, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception e) when (e is DirectoryNotFoundException or IOException or UnauthorizedAccessException)
        {
            return Array.Empty<ReplayFileInfo>();
        }
    }

    /// <summary>
    /// Whether a name in this directory is a replay and nothing else.
    /// </summary>
    /// <remarks>
    /// <b>A shape, not an allow-list.</b> Replays are written as <c>&lt;lobby&gt;-&lt;match&gt;.json</c>
    /// by this archive, and nothing else writes here. The shape is what makes the check work for a
    /// file that appeared from outside — an editor's backup, a copy of something else, or a
    /// credential store that somebody parked in the wrong directory.
    /// </remarks>
    public static bool IsReplayFile(string fileName)
    {
        if (!IsPlainFileName(fileName))
            return false;

        if (!fileName.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
            return false;

        var kern = fileName[..^Extension.Length];

        // Genau ein Trennzeichen zwischen zwei nicht leeren Teilen, und keine weiteren.
        var trennung = kern.IndexOf('-');

        if (trennung <= 0 || trennung == kern.Length - 1)
            return false;

        return kern.IndexOf('-', trennung + 1) < 0
            && kern[..trennung].All(c => char.IsAsciiLetterOrDigit(c))
            && kern[(trennung + 1)..].All(c => char.IsAsciiLetterOrDigit(c));
    }

    /// <summary>Reads a replay back. Null when the file is not a replay this build can read.</summary>
    public MatchReplay? Load(string fileName) => ReadRecording(fileName)?.Replay;

    /// <summary>
    /// The raw bytes of a replay, or null when the name is not one.
    /// </summary>
    /// <remarks>
    /// Requires both a safe replay filename and readable replay content. This is format validation,
    /// not caller authorization; download routes must separately enforce their audience policy.
    /// </remarks>
    public byte[]? ReadBytes(string fileName) => ReadRecording(fileName)?.Bytes;

    private (MatchReplay Replay, byte[] Bytes)? ReadRecording(string fileName)
    {
        if (!IsPlainFileName(fileName) || !IsReplayFile(fileName))
            return null;

        try
        {
            var path = System.IO.Path.Combine(_directory, fileName);
            var bytes = System.IO.File.ReadAllBytes(path);
            // Validate the same bytes returned to callers, not a separate preflight disk read.
            // Preserve the existing text loader's BOM detection without changing download bytes.
            using var reader = new StreamReader(new MemoryStream(bytes), System.Text.Encoding.UTF8,
                detectEncodingFromByteOrderMarks: true);
            var replay = ReplayJson.Deserialize(reader.ReadToEnd());
            return replay is null ? null : (replay, bytes);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Whether a name is a plain file name: no directory parts, no rooted path, no traversal.
    /// </summary>
    public static bool IsPlainFileName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;

        if (name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0)
            return false;

        // A rooted path is refused on purpose. ':' is a legal character in a Windows file name, so
        // checking against the invalid-character set does not catch "C:\secrets.json" - and a name
        // that can carry a drive or a root would turn "open a replay" into "open any file".
        if (System.IO.Path.IsPathRooted(name))
            return false;

        return !name.Contains(System.IO.Path.DirectorySeparatorChar)
            && !name.Contains(System.IO.Path.AltDirectorySeparatorChar)
            && !name.Contains('/')
            && !name.Contains('\\')
            && !name.Contains(':')
            && !name.Contains("..", StringComparison.Ordinal);
    }

    /// <summary>Turns a lobby id into something safe to use as a file name.</summary>
    private static string Sanitise(string lobbyId)
    {
        if (string.IsNullOrWhiteSpace(lobbyId))
            return "match";

        var bad = new HashSet<char>(System.IO.Path.GetInvalidFileNameChars()) { ' ', '/', '\\', ':' };
        var cleaned = new string(lobbyId.Select(c => bad.Contains(c) ? '_' : c).ToArray());

        return cleaned.Length == 0 ? "match" : cleaned;
    }
}

/// <summary>What is known about a stored replay without reading it.</summary>
/// <param name="Name">The file name, which is how it is addressed.</param>
/// <param name="Bytes">Size on disk.</param>
/// <param name="WrittenAt">When it was last written, which is what the archive trims by.</param>
public readonly record struct ReplayFileInfo(string Name, long Bytes, DateTime WrittenAt);
