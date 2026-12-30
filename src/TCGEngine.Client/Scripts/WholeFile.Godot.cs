// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client;

internal static partial class WholeFile
{
    /// <summary><see cref="ConfigFile.Save"/> that leaves the old file whole when it does not come to its end.</summary>
    public static Error SaveWhole(this ConfigFile config, string path)
    {
        var error = Error.Failed;
        try { Replace(ProjectSettings.GlobalizePath(path), temporary => (error = config.Save(temporary)) == Error.Ok); return error; }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { return Error.Failed; }
    }
}
