// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class MatchMenu
{
    /// <summary>
    /// The page behind "Advanced graphics": single parts of the picture, each "automatic" until the player wants it otherwise. A change
    /// shows on the table behind the menu at once. What this renderer cannot do is not offered.
    /// </summary>
    private void AdvancedGraphics()
    {
        Page("match.menu.graphics.title", "match.menu.graphics.help", "graphics");
        var scroll = new ScrollContainer { Name = "GraphicsScroll", FollowFocus = true, SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = ScrollContainer.ScrollMode.Reserve };
        _body.AddChild(scroll);
        var settings = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        settings.AddThemeConstantOverride("separation", 10); scroll.AddChild(settings);
        var forward = RenderingServer.GetCurrentRenderingMethod() == "forward_plus";
        var now = _preferences.Graphics;
        const string auto = "match.menu.graphics.auto", off = "match.menu.graphics.off", on = "match.menu.graphics.on";

        Button? reset = null;
        var smoothing = Add("Antialiasing", "match.menu.graphics.antialiasing", now.Antialiasing + 1, (g, i) => g with { Antialiasing = i - 1 },
            auto, off, "FXAA", "SMAA", "MSAA 2×", "MSAA 4×", "MSAA 8×");
        var scales = GraphicsOptions.Scales;
        Add("RenderScale", "match.menu.graphics.scale", scales.ToList().IndexOf(now.Scale) + 1,
            (g, i) => g with { Scale = i == 0 ? GraphicsOptions.Auto : scales[i - 1] }, [auto, .. scales.Select(scale => scale + " %")]);
        Add("Shadows", "match.menu.graphics.shadows", now.Shadows + 1, (g, i) => g with { Shadows = i - 1 },
            auto, off, "match.menu.graphics.low", "match.menu.graphics.high", "match.menu.graphics.ultra");
        Add("Glow", "match.menu.graphics.glow", now.Glow + 1, (g, i) => g with { Glow = i - 1 }, auto, off, on);
        if (forward)
        {
            Add("Occlusion", "match.menu.graphics.occlusion", now.Occlusion + 1, (g, i) => g with { Occlusion = i - 1 }, auto, off, on);
            Add("Reflections", "match.menu.graphics.reflections", now.Reflections + 1, (g, i) => g with { Reflections = i - 1 }, auto, off, on);
        }
        reset = Button(settings, "ResetGraphics", "match.menu.graphics.reset", () =>
        {
            ApplyPreference(p => p with { Graphics = new() }); AdvancedGraphics();
        });
        reset.Disabled = now.IsAuto;
        Button(_body, "GraphicsBack", "match.decision.previous", () => Options(Category.Visual));
        RefreshOptionCaptions(); Focus(smoothing);

        OptionButton Add(string name, string caption, int selected, Func<GraphicsOptions, int, GraphicsOptions> set, params string[] items)
        {
            var choice = Select("Graphics" + name, items); choice.Select(selected); Row(settings, caption, choice);
            choice.TooltipText = caption + "_help";
            choice.ItemSelected += i =>
            {
                if (i < 0 || i >= items.Length) return;
                Update(choice, p => p with { Graphics = set(p.Graphics, (int)i) });
                if (reset is not null) reset.Disabled = _preferences.Graphics.IsAuto;
            };
            return choice;
        }
    }
}
