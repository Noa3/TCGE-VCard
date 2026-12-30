// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The VCard floor answering the player: the pointer stirs water whose crests light the hexagons, in the viewer's colour on
/// the near half and the opponent's on the far one, and every card that lands sends a ring over the floor, followed by two
/// weaker ones on the next beats of the music. A thrown coin lights the hexagons under it and sends rings where it touches
/// the deck; a Crit answers in gold.
/// </summary>
/// <remarks>
/// <para>
/// <b>Who says what.</b> The screen says where the pointer is on the table and which cards landed
/// (<c>MatchScreen.VCardFloor</c>); <see cref="StageWaves"/> keeps the rings and <see cref="StageWater"/> the water, and
/// <c>vcard-answers.gdshaderinc</c> draws them on the deck and, faintly, across the pads. A ring is handed over once, when
/// it is made; after that only the clock is told. The water is a small picture, sent only when a step changed it.
/// </para>
/// <para>
/// <b>Limits.</b> At the middle quality and on phones the water has half as many cells, and at the middle quality a card
/// gives one ring. With reduced motion and at the lowest quality the floor stands still: a spot that can be chosen shows it
/// by its frame's steady light alone.
/// </para>
/// </remarks>
public partial class VCardStage3D
{
    private static readonly StringName ClockName = "clock", AnsweringName = "answering", RingAtName = "ring_at", RingLookName = "ring_look",
        CoinAtName = "coin_at", CoinLookName = "coin_look", PointerName = "pointer", PointerSpotName = "pointer_spot", PointerToneName = "pointer_tone",
        FarToneName = "far_tone", PadName = "pad", WaterMapName = "water_map", WaterHalfName = "water_half", WaterName = "water";

    private readonly StageWaves _waves = new();
    private StageWater? _water;
    private Image? _waterImage;
    private ImageTexture? _waterTexture;
    private float _waterShown = -1;
    private bool _finger;
    private long _waterTicks, _waterSteps, _waterUploadTicks;
    private readonly Vector4[] _ringAt = new Vector4[StageWaves.Limit], _ringLook = new Vector4[StageWaves.Limit];
    private ShaderMaterial[] _answerMaterials = [];
    private double _clock;
    private int _wavesTold = -1;
    private bool _answering;
    private Vector2? _pointAt;
    private Vector2 _pointShown;
    private Vector4 _spotShown;
    private float _pointLight, _spotLight;

    /// <summary>The rings on the floor by place, and the clock they are timed by, for checks.</summary>
    public IReadOnlyList<StageWave?> Waves => _waves.All;
    public double WaveClock => _clock;

    /// <summary>How many cards have sent a ring over the floor, for checks.</summary>
    public int LandingsShown { get; private set; }

    /// <summary>How many cards that turned face up have, for checks.</summary>
    public int RevealsShown { get; private set; }

    /// <summary>The water on the floor, null while the floor stands still, for checks.</summary>
    public StageWater? Water => _water;

    /// <summary>For checks: the floor draws no water, so a picture with and one without tell what the water adds.</summary>
    public bool WaterHidden { get => _waterHidden; set { _waterHidden = value; _waterShown = -1; TellWater(); } }
    private bool _waterHidden;

    /// <summary>Steps the water ran and the microseconds they and their pictures took on this thread, for measurements.</summary>
    public (long Steps, double Microseconds) WaterCost => (_waterSteps, _waterTicks * 1e6 / System.Diagnostics.Stopwatch.Frequency);

    /// <summary>Of <see cref="WaterCost"/>, the microseconds spent handing the pictures to the renderer.</summary>
    public double WaterUploadMicroseconds => _waterUploadTicks * 1e6 / System.Diagnostics.Stopwatch.Frequency;

    /// <summary>Cells across the water: half as many at the middle quality and on phones.</summary>
    private int WaterWidth => _quality >= 2 && !DeviceUi.IsMobile ? 128 : 64;

