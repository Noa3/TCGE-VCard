// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>How much of the show plays at a level. All values are factors the stage's shaders read; 1 is the full show.</summary>
/// <param name="Sticks">Share of the audience whose light stick is on.</param>
/// <param name="Hop">How high the audience bounces on the beat.</param>
/// <param name="Swing">How wide the light sticks swing.</param>
/// <param name="Colour">How many lamps and sticks leave their seat's colour for the show's other colours.</param>
/// <param name="Beams">Strength of the moving heads' beams.</param>
/// <param name="House">Light on the audience and in the floor's pixels.</param>
/// <param name="Focus">1 while the lights are drawn to the two live stages.</param>
/// <param name="Whole">1 while both halves of the house celebrate, not only the seat whose turn it is.</param>
/// <param name="Finale">1 while everything wears the winner's colour.</param>
public readonly record struct StageMood(float Sticks, float Hop, float Swing, float Colour, float Beams, float House, float Focus, float Whole, float Finale)
{
    /// <summary>The stage without music: every light on, in its seat's colour, moving at its own calm pace.</summary>
    public static readonly StageMood Calm = new(1, 0, 0, 0, 1, 1, 0, 0, 0);

    public static StageMood Of(PartyLevel level) => level switch
    {
        PartyLevel.Warmup => new(.32f, .30f, .60f, 0, .45f, .62f, 0, 0, 0),
        PartyLevel.Groove => new(.72f, .65f, .85f, .15f, .80f, .85f, 0, 0, 0),
        PartyLevel.Show => new(1, .95f, 1, .85f, 1, 1, 0, .25f, 0),
        PartyLevel.Combat => new(.80f, .70f, .70f, 0, .75f, .50f, 1, .5f, 0),
        PartyLevel.MatchPoint => new(1, 1.25f, 1.10f, .45f, 1.15f, 1.12f, 0, 1, 0),
        PartyLevel.Finale => new(1, 1.40f, 1.20f, 0, 1.20f, 1.12f, 0, 1, 1),
        _ => Calm,
    };

    public StageMood Towards(StageMood goal, float share)
    {
        float Mix(float from, float to) => MathF.Abs(to - from) < .002f ? to : from + (to - from) * share;
        return new(Mix(Sticks, goal.Sticks), Mix(Hop, goal.Hop), Mix(Swing, goal.Swing), Mix(Colour, goal.Colour), Mix(Beams, goal.Beams),
            Mix(House, goal.House), Mix(Focus, goal.Focus), Mix(Whole, goal.Whole), Mix(Finale, goal.Finale));
    }
}

/// <summary>
/// Turns the beat the music reports (<see cref="StageBeat"/>) into what the VCard stage's lights and fans can follow.
/// </summary>
/// <remarks>
/// <para>
/// <b>A steady hand on a jumpy clock.</b> An audio clock moves in the steps of its buffers and jumps when a piece changes.
/// The stage keeps a position of its own that runs at the reported tempo and is pulled towards the reported one within
/// about half a second, over the shortest way inside a bar, never backwards.
/// </para>
/// <para>
/// <b>No strobe.</b> The bass may hit as often as it likes: its light rises at most <see cref="PulsesPerSecond"/> times a
/// second and falls slowly, so no large area changes its brightness faster than that. Energy and party level are blended.
/// </para>
/// <para>Pure and free of allocations; the Godot side asks it once a frame.</para>
/// </remarks>
public sealed class StageRhythm
{
    /// <summary>The position is folded at this many beats (sixteen bars), so a shader keeps its precision over a long match.</summary>
    public const int Fold = 64;

    /// <summary>The most often the bass light may rise in a second.</summary>
    public const float PulsesPerSecond = 2.8f;

    private const float BeatsPerBar = 4;
    private double _sinceRise = 1;
    private bool _rising;

    /// <summary>Beats, folded at <see cref="Fold"/>.</summary>
    public double Position { get; private set; }

    /// <summary>0 while no clock runs (the stage's calm motion), 1 while the music leads; blended.</summary>
    public float Lead { get; private set; }
    public float Bass { get; private set; }
    public float Energy { get; private set; }
    public float Tempo { get; private set; }
    public StageMood Mood { get; private set; } = StageMood.Calm;

    /// <summary>True when the last step changed nothing: no music, everything at rest.</summary>
    public bool AtRest { get; private set; } = true;

    /// <summary>Seconds per beat; a calm default while no clock runs, so a ring has a pace without music too.</summary>
    public double BeatSeconds => Tempo > 0 ? 60 / Math.Clamp(Tempo, 60, 190) : .6;

    /// <summary>Seconds until the next beat of the music, or one whole beat without music.</summary>
    public double UntilNextBeat => Tempo > 0 ? (1 - (Position - Math.Floor(Position))) * BeatSeconds : BeatSeconds;

    /// <summary>Back to the calm stage at once.</summary>
    public void Reset()
    {
        Position = 0; Lead = Bass = Energy = Tempo = 0; Mood = StageMood.Calm; AtRest = true; _rising = false; _sinceRise = 1;
    }

    public void Advance(double seconds, StageBeat beat)
    {
        seconds = Math.Clamp(seconds, 0, .25);
        var plays = beat.Tempo > 0 && double.IsFinite(beat.Position);
        var wasPlaying = Tempo > 0;
        Tempo = plays ? beat.Tempo : 0;
        if (plays)
        {
            if (!wasPlaying && Lead < .02f) Position = Wrap(beat.Position, Fold);
            else
            {
                var step = seconds * beat.Tempo / 60;
                var ahead = Wrap(beat.Position - (Position + step) + BeatsPerBar / 2, BeatsPerBar) - BeatsPerBar / 2;
                Position = Wrap(Position + Math.Max(0, step + ahead * (1 - Math.Exp(-7 * seconds))), Fold);
            }
        }

        var goal = plays ? StageMood.Of(beat.Level) : StageMood.Calm;
        var before = (Lead, Bass, Energy, Mood);
        Lead = Near(Lead, plays ? 1 : 0, seconds, .35);
        Energy = Near(Energy, plays ? Unit(beat.Energy) : 0, seconds, .30);
        Mood = Mood.Towards(goal, (float)(1 - Math.Exp(-seconds / .35)));
        FollowBass(plays ? Unit(beat.Bass) : 0, seconds);
        AtRest = !plays && before == (Lead, Bass, Energy, Mood);
    }

    private void FollowBass(float target, double seconds)
    {
        _sinceRise += seconds;
        if (target > Bass + .03f && !_rising && _sinceRise >= 1 / PulsesPerSecond) { _rising = true; _sinceRise = 0; }
        else if (target <= Bass + .005f) _rising = false;
        if (_rising) Bass = Near(Bass, target, seconds, .035);
        else if (target < Bass) Bass = Near(Bass, target, seconds, .26);
    }

    private static float Unit(float value) => float.IsFinite(value) ? Math.Clamp(value, 0, 1) : 0;

    private static float Near(float value, float goal, double seconds, double time) =>
        MathF.Abs(goal - value) < .002f ? goal : value + (goal - value) * (float)(1 - Math.Exp(-seconds / time));

    private static double Wrap(double value, double size) => value - Math.Floor(value / size) * size;
}
