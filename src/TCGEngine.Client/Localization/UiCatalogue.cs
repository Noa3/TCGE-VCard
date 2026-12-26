// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json;

namespace TCGEngine.Client.Localization;

/// <summary>Export-safe, complete UI catalogues. Stable keys are shared across all supported languages.</summary>
public static class UiCatalogue
{
    public static IReadOnlyList<string> Locales { get; } = Array.AsReadOnly(new[] { "en", "de", "ja", "zh_CN", "es" });
    public static IReadOnlyList<string> NativeNames { get; } = Array.AsReadOnly(new[] { "English", "Deutsch", "日本語", "简体中文", "Español" });

    public static string NormalizeLocale(string? locale)
    {
        var value = (locale ?? "").Replace('-', '_');
        if (value.Equals("zh", StringComparison.OrdinalIgnoreCase) || value.Equals("zh_CN", StringComparison.OrdinalIgnoreCase)
            || value.Equals("zh_SG", StringComparison.OrdinalIgnoreCase) || value.StartsWith("zh_Hans", StringComparison.OrdinalIgnoreCase)) return "zh_CN";
        var language = value.Split('_')[0].ToLowerInvariant();
        return language is "en" or "de" or "ja" or "es" ? language : "en";
    }

    public static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Load()
    {
        var result = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);
        HashSet<string>? keys = null;
        foreach (var locale in Locales)
        {
            using var stream = typeof(UiCatalogue).Assembly.GetManifestResourceStream($"TCGEngine.Client.Localization.ui.{locale}.json")
                ?? throw new InvalidOperationException($"UI catalogue is not embedded: {locale}");
            var messages = JsonSerializer.Deserialize<Dictionary<string, string>>(stream)
                ?? throw new InvalidOperationException($"UI catalogue is empty: {locale}");
            if (messages.Count == 0 || messages.Any(pair => string.IsNullOrWhiteSpace(pair.Key) || string.IsNullOrWhiteSpace(pair.Value)))
                throw new InvalidOperationException($"UI catalogue contains an empty key or message: {locale}");
            keys ??= messages.Keys.ToHashSet(StringComparer.Ordinal);
            if (!keys.SetEquals(messages.Keys)) throw new InvalidOperationException($"UI catalogue keys differ: {locale}");
            result.Add(locale, new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(messages));
        }
        return new System.Collections.ObjectModel.ReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>(result);
    }
}