    /// <summary>The most coins that light the floor at a time.</summary>
    public const int CoinLimit = 6;
    private readonly Vector4[] _coinAt = new Vector4[CoinLimit], _coinLook = new Vector4[CoinLimit];
    private int _coinsLit;
    private bool _coinsChanged;

    /// <summary>How many coins light the floor now, and how many rings coins have sent over it, for checks.</summary>
    public int CoinsLit => _coinsLit;
    public int CoinRings { get; private set; }

    /// <summary>
    /// The coins of a throw as the floor sees them this frame, none when it is over. False when the floor stands still and the
    /// coin has only its own light.
    /// </summary>
    public bool ShowCoins(IReadOnlyList<CoinFloorLight> coins)
    {
        if (!Moves) return false;
        var count = Math.Min(coins.Count, CoinLimit);
        if (count == 0 && _coinsLit == 0) return true;
        for (var i = 0; i < CoinLimit; i++)
        {
            if (i >= count) { _coinAt[i] = _coinLook[i] = default; continue; }
            var tone = coins[i].Tone.SrgbToLinear();
            _coinAt[i] = new Vector4(coins[i].At.X, coins[i].At.Y, coins[i].Light, coins[i].Radius);
            _coinLook[i] = new Vector4(tone.R, tone.G, tone.B, 0);
        }
        _coinsLit = count; _coinsChanged = true;
        return true;
    }

    /// <summary>A coin touched the deck: a small ring, a large one in gold for a Crit, and one over the whole floor when every coin was one.</summary>
    public void CoinRing(CoinTouch touch, Vector2 at, bool near)
    {
        if (!Moves) return;
        var gold = touch is CoinTouch.Crit or CoinTouch.AllCrit;
        var size = touch switch { CoinTouch.Crit => StageWaveSize.Large, CoinTouch.AllCrit => StageWaveSize.Point, _ => StageWaveSize.Small };
        _waves.Single(new(at.X, at.Y), size, Hex(gold ? VCardStageStyle.World : near ? _near : _far), _clock, _rhythm.BeatSeconds,
            strength: touch == CoinTouch.Bounce ? .45f : 1f);
        _water?.Push(new(at.X, at.Y), touch == CoinTouch.Bounce ? .12f : .25f, .35f);
        CoinRings++;
    }

    /// <summary>Where the floor answers the pointer, how brightly, and whether a spot that can be chosen lies there, for checks.</summary>
    public (Vector2? At, float Light, float Spot) PointerLight => (_pointAt, _pointLight, _spotLight);

    private void ConnectAnswers()
    {
        _answerMaterials = new[] { _floor, _topMaterial }.OfType<ShaderMaterial>().ToArray();
        _topMaterial?.SetShaderParameter(PadName, .5f);
        foreach (var material in _answerMaterials)
        {
            material.SetShaderParameter(PointerToneName, _near);
            material.SetShaderParameter(FarToneName, _far);
        }
        _wavesTold = -1; _waterShown = -1;
        PrepareWater();
    }

    /// <summary>A card came to lie at a point of the table: its ring starts now.</summary>
    public void Land(StageLanding landing, Vector2 at)
    {
        if (!Moves) return;
        _waves.Land(new(at.X, at.Y), landing.Size, VCardStageLandings.Tone(landing, SeatTone(at)), _clock, _rhythm.BeatSeconds, _rhythm.UntilNextBeat, echoes: _quality > 1);
        _water?.Push(new(at.X, at.Y), landing.Size == StageWaveSize.Large ? .55f : .35f, .55f);
        LandingsShown++;
    }

    /// <summary>A card turned face up at a point of the table: one softer ring in the colour it now shows.</summary>
    public void Reveal(StageLanding landing, Vector2 at)
    {
        if (!Moves) return;
        _waves.Single(new(at.X, at.Y), StageWaveSize.Small, VCardStageLandings.Tone(landing, SeatTone(at)), _clock, _rhythm.BeatSeconds);
        _water?.Push(new(at.X, at.Y), .2f, .5f);
        RevealsShown++;
    }

