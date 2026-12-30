// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;

namespace TCGEngine.Server;

/// <summary>
/// Accounts: a name, a salted password hash, and when the account was last used.
/// </summary>
/// <remarks>
/// <para>
/// <b>PBKDF2 with a per-account salt, and the parameters are named constants.</b> Not because a
/// game server is a bank - it is not - but because the numbers a password hash uses are the whole
/// security of the thing, and a reader who has to find them in a call to see them will not. Raising
/// the iteration count later is a one-line change and does not invalidate anything, because the count
/// is stored with the hash.
/// </para>
/// <para>
/// <b>What this is not.</b> It is not a session: an account survives a disconnect, a session does
/// not. It is not a way to prove who you are beyond this server, and it stores no email, because an
/// email column that is never verified is a column that looks like a verification that never
/// happened. Password reset is therefore not implemented, and the honest way to do it - a mailed
/// token - is not something that can be half-built.
/// </para>
/// </remarks>
public sealed class AccountStore
{
    private const int SaltBytes = 16;
    private const int HashBytes = 32;
    private const int Iterationen = 210_000;

    private readonly string _pfad;
    private readonly object _gate = new();

    /// <summary>
    /// One file write at a time. Taken before <see cref="_gate"/>, never the other way round, so a sign-in
    /// that only reads is never held up by a slow disk and two writers never share the temporary file.
    /// </summary>
    private readonly object _writeGate = new();
    private readonly Dictionary<string, Account> _konten = new(StringComparer.OrdinalIgnoreCase);

    public AccountStore(string pfad)
    {
        _pfad = pfad;

        ProtectAccess();
        Laden();
    }

    /// <summary>
    /// Locks the account file down to this user account on Windows.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Why the file needs this and the hash does not need it.</b> The file holds no plaintext
    /// password, so reading it does not hand over a login. It holds the salts and hashes, which is
    /// enough to mount an offline guessing run against every account at once - so the file is worth
    /// protecting even though its contents are one-way.
    /// </para>
    /// <para>
    /// <b>Windows only, and it is additive rather than a replacement.</b> The ACL is set with
    /// <see cref="FileSecurity"/> because that is what a Windows account actually honours; on other
    /// platforms the file simply keeps the permissions it was created with, which is the honest
    /// outcome rather than a silent no-op. The method never throws: a read-only data directory should
    /// produce a warning on the console, not a server that will not start.
    /// </para>
    /// </remarks>
    private void ProtectAccess()
    {
        if (OperatingSystem.IsWindows() is false || File.Exists(_pfad) is false)
            return;

        try
        {
            var sicherheit = new FileSecurity();
            var ich = WindowsIdentity.GetCurrent().User;

            if (ich is null)
                return;

            // Inheritance off, then the owner and the system account get full control. A file that
            // keeps inheriting the directory's ACL is a file whose protection depends on where the
            // administrator put the replay directory.
            sicherheit.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
            sicherheit.SetOwner(ich);
            sicherheit.AddAccessRule(new FileSystemAccessRule(ich, FileSystemRights.FullControl, AccessControlType.Allow));

            var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            sicherheit.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl, AccessControlType.Allow));

