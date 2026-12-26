// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using Godot;

namespace TCGEngine.Client.Net;

/// <summary>A private, server-bound return ticket. Never serialize it into shared game state or logs.</summary>
public sealed class GespeicherterRueckkehr
{
    private static string Path
    {
        get
        {
            var args = OS.GetCmdlineUserArgs();
            if (false)
            {
                const string prefix = "--rejoin-check-directory=";
                var directory = args.SingleOrDefault(arg => arg.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];
                if (!args.Contains("--visual-check") || !args.Contains("--result-visual-check")
                    || string.IsNullOrWhiteSpace(directory) || !System.IO.Path.IsPathFullyQualified(directory))
                    throw new InvalidOperationException("Host return UI checks require an explicit absolute isolated ticket directory.");
                return System.IO.Path.Combine(directory, "return-ticket.json");
            }
            return ProjectSettings.GlobalizePath(args.Contains("--visual-check") ? "user://rejoin-check.json" : "user://rejoin.json");
        }
    }
    public string LobbyId { get; init; } = "";
    public string Token { get; init; } = "";
    public string ServerAddress { get; init; } = "";
    public int Seat { get; init; } = -1;
    public bool Vorhanden => LobbyId.Length is > 0 and <= 128 && Token.Length is > 0 and <= 512 && Seat is >= 0 and < 6;

    public static GespeicherterRueckkehr Laden()
    {
        try
        {
            if (!System.IO.File.Exists(Path)) return new();
            if (new System.IO.FileInfo(Path).Length > 8192) return new();
            var result = JsonSerializer.Deserialize<GespeicherterRueckkehr>(System.IO.File.ReadAllText(Path));
            return result is { LobbyId: not null, Token: not null, ServerAddress: not null } && result.Vorhanden ? result : new();
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or JsonException)
        { GD.PushWarning("Rueckkehr-Nachweis konnte nicht gelesen werden."); return new(); }
    }

    public bool Speichern(string lobbyId, string token, int seat, string serverAddress = "")
    {
        var ticket = new GespeicherterRueckkehr { LobbyId = lobbyId, Token = token, Seat = seat, ServerAddress = serverAddress };
        if (!ticket.Vorhanden || serverAddress.Length > 2048) return false;
        var temporary = Path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var empty = new System.IO.FileStream(temporary,System.IO.FileMode.CreateNew,System.IO.FileAccess.Write,System.IO.FileShare.None)) { }
            {
                // Restrict an empty temporary file BEFORE writing the bearer credential.
                if (OperatingSystem.IsWindows())
                {
                    using var identity = WindowsIdentity.GetCurrent();
                    var owner = identity.User ?? throw new UnauthorizedAccessException();
                    var security = new FileSecurity(); security.SetOwner(owner);
                    security.SetAccessRuleProtection(true,false);
                    security.AddAccessRule(new FileSystemAccessRule(owner,FileSystemRights.FullControl,AccessControlType.Allow));
                    security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null),FileSystemRights.FullControl,AccessControlType.Allow));
                    new System.IO.FileInfo(temporary).SetAccessControl(security);
                }
                else System.IO.File.SetUnixFileMode(temporary,UnixFileMode.UserRead | UnixFileMode.UserWrite);
                using var stream = new System.IO.FileStream(temporary,System.IO.FileMode.Open,System.IO.FileAccess.Write,System.IO.FileShare.None);
                JsonSerializer.Serialize(stream,ticket); stream.Flush(flushToDisk:true);
            }
            System.IO.File.Move(temporary,Path,overwrite:true); return true;
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        { GD.PushWarning($"Rueckkehr-Nachweis konnte nicht sicher gespeichert werden ({ex.GetType().Name}, {ex.HResult})."); return false; }
        finally
        {
            try { if (System.IO.File.Exists(temporary)) System.IO.File.Delete(temporary); }
            catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException) { GD.PushWarning("Temporärer Rueckkehr-Nachweis konnte nicht entfernt werden."); }
        }
    }

    public void Vergessen()
    {
        try { System.IO.File.Delete(Path); }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException) { GD.PushWarning("Rueckkehr-Nachweis konnte nicht entfernt werden."); }
    }
}
