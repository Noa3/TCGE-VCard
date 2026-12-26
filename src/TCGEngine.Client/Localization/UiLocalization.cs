// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Presentation;

namespace TCGEngine.Client.Localization;

/// <summary>Registers embedded catalogues with Godot's native translation system before any UI is created.</summary>
public static class UiLocalization
{
    private static bool _initialized;

    /// <summary>
    /// Captions that name the application itself ({0}): the edition's <see cref="ClientEdition.ApplicationName"/> is put in
    /// when the catalogue is registered, so controls that translate their key show it like any other caption.
    /// </summary>
    internal static readonly HashSet<string> ApplicationNameKeys = new(StringComparer.Ordinal)
    {
        "hosting.setup.title", "hosting.ready.title", "login.preset_tcgengine", "room.heading.eyebrow",
    };

    public static void Initialize(string language)
    {
        if (!_initialized)
        {
            foreach (var (locale, messages) in UiCatalogue.Load())
            {
                // With TCG_UI_KEY_LOG set, the catalogue also writes down every key asked for (UiKeyLog).
                var log = UiKeyLog.Path is null ? null : new UiKeyLog { Locale = locale };
                var translation = log ?? new Translation { Locale = locale };
                foreach (var (key, text) in messages)
                {
                    var shown = ApplicationNameKeys.Contains(key) ? text.Replace("{0}", ClientEdition.ApplicationName) : text;
                    if (log is not null) log.Put(key, shown); else translation.AddMessage(key, shown);
                }
                TranslationServer.AddTranslation(translation);
            }
            _initialized = true;
            // Server and rules-module prose follows the UI language (server-texts.*.json, embedded like ui.*.json).
            ServerTextLocalization.LocaleProvider = () => UiCatalogue.NormalizeLocale(TranslationServer.GetLocale());
        }
        TranslationServer.SetLocale(UiCatalogue.NormalizeLocale(language == "auto" ? OS.GetLocale() : language));
    }

    public static string Text(string key, params object[] arguments)
    {
        var text = TranslationServer.Translate(key).ToString();
        return arguments.Length == 0 ? text : string.Format(System.Globalization.CultureInfo.InvariantCulture, text, arguments);
    }

    public static OptionButton LanguageChoice()
    {
        var choice = FrontendStyle.Choice("InterfaceLanguage");
        foreach (var name in UiCatalogue.NativeNames) choice.AddItem(name);
        var current = UiCatalogue.NormalizeLocale(TranslationServer.GetLocale());
        choice.Select(UiCatalogue.Locales.ToList().IndexOf(current));
        choice.ItemSelected += index =>
        {
            if (index < 0 || index >= UiCatalogue.Locales.Count) return;
            var locale = UiCatalogue.Locales[(int)index];
            var error = (ClientPreferences.Load() with { Language = locale }).Save();
            if (error != Error.Ok) GD.PushWarning("UI language could not be saved: " + error);
            TranslationServer.SetLocale(locale);
        };
        return choice;
    }
}
