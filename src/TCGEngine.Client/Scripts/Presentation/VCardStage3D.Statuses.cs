// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The statuses on the VCard stage's spots, round the cards: a VTuber under Burn has flames licking outward from its card's
/// edge and a warm light on the floor, stronger for more Burn; Fracture puts glowing cracks into the spot's frame. Burn
/// flares up for a moment when it is applied and goes out in smoke when it is removed.
/// </summary>
/// <remarks>
/// <para>
/// One sign per spot, an instance of <c>Assets/VCardStage/status-sign.tscn</c> on the spot's frame; <c>vcard-status.gdshader</c>
/// draws it from finished pictures and leaves the card's own rectangle untouched. Its light reaches only
/// <see cref="WarmthLayer"/>, which the floor and the set carry and no card does, and its picture stays below the glow's
/// threshold, so a burning card looks exactly as it does without.
/// </para>
/// <para>
/// With reduced motion the flames stand as a still ember edge, without flare or smoke. At the lowest quality and on phones
/// the sheet draws one layer, and there is no light where <see cref="ClientPreferences.SteadyLights"/> says so.
/// </para>
/// </remarks>
public partial class VCardStage3D
{
    /// <summary>The render layer the warm light of a Burn reaches: the floor and the set, never a card.</summary>
    public const uint WarmthLayer = 1u << 12;

    private const float FlareSeconds = .55f, SmokeSeconds = 1.6f, WarmthEnergy = .55f;

    private static readonly StringName BurnName = "burn", FlareName = "flare", SmokeName = "smoke", FractureName = "fracture",
        CardHalfName = "card_half", ReachName = "reach", RailName = "frame_width", CheapName = "cheap", SeedName = "seed";

    private sealed class Sign
    {
        public required Node3D Root;
        public required ShaderMaterial Material;
        public required OmniLight3D Warmth;
        public StatusSign Now;
        public required MeshInstance3D Sheet;
        public Vector2 Card;
        public float Reach;
        public float Heat, Flare, Smoke, Fracture;
    }

    private readonly Dictionary<ZoneId, Sign> _signs = new();
    private PackedScene? _signScene;
    private bool _warmthLayered, _statusesHidden;
    private double _signClock;

    /// <summary>The statuses the stage shows now, for checks.</summary>
    public IReadOnlyDictionary<ZoneId, StatusSign> StatusSigns => _signs.Where(pair => pair.Value.Now.Any).ToDictionary(pair => pair.Key, pair => pair.Value.Now);

    /// <summary>Flares and smokes shown so far, for checks.</summary>
    public int StatusFlares { get; private set; }
    public int StatusSmokes { get; private set; }

    /// <summary>The warm lights that shine now, for checks.</summary>
    public int StatusLights => _signs.Values.Count(sign => sign.Warmth.Visible);

    /// <summary>For checks: the signs are drawn without their lights.</summary>
    public bool StatusLightsHidden { get; set; }

    /// <summary>For checks: the signs are not drawn, so a picture with and one without tell what they add.</summary>
    public bool StatusesHidden
    {
        get => _statusesHidden;
        set { _statusesHidden = value; foreach (var sign in _signs.Values) sign.Root.Visible = !value; ShowSigns(0); }
    }

    /// <summary>Takes the statuses of a view the screen applied; <paramref name="before"/> is the view shown before it.</summary>
    private void ApplyStatuses(PlayerView? before, PlayerView view)
    {
        ForgetLostSigns();
        var signs = StageStatusSigns.Of(view);
        foreach (var (spot, status) in signs)
            if (SignOf(spot) is { } sign) sign.Now = status;
        // Smoke keeps the way the card lay.
        foreach (var (spot, sign) in _signs) if (!signs.ContainsKey(spot)) sign.Now = sign.Now with { Burn = 0, Fracture = 0 };
        if (Moves)
            foreach (var moment in StageStatusSigns.Moments(before, view))
            {
                if (moment.Token != VCardTokens.Burn || !_signs.TryGetValue(moment.Spot, out var sign)) continue;
                if (moment.Applied) { sign.Flare = 1; StatusFlares++; }
                else { sign.Smoke = 1; StatusSmokes++; }
            }
        foreach (var sign in _signs.Values) if (!Moves) Settle(sign);
        ShowSigns(0);
    }

    /// <summary>A frame rebuilt for another card size took its sign with it.</summary>
    private void ForgetLostSigns()
    {
        foreach (var (spot, sign) in _signs.ToArray())
            if (!IsInstanceValid(sign.Root) || !_frames.TryGetValue(spot, out var frame) || sign.Root.GetParent() != frame)
            {
                if (IsInstanceValid(sign.Root)) sign.Root.QueueFree();
                _signs.Remove(spot);
            }
    }

    /// <summary>The frames changed: the signs of the shown view stand on the new ones, without a moment.</summary>
    private void ReplaceSigns()
    {
        ForgetLostSigns();
        if (_cueView is { } view) ApplyStatuses(null, view);
    }

