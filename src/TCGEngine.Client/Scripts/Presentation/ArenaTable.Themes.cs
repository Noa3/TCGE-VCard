// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class ArenaTable
{
    // Keep the established 0..2 content budgets. Ultra changes lighting, not interaction or information density.
    public int GraphicsPreset { get; private set; } = 1;
    /// <summary>The colour of the sparks on the table. A stage has no cloth and no theme: its sparks are always mint.</summary>
    public Color TableAccent => _vcardVisible ? new Color("a4ffd1") : _theme?.Accent ?? new Color("b4dda9");
    private TableTheme? _theme;
    private bool TailoredDuel => _theme?.Inlay is not null && _confluencePresentation && !_sharedPresentation;
    internal bool PileDockEnabled => TailoredDuel && !_duelVisible && !_vcardVisible;
    private int _tableSides;
    private (TableTheme Theme, int Sides, bool Duel, bool Stage, bool Confluence, int Generation)? _installed;
    private Node3D? _hardware;
    private ReflectionProbe? _polish;
    private readonly List<OmniLight3D> _lamps = new();
    private MultiMeshInstance3D? _motes;
    private float _lampTime;
    private const uint HardwareLayer = 1u << 17;
    private bool ForwardPlus => RenderingServer.GetCurrentRenderingMethod() == "forward_plus";

    public void SetTableStyle(TableTheme theme)
    {
        if (_theme == theme) return;
        _theme = theme;
        DressTable();
        if (!_stone) return;
        SetLivingVisibility();
        RefreshLandformVisibility();
        RefreshMoorRelief();
    }

    private void BindTextile(ShaderMaterial material, TableTheme theme)
    {
        material.SetShaderParameter("tailored", theme.Inlay is not null);
        material.SetShaderParameter("embroidery", theme.Inlay is { } pattern ? (Variant)pattern : default);
        material.SetShaderParameter("loom", GD.Load<Texture2D>("res://Assets/TableThemes/thread.png"));
        material.SetShaderParameter("felt", theme.Felt);
        material.SetShaderParameter("metal_thread", theme.Metal);
        material.SetShaderParameter("live_thread", theme.Accent);
        material.SetShaderParameter("rail_grain", theme.Rail);
        material.SetShaderParameter("thread_light", theme.Sparkle);
    }

    private void DressTable()
    {
        if (_theme is not { } theme) return;
        // Profile selection runs for every snapshot. Only a physical change replaces the dressing.
        var key = (theme, _tableSides, _duelVisible, OwnStage, _confluencePresentation, _duelStage?.Generation ?? 0);
        if (_installed != key)
        {
            _installed = key;
            if (_stone) BindTextile(_surface, theme);
            if (_duelVisible && _duelStage?.GetNode<MeshInstance3D>("Surface").MaterialOverride is ShaderMaterial deck)
                BindTextile(deck, theme);
            // A game's own table or stage is a set of its own: no cloth, no inlay, no lanterns of the player's table shine through it.
            if (_stone)
            {
                _surround.SetShaderParameter("surround_exposure", theme.Inlay is null ? 1f : .29f);
                _surface.SetShaderParameter("pile_dock", PileDockEnabled);
            }
            ReplaceHardware(theme);
        }
        var bespoke = theme.Inlay is not null && !OwnStage;
        var sun = GetNode<DirectionalLight3D>("KeyLight");
        sun.LightColor = bespoke ? theme.Key : new Color(_vcardVisible ? "d9e6ff" : _duelVisible ? "ccddec" : "fff0cf");
        var rim = GetNode<OmniLight3D>("RimLight");
        rim.LightColor = bespoke ? theme.Fill : new Color(.25f, .73f, .81f);
        rim.Visible = !OwnStage; // it stands low over the World's screen, which has light of its own
        _environment.AmbientLightColor = bespoke ? theme.Fill : new Color(.65f, .77f, .86f);
        _environment.AdjustmentEnabled = bespoke;
        _environment.AdjustmentSaturation = theme.Saturation;
        if (OwnDuelTable) LightOwnDuelTable(sun);
        UpdateHardware();
        DressEditionTable();
    }

    private void ReplaceHardware(TableTheme theme)
    {
        if (_hardware is not null) { RemoveChild(_hardware); _hardware.QueueFree(); }
        _lamps.Clear(); _polish = null; _hardware = null; _motes = null;
        if (theme.Lantern is null || OwnStage) return;
        var root = _hardware = new Node3D { Name = "TableHardware" };
        AddChild(root);
        // Shared lamps sit on the polygon vertices, never in a player's sector or library.
        var points = _tableSides > 0 ? TableGeometry.Outline(_tableSides, .46f) :
            [new(9.82f, -5.82f), new(-6.6f, 5.89f), new(-7.88f, -5.89f), new(9.82f, 5.82f)];
        foreach (var point in points)
        {
            var prop = theme.Lantern.Instantiate<Node3D>();
            prop.Position = new Vector3(point.X, _tableSides > 0 ? .13f : .04f, point.Y);
            if (_duelVisible)
                prop.Position = new Vector3(Mathf.Sign(point.X) * 11.36f, .12f, point.Y * 1.08f);
            else if (_tableSides == 0) prop.Scale = Vector3.One * 1.16f;
            foreach (var part in prop.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
                part.Layers = HardwareLayer;
            root.AddChild(prop);
            var lamp = new OmniLight3D { Position = prop.Position + Vector3.Up * .8f, LightColor = theme.Accent,
                OmniRange = 4.6f, LightEnergy = theme.LampEnergy, ShadowEnabled = false, LightSpecular = .65f };
            root.AddChild(lamp); _lamps.Add(lamp);
        }
        // Strict inclusion mask: never capture the hand, card artwork, badges or temporary effects.
        _polish = new ReflectionProbe { Name = "RimReflections", CullMask = HardwareLayer, Position = Vector3.Up * 1.6f,
            Size = new Vector3(44, 9, 44), Intensity = .38f, UpdateMode = ReflectionProbe.UpdateModeEnum.Once };
        root.AddChild(_polish);
        var count = Math.Clamp(theme.Motes, 0, 64);
        if (count == 0) return;
        var shimmer = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/table-mote.gdshader") };
        shimmer.SetShaderParameter("tint", theme.Accent);
        var motes = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new QuadMesh { Size = new Vector2(.105f, .105f), Material = shimmer }, InstanceCount = count };
        var random = new Random(167);
        for (int i = 0; i < count; i++)
        {
            var v = _lamps[i % _lamps.Count].Position;
            v.X += random.NextSingle() * 1.8f - .9f; v.Y += random.NextSingle() * .6f;
            v.Z += random.NextSingle() * 1.8f - .9f;
            motes.SetInstanceTransform(i, new Transform3D(Basis.Identity, v));
        }
        _motes = new MultiMeshInstance3D { Name = "Motes", Multimesh = motes,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 1f };
        root.AddChild(_motes);
    }

    private void UpdateHardware()
    {
        if (_theme is null) return;
        if (_polish is not null) _polish.Visible = ForwardPlus && Quality >= 2;
        if (_motes is not null)
        {
            _motes.Visible = Quality > 0 && !ReducedMotion;
            _motes.Multimesh.VisibleInstanceCount = Math.Min(_motes.Multimesh.InstanceCount, GraphicsPreset * 10);
        }
        for (int i = 0; i < _lamps.Count; i++)
        {
            _lamps[i].Visible = Quality > 0 && (Quality >= 2 || i < 2);
            _lamps[i].LightEnergy = _theme.LampEnergy;
        }
    }

    private void AnimateLamps(float delta)
    {
        if (ReducedMotion || Quality == 0 || _theme is null || _lamps.Count == 0) return;
        _lampTime = (_lampTime + delta) % (Mathf.Tau * 10);
        for (int i = 0; i < _lamps.Count; i++)
            if (_lamps[i].Visible) _lamps[i].LightEnergy = _theme.LampEnergy *
                (1 + .046f * Mathf.Sin(_lampTime * 3.4f + i) + .027f * Mathf.Sin(_lampTime * 7.1f + i * 5));
    }

    /// <summary>Rendered pixels of the table per pixel of the design size.</summary>
    public float TableDensity { get; private set; } = 1;

    private void UpdateTableResolution()
    {
        // Canvas-items stretch keeps the input/overlay coordinate system at the design size, and with it the node size of
        // this viewport. Only the renderer's target gets the display's own pixels: supersampling into the design size
        // would be stretched up again and show every card soft on a large display.
        var viewport = GetViewport();
        var window = GetWindow();
        float density = window.Size.Y / Math.Max(1f, window.GetVisibleRect().Size.Y);
        viewport.Scaling3DScale = ForwardPlus && GraphicsPreset == 0 && window.Size.Y >= 1080 ? .90f : 1f;
        if (viewport is not SubViewport table) return;
        // The container hands the viewport its design size again whenever it is laid out; SizeChanged brings us back here.
        TableDensity = !ForwardPlus ? 1f : GraphicsPreset switch
        {
            0 => 1f,
            1 => Math.Clamp(density, 1f, 1.35f),
            2 => Math.Clamp(density, 1f, 1.6f),
            _ => Math.Clamp(density, 1f, 2.4f)
        };
        RenderingServer.ViewportSetSize(table.GetViewportRid(), Mathf.RoundToInt(table.Size.X * TableDensity), Mathf.RoundToInt(table.Size.Y * TableDensity));
    }

    private (float Threshold, float Scale, float Intensity, Godot.Environment.GlowBlendModeEnum Blend)? _sceneGlow;

    /// <summary>The glow as the scene sets it, at the highest quality; a game with a stage of its own may ask for another.</summary>
    private void ConfigureGlow(bool advanced)
    {
        var own = _sceneGlow ??= (_environment.GlowHdrThreshold, _environment.GlowHdrScale, _environment.GlowIntensity, _environment.GlowBlendMode);
        _environment.GlowEnabled = Quality == 2;
        (_environment.GlowHdrThreshold, _environment.GlowHdrScale) = (own.Threshold, own.Scale);
        (_environment.GlowIntensity, _environment.GlowBlendMode) = (own.Intensity, own.Blend);
        ConfigureStageGlow(advanced);
    }

    partial void ConfigureStageGlow(bool advanced);

    private void ConfigureRendering()
    {
        var advanced = ForwardPlus;
        var ultra = advanced && GraphicsPreset == 3;
        var viewport = GetViewport();
        viewport.UseTaa = false;
        viewport.UseDebanding = _vcardVisible && advanced; // a dark hall is mostly long ramps, which showed steps
        viewport.Msaa3D = Quality == 2 ? Viewport.Msaa.Msaa4X : Quality == 1 ? Viewport.Msaa.Msaa2X : Viewport.Msaa.Disabled;
        UpdateTableResolution();
        _environment.TonemapMode = Godot.Environment.ToneMapper.Aces;
        ConfigureGlow(advanced);
        _environment.SsaoEnabled = advanced && Quality > 0;
        _environment.SsilEnabled = advanced && Quality == 2 && !_vcardVisible; // not to be seen on the black deck, a fifth of its frame
        _environment.SsilIntensity = .38f;
        _environment.SsilRadius = 1.35f;
        _environment.SdfgiCascades = 4;
        _environment.SdfgiMinCellSize = .25f;
        _environment.SdfgiEnergy = .42f;
        _environment.SdfgiEnabled = ultra;
        _environment.VolumetricFogDensity = .0014f;
        _environment.VolumetricFogLength = 42;
        _environment.VolumetricFogEnabled = ultra;
        UpdateHardware();
    }
}
