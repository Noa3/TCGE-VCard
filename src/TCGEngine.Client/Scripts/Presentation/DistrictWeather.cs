// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System;
using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>Cosmetic weather in Patch-local coordinates (+Z is the foreground lip).</summary>
public partial class DistrictWeather : Node3D
{
    private const int MaxSlivers = 5, MaxGrains = 24;
    private readonly record struct Part(Transform3D Rest, Color Ink, float Flex);
    private readonly record struct Grain(float X, float Z, float Phase, float Rate, float Size);

    // The same low-poly solid is stretched into overlapping armour plates, legs and feelers.
    // Dimensions are diameters. +X is the nose; Flex increases toward the tail fan.
    private static readonly Color Silver = new Color("d8e3e3").SrgbToLinear();
    private static readonly Color Pewter = new Color("91a1ab").SrgbToLinear();
    private static readonly Color Graphite = new Color("55616d").SrgbToLinear();
    private static Part Shape(float x, float y, float z, float length, float height, float width,
        float yaw, Color ink, float flex = 0) => new(new Transform3D(
            new Basis(Vector3.Up, yaw) * Basis.FromScale(new(length, height, width)), new(x, y, z)), ink, flex);

    private static readonly Part[] Shell = {
        Shape(.061f,.018f,0, .058f,.033f,.055f, 0,Pewter),
        Shape(.034f,.021f,0, .060f,.041f,.078f, 0,Silver),
        Shape(.006f,.020f,0, .054f,.037f,.069f, 0,Pewter,.08f),
        Shape(-.018f,.018f,.001f, .049f,.032f,.058f, .04f,Silver,.20f),
        Shape(-.042f,.015f,.004f, .044f,.028f,.045f, .14f,Pewter,.36f),
        Shape(-.065f,.013f,.009f, .037f,.023f,.031f, .29f,Silver,.53f),
        Shape(-.085f,.012f,.018f, .033f,.018f,.021f, .52f,Pewter,.72f),
        // Three caudal bristles splay out of the hooked last plate.
        Shape(-.110f,.012f,.034f, .056f,.007f,.010f, .62f,Silver,1),
        Shape(-.102f,.013f,.041f, .049f,.006f,.008f, 1.12f,Pewter,1),
        Shape(-.113f,.011f,.021f, .047f,.006f,.008f, .06f,Pewter,1),
        Shape(.098f,.022f,.030f, .086f,.008f,.008f, -.43f,Silver),
        Shape(.098f,.022f,-.030f, .086f,.008f,.008f, .43f,Silver),
        Shape(.038f,.009f,.034f, .043f,.009f,.011f, -.91f,Graphite),
        Shape(.038f,.009f,-.034f, .043f,.009f,.011f, .91f,Graphite),
        Shape(.008f,.009f,.035f, .041f,.009f,.011f, 1.25f,Pewter),
        Shape(.008f,.009f,-.035f, .041f,.009f,.011f, -1.25f,Pewter),
        Shape(-.023f,.008f,.029f, .041f,.009f,.011f, .73f,Graphite,.18f),
        Shape(-.023f,.008f,-.029f, .041f,.009f,.011f, -.73f,Graphite,.18f),
    };

    private MultiMeshInstance3D? _swarm, _snowfall, _cinders;
    private MultiMesh? _plates, _flakes, _coals;
    public Vector3? Vent { get; set; }
    private int _embers;
    private readonly Grain[] _grains = new Grain[MaxGrains];
    private readonly float[] _sizes = new float[MaxSlivers];
    private float _start;
    private double _clock;
    private int _seed, _slivers, _snow;
    private bool _seeded, _reduced, _ready;

    public void Configure(bool slivers, float snow, int seed, int quality, bool reducedMotion)
    {
        int bugs = !slivers || quality <= 0 ? 0 : quality == 1 ? 2 : MaxSlivers;
        int grains = reducedMotion || quality <= 0 || !float.IsFinite(snow) ? 0 :
            (int)MathF.Ceiling(Math.Clamp(snow, 0f, 1f) * (quality == 1 ? 8 : MaxGrains));
        int sparks=Vent.HasValue && !reducedMotion && quality>0 ? (quality==2?14:6) : 0;
        if (_seeded && (_seed, _slivers, _snow, _embers, _reduced) == (seed, bugs, grains, sparks, reducedMotion)) return;
        if (!_seeded || _seed != seed)
        {
            _seeded = true;
            _seed = seed;
            _clock = 0;
            var rng = new Random(seed);
            _start = rng.NextSingle() * MathF.Tau;
            for (int i = 0; i < MaxSlivers; i++) _sizes[i] = .77f + .23f * rng.NextSingle();
            for (int i = 0; i < MaxGrains; i++)
                _grains[i] = new((rng.NextSingle() - .5f) * 2.08f, (rng.NextSingle() - .5f) * .66f,
                    (i * .618034f + rng.NextSingle() * .12f) % 1f, .23f + .16f * rng.NextSingle(),
                    .018f + .015f * rng.NextSingle());
        }
        (_slivers, _snow, _embers, _reduced) = (bugs, grains, sparks, reducedMotion);
        if (_ready) Apply();
    }

    public override void _Ready()
    {
        _swarm ??= AddLayer("Swarm");
        _snowfall ??= AddLayer("Snowfall");
        _cinders ??= AddLayer("Cinders");
        _ready = true;
        Apply();
    }

