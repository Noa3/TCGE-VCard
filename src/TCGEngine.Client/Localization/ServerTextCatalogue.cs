// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TCGEngine.Client.Localization;

/// <summary>
/// Translations of the prose the server and the rules modules send (refusals, prompts, options, action labels,
/// notices, loss reasons), keyed by the module's own template in .NET composite format: <c>Cast {0}</c>,
/// <c>{0} cannot attack this turn.</c>. One flat JSON object per language, the same template set in all five.
/// </summary>
/// <remarks>
/// <para>
/// <b>Matching.</b> A received text is looked up exactly first; otherwise every template with placeholders that
/// could fit (same literal start or end) is tried as an anchored pattern, the most specific first (most literal
/// characters, then fewest placeholders). The captured values - card names, player names, numbers, mana symbols -
/// are put into the translation unchanged. A sentence that is itself a known complete text (a nested refusal) is
/// translated as well; anything else in a placeholder never is, so a card that happens to be called like a menu
/// entry keeps its printed name.
/// </para>
/// <para>
/// <b>Unknown text stays as received.</b> A text without a template, or a template without a translation for the
/// reader's language, is shown exactly as the server sent it. English stays on the wire as the fallback.
/// </para>
/// <para>Godot-free, so the client tests load it from the same embedded resources the client does.</para>
/// </remarks>
public sealed class ServerTextCatalogue
{
    public static IReadOnlyList<string> Locales => UiCatalogue.Locales;

    private static readonly Lazy<ServerTextCatalogue> SharedInstance = new(Load, LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>The catalogue embedded in this assembly, loaded once.</summary>
    public static ServerTextCatalogue Shared => SharedInstance.Value;

    private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> _translations;
    private readonly Dictionary<string, ServerTextTemplate> _exact = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<ServerTextTemplate>> _byPrefix = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<ServerTextTemplate>> _bySuffix = new(StringComparer.Ordinal);
    private readonly List<ServerTextTemplate> _floating = new();
    private readonly ConcurrentDictionary<string, ServerTextMatch?> _matches = new(StringComparer.Ordinal);
    private const int AnchorLength = 3;
    private const int CacheLimit = 20_000;

    private ServerTextCatalogue(IEnumerable<string> templates, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> translations)
    {
        _translations = translations;
        foreach (var key in templates.Distinct(StringComparer.Ordinal))
        {
            var template = ServerTextTemplate.Parse(key);
            Templates.Add(template);
            if (template.Placeholders.Count == 0) { _exact[template.Literal] = template; continue; }
            if (template.Prefix.Length > 0) Bucket(_byPrefix, Anchor(template.Prefix, fromStart: true)).Add(template);
            else if (template.Suffix.Length > 0) Bucket(_bySuffix, Anchor(template.Suffix, fromStart: false)).Add(template);
            else _floating.Add(template);
        }
        foreach (var list in _byPrefix.Values.Concat(_bySuffix.Values).Append(_floating)) list.Sort(ServerTextTemplate.MostSpecificFirst);
    }

    /// <summary>
    /// Every template the generator found (<c>server-texts.templates.json</c>), translated or not: a text is matched
    /// against all of them, so an untranslated, more specific template keeps its text English instead of letting a
    /// shorter translated one reword it half.
    /// </summary>
    public List<ServerTextTemplate> Templates { get; } = new();

    public int Count => Templates.Count;

    /// <summary>The templates with a translation into every language.</summary>
    public int TranslatedCount => _translations["en"].Count;

    public bool IsTranslated(string template) => _translations["en"].ContainsKey(template);

    public IReadOnlyDictionary<string, string> Translations(string locale) => _translations[UiCatalogue.NormalizeLocale(locale)];

    private static List<ServerTextTemplate> Bucket(Dictionary<string, List<ServerTextTemplate>> buckets, string key)
    {
        if (!buckets.TryGetValue(key, out var list)) buckets[key] = list = new List<ServerTextTemplate>();
        return list;
    }

    private static string Anchor(string literal, bool fromStart) =>
        literal.Length <= AnchorLength ? literal : fromStart ? literal[..AnchorLength] : literal[^AnchorLength..];

    // ------------------------------------------------------------------ loading

    public const string TemplatesResource = "TCGEngine.Client.Localization.server-texts.templates.json";

    public static ServerTextCatalogue Load()
    {
        var assembly = typeof(ServerTextCatalogue).Assembly;
        var catalogues = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);
        foreach (var locale in Locales)
        {
            using var stream = assembly.GetManifestResourceStream($"TCGEngine.Client.Localization.server-texts.{locale}.json")
                ?? throw new InvalidOperationException($"Server text catalogue is not embedded: {locale}");
            catalogues[locale] = JsonSerializer.Deserialize<Dictionary<string, string>>(stream)
                ?? throw new InvalidOperationException($"Server text catalogue is empty: {locale}");
        }
        using var list = assembly.GetManifestResourceStream(TemplatesResource)
            ?? throw new InvalidOperationException("Server text template list is not embedded.");
        return FromCatalogues(catalogues, ReadTemplates(list));
    }

