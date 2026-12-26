// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>One creature taking damage, as the table should animate it.</summary>
/// <remarks>
/// <b>A class, not a struct.</b> The client filters the feed with <c>c is not null</c> before it
/// uses an entry, and a record struct cannot be null - the check does not compile against one,
/// and a filter that cannot be written is a filter nobody writes. A reference type here costs one
/// allocation per damage event, which is a handful per turn.
/// </remarks>
/// <param name="Sequence">Position in the feed, so two hits in the same view are distinguishable.</param>
/// <param name="Target">Which creature.</param>
/// <param name="Amount">How much landed, which is not the creature's total.</param>
public sealed record CardDamageCue(long Sequence, CardInstanceId Target, int Amount);

/// <summary>
/// A bounded legacy event history plus target-bound, viewer-authorized cumulative damage telemetry.
/// </summary>
/// <remarks>
/// <para>
/// <b>A feed and not a snapshot.</b> A view carries each creature's current damage, which is enough
/// to draw the truth and not enough to animate anything: two views in the same turn look identical
/// unless something changed, and a hit that resolved while the player was looking elsewhere would
/// be a hit that never happened on screen.
/// </para>
/// <para>
/// <b>The epoch is what makes it reconnect-safe.</b> A client that reconnects receives the whole
/// feed and can tell how much of it it has already shown by comparing sequences; a client that lost
/// its position cannot reconstruct the board from a feed that has no start. Sequence 0 with an empty
/// event list is the "nothing has happened yet" case, which is not the same as a feed that has not
/// arrived - one is a value, the other is a null.
/// </para>
/// </remarks>
/// <param name="Epoch">Identifies the match timeline; a restore starts a fresh epoch.</param>
/// <param name="Sequence">Per-viewer count of authorized occurrences, including expired or revoked cues.</param>
/// <param name="Events">The events, oldest first.</param>
public sealed record CardDamageFeedView(string Epoch, long Sequence, IReadOnlyList<CardDamageCue> Events)
{
    /// <summary>
    /// Authorized cumulative damage per target incarnation. Null means a legacy event-only feed;
    /// an empty list means totals are supported but no targets are currently disclosed.
    /// This is telemetry, not the card's rules damage counter.
    /// </summary>
    public IReadOnlyList<CardDamageTotal>? Totals { get; init; }
}

/// <summary>One target's authorized hits since its last disclosure revocation.</summary>
/// <param name="FirstSequence">Identifies the incarnation; a private-zone round trip starts another.</param>
/// <param name="Sequence">Last authorized occurrence affecting this target.</param>
/// <param name="Target">Disclosed instance, without source or private card metadata.</param>
/// <param name="Amount">Cumulative landed amount, independent of cleanup/healing of rule damage.</param>
public sealed record CardDamageTotal(long FirstSequence, long Sequence, CardInstanceId Target, long Amount);