    /// <summary>A round's combat was decided: the two live stages send a ring at each other.</summary>
    public void Clash()
    {
        if (!Moves) return;
        foreach (var side in new[] { 1, -1 })
            _waves.Single(new(0, side * VCardStageLayout.ActiveDepth), StageWaveSize.Clash, side > 0 ? Hex(_near) : Hex(_far), _clock, _rhythm.BeatSeconds);
    }

    /// <summary>The blow of a shown combat: a shock runs through the water from both live stages, the winner's the harder.</summary>
    /// <param name="winner">+1 the viewer, -1 the opponent, 0 a tie.</param>
    public void Blow(int winner, float strength = 1)
    {
        if (!Moves || _water is null) return;
        foreach (var side in new[] { 1, -1 })
            _water.Shock(new(0, side * VCardStageLayout.ActiveDepth * .55f), strength * (winner == side ? 1f : winner == 0 ? .75f : .45f));
    }

    /// <summary>A seat gained a point: one wave over the whole floor from its live stage, after the rings of a combat have met.</summary>
    public void Point(bool near, bool afterClash)
    {
        if (!Moves) return;
        var delay = afterClash ? StageWaves.MeetsAfter(VCardStageLayout.ActiveDepth, _rhythm.BeatSeconds) : 0;
        _waves.Single(new(0, (near ? 1 : -1) * VCardStageLayout.ActiveDepth), StageWaveSize.Point, Hex(near ? _near : _far), _clock, _rhythm.BeatSeconds, delay);
    }

    /// <summary>Where the pointer is on the table (x across, y towards the viewer), or null when it is not on it. Asked for every frame.</summary>
    /// <param name="finger">A finger touches the table: a drop falls where it comes down.</param>
    public void PointAt(Vector2? at, bool finger = false) { _pointAt = Moves ? at : null; _finger = finger; }

    private string SeatTone(Vector2 at) => Hex(at.Y >= 0 ? _near : _far);
    private static string Hex(Color color) => color.ToHtml(false);

    private void ShowAnswers(float delta)
    {
        var on = _pointAt is not null;
        if (_pointAt is { } at) _pointShown = at;
        var spot = on && TargetSpotAt(_pointShown, ref _spotShown);
        _pointLight = Mathf.MoveToward(_pointLight, on ? 1 : 0, delta / (on ? .09f : .22f));
        _spotLight = Mathf.MoveToward(_spotLight, spot ? 1 : 0, delta / (spot ? .12f : .25f));
        StepWater(delta);

        var active = _coinsLit > 0 || _pointLight > 0 || _spotLight > 0 || _clock < _waves.Until || _waterShown > 0;
        if (!active && !_answering) return;
        if (active != _answering)
        {
            _answering = active;
            foreach (var material in _answerMaterials) material.SetShaderParameter(AnsweringName, active ? 1f : 0f);
        }
        Variant clock = (float)_clock, pointer = new Vector4(_pointShown.X, _pointShown.Y, _pointLight, _spotLight), chosen = _spotShown;
        foreach (var material in _answerMaterials)
        {
            material.SetShaderParameter(ClockName, clock); material.SetShaderParameter(PointerName, pointer); material.SetShaderParameter(PointerSpotName, chosen);
        }
        if (_coinsChanged) TellCoins();
        if (_wavesTold != _waves.Version) TellWaves();
    }

    /// <summary>The spot under a point of the table that the open question or the held card can choose now.</summary>
    /// <param name="area">Its middle and half size; kept as it was when there is none, so the light fades where it stood.</param>
    private bool TargetSpotAt(Vector2 at, ref Vector4 area)
    {
        if (_spotLights.Count == 0) return false;
        foreach (var (id, frame) in _frames)
        {
            if (!_spotLights.TryGetValue(id, out var light) || light == SpotLight.None || !_frameSizes.TryGetValue(id, out var size)) continue;
            var middle = new Vector2(frame.Position.X, frame.Position.Z); var off = (at - middle).Abs();
            if (off.X > size.X / 2 || off.Y > size.Y / 2) continue;
            area = new Vector4(middle.X, middle.Y, size.X / 2, size.Y / 2);
            return true;
        }
        return false;
    }

