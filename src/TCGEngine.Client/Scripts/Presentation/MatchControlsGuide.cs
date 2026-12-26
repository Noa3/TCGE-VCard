// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>
/// What the match menu's controls page lists: the keys and pointer gestures that work in the current situation.
/// </summary>
/// <remarks>
/// <para>
/// Every binding of the match is a key check in code (there is no input map), so the player had no way to learn them
/// but trying. The page names the ones a player uses, in their language, and only the ones that apply: the action
/// ring belongs to table mode, the side list to the classic layout, seat close-ups to a table of three or more, and a
/// replay is moved through with keys of its own while nothing on it can be played.
/// </para>
/// <para>
/// No Godot types, so the managed tests read the same lists the menu shows. A key cap that starts with
/// <see cref="KeyPrefix"/> is a catalogue key (the key's name in the player's language); any other cap is printed as
/// it is (Esc, F1, Alt, a chat command).
/// </para>
/// </remarks>
public static class MatchControlsGuide
{
    /// <summary>The situation the page describes.</summary>
    /// <param name="TableMode">Actions are chosen on the cards (otherwise from the classic side list).</param>
    /// <param name="Replay">The screen shows a recording.</param>
    /// <param name="SharedTable">Three or more seats share the table, so seats can be zoomed to.</param>
    public readonly record struct Situation(bool TableMode, bool Replay, bool SharedTable);

    /// <summary>One line of the page: the keys or gestures, and what they do.</summary>
    public sealed record Line(IReadOnlyList<string> Keys, string Text);

    /// <summary>A titled group of lines.</summary>
    public sealed record Section(string Title, IReadOnlyList<Line> Lines);

    /// <summary>Marks a key cap that is a catalogue key rather than printed text.</summary>
    public const string KeyPrefix = "match.controls.key.";

    /// <summary>The sections for <paramref name="situation"/>, in the order the page shows them.</summary>
    public static IReadOnlyList<Section> For(Situation situation)
    {
        var sections = new List<Section>();
        if (situation.Replay)
        {
            sections.Add(new Section("match.controls.section.replay",
            [
                new Line(["←", "→"], "match.controls.replay_step"),
                new Line([KeyPrefix + "page_up", KeyPrefix + "page_down"], "match.controls.replay_turn"),
                new Line([KeyPrefix + "home", KeyPrefix + "end"], "match.controls.replay_ends"),
                new Line([KeyPrefix + "space"], "match.controls.replay_play"),
            ]));
        }
        else
        {
            sections.Add(new Section("match.controls.section.play",
            [
                new Line([KeyPrefix + "space"], "match.controls.space"),
                new Line([KeyPrefix + "click"], situation.TableMode ? "match.controls.click_table" : "match.controls.click_classic"),
                new Line([KeyPrefix + "drag_up"], "match.controls.drag"),
                new Line(["Esc", KeyPrefix + "right_click"], "match.controls.cancel"),
            ]));
        }

        var cards = new List<Line>
        {
            new([KeyPrefix + "point"], "match.controls.point"),
            new([KeyPrefix + "alt_hold"], "match.controls.alt"),
            new(["I"], "match.controls.pin"),
            new([KeyPrefix + "click_pile"], "match.controls.pile"),
        };
        // In a replay the arrows and Home/End move through the recording, not through the hand.
        if (!situation.Replay) cards.Add(new Line(["←", "→", KeyPrefix + "home", KeyPrefix + "end"], "match.controls.hand_keys"));
        sections.Add(new Section("match.controls.section.cards", cards));

        if (situation.SharedTable)
        {
            sections.Add(new Section("match.controls.section.table",
            [
                new Line([KeyPrefix + "click_seat"], "match.controls.seat"),
                new Line([KeyPrefix + "wheel", KeyPrefix + "middle_drag"], "match.controls.seat_view"),
            ]));
        }

        // A replay has no chat.
        if (!situation.Replay)
        {
            sections.Add(new Section("match.controls.section.chat",
            [
                new Line([KeyPrefix + "enter"], situation.TableMode ? "match.controls.chat_enter_table" : "match.controls.chat_enter"),
                new Line(["/help"], "match.controls.chat_help"),
            ]));
        }

        sections.Add(new Section("match.controls.section.menu",
        [
            new Line(["F1"], "match.controls.f1"),
            new Line(["Esc"], "match.controls.menu_esc"),
            new Line(["Tab", KeyPrefix + "enter"], "match.controls.tab"),
        ]));
        return sections;
    }

    /// <summary>Every catalogue key the page can show, in any situation.</summary>
    public static IEnumerable<string> CatalogueKeys()
    {
        var keys = new SortedSet<string>(StringComparer.Ordinal) { "match.menu.controls", "match.menu.controls_help" };
        foreach (var tableMode in new[] { false, true })
        foreach (var replay in new[] { false, true })
        foreach (var shared in new[] { false, true })
        foreach (var section in For(new Situation(tableMode, replay, shared)))
        {
            keys.Add(section.Title);
            foreach (var line in section.Lines)
            {
                keys.Add(line.Text);
                foreach (var key in line.Keys.Where(key => key.StartsWith(KeyPrefix, StringComparison.Ordinal))) keys.Add(key);
            }
        }
        return keys;
    }
}