    private Sign? SignOf(ZoneId spot)
    {
        if (_signs.TryGetValue(spot, out var known)) return known;
        if (!_frames.TryGetValue(spot, out var frame) || !_frameSizes.TryGetValue(spot, out var size)) return null;
        _signScene ??= Asset<PackedScene>("res://Assets/VCardStage/status-sign.tscn");
        var root = _signScene.Instantiate<Node3D>();
        var material = (ShaderMaterial)root.GetNode<MeshInstance3D>("Sheet").MaterialOverride;
        var active = spot.Kind == ZoneKind.ActiveSpot;
        // The card's half from its frame's (FrameSize): the live card's frame is a little larger than the card, the others more.
        var card = (size - (active ? new Vector2(.12f, .10f) : new Vector2(.34f, .34f))) / 2;
        var reach = active ? .34f : .24f;
        material.SetShaderParameter(ReachName, reach);
        material.SetShaderParameter(RailName, active ? .12f : .18f);
        material.SetShaderParameter(SeedName, ((spot.Owner?.Value ?? 0) * 5 + (int)spot.Kind * 3 + spot.Slot) * .173f % 1f);
        root.Position = Vector3.Up * .012f;
        root.Visible = !_statusesHidden;
        var warmth = root.GetNode<OmniLight3D>("Warmth");
        warmth.LightCullMask = WarmthLayer;
        frame.AddChild(root);
        if (!_warmthLayered) { LayerWarmth(this); _warmthLayered = true; }
        var sign = new Sign { Root = root, Material = material, Warmth = warmth, Sheet = root.GetNode<MeshInstance3D>("Sheet"), Card = card, Reach = reach };
        _signs.Add(spot, sign);
        return sign;
    }

    /// <summary>The floor and the set take the warm light; no card lies under the stage's node.</summary>
    private static void LayerWarmth(Node node)
    {
        if (node is MeshInstance3D mesh) mesh.Layers |= WarmthLayer;
        foreach (var child in node.GetChildren()) LayerWarmth(child);
    }

    private static void Settle(Sign sign)
    {
        sign.Flare = sign.Smoke = 0;
        sign.Heat = StageStatusSigns.Heat(sign.Now.Burn); sign.Fracture = Math.Min(sign.Now.Fracture, 2);
    }

    /// <summary>Flares, smoke and heat follow their amounts; a sign that has gone out is taken away.</summary>
    private void ShowSigns(float delta)
    {
        if (_signs.Count == 0) return;
        if (_signs.Values.Any(sign => !IsInstanceValid(sign.Root))) ForgetLostSigns();
        _signClock += delta;
        var cheap = _quality == 0 || DeviceUi.IsMobile;
        var lights = !ClientPreferences.SteadyLights && _quality > 0;
        var motion = Moves ? 1f : 0f;
        foreach (var (spot, sign) in _signs.ToArray())
        {
            var heat = StageStatusSigns.Heat(sign.Now.Burn);
            // Up at once with the flare; down slowly while the smoke rises.
            sign.Heat = delta <= 0 || heat > sign.Heat ? heat : Mathf.MoveToward(sign.Heat, heat, delta / .8f);
            sign.Fracture = delta <= 0 ? Math.Min(sign.Now.Fracture, 2) : Mathf.MoveToward(sign.Fracture, Math.Min(sign.Now.Fracture, 2), delta / .5f);
            sign.Flare = Math.Max(0, sign.Flare - delta / FlareSeconds);
            sign.Smoke = Math.Max(0, sign.Smoke - delta / SmokeSeconds);
            if (!sign.Now.Any && sign.Heat == 0 && sign.Smoke == 0 && sign.Fracture == 0)
            {
                sign.Root.GetParent()?.RemoveChild(sign.Root); sign.Root.QueueFree(); _signs.Remove(spot);
                continue;
            }
            // A card turned sideways keeps its flames along its own edge.
            var card = sign.Now.Turned ? new Vector2(sign.Card.Y, sign.Card.X) : sign.Card;
            sign.Sheet.Scale = new Vector3(card.X + sign.Reach + .05f, 1, card.Y + sign.Reach + .05f);
            sign.Material.SetShaderParameter(CardHalfName, card);
            var flare = sign.Flare * sign.Flare;
            sign.Material.SetShaderParameter(BurnName, sign.Heat);
            sign.Material.SetShaderParameter(FlareName, flare);
            sign.Material.SetShaderParameter(SmokeName, Mathf.Sin(sign.Smoke * Mathf.Pi * .5f));
            sign.Material.SetShaderParameter(FractureName, sign.Fracture);
            sign.Material.SetShaderParameter(MotionName, motion);
            sign.Material.SetShaderParameter(CheapName, cheap ? 1f : 0f);
            var glow = sign.Heat + 1.4f * flare;
            sign.Warmth.Visible = lights && glow > .01f && !StatusLightsHidden;
            if (!sign.Warmth.Visible) continue;
            // A slow, uneven flicker: two waves that never meet in step.
            var flicker = motion > 0 ? 1 + .12f * Mathf.Sin((float)_signClock * 9.1f + spot.Slot) + .07f * Mathf.Sin((float)_signClock * 23.7f) : 1;
            sign.Warmth.LightEnergy = WarmthEnergy * glow * flicker;
        }
    }

    /// <summary>After a change of quality or motion: the signs settle and take the new limits.</summary>
    private void RestyleSigns()
    {
        if (!Moves) foreach (var sign in _signs.Values) Settle(sign);
        ShowSigns(0);
    }
}
