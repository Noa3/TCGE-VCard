// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Dates and numbers in the player's language, written out here. An exported game carries no culture data (Godot builds it with
/// <c>InvariantGlobalization</c>), so <c>CultureInfo.GetCultureInfo("en-US")</c> throws there and works in the editor: with one saved
/// deck the shelf of the workshop did not open and left its veil over the screen, in every package.
/// </summary>
public static class UiFormats
{
    /// <param name="locale">A locale of the client's catalogues: de, en, es, ja or zh_CN.</param>
    public static string Date(DateTime date, string locale) => date.ToString(locale switch
    {
        "de" => "dd'.'MM'.'yyyy", "es" => "d'/'M'/'yyyy", "ja" => "yyyy'/'MM'/'dd", "zh_CN" => "yyyy'/'M'/'d", _ => "MMM d, yyyy",
    }, CultureInfo.InvariantCulture);

    /// <summary>A number with two decimal places.</summary>
    public static string Decimal(double number, string locale)
    {
        var text = number.ToString("0.00", CultureInfo.InvariantCulture);
        return locale is "de" or "es" ? text.Replace('.', ',') : text;
    }
}
