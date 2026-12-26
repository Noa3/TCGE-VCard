// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Model;
using TCGEngine.Core;
using TCGEngine.Server;

namespace TCGEngine.Client.Presentation;

public partial class OpponentHands3D
{
    private readonly Dictionary<string, (ImageTexture Texture, StandardMaterial3D Material)> _customBacks = new();
    private IReadOnlyDictionary<PlayerId, CardBackView>? _backSnapshot;
    private readonly Dictionary<PlayerId, string> _backHashes = new();
    public int CustomTextureCount => _customBacks.Count;
    private bool _showCustomBacks = true;
    public event Action? PublicBacksChanged;
    public Texture2D? PublicBackTexture(PlayerId player) =>
        _showCustomBacks && _backHashes.TryGetValue(player, out var hash) ? _customBacks[hash].Texture : null;
    public void SetShowCustomBacks(bool show)
    {
        _showCustomBacks = show;
        foreach (var (player, fan) in _fans)
            foreach (var mesh in fan.GetChildren().OfType<MeshInstance3D>()) mesh.MaterialOverride = BackMaterial(player);
        PublicBacksChanged?.Invoke();
    }

    public void SetCardBacks(IReadOnlyDictionary<PlayerId, CardBackView> backs)
    {
        // Validate even a reference-equal input: callers can mutate dictionary entries or pixel arrays.
        if (backs is null || backs.Count > CardBackSnapshotPolicy.MaximumPlayers
            || backs.Any(pair => !CardBackSnapshotPolicy.IsValid(pair.Value) || pair.Key != pair.Value.Player))
            throw new ArgumentException("Invalid public card-back snapshot.", nameof(backs));
        if (ReferenceEquals(backs, _backSnapshot) && backs.Count == _backHashes.Count
            && backs.All(pair => _backHashes.TryGetValue(pair.Key, out var hash) && hash == pair.Value.Hash)) return;
        _backSnapshot = backs;
        _backHashes.Clear();
        foreach (var back in backs.Values)
        {
            _backHashes.Add(back.Player, back.Hash);
            if (_customBacks.ContainsKey(back.Hash)) continue;
            var texture = CardBackStore.Texture(back.Rgb);
            var material = (StandardMaterial3D)_material.Duplicate();
            material.AlbedoTexture = texture;
            _customBacks.Add(back.Hash, (texture, material));
        }
        foreach (var (player, fan) in _fans)
            foreach (var mesh in fan.GetChildren().OfType<MeshInstance3D>())
                mesh.MaterialOverride = BackMaterial(player);
        // Detach borrowed library bindings before retiring their shared GPU resources.
        PublicBacksChanged?.Invoke();
        foreach (var hash in _customBacks.Keys.Where(hash => !_backHashes.Values.Contains(hash)).ToArray())
        {
            var retired = _customBacks[hash];
            retired.Material.Dispose(); retired.Texture.Dispose(); _customBacks.Remove(hash);
        }
    }

    private StandardMaterial3D BackMaterial(PlayerId player) =>
        _showCustomBacks && _backHashes.TryGetValue(player, out var hash) ? _customBacks[hash].Material : _vcardBack ?? _material;

    // A stage table shows the opponent's hand with its own back in the far seat's colour; a
    // player's published back above still wins. Null on every other table, which keeps the face's own back.
    private StandardMaterial3D? _vcardBack;
    private StandardMaterial3D? _vcardBackMade;

    /// <summary>True while the hand shows the stage back (no published back of the player in the way), for checks.</summary>
    public bool ShowsVCardBack(PlayerId player) => BackMaterial(player) is { } material && ReferenceEquals(material, _vcardBack);

    private void SetVCardBacks(bool stage)
    {
        if (stage && _vcardBackMade is null)
        {
            _vcardBackMade = (StandardMaterial3D)_material.Duplicate();
            _vcardBackMade.AlbedoTexture = VCardCardBack.ForSeat(false);
        }
        var wanted = stage ? _vcardBackMade : null;
        if (ReferenceEquals(wanted, _vcardBack)) return;
        _vcardBack = wanted;
        foreach (var (player, fan) in _fans)
            foreach (var mesh in fan.GetChildren().OfType<MeshInstance3D>()) mesh.MaterialOverride = BackMaterial(player);
    }

    private void DisposeCardBacks()
    {
        _backHashes.Clear();
        PublicBacksChanged?.Invoke();
        foreach (var back in _customBacks.Values) { back.Material.Dispose(); back.Texture.Dispose(); }
        _customBacks.Clear(); _backHashes.Clear(); _backSnapshot = null;
        // The stage back's texture is shared and stays; only this hand's material goes.
        _vcardBack = null; _vcardBackMade?.Dispose(); _vcardBackMade = null;
    }
}
