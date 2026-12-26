// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Persistent outlines for exactly the supplied field slots, including empty ones.</summary>
public partial class FieldSlots3D : Node3D
{
    private readonly Dictionary<ZoneId, Node3D> _slots = new();
    private BoxMesh _mesh = null!;
    private StandardMaterial3D _monster = null!, _spell = null!;
    public IReadOnlyDictionary<ZoneId, Node3D> Slots => _slots;

    public override void _Ready()
    {
        _mesh = new BoxMesh { Size = Vector3.One };
        _monster = new StandardMaterial3D { Metallic = .3f, Roughness = .6f, EmissionEnabled = true, EmissionEnergyMultiplier = .22f };
        _spell = (StandardMaterial3D)_monster.Duplicate();
    }

    public void Apply(IReadOnlyList<DuelFieldSlot> slots, MatchPresentationProfile profile)
    {
        _monster.AlbedoColor = new Color(profile.Accent).Darkened(.45f); _monster.Emission = new Color(profile.Accent);
        _spell.AlbedoColor = new Color(profile.Secondary).Darkened(.45f); _spell.Emission = new Color(profile.Secondary);
        foreach (var id in _slots.Keys.Where(id => !slots.Any(s => s.Id == id)).ToArray())
        { var old = _slots[id]; RemoveChild(old); old.QueueFree(); _slots.Remove(id); }
        foreach (var slot in slots)
        {
            if (!_slots.TryGetValue(slot.Id, out var node))
            {
                node = new Node3D { Name = "Slot_" + slot.Id.Kind + "_" + (slot.Id.Owner?.Value.ToString() ?? "shared") + "_" + slot.Id.Slot };
                AddChild(node); _slots.Add(slot.Id, node);
                var material = slot.Id.Kind == ZoneKind.SpellTrapZone ? _spell : _monster;
                foreach (var sign in new[] { -1, 1 })
                {
                    node.AddChild(new MeshInstance3D { Mesh = _mesh, MaterialOverride = material,
                        Position = new Vector3(sign * .95f, 0, 0), Scale = new Vector3(.025f, .025f, 1.65f) });
                    node.AddChild(new MeshInstance3D { Mesh = _mesh, MaterialOverride = material,
                        Position = new Vector3(0, 0, sign * .825f), Scale = new Vector3(1.9f, .025f, .025f) });
                }
            }
            node.Position = new Vector3(slot.Position.X, .035f, slot.Position.Y);
        }
    }

    public override void _ExitTree() { _mesh?.Dispose(); _monster?.Dispose(); _spell?.Dispose(); }
}
