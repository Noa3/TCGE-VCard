// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Platform;

/// <summary>What the phone's connectivity service says about the network in use.</summary>
internal static class AndroidNetwork
{
    /// <summary>
    /// Whether the active network is metered (mobile data, a hotspot). False off Android and whenever the question
    /// cannot be asked: not knowing is treated as "not metered".
    /// </summary>
    public static bool IsMetered()
    {
        if (!OS.HasFeature("android") || !Engine.HasSingleton("AndroidRuntime")) return false;
        try
        {
            var runtime = Engine.GetSingleton("AndroidRuntime");
            if (runtime.Call("getApplicationContext").AsGodotObject() is not { } context) return false;
            if (context.Call("getSystemService", "connectivity").AsGodotObject() is not { } manager) return false;
            var metered = manager.Call("isActiveNetworkMetered").AsBool();
            JavaClassWrapper.GetException();
            return metered;
        }
        catch (Exception ex)
        {
            GD.PushWarning("[Pictures] The network could not be asked: " + ex.Message);
            return false;
        }
    }
}
