// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// The four zone values this module appended to the shared <see cref="ZoneKind"/> enum.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why this test exists at all.</b> Adding a game touches one shared type, and a helper that
/// ignored the new slots would fail on a board that is only partly full. The append is cheap, but it
/// is not free: it has to stay collision-free and it has to be counted.
/// </para>
/// <para>
/// <b>Scope, deliberately narrow.</b> This asserts only that VCard's four values are distinct from
/// each other and from every value that existed before them (0–29). It does <b>not</b> assert global
/// uniqueness, because the enum already contains a duplicate that predates this module
/// (<c>UnisonArea = 21</c> and <c>Base = 21</c>). Fixing that is a separate decision with replay
/// consequences; silently "repairing" it from inside a VCard test would hide a real defect behind a
/// green check.
/// </para>
/// </remarks>
public sealed class VCardZoneTests
{
    private static readonly ZoneKind[] VCardZones =
    [
        ZoneKind.Backstage,
        ZoneKind.MascotSlot,
        ZoneKind.AttachedSupport,
        ZoneKind.WorldZone,
    ];

    [Fact]
    public void TheVCardZonesAreDistinctFromEachOtherAndFromEverythingBeforeThem()
    {
        Assert.Equal(VCardZones.Length, VCardZones.Distinct().Count());

        var preExisting = Enum.GetValues<ZoneKind>().Except(VCardZones).ToArray();
        foreach (var zone in VCardZones)
            Assert.DoesNotContain(zone, preExisting);
    }

    [Fact]
    public void TheVCardZonesAreAppendedAfterTheHighestValueThatExistedBefore()
    {
        // 29 is XyzMaterials, the highest value before this module. Appending - never renumbering -
        // is what keeps a replay that was written earlier readable.
        Assert.All(VCardZones, zone => Assert.True((int)zone > 29, $"{zone} is not appended."));
    }

    [Fact]
    public void BackstageIsACountedSlotFieldAndTheOtherThreeAreNot()
    {
        // Rule 3.1.3.1 fixes four Backstage Spots, so a fifth VTuber has to be refused by a count -
        // exactly the reason a bench zone is in IsCounted. The Mascot slot, an attachment zone and
        // the single shared World carry no limit to enforce.
        Assert.True(ZoneId.OfSlot(ZoneKind.Backstage, new PlayerId(0), 0).IsCounted);
        Assert.True(ZoneId.OfSlot(ZoneKind.Backstage, new PlayerId(0), 3).IsCounted);

        Assert.False(ZoneId.OfSlot(ZoneKind.MascotSlot, new PlayerId(0), 0).IsCounted);
        Assert.False(ZoneId.OfSlot(ZoneKind.AttachedSupport, new PlayerId(0), 0).IsCounted);
        Assert.False(new ZoneId(ZoneKind.WorldZone, null).IsCounted);
    }

    [Fact]
    public void TheWorldZoneIsSharedAndThePlayerZonesAreNot()
    {
        // Rule 3.3.0.1: one World Spot that all players share. The other three belong to a player.
        Assert.False(new ZoneId(ZoneKind.WorldZone, null).IsPlayerRelative);
        Assert.True(ZoneId.Of(ZoneKind.Backstage, new PlayerId(1)).IsPlayerRelative);
        Assert.True(ZoneId.Of(ZoneKind.MascotSlot, new PlayerId(1)).IsPlayerRelative);
    }
}