    /// <summary>The template texts of a generated list (<c>{"templates":[{"template":"..."}]}</c>).</summary>
    public static IReadOnlyList<string> ReadTemplates(Stream json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetProperty("templates").EnumerateArray()
            .Select(entry => entry.GetProperty("template").GetString() ?? string.Empty).ToArray();
    }

    /// <summary>Validates the five catalogues and builds the matcher; throws on any inconsistency.</summary>
    /// <param name="templates">Every known template; null takes the translated ones only.</param>
    public static ServerTextCatalogue FromCatalogues(IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> catalogues,
        IEnumerable<string>? templates = null)
    {
        var problems = Problems(catalogues);
        var known = templates?.ToHashSet(StringComparer.Ordinal);
        if (known is not null && catalogues.TryGetValue("en", out var english))
            problems.AddRange(english.Keys.Where(key => !known.Contains(key)).Select(key => $"\"{key}\" is translated but no longer generated"));
        if (problems.Count > 0) throw new InvalidOperationException("Server text catalogue is inconsistent:\n" + string.Join("\n", problems.Take(20)));
        var copy = catalogues.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        return new ServerTextCatalogue((IEnumerable<string>?)known ?? copy["en"].Keys, copy);
    }

    /// <summary>Every consistency problem: missing language, differing template sets, empty values, placeholders that differ.</summary>
    public static List<string> Problems(IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> catalogues)
    {
        var problems = new List<string>();
        foreach (var locale in Locales)
            if (!catalogues.ContainsKey(locale)) problems.Add($"missing language {locale}");
        if (problems.Count > 0) return problems;
        var keys = catalogues["en"].Keys.ToHashSet(StringComparer.Ordinal);
        foreach (var locale in Locales)
        {
            var catalogue = catalogues[locale];
            foreach (var missing in keys.Where(key => !catalogue.ContainsKey(key))) problems.Add($"{locale}: no translation of \"{missing}\"");
            foreach (var extra in catalogue.Keys.Where(key => !keys.Contains(key))) problems.Add($"{locale}: \"{extra}\" is not in the English catalogue");
            foreach (var (key, value) in catalogue)
            {
                if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value)) { problems.Add($"{locale}: empty entry for \"{key}\""); continue; }
                if (!ServerTextTemplate.TryPlaceholders(key, out var expected)) { problems.Add($"\"{key}\" is no valid template"); continue; }
                if (!ServerTextTemplate.TryPlaceholders(value, out var actual)) { problems.Add($"{locale}: \"{value}\" is no valid format"); continue; }
                if (!expected.SetEquals(actual)) problems.Add($"{locale}: placeholders of \"{key}\" differ in \"{value}\"");
            }
        }
        return problems;
    }

    // ------------------------------------------------------------------ matching

    /// <summary>The template a received text was made from, with the values it was filled with; null when none fits.</summary>
    public ServerTextMatch? Match(string text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        if (_matches.TryGetValue(text, out var cached)) return cached;
        var match = FindMatch(text);
        if (_matches.Count >= CacheLimit) _matches.Clear();
        _matches[text] = match;
        return match;
    }

    private ServerTextMatch? FindMatch(string text)
    {
        if (_exact.TryGetValue(text, out var exact)) return new ServerTextMatch(exact, Array.Empty<string>());
        ServerTextTemplate? best = null;
        string[]? bestArguments = null;
        void Try(IEnumerable<ServerTextTemplate> candidates)
        {
            foreach (var candidate in candidates)
            {
                if (best is not null && ServerTextTemplate.MostSpecificFirst(candidate, best) >= 0) return; // sorted: nothing better follows
                if (candidate.TryMatch(text, out var arguments)) { best = candidate; bestArguments = arguments; return; }
            }
        }
        for (var length = 1; length <= AnchorLength && length <= text.Length; length++)
        {
            if (_byPrefix.TryGetValue(text[..length], out var starting)) Try(starting);
            if (_bySuffix.TryGetValue(text[^length..], out var ending)) Try(ending);
        }
        Try(_floating);
        return best is null ? null : new ServerTextMatch(best, bestArguments!);
    }

    // ------------------------------------------------------------------ translating

    /// <summary>The text in <paramref name="locale"/>; the received text when no template or translation fits.</summary>
    /// <param name="allowExact">False where the text may be a printed card name: only templates with placeholders apply then.</param>
    public string Translate(string text, string locale, bool allowExact = true) =>
        (allowExact || Match(text) is { Template.Placeholders.Count: > 0 }) && TryTranslate(text, locale, out var translated) ? translated : text;

    public bool TryTranslate(string text, string locale, out string translated) => TryTranslate(text, UiCatalogue.NormalizeLocale(locale), 0, out translated);

    private bool TryTranslate(string text, string locale, int depth, out string translated)
    {
        translated = text;
        if (string.IsNullOrEmpty(text)) return false;
        var match = Match(text);
        // A server may name the card a question is about on a second line ("Pay 3", then the card's name). The question
        // is the first line; what follows is a name and stays as it is, also where a placeholder would reach across.
        var line = depth == 0 ? text.IndexOf('\n') : -1;
        if (line > 0 && (match is null || match.Arguments.Any(argument => argument.Contains('\n')))
            && TryTranslate(text[..line], locale, 1, out var question))
        {
            translated = question + text[line..];
            return true;
        }

        if (match is null || !_translations[locale].TryGetValue(match.Template.Text, out var wording)) return false;
        var arguments = new object[match.Arguments.Count];
        for (var i = 0; i < arguments.Length; i++)
        {
            var value = match.Arguments[i];
            // Only a whole known sentence is reworded (a refusal quoted inside a refusal); names and values never are.
            arguments[i] = depth < 2 && IsSentence(value) && _exact.ContainsKey(value)
                && TryTranslate(value, locale, depth + 1, out var nested) ? nested : value;
        }
        try { translated = string.Format(CultureInfo.InvariantCulture, wording, arguments); return true; }
        catch (FormatException) { translated = text; return false; }
    }

    private static bool IsSentence(string value) => value.Length > 3 && value.Contains(' ') && value[^1] is '.' or '!' or '?';
}

