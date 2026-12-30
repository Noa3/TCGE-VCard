// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text.Json;

namespace TCGEngine.Web;

/// <summary>The JavaScript door: every method takes and returns JSON text, and never throws into the page.</summary>
[SupportedOSPlatform("browser")]
public static partial class WebExports
{
    private static readonly WebSession Session = new();

    private static string Run(Func<string> work)
    {
        try { return work(); }
        catch (ArgumentException e) { return Error("argument", e.Message); }
        catch (InvalidOperationException e) { return Error("state", e.Message); }
        catch (Exception e) { return Error("error", e.GetType().Name + ": " + e.Message); }
    }

    private static string Error(string code, string message) => JsonSerializer.Serialize(new JsError { Code = code, Error = message }, WebJson.Default.JsError);
    private static string Json(State s) => JsonSerializer.Serialize(s, WebJson.Default.State);

    [JSExport] public static string Boot(string locale) => Run(() => JsonSerializer.Serialize(Session.Boot(locale), WebJson.Default.Info));
    [JSExport] public static string SetLocale(string locale) => Run(() => Session.Game is null ? JsonSerializer.Serialize(Session.SetLocale(locale), WebJson.Default.Info) : Json(Session.SetLocaleState(locale)));
    [JSExport] public static string Start(string request) => Run(() => Json(Session.Start(JsonSerializer.Deserialize(request, WebJson.Default.StartRequest) ?? throw new ArgumentException("no request"))));
    [JSExport] public static string Act(int index) => Run(() => Json(Session.Act(index)));
    [JSExport] public static string Answer(string askId, string optionsJson) => Run(() => Json(Session.Answer(askId, JsonSerializer.Deserialize(optionsJson, WebJson.Default.StringArray) ?? [])));
    [JSExport] public static string Step() => Run(() => Json(Session.Step()));
    [JSExport] public static string Lesson(string what) => Run(() => Json(Session.Lesson(what)));
    [JSExport] public static string Concede() => Run(() => Json(Session.Concede()));
    [JSExport] public static string Save() => Run(Session.Save);
    [JSExport] public static string Restore(string text) => Run(() => Session.Restore(text) is { } state ? Json(state) : "null");
    [JSExport] public static string Card(string definition) => Run(() => JsonSerializer.Serialize(Session.CardInfo(definition), WebJson.Default.Card));
}