    /// <summary>A field of the size the quality asks for, and the picture the floor reads it from.</summary>
    private void PrepareWater()
    {
        if (_floor is null) return;
        if (!Moves) { if (_water is { Asleep: false } still) { still.Clear(); TellWater(); } return; }
        if (_water is not null && _water.Width == WaterWidth) return;
        _water = new StageWater(WaterWidth, new System.Numerics.Vector2(DeckHalf.X, DeckHalf.Y));
        _waterImage = Image.CreateFromData(_water.Width, _water.Height, false, Image.Format.Rgba8, _water.Texels);
        if (_waterTexture is null) _waterTexture = Own(ImageTexture.CreateFromImage(_waterImage));
        else _waterTexture.SetImage(_waterImage);
        Variant half = DeckHalf;
        foreach (var material in _answerMaterials) { material.SetShaderParameter(WaterMapName, _waterTexture); material.SetShaderParameter(WaterHalfName, half); }
        _waterShown = -1;
    }

    private void StepWater(float delta)
    {
        if (_water is null) return;
        var from = System.Diagnostics.Stopwatch.GetTimestamp(); var steps = _water.Steps;
        _water.Advance(delta, _pointAt is { } at ? new System.Numerics.Vector2(at.X, at.Y) : null, _finger);
        if (_water.Changed) { var upload = System.Diagnostics.Stopwatch.GetTimestamp(); TellWater(); _waterUploadTicks += System.Diagnostics.Stopwatch.GetTimestamp() - upload; }
        _waterSteps += _water.Steps - steps; _waterTicks += System.Diagnostics.Stopwatch.GetTimestamp() - from;
    }

    private void TellWater()
    {
        if (_water is null || _waterImage is null || _waterTexture is null) return;
        _water.Taken();
        _waterImage.SetData(_water.Width, _water.Height, false, Image.Format.Rgba8, _water.Texels);
        _waterTexture.Update(_waterImage);
        var shown = _water.Asleep || _waterHidden ? 0f : 1f;
        if (shown == _waterShown) return;
        _waterShown = shown;
        foreach (var material in _answerMaterials) material.SetShaderParameter(WaterName, shown);
    }

    private void TellCoins()
    {
        _coinsChanged = false;
        foreach (var material in _answerMaterials) { material.SetShaderParameter(CoinAtName, _coinAt); material.SetShaderParameter(CoinLookName, _coinLook); }
    }

    /// <summary>Hands the rings over; only when one was made.</summary>
    private void TellWaves()
    {
        _wavesTold = _waves.Version;
        for (var i = 0; i < StageWaves.Limit; i++)
        {
            if (_waves.All[i] is not { } wave) { _ringAt[i] = new Vector4(0, 0, float.MaxValue, 1); _ringLook[i] = default; continue; }
            var tone = new Color(wave.Tone).SrgbToLinear() * wave.Strength;
            _ringAt[i] = new Vector4(wave.At.X, wave.At.Y, (float)wave.Start, wave.Speed);
            _ringLook[i] = new Vector4(tone.R, tone.G, tone.B, wave.Reach);
        }
        foreach (var material in _answerMaterials) { material.SetShaderParameter(RingAtName, _ringAt); material.SetShaderParameter(RingLookName, _ringLook); }
    }

    /// <summary>Motion was switched off: nothing on the floor answers any more.</summary>
    private void StillAnswers()
    {
        _waves.Clear(); _pointAt = null; _pointLight = _spotLight = 0; _answering = false;
        Array.Clear(_coinAt); Array.Clear(_coinLook); _coinsLit = 0; TellCoins();
        if (_water is not null) { _water.Clear(); TellWater(); }
        foreach (var material in _answerMaterials) material.SetShaderParameter(AnsweringName, 0f);
    }

    private void ForgetAnswers() { _answerMaterials = []; _wavesTold = -1; _answering = false; _water = null; _waterImage = null; _waterTexture = null; _waterShown = -1; }
}
