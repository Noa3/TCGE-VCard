// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;


/// <summary>A rectangle in logical pixels, free of Godot so the layout can be tested without the engine.</summary>
public readonly record struct OutcomeRect(float X, float Y, float W, float H)
{
    public float Right => X + W;
    public float Bottom => Y + H;
    public bool Contains(OutcomeRect other) => other.X >= X - .01f && other.Y >= Y - .01f && other.Right <= Right + .01f && other.Bottom <= Bottom + .01f;
    public bool Intersects(OutcomeRect other) => X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;
}

/// <summary>
/// One coin or die of a throw: where it comes from, where it lands, how it spins and which faces it shows while it
/// tumbles. Positions are in units of the piece size relative to its landing slot, so the same throw looks the same
/// on every screen whatever the window size.
/// </summary>
public sealed record OutcomePiece(int Index, int Value, int Row, int Column, float JitterX, float JitterY,
    float FromX, float FromY, double Delay, double Flight, float StartAngle, float Spin, float LandAngle, int Flips,
    IReadOnlyList<int> TumbleFaces);

/// <summary>The look of one throw, derived from its sequence number and results only.</summary>
public sealed record OutcomeLayout(long Sequence, IReadOnlyList<OutcomePiece> Pieces, int Rows, int Columns)
{
    /// <summary>How long the result stays after the pieces rest, when it differs from the common hold (null: the common one).</summary>
    public double? Hold { get; init; }

    /// <summary>The same, while another throw waits.</summary>
    public double? QueuedHold { get; init; }

    /// <summary>Seconds from the start until the last piece rests.</summary>
    public double Landed => Pieces.Count == 0 ? 0 : Pieces.Max(piece => piece.Delay + piece.Flight);
}

/// <summary>
/// Coin flips and die rolls the rules made (<see cref="PlayerView.RandomOutcomes"/>), put on the table: the
/// deterministic look of each throw, its caption, and which outcomes of a view are new.
/// </summary>
/// <remarks>
/// <para>
/// <b>Read, never decided.</b> The results are the rules' own; the client only shows them. Every random-looking
/// detail of the animation (entry direction, spin, tumbling faces, landing jitter) comes from a hash of the
/// outcome's <see cref="RandomOutcomeView.Sequence"/>, so every player and spectator sees the same throw.
/// </para>
/// <para>
/// <b>A game's own die.</b> An outcome whose <c>Why</c> names a die a game module defines with faces of its own is
/// drawn with those faces (<see cref="IsPlanarDie"/>); every other die shows its numbers.
/// </para>
/// </remarks>
public static class RandomOutcomePresentation
{
    public const int PiecesPerRow = 5;
    public const double SettleSeconds = .3;
    public const double HoldSeconds = 3.2;
    public const double QueuedHoldSeconds = 1.2;
    public const double FadeSeconds = .6;
    public const double ReducedAppearSeconds = .2;
    public static bool IsPlanarDie(RandomOutcomeView outcome) => false;

    /// <summary>Whether an outcome carries a throw the client can draw (known kind, sane sides and results).</summary>
    public static bool IsDrawable(RandomOutcomeView outcome) => outcome.Results.Count is > 0 and <= 20 && outcome.Kind switch
    {
        RandomOutcomeKind.Coin => outcome.Results.All(result => result is 1 or 2),
        RandomOutcomeKind.Die => outcome.Sides is >= 2 and <= 1000 && outcome.Results.All(result => result >= 1 && result <= outcome.Sides),
        _ => false,
    };

    // ------------------------------------------------------------------ the caption

    /// <summary>
    /// The caption in no language ("Aster flipped 2 coins for a card: heads, tails"), worded when shown so a
    /// language switch rewords it. <paramref name="who"/> is the player's name (or a bounded text for it).
    /// </summary>
    public static MatchHistoryText Caption(RandomOutcomeView outcome, object who)
    {
        var why = outcome.Why?.Trim() ?? "";
        object reason = MatchHistoryText.ServerProse(why.Length <= 200 ? why : why[..200] + " …");
        var plain = why.Length == 0;
        if (outcome.Kind == RandomOutcomeKind.Coin)
        {
            var faces = List(outcome.Results.Select(result => (object)Of(outcome.Crit == true ? result == 1 ? "random.coin.crit" : "random.coin.miss"
                : result == 1 ? "random.coin.heads" : "random.coin.tails")));
            return outcome.Results.Count == 1
                ? plain ? Of("random.caption.coin_plain", who, faces) : Of("random.caption.coin", who, reason, faces)
                : plain ? Of("random.caption.coins_plain", who, outcome.Results.Count, faces) : Of("random.caption.coins", who, outcome.Results.Count, reason, faces);
        }
        if (outcome.Results.Count == 1)
        {
            var die = Of("random.notation.one", outcome.Sides);
            return plain ? Of("random.caption.die_plain", who, die, outcome.Results[0]) : Of("random.caption.die", who, die, reason, outcome.Results[0]);
        }
        var dice = Of("random.notation.many", outcome.Results.Count, outcome.Sides);
        var sum = Sum(outcome.Results);
        var total = outcome.Results.Sum();
        return plain ? Of("random.caption.dice_plain", who, dice, sum, total) : Of("random.caption.dice", who, dice, reason, sum, total);
    }

