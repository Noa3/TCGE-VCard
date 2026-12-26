// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json;
using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>Pictures of the cost symbols a game ships, shared while live card faces or action rails hold leases.
/// A game without such pictures has none: every symbol then reads as unknown and is drawn as text.</summary>
internal static partial class ManaSymbolAssets
{
    private static readonly Dictionary<string, Texture2D> Textures = new(StringComparer.Ordinal);
    private static Dictionary<string, string>? _paths;
    private static string _folder = "";
    private static int _users;

    // The game that ships cost symbol pictures names its embedded index (symbol -> file) and the picture folder.
    static partial void SymbolSource(ref string? resource, ref string? folder);

    internal static void Acquire() => _users++;
    internal static Texture2D? Get(string symbol)
    {
        if (_paths is null)
        {
            string? resource = null, folder = null;
            SymbolSource(ref resource, ref folder);
            if (resource is null || folder is null) _paths = new(StringComparer.Ordinal);
            else
            {
                using var stream = typeof(ManaSymbolAssets).Assembly.GetManifestResourceStream(resource)
                    ?? throw new InvalidOperationException("Bundled cost symbol index is missing.");
                using var document = JsonDocument.Parse(stream);
                _paths = document.RootElement.EnumerateArray().ToDictionary(r => r.GetProperty("symbol").GetString()!, r => r.GetProperty("file").GetString()!, StringComparer.Ordinal);
                _folder = folder;
            }
        }
        if (!_paths.TryGetValue(symbol, out var file)) return null;
        if (!Textures.TryGetValue(symbol, out var texture))
            Textures[symbol] = texture = GD.Load<Texture2D>(_folder + file);
        return texture;
    }
    internal static void Release()
    {
        if (--_users != 0) return;
        foreach (var texture in Textures.Values) texture.Dispose();
        Textures.Clear();
    }
}
