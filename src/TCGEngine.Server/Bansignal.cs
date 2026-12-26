// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Security.Cryptography;
using System.Text;

namespace TCGEngine.Server;

/// <summary>
/// One signal a ban decision is made from. Several are collected per session and weighed together.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why several and not one.</b> A ban on an address alone is undone by changing address, and
/// that is the first thing anybody does. A ban on an account alone is undone by making a new one,
/// and a free registration means that is free. Each signal on its own is a speed bump, and this
/// project already says so in the file where the rate limit lives. A decision needs a combination
/// that costs something to reproduce: the address is cheap to change, the account is cheap to
/// make, the password hash is not, and the account carries a second identity that a new
/// registration cannot pick.
/// </para>
/// <para>
/// <b>And the honest limit.</b> Nothing here identifies a person. A ban stops a set of accounts
/// from a set of addresses on a machine that has installed itself; it does not stop somebody who
/// reinstalls their operating system, and no amount of signal in this process changes that. A
/// caller who wants a claim stronger than this needs an external identity provider, and the
/// honest thing is to say that rather than to name a fingerprint something is not.
/// </para>
/// </remarks>
public sealed record Bansignal(
    string Art,
    string Wert,
    DateTimeOffset Erstellt,
    int Treffer);

/// <summary>
/// Why one address or one account is on the list, in words an operator can act on.
/// </summary>
/// <remarks>
/// The reason travels with the ban and is shown to the player, because a ban a person cannot
/// understand is a support ticket, and a support ticket about a ban is usually about the reason not
/// being visible. It is also what makes an operator able to tell a deliberate ban from a
/// misfired heuristic rule: the rule that fired is named.
/// </remarks>
public sealed record Bangrund(
    string Art,
    string Wert,
    string Regel,
    string Erklaerung,
    DateTimeOffset Abgelegt,
    DateTimeOffset? Ablauf,
    bool Dauerhaft);

/// <summary>
/// A ban as it is stored, and as it is answered.
/// </summary>
public sealed record Ban(int Index, Bangrund Grund, string Kodierung);

/// <summary>
/// The decision one login attempt produced.
/// </summary>
/// <param name="Gesperrt">Whether the attempt is refused.</param>
/// <param name="Grund">Why, or null when the attempt is allowed.</param>
/// <param name="Bestaetigt">
/// True when the refusal does not depend on a signal the client controls - an account the caller
/// proved by password, or a ban that was placed on the name rather than on the address. This is
/// what a client uses to decide whether to show the reason at all.
/// </param>
public sealed record BanDecision(bool Gesperrt, Bangrund? Grund, bool Bestaetigt)
{
    public static readonly BanDecision Erlaubt = new(false, null, true);
}