    private MultiMeshInstance3D AddLayer(string name)
    {
        var layer = new MultiMeshInstance3D { Name = name, Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(layer);
        return layer;
    }

    private static MultiMesh MakePool(bool shell)
    {
        // Native references form a single ownership chain: layer -> pool -> mesh -> material.
        using var mat = new StandardMaterial3D { VertexColorUseAsAlbedo = shell,
            AlbedoColor = shell ? Colors.White : new Color("e1f5ff"),
            Metallic = shell ? .38f : .04f, Roughness = shell ? .35f : .76f };
        using var solid = new SphereMesh { Radius = .5f, Height = 1, RadialSegments = shell ? 8 : 5,
            Rings = shell ? 3 : 1, Material = mat };
        var pool = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = shell, Mesh = solid, InstanceCount = shell ? MaxSlivers * Shell.Length : MaxGrains,
            VisibleInstanceCount = 0, CustomAabb = new Aabb(new(-1.17f,0,-.42f), new(2.34f,.90f,.84f)) };
        if (shell)
            for (int i = 0; i < pool.InstanceCount; i++) pool.SetInstanceColor(i, Shell[i % Shell.Length].Ink);
        return pool;
    }

    private void Apply()
    {
        if (_slivers > 0 && _plates == null) _swarm!.Multimesh = _plates = MakePool(true);
        if (_snow > 0 && _flakes == null) _snowfall!.Multimesh = _flakes = MakePool(false);
        if (_embers>0 && _coals==null) {
            using var hot=new StandardMaterial3D { ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo=true };
            using var shard=new SphereMesh { Radius=.5f, Height=1, RadialSegments=5, Rings=1, Material=hot };
            _cinders!.Multimesh=_coals=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D, UseColors=true, Mesh=shard, InstanceCount=14, CustomAabb=new Aabb(new(-1.22f,0,-.49f),new(2.44f,1.85f,.98f)) };
        }
        if(_coals!=null) _coals.VisibleInstanceCount=_embers;
        _cinders!.Visible=_embers>0;
        if (_plates != null) _plates.VisibleInstanceCount = _slivers * Shell.Length;
        if (_flakes != null) _flakes.VisibleInstanceCount = _snow;
        _swarm!.Visible = _slivers > 0;
        _snowfall!.Visible = _snow > 0;
        Pose();
        RefreshProcessing();
    }

    private void RefreshProcessing() => SetProcess(_ready && !_reduced && (_slivers + _snow + _embers > 0) && IsVisibleInTree());

    public override void _Notification(int what)
    {
        if (_ready && what == NotificationVisibilityChanged) RefreshProcessing();
    }

    public override void _Process(double delta)
    {
        _clock += delta;
        Pose();
    }

    private void Pose()
    {
        // A narrow ellipse along the lip. Follow its tangent, not a fixed facing; keep a
        // phase gap between followers even when a fresh snapshot changes the visible count.
        for (int i = 0; i < _slivers; i++)
        {
            float a = (float)((_start + _clock * .30 + i * 2.40) % Math.Tau);
            float s = MathF.Sin(a), c = MathF.Cos(a);
            float wave = (float)((_clock * 5.2 + i * 1.7 + _start) % Math.Tau);
            var origin = new Vector3(.91f * c, .002f, .268f + .039f * s);
            float yaw = MathF.Atan2(-.039f * c, -.91f * s) + .045f * MathF.Sin(wave);
            var pose = new Transform3D(new Basis(Vector3.Up, yaw).Scaled(Vector3.One * _sizes[i]), origin);
            for (int j = 0; j < Shell.Length; j++)
            {
                var part = Shell[j];
                var local = part.Rest;
                if (part.Flex > 0)
                    local.Origin.Z += .014f * part.Flex * MathF.Sin(wave - 1.4f * part.Flex);
                _plates!.SetInstanceTransform(i * Shell.Length + j, pose * local);
            }
        }
        for (int i=0; i<_embers && Vent is { } mouth; i++) {
            var g=_grains[i];
            float age=(float)((g.Phase+_clock*(.32+g.Rate*.47))%1.0);
            float curl=MathF.Tau*(age+g.Phase);
            var pos=mouth+new Vector3(.045f*g.X+age*(.19f+.14f*MathF.Sin(curl)),.055f+age*(.73f+.25f*g.Phase),.08f*MathF.Sin(curl*.5f+i)*age);
            float size=(.026f+g.Size)*Math.Clamp(9f*Math.Min(age,1-age),.008f,1f);
            _coals!.SetInstanceTransform(i,new(new Basis(Vector3.Forward,.3f*MathF.Sin(curl)).Scaled(Vector3.One*size)*Basis.FromScale(new(.75f,1.42f,.64f)),pos));
            _coals.SetInstanceColor(i,new Color(1.7f-.96f*age,.48f*(1-age)*(1-age)+.028f,.011f));
        }
        for (int i = 0; i < _snow; i++)
        {
            var g = _grains[i];
            float fall = (float)((g.Phase + _clock * g.Rate) % 1.0);
            float angle = MathF.Tau * (fall + g.Phase);
            var position = new Vector3(g.X + .069f * MathF.Sin(angle), .018f + .84f * (1 - fall),
                g.Z + .041f * MathF.Cos(angle));
            // Grow in at the top, shrink into the stone; wrapping never flashes a full grain.
            float size = g.Size * Math.Clamp(10f * Math.Min(fall, 1f - fall), .02f, 1f);
            _flakes!.SetInstanceTransform(i, new(Basis.FromScale(new(size, size * 1.24f, size)), position));
        }
    }

    public override void _ExitTree()
    {
        _ready = false;
        SetProcess(false);
        if (_swarm != null) _swarm.Multimesh = null;
        if (_snowfall != null) _snowfall.Multimesh = null;
        if (_cinders != null) _cinders.Multimesh = null;
        _coals?.Dispose(); _coals=null;
        _plates?.Dispose(); _plates = null;
        _flakes?.Dispose(); _flakes = null;
        RequestReady(); // A detached patch may be reattached with its existing children.
    }
}
