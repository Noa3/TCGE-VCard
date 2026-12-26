// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The look the VCard stage wears while a World is in play: an editable resource (<c>Assets/VCardWorlds/looks/*.tres</c>
/// for the 42 Worlds, <c>Assets/VCardWorlds/bases/*.tres</c> for the eight looks they build on).
/// </summary>
/// <remarks>
/// A World's look names its base and only what is its own; whatever it leaves empty (a colour with alpha 0, a pattern
/// of -1, no particles, no surroundings) comes from the base. The stage reads the resolved values
/// (<see cref="VCardStage3D"/>, <c>VCardStage3D.Worlds</c>); nothing here moves.
/// </remarks>
[GlobalClass]
public partial class VCardWorldLook : Resource
{
    /// <summary>The look this one builds on; null for a base look.</summary>
    [Export] public VCardWorldLook? Base { get; set; }

    /// <summary>The World's main light (haze, floor pixels, beams), its second colour and its accent (sparkles, the wave's crest).</summary>
    [Export] public Color Main { get; set; } = new(0, 0, 0, 0);
    [Export] public Color Second { get; set; } = new(0, 0, 0, 0);
    [Export] public Color Accent { get; set; } = new(0, 0, 0, 0);

    /// <summary>The floor's pattern: 0 neutral tiles, 1 water, 2 electric, 3 grass, 4 fire, 5 platinum, 6 divine, 7 chaos; -1 the base's.</summary>
    [Export(PropertyHint.Range, "-1,7,1")] public int Pattern { get; set; } = -1;
    [Export(PropertyHint.Range, "0,4,0.05")] public float PatternScale { get; set; }
    /// <summary>How much of the floor the pattern fills (0..1); 0 takes the base's.</summary>
    [Export(PropertyHint.Range, "0,1,0.05")] public float PatternFill { get; set; }
    [Export(PropertyHint.Range, "0,4,0.05")] public float PatternSpeed { get; set; }

    /// <summary>The floor's painted pattern (<c>Assets/VCardWorlds/floors</c>, made by the art tools' <c>VCardWorlds/floors.py</c>): r its main light, g its fill, b its accents.</summary>
    [Export] public Texture2D? Floor { get; set; }

    /// <summary>What drifts in the air (scenes of <c>Scenes/Match/VCardWorlds/particles</c>).</summary>
    [Export] public Godot.Collections.Array<PackedScene> Particles { get; set; } = new();

    /// <summary>What stands or hangs in the dark round the deck (a scene of <c>Scenes/Match/VCardWorlds/sets</c>).</summary>
    [Export] public PackedScene? Surroundings { get; set; }

    /// <summary>The tint of the big screens behind the World's picture or name.</summary>
    [Export] public Color ScreenTint { get; set; } = new(0, 0, 0, 0);

    /// <summary>How strongly the World takes the venue (0..1); 0 takes the base's.</summary>
    [Export(PropertyHint.Range, "0,1,0.05")] public float Strength { get; set; }

    /// <summary>The background of the house and the ground's own dark.</summary>
    [Export] public Color Sky { get; set; } = new(0, 0, 0, 0);

    private static Color Pick(Color own, Color? base_) => own.A > 0 || base_ is null ? own : base_.Value;

    public Color ResolvedMain => Pick(Main, Base?.ResolvedMain);
    public Color ResolvedSecond => Pick(Second, Base?.ResolvedSecond);
    public Color ResolvedAccent => Pick(Accent, Base?.ResolvedAccent);
    public Color ResolvedScreenTint => Pick(ScreenTint, Base?.ResolvedScreenTint ?? ResolvedMain);
    public Color ResolvedSky => Pick(Sky, Base?.ResolvedSky ?? new Color("040c16"));
    public int ResolvedPattern => Pattern >= 0 || Base is null ? Math.Max(0, Pattern) : Base.ResolvedPattern;
    public float ResolvedPatternScale => PatternScale > 0 || Base is null ? Math.Max(.05f, PatternScale == 0 ? 1 : PatternScale) : Base.ResolvedPatternScale;
    public float ResolvedPatternFill => PatternFill > 0 || Base is null ? PatternFill : Base.ResolvedPatternFill;
    public float ResolvedPatternSpeed => PatternSpeed > 0 || Base is null ? (PatternSpeed == 0 ? 1 : PatternSpeed) : Base.ResolvedPatternSpeed;
    public float ResolvedStrength => Strength > 0 || Base is null ? Strength : Base.ResolvedStrength;
    public IReadOnlyList<PackedScene> ResolvedParticles => Particles.Count > 0 || Base is null ? Particles : Base.ResolvedParticles;
    public PackedScene? ResolvedSurroundings => Surroundings ?? Base?.ResolvedSurroundings;
    public Texture2D? ResolvedFloor => Floor ?? Base?.ResolvedFloor;
}
