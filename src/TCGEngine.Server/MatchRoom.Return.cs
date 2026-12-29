// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Server;

/// <summary>What a returning player's connection needs to know about the seat before it has a session.</summary>
public sealed partial class MatchRoom
{
    private sealed partial class Seat
    {
        /// <summary>The account that sat here when the connection was lost; the return gives it back.</summary>
        public string? HeldAccount { get; set; }

        /// <summary>The token of the last return, until the player has the next one.</summary>
        public string? SpentToken { get; set; }

        public bool IsProvenBy(string token) => SameToken(RejoinToken, token) || SameToken(SpentToken, token);
    }

    /// <summary>Remembers the account of a seat right before its session ends.</summary>
    internal void KeepAccount(string sessionId, string? account)
    {
        lock (_gate)
            if (Started && _seats.FirstOrDefault(s => s.SessionId == sessionId) is { } seat) seat.HeldAccount = account;
    }

    internal void ForgetSpentToken(string sessionId)
    {
        lock (_gate)
            if (_seats.FirstOrDefault(s => s.SessionId == sessionId) is { } seat) seat.SpentToken = null;
    }

    /// <summary>The session that sits on the seat of this token, or null when nobody does.</summary>
    internal string? SessionWithToken(string token)
    {
        if (string.IsNullOrEmpty(token)) return null;
        lock (_gate) return Started ? _seats.FirstOrDefault(s => s.SessionId is not null && s.IsProvenBy(token))?.SessionId : null;
    }

    /// <summary>The name and account of the held seat this token belongs to.</summary>
    internal bool TryReadHeldSeat(string token, out string name, out string? account)
    {
        name = string.Empty;
        account = null;
        if (string.IsNullOrEmpty(token)) return false;
        lock (_gate)
        {
            if (!Started || _seats.FirstOrDefault(s => s.HeldForDisconnect && s.IsProvenBy(token)) is not { } seat) return false;
            // The answer to the last return was lost with the line: the same proof opens the seat once more.
            if (!SameToken(seat.RejoinToken, token)) { seat.RejoinToken = token; seat.SpentToken = null; }
            name = seat.DisplayName;
            account = seat.HeldAccount;
            return name.Length > 0;
        }
    }

    private static bool SameToken(string? own, string given) => own is not null && System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
        System.Text.Encoding.UTF8.GetBytes(own), System.Text.Encoding.UTF8.GetBytes(given));
}