    /// <summary>"a, b, c" in the reader's language, nested so each separator is worded by the catalogue.</summary>
    private static object List(IEnumerable<object> items) => Fold(items, "random.list");

    private static object Sum(IEnumerable<int> values) => Fold(values.Select(value => (object)value), "random.sum");

    private static object Fold(IEnumerable<object> items, string key)
    {
        object? text = null;
        foreach (var item in items) text = text is null ? item : Of(key, text, item);
        return text ?? "";
    }

    private static MatchHistoryText Of(string key, params object[] arguments) => MatchHistoryText.Of(key, arguments);

    /// <summary>The short word a coin face shows ("random.coin.face_heads").</summary>
    public static string CoinFaceKey(int result) => result == 1 ? "random.coin.face_heads" : "random.coin.face_tails";

    // ------------------------------------------------------------------ the look

    /// <summary>The deterministic look of a throw: the same sequence and results give the same layout everywhere.</summary>
    public static OutcomeLayout Layout(RandomOutcomeView outcome)
    {
        var count = Math.Max(1, outcome.Results.Count);
        var columns = Math.Min(PiecesPerRow, count);
        var rows = (count + PiecesPerRow - 1) / PiecesPerRow;
        var throwHash = Mix((ulong)outcome.Sequence * 0x9E3779B97F4A7C15UL ^ 0xD1CEUL);
        // One direction for the whole throw: the hand that throws is on one side of the table.
        var direction = Unit(throwHash, 0) * MathF.Tau;
        var pieces = new List<OutcomePiece>(count);
        for (var i = 0; i < outcome.Results.Count; i++)
        {
            var h = Mix(throwHash ^ ((ulong)(i + 1) * 0xBF58476D1CE4E5B9UL));
            var row = i / PiecesPerRow;
            var inRow = Math.Min(PiecesPerRow, outcome.Results.Count - row * PiecesPerRow);
            var column = i % PiecesPerRow + (columns - inRow) / 2;
            var spread = direction + (Unit(h, 1) - .5f) * .7f;
            var distance = 5.5f + Unit(h, 2) * 2.5f;
            var coin = outcome.Kind == RandomOutcomeKind.Coin;
            var landAngle = coin ? 0f : (Unit(h, 3) - .5f) * .5f;
            var turns = 2 + (int)(Unit(h, 4) * 2.99f);
            var spin = (Unit(h, 5) < .5f ? -1 : 1) * turns * MathF.Tau;
            var flight = 1.15 + Unit(h, 6) * .35;
            var delay = i * .06 + Unit(h, 7) * .08;
            // A coin turns over an even number of half turns more than its final face needs.
            var flips = 6 + 2 * (int)(Unit(h, 8) * 3.99f);
            var sides = coin ? 2 : Math.Max(2, outcome.Sides);
            var tumble = new int[9];
            var last = outcome.Results[i];
            for (var k = 0; k < tumble.Length; k++)
            {
                var face = 1 + (int)(Mix(h ^ (ulong)(k + 17) * 0x94D049BB133111EBUL) % (ulong)sides);
                // Never show the final face just before it lands, so the landing reads as a change.
                if (k == tumble.Length - 1 && face == outcome.Results[i]) face = face % sides + 1;
                if (face == last && sides > 2) face = face % sides + 1;
                tumble[k] = last = face;
            }
            pieces.Add(new OutcomePiece(i, outcome.Results[i], row, column,
                (Unit(h, 9) - .5f) * .3f, (Unit(h, 10) - .5f) * .3f,
                MathF.Cos(spread) * distance, MathF.Sin(spread) * distance * .6f - 1.5f,
                delay, flight, (Unit(h, 11) - .5f) * MathF.PI, spin, landAngle, flips, tumble));
        }
        return new OutcomeLayout(outcome.Sequence, pieces, rows, columns);
    }

