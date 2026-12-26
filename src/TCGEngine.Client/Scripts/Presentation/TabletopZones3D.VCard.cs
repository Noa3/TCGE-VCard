// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The VCard piles as part of the set: the deck stands in a flight case with an LED meter of its count, the discard
/// lies on a low tray, both in the seat's colour, and the hidden cards show the VCard back in that colour.
/// </summary>
/// <remarks>
/// Only the presentation changes: the pile keeps its node, its stack, its face actor and its caption with the count
/// (<c>MatchScreen.Zones</c>), so everything that reads a pile reads a VCard pile the same way. The meter shows the
/// public count, nothing else. The stone pedestal other tables use is hidden on a VCard table, not removed, so a pile
/// that outlives a change of table shows the right stand. A player's own published card back still wins on the deck.
/// </remarks>
public partial class TabletopZones3D
{
    /// <summary>The node name of a VCard pile's stand, for checks.</summary>
    public const string VCardStandName = "VCardStand";

    /// <summary>The count a full meter stands for: a VCard deck (rule 5.1.0.1: exactly 50 cards).</summary>
    public const int VCardMeterFull = 50;

    private BoxMesh? _vcardBox;
    private ShaderMaterial? _vcardMeter;
    private readonly Dictionary<string, StandardMaterial3D> _vcardMaterials = new();

    private void ApplyVCardPile(TabletopZone zone, Node3D pile, CardActor3D face, MatchPresentationProfile? presentation)
    {
        var vcard = presentation == MatchPresentationProfile.VCard;
        var stand = pile.GetNodeOrNull<Node3D>(VCardStandName);
        if (pile.GetNodeOrNull<Node3D>("ObsidianPedestal") is { } pedestal) pedestal.Visible = !vcard;
        // The Library's pad was hidden for its pedestal already; the other piles' pads give way to the tray.
        if (zone.Id.Kind != ZoneKind.Library) pile.GetNode<Node3D>("Pad").Visible = !vcard;
        if (!vcard) { if (stand is not null) stand.Visible = false; return; }

        // The layout puts the viewer's piles at yaw 0 and the opponent's turned round (TabletopZoneLayout).
        var near = Mathf.Abs(Mathf.AngleDifference(zone.Yaw, 0)) < .1f;
        var tone = near ? VCardStageStyle.Backstage : VCardStageStyle.Live;
        if (stand is null)
        {
            stand = zone.Id.Kind == ZoneKind.Library ? BuildVCardCase(tone) : BuildVCardTray(tone);
            pile.AddChild(stand);
        }
        stand.Visible = true;
        if (stand.GetNodeOrNull<GeometryInstance3D>("Meter") is { } meter)
            meter.SetInstanceShaderParameter("fill", Mathf.Clamp(zone.Count / (float)VCardMeterFull, 0, 1));
        // The deck's published back (the player's own choice) stays; otherwise the VCard back in the seat's colour.
        face.SetPublicBackTexture(VCardPileBack(zone.Id, pile));
    }

    /// <summary>The back a VCard pile shows (the published one first), or null when the pile is not on a VCard table.</summary>
    private Texture2D? VCardPileBack(ZoneId id, Node3D pile)
    {
        if (pile.GetNodeOrNull<Node3D>(VCardStandName) is not { Visible: true }) return null;
        // PublicBackTexture is null while the player turned published backs off (OpponentHands3D.SetShowCustomBacks).
        var published = id.Kind == ZoneKind.Library && id.Owner is { } owner ? _backSource?.PublicBackTexture(owner) : null;
        var near = Mathf.Abs(Mathf.AngleDifference(pile.Rotation.Y, 0)) < .1f;
        return CardBackSelection.Choose(published, true, VCardCardBack.Texture(CardBackSelection.VCardSeatTone("vcard", near)!.Value));
    }

