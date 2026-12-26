// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Net;

/// <summary>
/// Waits for the server's answer to one step of a quick match, and gives up on a server that never answers.
/// </summary>
/// <remarks>
/// The time runs only while the client can listen. The first view of a match makes the main thread build the whole table,
/// and the answer waits in the inbox behind it: on a slow phone longer than any fixed deadline. Every step below resumes
/// on that same thread, so a thread busy with the table costs one step, however long it takes.
/// </remarks>
public static class QuickMatchAnswer
{
    public static readonly TimeSpan Step = TimeSpan.FromSeconds(1);
    public const int Steps = 60;

    /// <exception cref="TimeoutException">No answer within <paramref name="steps"/> steps of listening.</exception>
    public static async Task<T> WaitAsync<T>(Task<T> answer, string timeoutMessage, CancellationToken cancellationToken,
        TimeSpan? step = null, int steps = Steps)
    {
        for (var waited = 0; !answer.IsCompleted; waited++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (waited == steps) throw new TimeoutException(timeoutMessage);
            await Task.WhenAny(answer, Task.Delay(step ?? Step, cancellationToken));
        }
        return await answer;
    }
}