    /// <summary>The size of one piece in logical pixels for a throw area.</summary>
    public static float PieceSize(OutcomeRect area) => Math.Clamp(MathF.Min(area.W / 8.5f, area.H / 4.6f), 44f, 84f);

    /// <summary>
    /// The landing rectangle of each piece inside <paramref name="area"/>: rows centred around the middle of the
    /// area, one and a half sizes apart, so faces never overlap and none leaves the area.
    /// </summary>
    public static IReadOnlyList<OutcomeRect> Landing(OutcomeLayout layout, OutcomeRect area)
    {
        var size = PieceSize(area);
        var pitch = size * 1.45f;
        var centreX = area.X + area.W / 2;
        var centreY = area.Y + area.H * .5f;
        var result = new OutcomeRect[layout.Pieces.Count];
        foreach (var piece in layout.Pieces)
        {
            var x = centreX + (piece.Column - (layout.Columns - 1) / 2f + piece.JitterX * .5f) * pitch - size / 2;
            var y = centreY + (piece.Row - (layout.Rows - 1) / 2f + piece.JitterY * .5f) * pitch - size / 2;
            x = Math.Clamp(x, area.X, Math.Max(area.X, area.Right - size));
            y = Math.Clamp(y, area.Y, Math.Max(area.Y, area.Bottom - size));
            result[piece.Index] = new OutcomeRect(x, y, size, size);
        }
        return result;
    }

    /// <summary>The caption's rectangle: centred above the landed pieces, inside the area.</summary>
    public static OutcomeRect CaptionRect(OutcomeLayout layout, OutcomeRect area, float width, float height) =>
        CaptionAbove(layout, area, width, height, null);

    private static OutcomeRect CaptionAbove(OutcomeLayout layout, OutcomeRect area, float width, float height, IReadOnlyList<OutcomeRect>? resting)
    {
        var landing = resting ?? Landing(layout, area);
        var top = landing.Count == 0 ? area.Y + area.H / 2 : landing.Min(rect => rect.Y);
        width = Math.Min(width, area.W);
        var y = Math.Clamp(top - height - PieceSize(area) * .35f, area.Y, Math.Max(area.Y, area.Bottom - height));
        return new OutcomeRect(area.X + (area.W - width) / 2, y, width, height);
    }

    /// <summary>
    /// The caption's rectangle with what the table draws above the stage kept free (pile captions such as "GY 3", seat
    /// panels): the usual place above the pieces when nothing there is touched - exactly
    /// <see cref="CaptionRect(OutcomeLayout, OutcomeRect, float, float)"/> - otherwise the nearest height in the area,
    /// still centred, that touches neither an obstacle nor a piece (upwards first at an equal distance). Where no height
    /// is free the usual place stays.
    /// </summary>
    public static OutcomeRect CaptionRect(OutcomeLayout layout, OutcomeRect area, float width, float height, IReadOnlyList<OutcomeRect> obstacles) =>
        CaptionRect(layout, area, width, height, obstacles, null);

    /// <summary>The same with the pieces' resting places given (a table that shows them in its own space) instead of the flat layout's.</summary>
    public static OutcomeRect CaptionRect(OutcomeLayout layout, OutcomeRect area, float width, float height, IReadOnlyList<OutcomeRect> obstacles,
        IReadOnlyList<OutcomeRect>? resting)
    {
        var usual = CaptionAbove(layout, area, width, height, resting);
        if (obstacles.Count == 0 || !obstacles.Any(usual.Intersects)) return usual;
        var landing = resting ?? Landing(layout, area);
        bool Free(OutcomeRect rect) => !obstacles.Any(rect.Intersects) && !landing.Any(rect.Intersects);
        var lowest = area.Y; var highest = Math.Max(area.Y, area.Bottom - usual.H);
        for (var step = 1f; step <= area.H; step += 1f)
            foreach (var y in new[] { usual.Y - step, usual.Y + step })
                if (y >= lowest && y <= highest && Free(usual with { Y = y })) return usual with { Y = y };
        return usual;
    }

