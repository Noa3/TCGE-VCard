// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Security.Cryptography;
using System.Text;

namespace TCGEngine.Server;

/// <summary>
/// Verifies a secret against something stored, without keeping the secret.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why this exists for room passwords and not for accounts.</b> Accounts use PBKDF2, because an
/// account password outlives the process and has to survive a restart, and because a login has to
/// stay verifiable forever. A room password lives for one match and is shared by a handful of people
/// in voice chat. It has a different threat: not a stolen file from last year, but a process dump, a
/// debugger, or a machine snapshot taken right now. Plaintext in the heap loses that case, and so
/// does anything derived from it without a key that is not in the same process.
/// </para>
/// <para>
/// <b>So the room stores a hash under a per-room salt, and never the password.</b> A room password is
/// not an account secret: it is low-entropy and shared, so no derivation function makes guessing it
/// expensive enough to matter. What it does buy is that the value sitting in memory is not the value
/// the player typed, and a memory dump no longer hands out a live room's password.
/// </para>
/// <para>
/// <b>What this deliberately does not claim.</b> An operator with this process's memory can still
/// read the salt and the hash and crack a low-entropy room password offline. That is the honest
/// limit: this is a reduction in what one artefact reveals, not a defence against an operator who is
/// already the operator. For the stronger claim - a stolen dump must not yield a usable password -
/// the answer is a server-side pepper held outside the process, and that is a deployment decision,
/// not something to fake in code.
/// </para>
/// </remarks>
public static class PasswortSchutz
{
    /// <summary>Bytes of randomness per salt.</summary>
    private const int SaltBytes = 16;

    /// <summary>
    /// Iterations for a room password. Deliberately modest, and the reason is stated rather than
    /// left to be discovered: a room password is a shared word from a voice channel, not a stored
    /// credential, so the attack it has to slow is an offline guess on a captured dump. A high count
    /// would buy minutes there and cost latency on every player who types it.
    /// </summary>
    private const int Iterationen = 50_000;

    /// <summary>Creates a new salt, base64 encoded for storage.</summary>
    public static string NeuesSalt() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(SaltBytes));

    /// <summary>Derives the stored value for a password under a salt.</summary>
    public static string Hashen(string passwort, string salt)
    {
        var saltBytes = Convert.FromBase64String(salt);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(passwort),
            saltBytes,
            Iterationen,
            HashAlgorithmName.SHA256,
            32);

        return Convert.ToBase64String(hash);
    }

    /// <summary>
    /// Whether a typed password matches the stored salt and hash.
    /// </summary>
    /// <remarks>
    /// The comparison is constant time, and a malformed stored value fails closed rather than
    /// throwing: a corrupt room must not turn a join into a crash, and a room whose stored value is
    /// broken must not become a room anyone can walk into.
    /// </remarks>
    public static bool Stimmt(string? salt, string? erwarteterHash, string? angeboten)
    {
        if (salt is null || erwarteterHash is null)
            return false;

        try
        {
            var erwartet = Convert.FromBase64String(erwarteterHash);
            var tatsaechlich = Convert.FromBase64String(Hashen(angeboten ?? string.Empty, salt));

            return CryptographicOperations.FixedTimeEquals(erwartet, tatsaechlich);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
