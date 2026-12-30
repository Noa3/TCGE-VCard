// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>Where a refusal of the online window belongs: beside the field the player has to change.</summary>
public enum LoginIssueField
{
    /// <summary>Not about one field; it stays in the notice under the window.</summary>
    General,
    /// <summary>The name.</summary>
    Name,
    /// <summary>The password.</summary>
    Password,
    /// <summary>The server's address or its encryption.</summary>
    Server,
}

/// <summary>Sorts the texts and catalogue keys the online window is told into the field they are about.</summary>
public static class LoginIssue
{
    /// <summary>The field a refusal is about; the text may still be a catalogue key or the server's own English.</summary>
    public static LoginIssueField FieldOf(string? text)
    {
        var key = (text ?? "").Trim();
        return key switch
        {
            "account.error.invalid_name" or "account.error.name_taken_or_invalid" or NotAllowedKey => LoginIssueField.Name,
            "account.error.bad_credentials" or "account.error.password_too_short" or "account.error.password_too_long"
                or "login.password_required" or "login.registration_password_required" => LoginIssueField.Password,
            "account.error.invalid_address" or "account.error.requires_tls" or "account.error.tls_required" or "login.invalid_address"
                or "login.transport_requires_tls" => LoginIssueField.Server,
            _ when IsAccountName(key) || IsNameInUse(key) || IsNotAllowed(key) => LoginIssueField.Name,
            _ => LoginIssueField.General,
        };
    }

    private const string NotAllowedKey = "account.error.name_not_allowed";

    private static bool IsNotAllowed(string text) => text == "That name is not allowed.";

    private static bool IsAccountName(string text) => text.Contains("belongs to an account", StringComparison.OrdinalIgnoreCase);

    private static bool IsNameInUse(string text) => text.StartsWith("The name '", StringComparison.Ordinal) && text.Contains("is in use", StringComparison.Ordinal);

    /// <summary>The catalogue key that says it in plain words when the server's own sentence is known, else the text itself.</summary>
    public static string Plain(string? text)
    {
        var key = (text ?? "").Trim();
        return IsAccountName(key) ? "login.error.name_is_account" : IsNameInUse(key) ? "login.error.name_in_use" : IsNotAllowed(key) ? NotAllowedKey : key;
    }
}
