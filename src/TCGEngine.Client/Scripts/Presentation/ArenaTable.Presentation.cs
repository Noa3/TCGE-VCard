// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class ArenaTable
{
    private DuelArena3D? _duelStage;
    private VCardStage3D? _vcardStage;
    private bool _duelVisible;

    /// <summary>True while a duel lies on its game's own table instead of the plain duel arena.</summary>
    public bool OwnDuelTable { get; private set; }

    /// <summary>A set that brings its own floor and light: the player's table design stays outside it.</summary>
    private bool OwnStage => _vcardVisible || OwnDuelTable;

    // A game that brings a table of its own implements these beside it; without one the duel arena is shown.
    partial void ShowOwnDuelTable(bool duel, ref bool shown);
    partial void SetOwnDuelTableState();
    partial void LightOwnDuelTable(DirectionalLight3D key);

    private bool _vcardVisible;
    private bool _vcardStageMissing;
    private bool _nearPriority;
    private bool _confluencePresentation = true;
    private (bool Duel, int Tier, int Reflections)? _stoneLightState;
    private float? _keySpecular;
    private (float Reach, float Normal, float Bias, float Angle)? _originalKey;

    private void UpdateDuelStoneLighting()
    {
        bool duel = _confluencePresentation && !_sharedPresentation;
        if (_stoneLightState == (duel, Quality, Graphics.Reflections)) return;
        _stoneLightState = (duel, Quality, Graphics.Reflections);
        if (_stone) GetNode<Node3D>("CourtStoneLips").Visible = duel;
        // Sky is a reflection source only. Do not wash the slate with a second ambient light.
        _environment.ReflectedLightSource = duel && Quality > 0 ? Godot.Environment.ReflectionSource.Sky : Godot.Environment.ReflectionSource.Bg;
        _environment.SsrEnabled = ForwardPlus && GraphicsOptions.Choose(Graphics.Reflections, duel && Quality == 2);
        _environment.SsrMaxSteps = 48;
        var key = GetNode<DirectionalLight3D>("KeyLight");
        var original = _originalKey ??= (key.DirectionalShadowMaxDistance, key.ShadowNormalBias, key.ShadowBias, key.LightAngularDistance);
        key.DirectionalShadowMaxDistance = duel ? 30f : original.Reach;
        key.ShadowNormalBias = duel ? .40f : original.Normal;
        key.ShadowBias = duel ? .032f : original.Bias;
        key.LightAngularDistance = duel && Quality == 2 ? .42f : original.Angle;
        if (_stone) _water.SetShaderParameter("courtyard_water",duel);
    }

    private void UpdateNaturePresentation()
    {
        if (!_stone) return;
        UpdateCouncilVisibility();
        Modules?.SetNatureTrim(Quality, _confluencePresentation);
        GetNode<SharedRuinGarden>("SharedRuinGarden").SetPresentation(Quality, _confluencePresentation, ReducedMotion);
        _natureInset.Visible = _sharedPresentation && _confluencePresentation && Quality > 0;
        var shadows = Quality == 2 ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
        foreach (var mesh in _natureMeshes) mesh.CastShadow = shadows;
        UpdateTidalPresentation();
        UpdateEmberPresentation();
        UpdateSwampPresentation();
        UpdateSunlitPresentation();
    }

    public void SetPresentation(MatchPresentationProfile profile, bool shared)
    {
        _confluencePresentation = false;
        _sharedPresentation = shared;
        if (shared || !(profile.IsStage && !_vcardStageMissing || profile.IsDuel)) EnsureStone();
        if (_stone)
        {
            SetLivingVisibility();
            if ((!_confluencePresentation || shared) && _moorViewer.HasValue) ResetMoorBanks();
            _surface.SetShaderParameter("field_stone_enabled", _confluencePresentation && shared);
            _surface.SetShaderParameter("honed_duel_court", _confluencePresentation && !shared);
            UpdateNaturePresentation();
        }
        _duelVisible = profile.IsDuel && !shared;
        var own = false; ShowOwnDuelTable(_duelVisible, ref own); OwnDuelTable = own;
        var arena = _duelVisible && !own;
        if (arena) EnsureStone(); // the plain duel arena stands between the stone corners
        if (_stone) GetNode<DuelCornerModules>("DuelCorners").Configure(profile, arena);
        if (arena)
        {
            if (_duelStage is null) { _duelStage = new DuelArena3D { Name = "DuelStage" }; AddChild(_duelStage); }
            _duelStage.Configure(profile);
            _duelStage.SetState(ReducedMotion, Quality, _nearPriority);
        }
        if (_duelStage is not null) _duelStage.Visible = arena;
        // A stage table plays on its own stage, beside the duel arena rather than inside it: no columns, no corners.
        _vcardVisible = profile.IsStage && !shared && !_vcardStageMissing;
        if (_vcardVisible)
        {
            if (_vcardStage is null) { _vcardStage = new VCardStage3D { Name = "VCardStage" }; AddChild(_vcardStage); }
            try
            {
                _vcardStage.Configure(profile);
                _vcardStage.SetState(ReducedMotion, Quality, _nearPriority);
            }
            catch (System.IO.FileNotFoundException error)
            {
                // The set is decoration: without it the match is played on the plain table instead of not at all.
                GD.PushError($"{error.Message} {error.FileName} - the match goes on without the stage.");
                _vcardStageMissing = true; _vcardVisible = false;
                RemoveChild(_vcardStage); _vcardStage.QueueFree(); _vcardStage = null;
                EnsureStone();
            }
        }
        if (_vcardStage is not null) _vcardStage.Visible = _vcardVisible;
        var ownStage = _duelVisible || _vcardVisible;
        if (_stone)
        {
            foreach (var name in new[] { "Base", "Surface", "Dressing" }) GetNode<Node3D>(name).Visible = !shared && !ownStage;
            GetNode<Node3D>("StoneSurround").Visible = !ownStage;
        }
        var sanctumDuel = _confluencePresentation && !shared;
        _environment.AmbientLightEnergy = _vcardVisible ? .34f : _duelVisible ? .38f : sanctumDuel ? .52f : .65f;
        _environment.BackgroundColor = new Color(_vcardVisible ? "040c16" : _duelVisible ? "0c1120" : "070b11");
        var sun = GetNode<DirectionalLight3D>("KeyLight");
        sun.LightColor = new Color(_vcardVisible ? "d9e6ff" : _duelVisible ? "ccddec" : "fff0cf");
        // The concert deck is glossy black: the key light shapes the cards, but its glare would turn the floor grey.
        _keySpecular ??= sun.LightSpecular;
        sun.LightSpecular = _vcardVisible ? .25f : _keySpecular.Value;
        sun.RotationDegrees = sanctumDuel ? new Vector3(-48f, -38f, 0) : new Vector3(-65f, -25f, 0);
        if (own) LightOwnDuelTable(sun);
        ConfigureRendering();
        UpdateDuelStoneLighting();
        DressTable();
    }

    /// <summary>The stage spots to frame; empty for every other table.</summary>
    /// <param name="slots">The layout's spots, exactly as the cards are placed on them.</param>
    /// <param name="cardDepth">The depth of a card body at scale one (1.82 full, 1.3 compact).</param>
    public void SetStageSlots(IReadOnlyList<DuelFieldSlot> slots, float cardDepth)
    {
        if (_vcardStage is null) return;
        _vcardStage.SetSlots(_vcardVisible ? slots : Array.Empty<DuelFieldSlot>(), cardDepth);
    }
}
