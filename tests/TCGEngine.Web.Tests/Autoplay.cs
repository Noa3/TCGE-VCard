// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json;
using TCGEngine.Web;

namespace TCGEngine.Web.Tests;

/// <summary>Plays the human seat through the public session API only, the way a page does.</summary>
public static class Autoplay
{
    public static string Json(State s) => JsonSerializer.Serialize(s, WebJson.Default.State);

    /// <summary>One decision of the human seat: the first offered play, else the main pass; a question gets its minimum.</summary>
    public static State Move(WebSession session, State s, Random random)
    {
        if (s.Ask is { } ask)
        {
            var enabled = ask.Options.Where(o => o.Enabled).Select(o => o.Id).ToList();
            var take = Math.Min(ask.Max, Math.Max(ask.Min, ask.Max >= 1 && random.Next(3) > 0 ? 1 : 0));
            return session.Answer(ask.Id, enabled.OrderBy(_ => random.Next()).Take(Math.Max(ask.Min, take)).ToList());
        }
        var plays = s.Actions.Where(a => a.Kind is not "pass").ToList();
        if (plays.Count > 0 && random.Next(4) > 0) return session.Act(plays[random.Next(plays.Count)].I);
        var pass = s.Actions.FirstOrDefault(a => a.Main) ?? s.Actions.FirstOrDefault();
        return pass is null ? session.Concede() : session.Act(pass.I);
    }

    /// <summary>Plays to the end; calls <paramref name="each"/> with every state. Returns the last.</summary>
    public static State Run(WebSession session, State s, int seed, Action<State>? each = null, int cap = 6000)
    {
        var random = new Random(seed);
        each?.Invoke(s);
        for (var i = 0; i < cap && s.Next != "over"; i++)
        {
            var before = s.N;
            s = s.Next == "you" ? Move(session, s, random) : session.Step();
            if (s.Refused is not null) throw new InvalidOperationException($"refused: {s.Refused} (next {s.Next}, phase {s.Phase.Id})");
            each?.Invoke(s);
        }
        return s;
    }
}
