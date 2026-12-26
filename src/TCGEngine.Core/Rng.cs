// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Numerics;

namespace TCGEngine.Core;

/// <summary>
/// Deterministic random source. Every random event in a match must come from this interface
/// and be driven by a server-chosen seed, so that replays and server validation can reproduce
/// the exact same match.
/// </summary>
public interface IRandomSource
{
    /// <summary>Uniform integer in [0, exclusiveMax).</summary>
    int NextInt(int exclusiveMax);

    /// <summary>Uniform integer in [inclusiveMin, exclusiveMax).</summary>
    int NextInt(int inclusiveMin, int exclusiveMax);

    /// <summary>Uniform double in [0, 1).</summary>
    double NextDouble();

    /// <summary>
    /// A derived, independent stream. Games that need a separate dice stream (for example coin flips)
    /// take it from here instead of a second global RNG, so replay determinism stays intact.
    /// </summary>
    IRandomSource Fork(string label);
}

public static class RandomSourceExtensions
{
    /// <summary>Samples a uniform integer in [0, exclusiveMax) without modulo bias.</summary>
    public static int NextUnbiasedInt(this IRandomSource source, int exclusiveMax)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(exclusiveMax);
        var sampleSpace = BitOperations.RoundUpToPowerOf2((uint)exclusiveMax);
        int sample;
        do
        {
            // Power-of-two bounds are unbiased on the existing modulo-based stream.
            // The 31-bit range needs two calls because 2^31 is not a positive int.
            sample = sampleSpace <= int.MaxValue
                ? source.NextInt((int)sampleSpace)
                : (source.NextInt(1 << 30) << 1) | source.NextInt(2);
        } while (sample >= exclusiveMax);
        return sample;
    }
}

/// <summary>
/// A named, seekable stream. The current state is the value a replay stores; the same seed plus
/// the same sequence of draws always yields the same numbers.
/// </summary>
public sealed class DeterministicRandom : IRandomSource
{
    // 128-bit state (xoshiro256**) — well above the 32-bit state of System.Random, so that
    // long matches cannot correlate draws and remain reproducible on any platform.
    private ulong _s0, _s1, _s2, _s3;

    private readonly string _label;
    internal string Label => _label;

    public DeterministicRandom(ulong seed, string label = "root")
    {
        _label = label;
        // SplitMix64 expansion: a single 64-bit seed fills the 256-bit state without correlation.
        var x = seed == 0 ? 0x9E3779B97F4A7C15UL : seed;
        _s0 = SplitMix64(ref x);
        _s1 = SplitMix64(ref x);
        _s2 = SplitMix64(ref x);
        _s3 = SplitMix64(ref x);
        if ((_s0 | _s1 | _s2 | _s3) == 0)
            _s0 = 0x9E3779B97F4A7C15UL;
    }

    private static ulong SplitMix64(ref ulong x)
    {
        x += 0x9E3779B97F4A7C15UL;
        var z = x;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    private static ulong Rotl(ulong x, int k) => (x << k) | (x >> (64 - k));

    private ulong NextUInt64()
    {
        var result = Rotl(_s1 * 5, 7) * 9;
        var t = _s1 << 17;

        _s2 ^= _s0;
        _s3 ^= _s1;
        _s1 ^= _s2;
        _s0 ^= _s3;
        _s2 ^= t;
        _s3 = Rotl(_s3, 45);

        return result;
    }

    public int NextInt(int exclusiveMax)
    {
        if (exclusiveMax <= 0)
            throw new ArgumentOutOfRangeException(nameof(exclusiveMax), "exclusiveMax must be > 0.");
        return (int)(NextUInt64() % (ulong)exclusiveMax);
    }

    public int NextInt(int inclusiveMin, int exclusiveMax)
    {
        if (inclusiveMin >= exclusiveMax)
            throw new ArgumentOutOfRangeException(nameof(exclusiveMax), "exclusiveMax must be > inclusiveMin.");
        return inclusiveMin + NextInt(exclusiveMax - inclusiveMin);
    }

    public double NextDouble() => (NextUInt64() >> 11) * (1.0 / 9007199254740992.0);

    public IRandomSource Fork(string label) =>
        new DeterministicRandom(NextUInt64() ^ HashSeed(_label, label), $"{_label}/{label}");

    private static ulong HashSeed(string a, string b)
    {
        var h = 1469598103934665603UL;
        foreach (var ch in a)
        {
            h ^= ch;
            h *= 1099511628211UL;
        }

        foreach (var ch in b)
        {
            h ^= ch;
            h *= 1099511628211UL;
        }

        return h;
    }

    /// <summary>Current internal state, for replay snapshots.</summary>
    public (ulong S0, ulong S1, ulong S2, ulong S3) State => (_s0, _s1, _s2, _s3);

    /// <summary>Restores a state captured earlier, so a replay can resume mid-match.</summary>
    public void RestoreState(ulong s0, ulong s1, ulong s2, ulong s3)
    {
        _s0 = s0;
        _s1 = s1;
        _s2 = s2;
        _s3 = s3;
    }

    public override string ToString() => $"DeterministicRandom({_label})";
}

/// <summary>
/// Cryptographically strong seeding source for the server. Used ONCE per match to pick the
/// match seed; the match itself then runs on <see cref="DeterministicRandom"/>.
/// </summary>
public static class SeedGenerator
{
    public static ulong CreateSeed()
    {
        Span<byte> bytes = stackalloc byte[8];
        System.Security.Cryptography.RandomNumberGenerator.Fill(bytes);
        return BitConverter.ToUInt64(bytes);
    }
}
