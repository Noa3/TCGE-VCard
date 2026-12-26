// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TCGEngine.Core;

namespace TCGEngine.Server;

public sealed partial class Session
{
    // A connection-scoped credential, never the public session id or an account-login ticket.
    internal string ReplayToken { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
}

public sealed partial class LobbyRegistry
{
    private readonly object _replayAccessGate = new();
    private const string ReplayAccessSuffix = ".acl.json";
    private sealed record ReplayAccessMetadata(int Version, string ReplaySha256, string[] OwnerHashes);

    public Session? ReplaySession(string? token)
    {
        if (token is null || token.Length != 64 || !token.All(c => c is >= '0' and <= '9' or >= 'A' and <= 'F')) return null;
        var bytes = Encoding.ASCII.GetBytes(token);
        return _sessions.Values.FirstOrDefault(session => session.Connected
            && CryptographicOperations.FixedTimeEquals(bytes, Encoding.ASCII.GetBytes(session.ReplayToken)));
    }

    internal void CaptureReplayParticipants(MatchRoom room)
    {
        room.RecordReplayParticipants(_sessions.Values.Select(session =>
            (session.Id, UserDeckStore.OwnerHash(UserDeckStore.PrincipalOf(session)))).ToArray());
    }

    internal bool ConfirmReplayFor(Session sender, MatchRoom room, out string? error)
    {
        if (!room.ConfirmReplay(sender.Id, out error)) return false;
        var path = room.ReplayPath;
        if (path is null) return false;
        lock (_replayAccessGate)
        {
            try
            {
                var name = Path.GetFileName(path);
                var bytes = ReadReplayBytes(name);
                if (bytes is null) { error = "The saved replay is not readable."; return false; }
                var participants = room.ReplayParticipantHashes();
                if (participants.Length == 0) { error = "The replay has no verified participants."; return false; }
                var folder = Path.Combine(ReplayDirectory, ".access");
                Directory.CreateDirectory(folder);
                var file = Path.Combine(folder, name + ReplayAccessSuffix);
                var data = new ReplayAccessMetadata(1, Convert.ToHexString(SHA256.HashData(bytes)), participants);
                File.WriteAllText(file + ".partial", JsonSerializer.Serialize(data));
                File.Move(file + ".partial", file, overwrite: true);
                // Access metadata cannot keep growing after its corresponding replay is trimmed.
                var retained = Replays().Select(replay => replay.Name).ToHashSet(StringComparer.Ordinal);
                foreach (var old in Directory.EnumerateFiles(folder, "*" + ReplayAccessSuffix))
                {
                    var oldName = Path.GetFileName(old)[..^ReplayAccessSuffix.Length];
                    if (retained.Contains(oldName) || !ReplayArchive.IsReplayFile(oldName) || new FileInfo(old).Length > 16384) continue;
                    ReplayAccessMetadata? metadata;
                    try { metadata = JsonSerializer.Deserialize<ReplayAccessMetadata>(File.ReadAllText(old)); }
                    catch (JsonException) { continue; } // Unknown data is not ours to delete.
                    if (metadata is not { Version: 1 } || !IsAccessHash(metadata.ReplaySha256)
                        || metadata.OwnerHashes is not { Length: > 0 } || !metadata.OwnerHashes.All(IsAccessHash)) continue;
                    File.Delete(old);
                }
                return true;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                error = "The replay was saved locally, but its participant access could not be recorded. Retry saving.";
                return false;
            }
        }
    }

    public IReadOnlyList<ReplayFileView> ReplaysFor(Session session) =>
        Replays().Where(replay => ReadReplayFor(session, replay.Name) is not null).ToArray();

    private static bool IsAccessHash(string? value) => value is { Length: 64 } && value.All(char.IsAsciiHexDigit);

    public byte[]? ReadReplayFor(Session session, string name)
    {
        if (!ReplayArchive.IsReplayFile(name)) return null;
        lock (_replayAccessGate)
        {
            try
            {
                var file = Path.Combine(ReplayDirectory, ".access", name + ReplayAccessSuffix);
                if (!File.Exists(file)) return null; // Legacy/unowned files stay local, never implicitly public.
                if (new FileInfo(file).Length > 16384) return null;
                var access = JsonSerializer.Deserialize<ReplayAccessMetadata>(File.ReadAllText(file));
                if (access is null || access.Version != 1 || access.OwnerHashes is null) return null;
                var owner = UserDeckStore.OwnerHash(UserDeckStore.PrincipalOf(session));
                var owns = access.OwnerHashes.Contains(owner, StringComparer.Ordinal);
                // A successful seat rejoin may replace a guest connection's identity. Only the
                // actual concluded room and its exact saved file can establish that continuation.
                if (!owns) owns = _rooms.Values.Any(room => room.CanReadSavedReplay(session.Id, name));
                if (!owns) return null;
                var bytes = ReadReplayBytes(name);
                return bytes is not null && Convert.ToHexString(SHA256.HashData(bytes)) == access.ReplaySha256 ? bytes : null;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
            {
                return null;
            }
        }
    }
}
