// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Server;

internal enum ServerFaultStage
{
    WebSocketDispatch,
    RegistryBotPump,
    RegistryFaultNotification,
}

internal static class ServerFaultDiagnostics
{
    /// <summary>Correlates unexpected faults without reading message, inner exception, data or stack text.</summary>
    public static string Report(ServerFaultStage stage, Exception error)
    {
        var reference = Guid.NewGuid().ToString("N");
        // Request/session/room values are deliberately absent: some originate in untrusted messages.
        Console.Error.WriteLine($"Server fault {reference}: stage={stage}; exception={error.GetType().Name}");
        return reference;
    }
}
