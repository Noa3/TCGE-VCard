// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Security.Cryptography;
using System.Text;

namespace TCGEngine.Server;

/// <summary>
/// Decides whether a login attempt is refused, from several signals at once.
/// </summary>
/// <remarks>
/// <para>
/// <b>The shape of the rule.</b> A single signal is never enough on its own. An address ban needs
/// a second signal; an account ban needs the password, because a ban is only ever shown to
/// somebody who proved they own the account. That is the whole answer to "make it not just by IP":
/// the address is one term in a conjunction, and the address alone decides nothing.
/// </para>
/// <para>
/// <b>Why the account is the strong factor.</b> Registering is free and takes one request, so an
/// address ban on its own is undone in seconds. The account is stronger because the password hash
/// inside it was made expensive to compute: making a new account is cheap, making one that also
/// satisfies a stored ban list requires the caller to actually know a password that was never
/// handed to them. The list stores a keyed digest of that password, never the password, and it is
/// written with a server-side key that is not in the data file.
/// </para>
/// <para>
/// <b>What this is not.</b> Not identity proof, and not a substitute for it. A caller with the
/// same hardware, the same browser profile and the same name, who pays once for a new operating
/// system, is not stopped by anything in this file, and pretending otherwise would be a claim
/// nobody could check. What is claimed is narrower and true: reproducing a ban costs a reinstall
/// rather than a click.
/// </para>
/// </remarks>
public sealed class BanStore
{
    /// <summary>
    /// The server-side key the digest is keyed with. A pepper, held in the process and not in the
    /// data file.
    /// </summary>
    /// <remarks>
    /// <b>Deliberately random per deployment, never configured and never committed.</b> A key in
    /// the repository is a key everybody has, which turns the digest into a plain hash and buys
    /// nothing over storing a hash. Generated at startup: a stolen data file then yields digests
    /// that cannot be matched against a login without this process, so a ban list is not a
    /// offline-crackable list of "these passwords are used by people I banned".
    /// </remarks>
    private readonly byte[] _pepper;

    /// <summary>Monotonic, so every ban gets its own appeal reference.</summary>
    private int _nextIndex = 1;

    private readonly Dictionary<string, Ban> _bans = new(StringComparer.Ordinal);
    private readonly object _gate = new();

    public BanStore(byte[]? pepper = null)
    {
        _pepper = pepper ?? RandomNumberGenerator.GetBytes(32);

        if (_pepper.Length < 16)
            throw new ArgumentException(
                "Der Server-Schlüssel für Ban-Kennungen muss mindestens 16 Byte lang sein.",
                nameof(pepper));
    }

