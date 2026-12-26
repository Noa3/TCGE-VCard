// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json;
using System.Text.RegularExpressions;

namespace TCGEngine.Tests.Shared;

/// <summary>
/// The client's UI catalogues (src/TCGEngine.Client/Localization/ui.*.json) against the code that reads them: the
/// five languages hold the same keys, none is empty, and every key the code names is there. A key is named by a
/// literal passed to <c>UiLocalization.Text</c>, by a scene's text property, or by the literal start of a key
/// built at run time (a format's name key: the start <c>lobby.format</c> and the format's id). An exported edition carries reduced
/// catalogues, so this test is what keeps a dropped key from reaching a player as its bare id.
/// </summary>
public sealed class UiCatalogueCoverageTests
{
    private static readonly string[] Locales = ["en", "de", "ja", "zh_CN", "es"];
    private static readonly Regex Key = new(@"^[a-z][a-z0-9_]*(?:\.[a-z0-9_]+)+$", RegexOptions.CultureInvariant);
    private static readonly Regex Direct = new(@"UiLocalization\.Text\(\s*""([^""\\\n]+)""", RegexOptions.CultureInvariant);
    private static readonly Regex Built = new(@"UiLocalization\.Text\(\s*\$@?""([a-z][a-z0-9_.]*[._])\{", RegexOptions.CultureInvariant);
    private static readonly Regex SceneText = new(@"^(?:text|tooltip_text|placeholder_text|title)\s*=\s*""([^""\\\n]+)""\s*$", RegexOptions.CultureInvariant | RegexOptions.Multiline);

    private static readonly Regex Literal = new(@"""([a-z][a-z0-9_]*(?:\.[a-z0-9_]+)+)""", RegexOptions.CultureInvariant);
    private static readonly Regex End = new(@"\+\s*""((?:\.[a-z0-9_]+)+)""", RegexOptions.CultureInvariant);

    private static string? ClientRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "src", "TCGEngine.Client");
            if (File.Exists(Path.Combine(candidate, "Localization", "ui.en.json"))) return candidate;
        }
        return null;
    }

    private static Dictionary<string, Dictionary<string, string>> Catalogues(string client) => Locales.ToDictionary(
        locale => locale,
        locale => JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(client, "Localization", $"ui.{locale}.json")))!);

    private static IEnumerable<(string Path, string Text)> Sources(string client, params string[] extensions) =>
        Directory.EnumerateFiles(client, "*", SearchOption.AllDirectories)
            .Where(path => extensions.Contains(Path.GetExtension(path), StringComparer.Ordinal))
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is ".godot" or "bin" or "obj"))
            .Select(path => (Path.GetRelativePath(client, path).Replace('\\', '/'), File.ReadAllText(path)));

    [Fact]
    public void TheFiveLanguagesHoldTheSameNonEmptyKeys()
    {
        if (ClientRoot() is not { } client) return; // an edition without the client carries no UI catalogue
        var catalogues = Catalogues(client);
        var english = catalogues["en"].Keys.ToHashSet(StringComparer.Ordinal);
        Assert.NotEmpty(english);
        foreach (var (locale, messages) in catalogues)
        {
            Assert.True(english.SetEquals(messages.Keys),
                $"ui.{locale}.json: missing {string.Join(", ", english.Except(messages.Keys).Take(10))}; extra {string.Join(", ", messages.Keys.Except(english).Take(10))}");
            Assert.DoesNotContain(messages, pair => string.IsNullOrWhiteSpace(pair.Value));
        }
    }

    [Fact]
    public void EveryKeyTheCodeNamesIsInEveryLanguage()
    {
        if (ClientRoot() is not { } client) return;
        var catalogues = Catalogues(client);
        var namespaces = catalogues["en"].Keys.Select(key => key.Split('.')[0]).ToHashSet(StringComparer.Ordinal);
        var missing = new List<string>();
        void Need(string key, string where)
        {
            foreach (var locale in Locales)
                if (!catalogues[locale].ContainsKey(key)) missing.Add($"{where}: {key} ({locale})");
        }

        foreach (var (path, text) in Sources(client, ".cs"))
        {
            foreach (Match found in Direct.Matches(text))
                if (Key.IsMatch(found.Groups[1].Value)) Need(found.Groups[1].Value, path);
            foreach (Match found in Built.Matches(text))
                if (!catalogues["en"].Keys.Any(key => key.StartsWith(found.Groups[1].Value, StringComparison.Ordinal)))
                    missing.Add($"{path}: no key starts with {found.Groups[1].Value}");
        }
        foreach (var (path, text) in Sources(client, ".tscn", ".tres"))
            foreach (Match found in SceneText.Matches(text))
                if (Key.IsMatch(found.Groups[1].Value) && namespaces.Contains(found.Groups[1].Value.Split('.')[0]))
                    Need(found.Groups[1].Value, path);

        Assert.True(missing.Count == 0, string.Join("\n", missing.Take(40)));
    }

    /// <summary>A screen that builds a title and a summary from one start (<c>key + ".title"</c>, <c>key + ".summary"</c>)
    /// needs both for every start: a catalogue that lost one of them shows the player its bare id.</summary>
    [Fact]
    public void KeysBuiltFromOneStartHaveAllTheirEnds()
    {
        if (ClientRoot() is not { } client) return;
        var english = Catalogues(client)["en"];
        var sources = Sources(client, ".cs").ToList();
        var starts = sources.SelectMany(source => Literal.Matches(source.Text)).Select(found => found.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
        var missing = new List<string>();
        foreach (var (path, text) in sources)
        foreach (var line in text.Split('\n'))
        {
            var ends = End.Matches(line).Select(found => found.Groups[1].Value).Distinct(StringComparer.Ordinal).ToList();
            if (ends.Count < 2) continue;
            missing.AddRange(starts.Where(start => ends.Any(end => english.ContainsKey(start + end)))
                .SelectMany(start => ends.Where(end => !english.ContainsKey(start + end)).Select(end => $"{path}: {start}{end}")));
        }
        Assert.True(missing.Count == 0, string.Join("\n", missing.Take(40)));
    }
}
