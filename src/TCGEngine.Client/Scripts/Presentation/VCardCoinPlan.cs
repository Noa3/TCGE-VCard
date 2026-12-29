// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>Where in its throw a coin is.</summary>
public enum CoinPhase { Waiting, WindUp, Flight, Bounce, Rattle, Rest }

/// <summary>
/// One coin's pose at a time: where it is, how it is turned and how much light the ring under it carries. Orientation is
/// <c>Yaw * Tilt * Flip</c>: the flip about the horizontal axis at <see cref="Phi"/>, the tilt about the one across it.
/// At <c>Flip = 0</c> the coin lies with its Crit face up; at <c>Flip = Pi</c> the quiet face is up.
/// </summary>
public readonly record struct CoinPose(float X, float Y, float Z, float Yaw, float Phi, float Flip, float Tilt, float Glow, float Tension,
    bool Visible, CoinPhase Phase);

/// <summary>
/// The throw of one VCard coin as a function of time: a short wind-up, a parabola over the table with the coin spinning, a
/// slower last stretch before it lands, a first contact at a slant, two small bounces and a rattle that dies away. Pure
/// arithmetic, so the same throw looks the same on every screen and a check can read any instant of it.
/// </summary>
/// <remarks>
/// <para>
/// <b>The result never shows early.</b> Arc, spin speed, axis, drift and landing slant come from the outcome's sequence and the
/// coin's index only. The number of half turns is the one the sequence's own spin speed gives, moved by at most one to
/// the nearest count whose parity matches the result: for a given sequence both results spin alike to within a half turn
/// of ten, and no instant before the landing says which side is coming.
/// </para>
/// <para>
/// <b>Times</b> (single coin): wind-up .22 s, flight .8 to .92 s (a beat may add up to .3 s), first bounce .24 s, second .16 s - at rest after about
/// 1.5 s - and a rattle of .30 s that the stage counts as settling, together under the 2.2 s the throw may take.
/// </para>
/// </remarks>
public sealed class VCardCoinPlan
{
    public const double WindUp = .22, FirstBounce = .24, SecondBounce = .16, Rattle = .30;
    public const float CoinRadius = .75f;

    public int Index { get; }
    public int Result { get; }
    public double Delay { get; }
    public double Flight { get; }
    public float StartX { get; }
    public float StartY { get; }
    public float StartZ { get; }
    public float RestX { get; }
    public float RestY { get; }
    public float RestZ { get; }
    public float Apex { get; }
    public float Phi { get; }
    public float HalfTurns { get; }
    public float Slant { get; }
    private float After => .12f * MathF.Sign(Slant);
    public float DriftX { get; }
    public float DriftZ { get; }
    public float Hop { get; }
    public float Yaw { get; }
    public float YawTurn { get; }

    private readonly float _contactX, _contactZ;

    /// <summary>Seconds from the throw's start to the first touch of the table.</summary>
    public double Contact => Delay + WindUp + Flight;

    /// <summary>Seconds at which the coin lies flat for good (the rattle is still to come).</summary>
    public double Landed => Contact + FirstBounce + SecondBounce;

    /// <summary>Seconds at which the coin is quite still.</summary>
    public double End => Landed + Rattle;

    private VCardCoinPlan(int index, int result, double delay, double flight, float startX, float startY, float startZ,
        float restX, float restY, float restZ, ulong hash, double stretch)
    {
        Index = index; Result = result; Delay = delay; Flight = flight * stretch;
        StartX = startX; StartY = startY; StartZ = startZ; RestX = restX; RestY = restY; RestZ = restZ;
        Apex = 3.3f + RandomOutcomePresentation.Unit(hash, 20) * 1.3f;
        Phi = RandomOutcomePresentation.Unit(hash, 21) * MathF.PI * 2;
        // The spin speed of the sequence, then the nearest count of half turns of the right parity.
        var wanted = 9f + RandomOutcomePresentation.Unit(hash, 22) * 5f;
        var parity = result == 1 ? 0 : 1;
        var n = (int)MathF.Round((wanted - parity) / 2) * 2 + parity;
        HalfTurns = Math.Max(parity == 0 ? 8 : 7, n);
        Slant = (RandomOutcomePresentation.Unit(hash, 23) < .5f ? -1 : 1) * (.34f + RandomOutcomePresentation.Unit(hash, 24) * .16f);
        var drift = .26f + RandomOutcomePresentation.Unit(hash, 25) * .2f;
        var toward = MathF.Atan2(restZ - startZ, restX - startX) + (RandomOutcomePresentation.Unit(hash, 26) - .5f) * 1.2f;
        DriftX = MathF.Cos(toward) * drift; DriftZ = MathF.Sin(toward) * drift;
        _contactX = restX - DriftX; _contactZ = restZ - DriftZ;
        Hop = .38f + RandomOutcomePresentation.Unit(hash, 27) * .2f;
        Yaw = (RandomOutcomePresentation.Unit(hash, 28) - .5f) * MathF.PI;
        YawTurn = (RandomOutcomePresentation.Unit(hash, 29) - .5f) * 2.4f;
    }

