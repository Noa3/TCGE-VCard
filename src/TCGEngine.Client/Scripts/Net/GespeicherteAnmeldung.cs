// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Net;

/// <summary>Non-secret entry preferences. Account secrets live only in the OS credential store.</summary>
public sealed class GespeicherteAnmeldung
{
    private static string SettingsPath => OS.GetCmdlineUserArgs().Contains("--visual-check") ? "user://login-check.cfg" : "user://login.cfg";
    public string Name { get; init; } = "";
    public string Adresse { get; init; } = "";
    public bool AutoVerbinden { get; init; }
    public bool Account { get; init; }
    public static GespeicherteAnmeldung Laden()
    {
        using var config = new ConfigFile();
        if (config.Load(SettingsPath) != Error.Ok) return new();
        try
        {
            var saved = new GespeicherteAnmeldung { Name = config.GetValue("login", "name", "").AsString(),
                Adresse = config.GetValue("login", "address", "").AsString(),
                AutoVerbinden = config.GetValue("login", "auto", false).AsBool(),
                Account = config.GetValue("login", "account", false).AsBool() };
            if (ConnectTargets.IsOwnServerLeftover(saved.Adresse, saved.Name, saved.Account)) return new();
            // The name stays; the official server is offered and not dialled, because nobody has agreed to that one yet.
            return ConnectTargets.IsFormerDefault(saved.Adresse, config.GetValue("login", "beside_official", false).AsBool(), saved.Account, OfficialServer.Current is not null)
                ? new() { Name = saved.Name } : saved;
        }
        catch (Exception) { return new(); }
    }
    public void Speichern(string name, string adresse, bool merken) => Save(name, adresse, merken, false);
    public static bool Save(string name, string address, bool remember, bool account)
    {
        var previous = Laden();
        var removed = true;
        if (previous.Account && (!remember || previous.Name != name || previous.Adresse != address || !account))
            removed = RememberedAccountSecret.Forget(previous.Adresse, previous.Name);
        if (!removed) GD.PushWarning("Saved account credential could not be removed from Windows Credential Manager.");
        using var config = new ConfigFile();
        config.SetValue("login", "name", remember ? name : "");
        config.SetValue("login", "address", remember ? address : "");
        config.SetValue("login", "auto", remember);
        config.SetValue("login", "account", remember && account);
        if (OfficialServer.Current is not null) config.SetValue("login", "beside_official", true);
        var error = config.SaveWhole(SettingsPath);
        if (error != Error.Ok) GD.PushWarning("Login preferences could not be saved: " + error);
        return error == Error.Ok && removed;
    }
}