/// <summary>A template and the values it was filled with in one received text.</summary>
public sealed record ServerTextMatch(ServerTextTemplate Template, IReadOnlyList<string> Arguments);

/// <summary>One template in .NET composite format, parsed into literal text and placeholders.</summary>
public sealed class ServerTextTemplate
{
    private readonly List<object> _segments; // string literal or int placeholder index
    private Regex? _pattern;

    private ServerTextTemplate(string text, List<object> segments)
    {
        Text = text;
        _segments = segments;
        Placeholders = segments.OfType<int>().ToList();
        Literal = string.Concat(segments.OfType<string>());
        Prefix = segments.Count > 0 && segments[0] is string first ? first : string.Empty;
        Suffix = segments.Count > 0 && segments[^1] is string last ? last : string.Empty;
        Specificity = Literal.Count(c => !char.IsWhiteSpace(c));
    }

    public string Text { get; }
    public IReadOnlyList<int> Placeholders { get; }
    /// <summary>The literal characters, braces unescaped.</summary>
    public string Literal { get; }
    public string Prefix { get; }
    public string Suffix { get; }
    public int Specificity { get; }

    /// <summary>Most literal characters first, then fewest placeholders, then a stable order.</summary>
    public static int MostSpecificFirst(ServerTextTemplate a, ServerTextTemplate b)
    {
        var specificity = b.Specificity.CompareTo(a.Specificity);
        if (specificity != 0) return specificity;
        var holes = a.Placeholders.Count.CompareTo(b.Placeholders.Count);
        return holes != 0 ? holes : string.CompareOrdinal(a.Text, b.Text);
    }

    public static ServerTextTemplate Parse(string text)
    {
        var segments = new List<object>();
        if (!TrySegments(text, segments)) throw new FormatException("Not a composite-format template: " + text);
        return new ServerTextTemplate(text, segments);
    }