    /// <summary>
    /// The plan of piece <paramref name="index"/> of <paramref name="count"/>. <paramref name="stagger"/> is the gap between
    /// two coins' throws; <paramref name="stretch"/> lengthens or shortens the flight to meet a beat.
    /// </summary>
    public static VCardCoinPlan For(long sequence, int index, int count, int result, double stagger, double stretch,
        (float X, float Y, float Z) start, (float X, float Y, float Z) rest)
    {
        var throwHash = RandomOutcomePresentation.Mix((ulong)sequence * 0x9E3779B97F4A7C15UL ^ 0xC01DUL);
        var h = RandomOutcomePresentation.Mix(throwHash ^ ((ulong)(index + 1) * 0xBF58476D1CE4E5B9UL));
        // One hand throws all of a throw's coins, a little different each time.
        var flight = .80 + RandomOutcomePresentation.Unit(throwHash, 30) * .12;
        var from = (start.X + (RandomOutcomePresentation.Unit(h, 31) - .5f) * .8f, start.Y, start.Z);
        return new VCardCoinPlan(index, result, index * stagger, flight, from.Item1, from.Item2, from.Item3, rest.X, rest.Y, rest.Z, h, stretch);
    }

    /// <summary>How long a throw of <paramref name="count"/> coins staggers its coins, in seconds: .3 s apart, at most 1.2 s in all.</summary>
    public static double Stagger(int count, double beatStep = 0) =>
        count <= 1 ? 0 : Math.Min(beatStep > 0 ? beatStep : .30, 1.2 / (count - 1));

    private static float Ease(float t) => 1 - (1 - t) * (1 - t);
    private static float Smooth(float t) => t * t * (3 - 2 * t);

    /// <summary>The pose <paramref name="time"/> seconds after the throw began.</summary>
    public CoinPose At(double time)
    {
        var t = time - Delay;
        var restFlip = HalfTurns * MathF.PI;                      // the angle at which the coin lies flat on its final side
        if (t < 0) return new CoinPose(StartX, StartY, StartZ, Yaw, Phi, 0, 0, 0, 0, false, CoinPhase.Waiting);
        if (t < WindUp)
        {
            // The hand dips and draws back, then springs.
            var s = (float)(t / WindUp);
            var back = s < .7f ? Ease(s / .7f) : 1 - Smooth((s - .7f) / .3f);
            var away = MathF.Atan2(RestZ - StartZ, RestX - StartX);
            var x = StartX - MathF.Cos(away) * .35f * back; var z = StartZ - MathF.Sin(away) * .35f * back;
            return new CoinPose(x, StartY - .22f * back, z, Yaw, Phi, 0, -.45f * back, .1f, 0, true, CoinPhase.WindUp);
        }
        t -= WindUp;
        var contactFlip = restFlip - Slant;
        if (t < Flight)
        {
            var s = (float)(t / Flight);
            var x = StartX + (_contactX - StartX) * s; var z = StartZ + (_contactZ - StartZ) * s;
            // Tilted at the contact, the coin's edge is the first to touch: its middle is that much higher.
            var y = StartY + (RestY - StartY) * s + 4 * Apex * s * (1 - s) + CoinRadius * MathF.Abs(MathF.Sin(Slant)) * MathF.Pow(s, 6);
            // The spin slows towards the end: the last stretch is the moment of tension.
            var flip = contactFlip * (1 - MathF.Pow(1 - s, 1.25f));
            var tilt = .24f * (1 - s) * MathF.Sin(MathF.Tau * (1.4f * s + Phi));
            var tension = Smooth(Math.Clamp((s - .55f) / .45f, 0, 1));
            return new CoinPose(x, y, z, Yaw + YawTurn * s, Phi, flip, tilt, .12f + .6f * tension, tension, true, CoinPhase.Flight);
        }
        t -= Flight;
        if (t < FirstBounce)
        {
            var s = (float)(t / FirstBounce);
            var offset = Slant + (After - Slant) * Smooth(s);
            var lift = RestY + 4 * Hop * s * (1 - s) + CoinRadius * MathF.Abs(MathF.Sin(offset));
            return new CoinPose(_contactX + DriftX * Ease(s) * .8f, lift, _contactZ + DriftZ * Ease(s) * .8f, Yaw + YawTurn, Phi, restFlip - offset, 0,
                1, 0, true, CoinPhase.Bounce);
        }
        t -= FirstBounce;
        if (t < SecondBounce)
        {
            var s = (float)(t / SecondBounce);
            var offset = After + (.04f * MathF.Sign(Slant) - After) * Smooth(s);
            var lift = RestY + 4 * Hop * .22f * s * (1 - s) + CoinRadius * MathF.Abs(MathF.Sin(offset));
            return new CoinPose(_contactX + DriftX * (.8f + .15f * Ease(s)), lift, _contactZ + DriftZ * (.8f + .15f * Ease(s)), Yaw + YawTurn, Phi,
                restFlip - offset, 0, .8f, 0, true, CoinPhase.Bounce);
        }
        t -= SecondBounce;
        if (t < Rattle)
        {
            // The coin rocks on its edge and the rocking gets quicker and smaller as it falls flat.
            var v = (float)(t / Rattle);
            var swing = .04f * MathF.Exp(-4.5f * v) * MathF.Cos(MathF.Tau * (2f + 6f * v) * v) * MathF.Sign(Slant);
            var lift = RestY + CoinRadius * MathF.Abs(MathF.Sin(swing));
            return new CoinPose(RestX - DriftX * .05f * (1 - v), lift, RestZ - DriftZ * .05f * (1 - v), Yaw + YawTurn, Phi, restFlip - swing, 0, .7f, 0, true, CoinPhase.Rattle);
        }
        return new CoinPose(RestX, RestY, RestZ, Yaw + YawTurn, Phi, restFlip, 0, .7f, 0, true, CoinPhase.Rest);
    }

    /// <summary>The pose of a coin that lies still (reduced motion, a skipped throw).</summary>
    public CoinPose Still() => new(RestX, RestY, RestZ, Yaw + YawTurn, Phi, HalfTurns * MathF.PI, 0, .7f, 0, true, CoinPhase.Rest);
}
