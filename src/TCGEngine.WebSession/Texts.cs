// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using TCGEngine.Client.Localization;
using TCGEngine.Games.VCard;

namespace TCGEngine.Web;

/// <summary>The words of the page that come from the core: UI catalogue, server prose catalogue, lesson texts.</summary>
public sealed class Texts(string locale)
{
    private static readonly Lazy<IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> Ui = new(UiCatalogue.Load);
    public string Locale { get; } = UiCatalogue.NormalizeLocale(locale);

    /// <summary>A UI catalogue text, or null when the key is unknown (never the key itself).</summary>
    public string? Find(string key, params object[] args)
    {
        if (!Ui.Value[Locale].TryGetValue(key, out var text) && !Ui.Value["en"].TryGetValue(key, out text)) return null;
        return args.Length == 0 ? text : string.Format(CultureInfo.InvariantCulture, text, args);
    }

    public string Text(string key, params object[] args) => Find(key, args) ?? "";

    /// <summary>Server prose (a prompt, a label, a log line) in the reader's language, as received when there is no translation.</summary>
    public string Server(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        using (ServerTextLocalization.Use(Locale)) return ServerTextLocalization.Localize(text);
    }

    public string Lesson(string id) => VCardTutorialText.Text(id, Locale) ?? VCardTutorialText.Text(id) ?? "";

    public Func<string, object[], string> Func => (key, args) => Text(key, args);

    public string PhaseName(string phase) => phase switch
    {
        "Start of Turn" => Text("match.turn.phase.vcard_start"),
        "Draw" => Text("match.turn.phase.vcard_draw"),
        "Main" => Text("match.turn.phase.vcard_main"),
        "Turn End" => Text("match.turn.phase.vcard_end"),
        "Reveal" => Text("match.turn.phase.vcard_reveal"),
        "Setup" => Text("match.turn.phase.vcard_setup"),
        _ => Server(phase),
    };

    public string You => Text("lesson.vcard.you");
    /// <summary>The player in the match log, whose sentences speak of him like of anybody else ("Player wins the coin flip").</summary>
    public string Player => Locale switch { "de" => "Spieler", "es" => "Jugador", "ja" => "プレイヤー", "zh_CN" => "玩家", _ => "Player" };
    public string Bot => Locale switch { "de" => "Bot", "es" => "Bot", "ja" => "ボット", "zh_CN" => "机器人", _ => "Bot" };
}