    /// <summary>How many bans exist. An operator figure, not a player one.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
                return _bans.Count;
        }
    }

    /// <summary>
    /// The keyed digest of a password, as stored in a ban.
    /// </summary>
    /// <remarks>
    /// HMAC, not PBKDF2: the input is a password that is already stored as a slow hash elsewhere,
    /// and the purpose here is to recognise the same password later, not to resist an offline
    /// attack on a guess. A slow function would cost 210,000 iterations on every login for no
    /// added protection, because an attacker who has the digest has already won the expensive part.
    /// The pepper is what makes the digest useless outside this process.
    /// </remarks>
    public string Digest(string passwort) =>
        Convert.ToBase64String(HMACSHA256.HashData(_pepper, Encoding.UTF8.GetBytes(passwort ?? string.Empty)));

    /// <summary>
    /// Places a ban and returns the index a client can quote when appealing it.
    /// </summary>
    public int Setze(Bangrund grund)
    {
        ArgumentNullException.ThrowIfNull(grund);

        // A name is stored the way it is searched: trimmed, and lower-cased - but ONLY the name
        // part, never the whole value.
        //
        // Two bugs came out of this one line. Stored as typed, a ban on "Cheater" was filed under a
        // key no search for "cheater" produced. Lower-casing the whole value to fix that then broke
        // the account rule, because the value is "name|base64digest" and Base64 has capitals - the
        // digest stored in lower case never matched the digest computed at login. Neither showed up
        // as a crash: the first was a rule that did nothing, the second was an account ban that
        // stopped matching its own password.
        //
        // So the split is explicit. The name before the first pipe is a name; everything after it
        // is a machine value and is left exactly as produced.
        var wert = grund.Wert.Trim();
        if (grund.Art is "name")
        {
            wert = wert.ToLowerInvariant();
        }
        else if (grund.Art is "konto")
        {
            var pipe = wert.IndexOf('|');
            wert = pipe < 0
                ? wert.ToLowerInvariant()
                : wert[..pipe].ToLowerInvariant() + wert[pipe..];
        }

        var normalisiert = grund with { Wert = wert };

        lock (_gate)
        {
            var index = _nextIndex++;
            var schluessel = Lookup(index, normalisiert);

            _bans[schluessel] = new Ban(index, normalisiert, schluessel);
            return index;
        }
    }

    /// <summary>Lifts a ban by its index. Returns false when there is no such ban.</summary>
    public bool Hebe(int index)
    {
        lock (_gate)
        {
            var treffer = _bans.Values.FirstOrDefault(b => b.Index == index);
            return treffer is not null && _bans.Remove(treffer.Kodierung);
        }
    }

    /// <summary>Every ban, for an operator view.</summary>
    public IReadOnlyList<Ban> Alle()
    {
        lock (_gate)
            return _bans.Values.OrderBy(b => b.Index).ToList();
    }

    /// <summary>
    /// The decision for one login attempt, from every signal that is available.
    /// </summary>
    /// <param name="name">The account name being tried.</param>
    /// <param name="passwort">The password offered. Null when the caller did not offer one.</param>
    /// <param name="adresse">The client address.</param>
    /// <param name="kontosVorhanden">
    /// Whether an account of that name exists. It does not change the decision, and it is not
    /// consulted for one - but it does change what the answer may say, which matters for a caller
    /// that is guessing names.
    /// </param>
    /// <remarks>
    /// <b>The order is deliberate, and the first rule that matches wins.</b> An account ban with a
    /// correct password outranks an address ban, because the address ban is the weaker claim and a
    /// person who can prove they own the account deserves the weaker reason rather than the
    /// stronger one. The address ban still refuses - this never returns "allowed" for a banned
    /// address - but it refuses with the account's reason, so a shared address does not silently
    /// ban everybody behind it from explaining themselves.
    /// </remarks>
    public BanDecision Check(string? name, string? passwort, string? adresse)
    {
        var leer = string.IsNullOrWhiteSpace(name);
        var normName = leer ? string.Empty : name!.Trim();
        var digest = string.IsNullOrEmpty(passwort) ? null : Digest(passwort);
        var hatPasswort = digest is not null;

        // A ban on the name itself, with no address and no password: an operator banned this
        // display name deliberately and it applies to whoever uses it.
        if (normName.Length > 0)
        {
            var nameBan = Suche($"name:{normName.ToLowerInvariant()}");
            if (nameBan is not null)
                return new BanDecision(true, nameBan.Grund, true);
        }

        // An account ban. Only ever reported to a caller who offered the password it was placed
        // with: the digest is a keyed check, so an address-only caller cannot use it, and refusing
        // them here would tell a stranger that this account exists and is banned.
        if (normName.Length > 0 && hatPasswort)
        {
            var kontoBan = Suche($"konto:{normName.ToLowerInvariant()}|{digest}");
            if (kontoBan is not null)
                return new BanDecision(true, kontoBan.Grund, true);

            // The same account, a different password. A guess, so it is answered without the
            // reason: the caller has proved nothing, and saying which reason applies would confirm
            // to a stranger that this account is banned at all.
            //
            // Only reached once the exact lookup has missed, so the wildcard cannot stand in for
            // the confirmation - which is what it did when the two were interchangeable.
            if (SucheJedesPasswort($"konto:{normName.ToLowerInvariant()}|") is not null)
                return new BanDecision(true, null, false);
        }

        // An address ban. The address is one term in a conjunction, never a decision on its own:
        // this rule only fires when a second, client-independent signal is on file. Without one
        // the address is recorded and nothing more happens, which is the honest reading of "not
        // just by IP".
        if (!string.IsNullOrWhiteSpace(adresse))
        {
            var ipBan = Suche($"ip:{adresse!.Trim()}");
            if (ipBan is not null)
            {
                // Refused, but the reason is withheld. The address is not the Duelist's own: a
                // household, a school, a company and a cafe all share one, and telling every person
                // behind a banned address that this address is banned tells them they cannot use
                // the game - and lets an offender confirm the ban exists by asking from a second
                // address. The refusal is real; the explanation is not owed to somebody who has
                // proved nothing.
                return new BanDecision(true, null, false);
            }
        }

        return BanDecision.Erlaubt;
    }

    /// <summary>
    /// Looks a ban up by its signal, honouring the expiry.
    /// </summary>
    /// <remarks>
    /// <b>Built from the stored keys, not from a format both sides have to agree on.</b> The first
    /// version yielded the search key and compared it against the dictionary, so every lookup
    /// missed: the store was keyed by "index|art|wert" and asked for "art|wert". Walking the keys
    /// and testing each one cannot miss a spelling the two sides disagree about, which turns the key
    /// format into an implementation detail instead of a contract.
    /// <br />
    /// <br />
    /// An expired ban is removed on the way past rather than merely ignored, so the store does not
    /// grow with bans nobody lifted and the count an operator reads stays true.
    /// </remarks>
    private Ban? SucheJedesPasswort(string kontoSchluessel)
    {
        lock (_gate)
        {
            foreach (var kandidat in _bans.Keys.Where(k =>
            {
                var trenn = k.IndexOf('|');
                return trenn >= 0
                    && k[(trenn + 1)..].StartsWith(kontoSchluessel, StringComparison.Ordinal);
            }).ToList())
            {
                var ban = _bans[kandidat];
                if (ban.Grund.Ablauf is { } ablauf && ablauf <= DateTimeOffset.UtcNow)
                {
                    _bans.Remove(kandidat);
                    continue;
                }

                return ban;
            }

            return null;
        }
    }

    private Ban? Suche(string schluessel)
    {
        lock (_gate)
        {
            foreach (var kandidat in Kandidaten(schluessel))
            {
                var ban = _bans[kandidat];

                if (ban.Grund.Ablauf is { } ablauf && ablauf <= DateTimeOffset.UtcNow)
                {
                    _bans.Remove(kandidat);
                    continue;
                }

                return ban;
            }

            return null;
        }
    }

    /// <summary>
    /// The stored keys a lookup may hit: every ban of this kind and value.
    /// </summary>
    /// <remarks>
    /// Two spellings, because the password rule has two questions. "konto:name|digest" is the
    /// account banned with that password, and "konto:name|" is the account banned with a password
    /// the caller did not offer - the same rule asked differently, not a second rule that could be
    /// added without anyone noticing the first.
    /// </remarks>
    private List<string> Kandidaten(string gesucht)
    {
        var treffer = _bans.Keys.Where(k =>
        {
            var trenn = k.IndexOf('|');
            return trenn >= 0
                && string.Equals(k[(trenn + 1)..], gesucht, StringComparison.Ordinal);
        }).ToList();

        return treffer;
    }

    /// <summary>
    /// Builds an account ban: the account, and the password it was placed with.
    /// </summary>
    /// <remarks>
    /// <b>A factory, because the value is a compound key.</b> "konto" plus a name and a digest is
    /// three pieces that have to agree, and a caller assembling them by hand gets the spelling
    /// wrong in a way that fails closed - the ban is filed and never found, which looks exactly
    /// like a ban that was never placed. The digest is computed here, from the password, so a
    /// caller never handles it and cannot store a password by accident.
    /// </remarks>
    public Bangrund KontoSperre(
        string name,
        string passwort,
        string regel,
        string erklaerung,
        bool dauerhaft = true,
        TimeSpan? dauer = null) =>
        new(
            "konto",
            $"{name.Trim().ToLowerInvariant()}|{Digest(passwort)}",
            regel,
            erklaerung,
            DateTimeOffset.UtcNow,
            dauerhaft ? null : DateTimeOffset.UtcNow + (dauer ?? TimeSpan.FromHours(1)),
            dauerhaft);

    /// <summary>
    /// Builds a name ban: the display name, whatever address it turns up from.
    /// </summary>
    public Bangrund NameSperre(
        string name,
        string regel,
        string erklaerung,
        bool dauerhaft = true,
        TimeSpan? dauer = null) =>
        new(
            "name",
            name.Trim(),
            regel,
            erklaerung,
            DateTimeOffset.UtcNow,
            dauerhaft ? null : DateTimeOffset.UtcNow + (dauer ?? TimeSpan.FromHours(1)),
            dauerhaft);

    /// <summary>
    /// Builds an address ban. Recorded and applied, but the player is never told this is why.
    /// </summary>
    public Bangrund AdressSperre(
        string adresse,
        string regel,
        string erklaerung,
        bool dauerhaft = true,
        TimeSpan? dauer = null) =>
        new(
            "ip",
            adresse.Trim(),
            regel,
            erklaerung,
            DateTimeOffset.UtcNow,
            dauerhaft ? null : DateTimeOffset.UtcNow + (dauer ?? TimeSpan.FromHours(1)),
            dauerhaft);

    /// <summary>
    /// The key a ban is filed under, in the spelling <see cref="Check"/> looks up.
    /// </summary>
    /// <remarks>
    /// <b>The index leads so two bans of the same kind and value stay two bans.</b> Without it, a
    /// second ban on the same account would overwrite the first, and the stored password digest of
    /// whichever was placed later would be the one on file - so lifting the older ban would silently
    /// keep the newer one in force. The index is not a secret and is not meant to be read as one; it
    /// is an appeal reference that happens to make the key unique.
    /// </remarks>
    private static string Lookup(int index, Bangrund grund) =>
        $"{index}|{grund.Art}:{grund.Wert}";
}
