// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class ArenaTable
{
    private readonly List<(MeshInstance3D Mesh,ShaderMaterial Finish)> _cutBanks = [];
    private (Vector4 Near,Vector4 Far,Vector2 Heights,Vector3 Eye)? _revealState;

    private void InitializeBankCuts()
    {
        var stone = GD.Load<Shader>("res://Shaders/seat-bank.gdshader");
        var leaves = GD.Load<Shader>("res://Shaders/seat-ferns.gdshader");
        foreach (var part in GetNode("Dressing").FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>())
        {
            if (part.Name == "Water") continue; // water retains its animated canal shader
            if (part.Name == "DressedStone")
            {
                // Socket cuts are per table; share textures, not their mutable material.
                var masonry = ResourceLoader.Load<ShaderMaterial>("res://Assets/Environment/Stone/canal-ashlar.tres", cacheMode: ResourceLoader.CacheMode.Ignore);
                _cutBanks.Add((part,masonry));
                continue;
            }
            var source = (StandardMaterial3D)part.Mesh.SurfaceGetMaterial(0);
            var finish = new ShaderMaterial { Shader = source.CullMode==BaseMaterial3D.CullModeEnum.Disabled ? leaves : stone };
            using var pigment = (Variant)source.AlbedoTexture;
            finish.SetShaderParameter("pigment_map",pigment);
            finish.SetShaderParameter("pigment",source.AlbedoColor);
            finish.SetShaderParameter("metallic",source.Metallic);
            finish.SetShaderParameter("roughness",source.Roughness);
            if (source.NormalEnabled && source.NormalTexture is {} map)
            {
                using var normal=(Variant)map;
                finish.SetShaderParameter("grain_map",normal);
                finish.SetShaderParameter("grain",source.NormalScale);
            }
            _cutBanks.Add((part,finish));
        }
    }

    public void SetStoneSockets(Vector4[] sockets,Vector2 heights,Vector3 eye)
    {
        if (!_stone) return;
        var state=(sockets[0],sockets[1],heights,eye);
        if (_revealState==state) return;
        _revealState=state;
        _surface.SetShaderParameter("stone_sockets",sockets);
        bool active=sockets[0].Z>0 || sockets[1].Z>0;
        foreach(var (mesh,finish) in _cutBanks)
        {
            if(active) Update(finish);
            mesh.MaterialOverride=active ? finish : null;
        }
        Update(_water);
        void Update(ShaderMaterial m)
        {
            m.SetShaderParameter("near_reveal",sockets[0]); m.SetShaderParameter("far_reveal",sockets[1]);
            m.SetShaderParameter("reveal_height",heights); m.SetShaderParameter("reveal_eye",eye);
        }
    }

    private void ReleaseBankCuts()
    {
        foreach(var (mesh,finish) in _cutBanks) { if(IsInstanceValid(mesh)) mesh.MaterialOverride=null; finish.Dispose(); }
        _cutBanks.Clear();
    }
}