    /// <summary>Where a piece is and how it is turned at <paramref name="time"/> seconds after the throw began.</summary>
    /// <returns>Centre, rotation, the face shown, how far the coin is turned towards the viewer (1 = flat), the hop
    /// height in piece sizes (for the shadow) and whether the piece rests.</returns>
    public static (float X, float Y, float Angle, int Face, float CoinWidth, float Height, bool Resting) Pose(
        OutcomePiece piece, OutcomeRect landing, double time, bool coin)
    {
        var size = landing.W;
        var restX = landing.X + size / 2; var restY = landing.Y + size / 2;
        // Compared as a sum, the way Landed adds them, so "landed" means the same instant everywhere.
        if (time >= piece.Delay + piece.Flight) return (restX, restY, piece.LandAngle, piece.Value, 1, 0, true);
        var t = (time - piece.Delay) / piece.Flight;
        var p = (float)Math.Clamp(t, 0, 1);
        var ease = 1 - MathF.Pow(1 - p, 3);
        var x = restX + piece.FromX * size * (1 - ease);
        var y = restY + piece.FromY * size * (1 - ease);
        // Two hops, the second smaller: a throw that lands, bounces once and settles.
        var height = p < .62f ? MathF.Sin(p / .62f * MathF.PI) * 1.1f : MathF.Sin((p - .62f) / .38f * MathF.PI) * .3f;
        var angle = piece.StartAngle + (piece.LandAngle - piece.StartAngle) * ease + piece.Spin * (1 - ease);
        if (coin)
        {
            var phase = ease * piece.Flips * MathF.PI;
            // The face towards the viewer changes when the coin stands on its edge (half a turn between two faces),
            // so the half turn it is nearest decides; after an even number of them it shows the face it lands on.
            var half = Math.Min(piece.Flips, (int)MathF.Round(phase / MathF.PI));
            var face = (piece.Flips - half) % 2 == 0 ? piece.Value : 3 - piece.Value;
            return (x, y, angle, face, MathF.Abs(MathF.Cos(phase)), height, false);
        }
        var index = Math.Min(piece.TumbleFaces.Count - 1, (int)(p * piece.TumbleFaces.Count));
        return (x, y, angle, p > .86f ? piece.Value : piece.TumbleFaces[index], 1, height, false);
    }

    /// <summary>How long a throw stays on the table in total, and its opacity at a time.</summary>
    public static double Duration(OutcomeLayout layout, bool reducedMotion, bool queued) =>
        (reducedMotion ? ReducedAppearSeconds : layout.Landed + SettleSeconds)
        + (queued ? layout.QueuedHold ?? QueuedHoldSeconds : layout.Hold ?? HoldSeconds) + FadeSeconds;

    public static float Opacity(OutcomeLayout layout, double time, bool reducedMotion, bool queued)
    {
        var duration = Duration(layout, reducedMotion, queued);
        if (time >= duration) return 0;
        if (reducedMotion && time < ReducedAppearSeconds) return (float)(time / ReducedAppearSeconds);
        var fadeStart = duration - FadeSeconds;
        return time <= fadeStart ? 1 : (float)(1 - (time - fadeStart) / FadeSeconds);
    }

    // ------------------------------------------------------------------ hashing

    internal static ulong Mix(ulong value)
    {
        value += 0x9E3779B97F4A7C15UL;
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }

    /// <summary>A number in [0, 1) from lane <paramref name="lane"/> of a hash.</summary>
    internal static float Unit(ulong hash, int lane) => (Mix(hash + (ulong)lane * 0x632BE59BD9B4E019UL) >> 40) / (float)(1UL << 24);
}

/// <summary>The outcomes of one view that are new to a screen, and whether this view only set the baseline.</summary>
public sealed record RandomOutcomeBatch(bool Baseline, IReadOnlyList<RandomOutcomeView> Fresh);

/// <summary>
/// Decides which outcomes of a view are new. The first view a screen gets (after joining or rejoining) marks
/// everything it already holds as seen; later views report what has a higher sequence than any seen before. A
/// feed that went back (a rollback, a new game in the same room) re-bases on what it now holds, so a throw made
/// after it is new again.
/// </summary>
public sealed class RandomOutcomeTracker
{
    private long? _highest;

    public void Reset() => _highest = null;

    public RandomOutcomeBatch Observe(PlayerView view)
    {
        var recent = view.RandomOutcomes?.Recent ?? Array.Empty<RandomOutcomeView>();
        var top = recent.Count == 0 ? 0 : recent.Max(outcome => outcome.Sequence);
        if (_highest is not { } highest)
        {
            _highest = top;
            return new RandomOutcomeBatch(true, recent.OrderBy(outcome => outcome.Sequence).ToArray());
        }
        if (top < highest)
        {
            _highest = top;
            return new RandomOutcomeBatch(true, Array.Empty<RandomOutcomeView>());
        }
        var fresh = recent.Where(outcome => outcome.Sequence > highest).OrderBy(outcome => outcome.Sequence).ToArray();
        _highest = top;
        return new RandomOutcomeBatch(false, fresh);
    }
}
