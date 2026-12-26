// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client;

public sealed partial class VCardLessonProgress
{
    /// <summary>The progress file of this run kind (see <see cref="CheckFileName"/>), in the Godot user folder.</summary>
    public static VCardLessonProgress Open(bool visualCheck) =>
        new(System.IO.Path.Combine(OS.GetUserDataDir(), visualCheck ? CheckFileName : FileName));
}