    /// <summary>The deck's flight case: a dark case as high as the stone pedestal, silver corners, an LED meter in front.</summary>
    private Node3D BuildVCardCase(Color tone)
    {
        var stand = new Node3D { Name = VCardStandName };
        var box = _vcardBox ??= new BoxMesh { Size = Vector3.One };
        stand.AddChild(new MeshInstance3D { Name = "Case", Mesh = box, MaterialOverride = VCardMaterial("case", tone),
            Position = new Vector3(0, .115f, 0), Scale = new Vector3(1.66f, .23f, 2.18f) });
        stand.AddChild(new MeshInstance3D { Name = "Lid", Mesh = box, MaterialOverride = VCardMaterial("edge", tone),
            Position = new Vector3(0, .231f, 0), Scale = new Vector3(1.5f, .004f, 2.02f) });
        foreach (var sx in new[] { -1f, 1f })
        foreach (var sz in new[] { -1f, 1f })
            stand.AddChild(new MeshInstance3D { Mesh = box, MaterialOverride = VCardMaterial("silver", tone),
                Position = new Vector3(sx * .78f, .118f, sz * 1.04f), Scale = new Vector3(.14f, .244f, .14f) });
        stand.AddChild(VCardMeter(new Vector3(0, .15f, 1.095f), new Vector3(1.3f, .06f, .02f), tone));
        return stand;
    }

    /// <summary>The discard's tray: a low plate with an LED line round it and the meter along its front.</summary>
    private Node3D BuildVCardTray(Color tone)
    {
        var stand = new Node3D { Name = VCardStandName };
        var box = _vcardBox ??= new BoxMesh { Size = Vector3.One };
        stand.AddChild(new MeshInstance3D { Name = "Tray", Mesh = box, MaterialOverride = VCardMaterial("case", tone),
            Position = new Vector3(0, .02f, 0), Scale = new Vector3(1.62f, .04f, 2.14f) });
        foreach (var sign in new[] { -1f, 1f })
        {
            stand.AddChild(new MeshInstance3D { Mesh = box, MaterialOverride = VCardMaterial("edge", tone),
                Position = new Vector3(sign * .78f, .042f, 0), Scale = new Vector3(.025f, .006f, 2.0f) });
            stand.AddChild(new MeshInstance3D { Mesh = box, MaterialOverride = VCardMaterial("edge", tone),
                Position = new Vector3(0, .042f, sign * 1.04f), Scale = new Vector3(1.5f, .006f, .025f) });
        }
        stand.AddChild(VCardMeter(new Vector3(0, .02f, 1.085f), new Vector3(1.3f, .03f, .02f), tone));
        return stand;
    }

    private MeshInstance3D VCardMeter(Vector3 position, Vector3 scale, Color tone)
    {
        _vcardMeter ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/vcard-pile-meter.gdshader") };
        var meter = new MeshInstance3D { Name = "Meter", Mesh = _vcardBox, MaterialOverride = _vcardMeter,
            Position = position, Scale = scale, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        meter.SetInstanceShaderParameter("tone", tone);
        return meter;
    }

    private StandardMaterial3D VCardMaterial(string role, Color tone)
    {
        var key = role + tone.ToHtml();
        if (_vcardMaterials.TryGetValue(key, out var made)) return made;
        made = role switch
        {
            "case" => new StandardMaterial3D { AlbedoColor = new Color("0b1522"), Metallic = .55f, Roughness = .45f },
            "silver" => new StandardMaterial3D { AlbedoColor = VCardStageStyle.Silver.Darkened(.35f), Metallic = .9f, Roughness = .3f },
            _ => new StandardMaterial3D { AlbedoColor = tone, EmissionEnabled = true, Emission = tone, EmissionEnergyMultiplier = 1.1f,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
        };
        _vcardMaterials[key] = made;
        return made;
    }

    private void DisposeVCardPiles()
    {
        foreach (var material in _vcardMaterials.Values) material.Dispose();
        _vcardMaterials.Clear();
        _vcardMeter?.Dispose(); _vcardMeter = null;
        _vcardBox?.Dispose(); _vcardBox = null;
    }
}
