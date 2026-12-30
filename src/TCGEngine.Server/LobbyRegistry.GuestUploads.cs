// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Collections.Concurrent;

namespace TCGEngine.Server;

/// <summary>
/// What a guest uploads lives only as long as the guest can use it. A guest is a new person with every
/// connection, so the decks of a connection that is gone for good can never be asked for again.
/// </summary>
public sealed partial class LobbyRegistry
{
    /// <summary>Decks all guests together may hold on this server (memory and disk).</summary>
    public const int MaxGuestUploads = 512;

    /// <summary>Characters of one guest deck text. A list with a hundred lines and comments is far below this.</summary>
    public const int MaxGuestDeckChars = 24_000;

    /// <summary>How long after the connection ended a guest's decks stay, for a player who comes back to a running match.</summary>
    internal static readonly TimeSpan GuestUploadGrace = TimeSpan.FromMinutes(10);

    private static readonly TimeSpan GuestSweepEvery = TimeSpan.FromSeconds(30);

    private readonly ConcurrentDictionary<string, DateTimeOffset> _guestsGone = new(StringComparer.Ordinal);
    private long _nextGuestSweep;

    /// <summary>The clock of the grace time; a test replaces it.</summary>
    internal TimeProvider GuestClock { get; set; } = TimeProvider.System;

    private static bool IsGuest(Session session) => string.IsNullOrWhiteSpace(session.AccountName);

    private int GuestUploadCount => _ownedUploads.Values.Count(upload => upload.Guest);

    /// <summary>Why a guest may not store this deck now, or null.</summary>
    private string? GuestUploadRefusal(string text)
    {
        if (text.Length > MaxGuestDeckChars)
            return "A deck list of a guest may have at most " + MaxGuestDeckChars + " characters. Sign in to keep larger lists.";
        if (GuestUploadCount >= MaxGuestUploads)
            return "The server keeps no more decks of guests right now. Sign in to keep your decks, or try again later.";
        return null;
    }

    private void NoteGuestGone(Session session)
    {
        if (!IsGuest(session)) return;
        var owner = UserDeckStore.OwnerHash(UserDeckStore.PrincipalOf(session));
        if (_ownedUploads.Values.Any(upload => upload.Owner == owner)) _guestsGone[owner] = GuestClock.GetUtcNow();
    }

    /// <summary>Whether a seat of any room still names a deck of this owner.</summary>
    private bool OwnerStillSeated(string owner) =>
        _rooms.Values.Any(room => room.Snapshot().Seats.Any(seat => !string.IsNullOrEmpty(seat.DeckId)
            && _deckOwners.TryGetValue(seat.DeckId, out var deckOwner) && deckOwner == owner));

    /// <summary>Forgets the decks of guests who are gone for good. Cheap to call often: it runs at most every few seconds.</summary>
    private void SweepGuestUploads()
    {
        if (_guestsGone.IsEmpty || Environment.TickCount64 < Interlocked.Read(ref _nextGuestSweep)) return;
        Interlocked.Exchange(ref _nextGuestSweep, Environment.TickCount64 + (long)GuestSweepEvery.TotalMilliseconds);
        ForgetGuestUploads();
    }

    /// <summary>One sweep without the pause. Returns how many guests' decks were dropped.</summary>
    internal int ForgetGuestUploads()
    {
        var now = GuestClock.GetUtcNow();
        var dropped = 0;
        foreach (var (owner, since) in _guestsGone.ToArray())
        {
            if (now - since < GuestUploadGrace || OwnerStillSeated(owner)) continue;
            lock (_ownedUploadGate)
            {
                foreach (var id in _ownedUploads.Where(pair => pair.Value.Owner == owner).Select(pair => pair.Key).ToArray())
                {
                    _ownedUploads.TryRemove(id, out _);
                    _deckOwners.TryRemove(id, out _);
                }
            }

            try { DeckStore?.RemoveOwner(owner); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Left for the next sweep rather than forgotten: the folder is still on disk.
                continue;
            }

            _guestsGone.TryRemove(owner, out _);
            dropped++;
        }

        return dropped;
    }
}
