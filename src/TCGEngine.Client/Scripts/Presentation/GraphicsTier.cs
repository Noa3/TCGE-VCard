// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>What a device's graphics can be asked for before its player has said anything; Godot-free so a test can state it.</summary>
public static class GraphicsTier
{
    /// <summary>The scripted switch that gives a run another graphics card's name, as <c>--graphics-adapter=Adreno (TM) 619</c>.</summary>
    public const string AdapterSwitch = "--graphics-adapter=";

    private const long GiB = 1L << 30;

    /// <summary>
    /// The first graphics level: 0 where the processor draws (<paramref name="software"/>) and on a phone of the middle class or
    /// older, 1 elsewhere. A phone is told by its graphics unit and its memory; one nobody has heard of counts as able.
    /// </summary>
    public static int FirstLevel(bool software, bool mobile, string adapter, long memory) =>
        software || mobile && (memory is > 0 and < 5 * GiB || IsModest(adapter)) ? 0 : 1;

    /// <summary>
    /// A phone's graphics unit that needs the lowest level to open the table in good time: Adreno before the 7 series except the
    /// fast 650, 660 and 690, the small and the old Mali, and PowerVR.
    /// </summary>
    public static bool IsModest(string adapter)
    {
        if (Number(adapter, "Adreno") is { } adreno) return adreno < 700 && adreno is not (650 or 660 or 680 or 690) || adreno is 702 or 710;
        if (Number(adapter, "Mali-G") is { } mali) return mali is < 77 or 310 or 510 or 610;
        return adapter.Contains("Mali-T", StringComparison.OrdinalIgnoreCase) || adapter.Contains("PowerVR", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Graphics units whose driver may build every pipeline while the picture waits for it: with the Adreno compiler EV031.32.02 the
    /// engine cannot prepare them in the background. That version is not to be read from here, so the whole 6 series counts.
    /// There a light that comes and goes costs seconds, because every surface it touches is built once more.
    /// </summary>
    public static bool BuildsWhileDrawing(string adapter) => Number(adapter, "Adreno") is >= 600 and < 700;

    /// <summary>A step of building a table in sight of nobody (<c>TableReveal</c>) that took less lets the next be larger, one that took more makes it smaller. Milliseconds.</summary>
    public const double QuickStep = 70, SlowStep = 260;

    /// <summary>However slow the device draws, the table is shown in at most this many steps.</summary>
    public const int MostSteps = 40;

    /// <summary>The fewest kinds a step shows, and what the first one shows: with it <see cref="MostSteps"/> holds.</summary>
    public static int LeastStep(int kinds) => Math.Max(1, (kinds + MostSteps - 1) / MostSteps);

    /// <summary>How many of <paramref name="kinds"/> kinds of surface the next step shows, after one that showed <paramref name="now"/>.</summary>
    public static int NextStep(int now, double tookMilliseconds, int kinds) =>
        Math.Max(LeastStep(kinds), tookMilliseconds < QuickStep ? now * 2 : tookMilliseconds > SlowStep ? now / 2 : now);

    private static int? Number(string adapter, string family)
    {
        var at = adapter.IndexOf(family, StringComparison.OrdinalIgnoreCase); if (at < 0) return null;
        var digits = new string(adapter[(at + family.Length)..].SkipWhile(letter => !char.IsAsciiDigit(letter)).TakeWhile(char.IsAsciiDigit).ToArray());
        return int.TryParse(digits, out var number) ? number : null;
    }
}