            new FileInfo(_pfad).SetAccessControl(sicherheit);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            Console.Error.WriteLine(
                $"Konten-Datei nicht abschliessbar, sie bleibt mit den Verzeichnisrechten: {ex.Message}");
        }
    }

    /// <summary>
    /// Where this store is written.
    /// </summary>
    /// <remarks>
    /// <b>Exposed so the server can print it at startup.</b> This is the one path an operator cannot
    /// change by accident and cannot find by guessing: everything else the server writes goes into
    /// the replay directory, and the replay directory is served over HTTP. Knowing where the
    /// passwords are is the difference between backing them up and losing them.
    /// </remarks>
    public string StorePath => _pfad;

    /// <summary>The names of all accounts, for the server's own housekeeping.</summary>
    public IReadOnlyList<string> Names { get { lock (_gate) return _konten.Keys.ToArray(); } }

    /// <summary>How many accounts exist. Safe to show; a name list is not.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
                return _konten.Count;
        }
    }

    /// <summary>
    /// Creates an account, or says why it could not.
    /// </summary>
    /// <remarks>
    /// The name rules are the session name rules, deliberately: one identity per name, so a player
    /// who registered "Alice" and a player who logs in as "Alice" are not two people to a spectator.
    /// </remarks>
    public bool TryCreate(string name, string passwort, out string? error)
    {
        error = null;

        var bereinigt = (name ?? string.Empty).Trim();

        // Fail closed, and before the name check: a registration that got past this would call
        // WriteFile, which replaces the file. The accounts in there are unreadable to this build,
        // not absent, and "absent" is the only case where replacing them loses nothing.
        if (_dateiUnlesbar)
        {
            error = "The account store exists but cannot be read. Accounts are not being changed.";
            return false;
        }

        if (!Name.IstGueltig(bereinigt))
        {
            error = "A name needs 3 to 24 characters: letters, digits, space, dash, underscore or dot.";
            return false;
        }

        // Refused without saying which rule it broke, and without repeating the name: a blocked word, a name that poses as staff,
        // one that looks like an operator's. The operator's own exact name is the one let through, for the operator to register.
        if (TextPolicy.Active.Judge(bereinigt, Operators, ownerMayUseOwnName: true) != NameVerdict.Ok)
        {
            error = ChatChannel.NameNotAllowed;
            return false;
        }

        if (!Passwort.IstGueltig(passwort))
        {
            // The message says what is wrong, not what the rule is. A minimum length is the one
            // password rule a person can act on without a dictionary.
            error = "A password needs at least 8 characters.";
            return false;
        }

        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var hash = Hashen(passwort!, salt);

        // The check, the insert and the write are one step: a registration that is told "done" is in the
        // file, and one that is told "failed" is in neither the file nor memory.
        lock (_writeGate)
        {
            lock (_gate)
            {
                if (_konten.ContainsKey(bereinigt))
                {
                    error = "That name is already registered.";
                    return false;
                }

                _konten[bereinigt] = new Account(bereinigt, Convert.ToBase64String(salt),
                    Convert.ToBase64String(hash), DateTimeOffset.UtcNow);
            }

            if (WriteFile())
                return true;

            // The account comes out again, so a later successful write cannot resurrect a name the
            // player was just told does not exist.
            lock (_gate)
                _konten.Remove(bereinigt);
        }

        error = "The account store could not be written. Nothing was changed.";
        return false;
    }

    /// <summary>
    /// Checks a name and password.
    /// </summary>
    /// <remarks>
    /// <b>Constant time, and the user does not exist case runs the same work.</b> A check that
    /// returns early for an unknown name tells an attacker which names are real, and the names are
    /// exactly what a room list publishes. The hash is compared over the same number of bytes in
    /// both cases for the same reason.
    /// </remarks>
    public bool TryCheck(string name, string passwort) => TryAuthenticate(name, passwort, out _);

    /// <summary>Returns the stored identity only after password verification succeeds.</summary>
    public bool TryAuthenticate(string name, string passwort, out string? canonicalAccount)
    {
        canonicalAccount = null;
        var bereinigt = (name ?? string.Empty).Trim();

        Account? konto;
        lock (_gate)
            _konten.TryGetValue(bereinigt, out konto);

        if (konto is null)
        {
            // Hash something anyway, so a wrong name costs the same as a wrong password.
            Hashen(passwort ?? string.Empty, new byte[SaltBytes]);
            return false;
        }

        var salt = Convert.FromBase64String(konto.Salt);
        var erwartet = Convert.FromBase64String(konto.Hash);
        var tatsaechlich = Hashen(passwort ?? string.Empty, salt);

        var gleich = CryptographicOperations.FixedTimeEquals(erwartet, tatsaechlich);

        if (gleich)
        {
            canonicalAccount = konto.Name;
            lock (_writeGate)
            {
                lock (_gate)
                    _konten[bereinigt] = konto with { ZuletztBenutzt = DateTimeOffset.UtcNow };

                WriteFile();
            }
        }

        return gleich;
    }

    /// <summary>The operators' account names (<c>--operator</c>), which nobody else may register or look like.</summary>
    public IReadOnlyList<string> Operators { get; init; } = Array.Empty<string>();

    /// <summary>Whether a name is registered, without checking a password.</summary>
    public bool Exists(string name)
    {
        lock (_gate)
            return _konten.ContainsKey((name ?? string.Empty).Trim());
    }

    private static byte[] Hashen(string passwort, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(passwort),
            salt,
            Iterationen,
            HashAlgorithmName.SHA256,
            HashBytes);

    /// <summary>Whether the file exists but could not be read, which is not the same as no file.</summary>
    /// <remarks>
    /// <b>Why the difference matters.</b> A file that is not there is the first run: the store
    /// creates it on the first write. A file that is there and unreadable is somebody's accounts
    /// that this build cannot see, and every answer after that has to be a lie - a login would say
    /// the password is wrong for an account that exists, and a registration would replace a file
    /// whose contents nobody read.
    /// </remarks>
    private bool _dateiUnlesbar;

    /// <summary>Whether this store may be used: its file is readable, or does not exist yet.</summary>
    public bool IsAvailable => !_dateiUnlesbar;

    private void Laden()
    {
        if (!File.Exists(_pfad))
            return;

        try
        {
            var json = File.ReadAllText(_pfad);
            var gespeichert = JsonSerializer.Deserialize<AccountFile>(json);

            lock (_gate)
            {
                foreach (var a in gespeichert?.Accounts ?? Array.Empty<Account>())
                    _konten[a.Name] = a;
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // A broken account file must not stop the server: games can be played without accounts.
            // It is logged rather than swallowed, because silently losing every account is worse
            // than starting with none.
            Console.Error.WriteLine($"Konten nicht lesbar, starte ohne: {ex.Message}");
            _dateiUnlesbar = true;
        }
    }

    /// <summary>Whether the write happened.</summary>
    /// <remarks>
    /// <b>A caller that cannot tell is a caller that lies to a player.</b> A write that fails - a
    /// directory where the file should be, a full disk, a revoked ACL - used to be logged and then
    /// reported as a successful registration. The account existed in memory until the next
    /// restart, and the player had a name and a password and no account.
    /// </remarks>
    private bool WriteFile()
    {
        // Callers hold _writeGate: the snapshot is taken after every earlier write, so none is lost.
        try
        {
            Account[] inhalt;
            lock (_gate)
                inhalt = _konten.Values.ToArray();

            // Atomic: a crash while writing must not leave a half file that locks everybody out.
            var temp = _pfad + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(_pfad)!);
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new AccountFile(inhalt))));
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(_pfad))
                File.Replace(temp, _pfad, null);
            else
                File.Move(temp, _pfad);

            // After the write, not before it. Protecting the file in the constructor protects
            // nothing on a first run, because the file does not exist yet - the very run that
            // creates it would leave it with whatever the directory hands out. Doing it here means
            // every file this class produces has been locked down at the moment it appears.
            ProtectAccess();

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Console.Error.WriteLine($"Konten nicht speicherbar: {ex.Message}");

            return false;
        }
    }

    private sealed record AccountFile(IReadOnlyList<Account> Accounts);
}

/// <summary>One stored account. The password itself is not here and never was.</summary>
public sealed record Account(string Name, string Salt, string Hash, DateTimeOffset ZuletztBenutzt);

/// <summary>The rules a name has to follow, in one place, for accounts and for sessions.</summary>
public static class Name
{
    /// <summary>Whether a display name may be used.</summary>
    /// <remarks>
    /// Letters, digits and a little punctuation. Not a security rule - the rules that matter are the
    /// password and the connection - but a name ends up in a log file, a replay and a table header,
    /// so the character set is kept to what survives all three without escaping.
    /// </remarks>
    public static bool IstGueltig(string name) =>
        !string.IsNullOrWhiteSpace(name) &&
        name.Length is >= 3 and <= 24 &&
        name.All(c => char.IsAsciiLetterOrDigit(c) || c is ' ' or '-' or '_' or '.');
}

/// <summary>The rules a password has to follow.</summary>
public static class Passwort
{
    /// <summary>Whether a password may be used.</summary>
    public static bool IstGueltig(string passwort) =>
        !string.IsNullOrEmpty(passwort) && passwort.Length >= 8;
}