    public static bool TryPlaceholders(string format, out HashSet<int> placeholders)
    {
        var segments = new List<object>();
        placeholders = new HashSet<int>();
        if (!TrySegments(format, segments)) return false;
        foreach (var index in segments.OfType<int>()) placeholders.Add(index);
        return true;
    }

    private static bool TrySegments(string text, List<object> segments)
    {
        var literal = new StringBuilder();
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '{')
            {
                if (i + 1 < text.Length && text[i + 1] == '{') { literal.Append('{'); i++; continue; }
                var close = text.IndexOf('}', i);
                if (close < 0 || !int.TryParse(text.AsSpan(i + 1, close - i - 1), NumberStyles.None, CultureInfo.InvariantCulture, out var index)) return false;
                if (literal.Length > 0) { segments.Add(literal.ToString()); literal.Clear(); }
                segments.Add(index);
                i = close;
                continue;
            }
            if (c == '}')
            {
                if (i + 1 < text.Length && text[i + 1] == '}') { literal.Append('}'); i++; continue; }
                return false;
            }
            literal.Append(c);
        }
        if (literal.Length > 0) segments.Add(literal.ToString());
        return true;
    }

    /// <summary>The values in placeholder order when <paramref name="text"/> was made from this template.</summary>
    public bool TryMatch(string text, out string[] arguments)
    {
        arguments = Array.Empty<string>();
        if (text.Length < Literal.Length || !text.StartsWith(Prefix, StringComparison.Ordinal) || !text.EndsWith(Suffix, StringComparison.Ordinal))
            return false;
        _pattern ??= BuildPattern();
        var match = _pattern.Match(text);
        if (!match.Success) return false;
        var count = Placeholders.Count == 0 ? 0 : Placeholders.Max() + 1;
        arguments = new string[count];
        for (var i = 0; i < count; i++) arguments[i] = string.Empty;
        for (var slot = 0; slot < Placeholders.Count; slot++) arguments[Placeholders[slot]] = match.Groups["p" + slot].Value;
        return true;
    }

    private Regex BuildPattern()
    {
        var pattern = new StringBuilder("^");
        var slot = 0;
        foreach (var segment in _segments)
            pattern.Append(segment is string literal ? Regex.Escape(literal) : "(?<p" + slot++ + ">.*?)");
        pattern.Append('$');
        return new Regex(pattern.ToString(), RegexOptions.CultureInvariant | RegexOptions.Singleline);
    }
}

/// <summary>
/// The reader's language for server prose. The Godot side keeps <see cref="LocaleProvider"/> in step with the UI
/// language; tests scope a language to their own call with <see cref="Use"/> instead of changing it for everybody.
/// </summary>
public static class ServerTextLocalization
{
    private static readonly AsyncLocal<string?> Scoped = new();

    /// <summary>Where the current UI language comes from; English until the client sets it.</summary>
    public static Func<string> LocaleProvider { get; set; } = () => "en";

    public static string CurrentLocale => UiCatalogue.NormalizeLocale(Scoped.Value ?? LocaleProvider());

    /// <summary>Server prose in the reader's language, or as received when it is unknown.</summary>
    /// <param name="allowExact">False where the text may be a printed card name: then only templates with placeholders apply.</param>
    public static string Localize(string? text, bool allowExact = true) =>
        string.IsNullOrEmpty(text) ? text ?? string.Empty : IsQuotation(text) ? text
            : ServerTextCatalogue.Shared.Translate(text, CurrentLocale, allowExact);

    /// <summary>
    /// A text that is one quotation from its first to its last character is a card's printed wording: it stays as printed. A
    /// template such as "{0} and {1}" would otherwise translate a single word in the middle of it.
    /// </summary>
    private static bool IsQuotation(string text) =>
        text.Length > 2 && text[0] == '"' && text[^1] == '"' && text.IndexOf('"', 1) == text.Length - 1;

    /// <summary>Reads server prose in <paramref name="locale"/> until the returned scope is disposed (this flow only).</summary>
    public static IDisposable Use(string locale)
    {
        var previous = Scoped.Value;
        Scoped.Value = locale;
        return new Restore(previous);
    }

    private sealed class Restore(string? previous) : IDisposable
    {
        public void Dispose() => Scoped.Value = previous;
    }
}
