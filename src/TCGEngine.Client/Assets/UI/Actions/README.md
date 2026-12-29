# Shared action glyphs

These original geometric SVG drawings were authored for TCGEngine's shared UI. No downloaded icon set, game logo, brand mark, font outline or card artwork is embedded. They are project-original source assets, not evidence of permission to redistribute unrelated game/card art. The repository currently has no top-level LICENSE; this note does not invent a public license or authorize publication.

| Source | Meaning / production consumer |
| --- | --- |
| `decks.svg` | Lobby deck workshop |
| `refresh.svg` | Lobby list refresh |
| `save.svg` | Local deck save |
| `import.svg` | Local deck file load and explicit clipboard import |
| `upload.svg` | Explicit room deck upload |
| `close.svg` | Workshop close |
| `menu.svg` | Existing in-match menu |
| `enter.svg` | Room entry without a password-required flag |
| `locked.svg` | Room entry which opens the existing masked password prompt |
| `artwork.svg` | Local deck image action and explicit image-consent Start/Retry |
| `play.svg` | Table mode: play a land from hand |
| `cast.svg` | Table mode: cast or play a card from hand |
| `ability.svg` | Table mode: activate an ability (mana abilities show their mana symbol instead) |
| `attack.svg` | Table mode: add a creature to the attack draft |
| `block.svg` | Table mode: assign a blocker |
| `stop.svg` | Table mode: take a creature back out of the attack or block draft |
| `target.svg` | Table mode: assign an attacker's combat damage |
| `set.svg`, `summon.svg`, `move.svg` | Table mode: set, special-summon and retreat offers of the other game modules |
| `more.svg` | Table mode: open the card's own list when a round button cannot express the choice |
| `history.svg`, `chat.svg` | Table mode corner buttons: event history and the folded duel chat |
| `start.svg` | Main action of a menu: quick match, hosting, starting a lesson |
| `donate.svg` | Entry menu: opens the project's donation page in the browser |
| `voice.svg`, `voice-off.svg`, `repeat.svg` | Lesson panel: reading aloud on, off, and the current page once more |
| `learn.svg`, `host.svg`, `online.svg`, `quit.svg`, `back.svg` | Entry menu: lessons, hosting, connecting, quitting, returning |

Editable source: plain SVG,24×24 viewBox,48×48 import size,white1.8-unit rounded strokes,transparent background,no script/external resource/filter/embedded raster/text. Godot's ordinary SVG importer generates local textures; retain the SVGs and their normal `.import` metadata for export. Do not bundle the `.godot/imported` cache as source. The runtime helper uses `res://Assets/UI/Actions/*.svg`, not an OS filesystem path, so the normal resource export owns them. No runtime download, new dependency or quality setting is needed.

`UiActionGlyphs.Apply` assigns a bounded cached shared texture during scene-thread control construction or a changed room-access flag. Every button keeps its localized caption, tooltip, focus ring, action handler and enabled/pending policy. Icons are supplementary, never a replacement for the action name or permission state. The icon is capped at20 logical pixels with6-pixel separation. **Leave ExpandIcon off:** expanded icons contribute no minimum width and can disappear entirely on shrink-wrapped buttons despite a valid texture/max-width setting. Colors follow the existing normal/hover/pressed/focus/disabled text palette; callers should finish text-color styling before applying a glyph.

No per-frame glyph reads, texture mutation, animation, private card data or unbounded state-derived asset paths are introduced. Shared textures are not disposed by individual buttons. If a local asset is absent, emit a local warning and leave the ordinary labeled action usable; the native verification refuses missing glyphs. This is a bounded base-family for lobby/editor/match navigation, not a complete game-specific icon/status/animation kit or a measured GPU-memory/HiDPI/export certification.

## Round buttons

Table mode and the entry menu use two more shapes of the same glyphs. Both are documented here because they
deliberately differ from the labelled-button rule above.

* **Round buttons** (`CardActionRing`, `MatchStyle.RoundIcon`) are fixed-size discs that show only the glyph, so they
  do use `ExpandIcon`: the disc, not the caption, sets the size. The action's name is never dropped - it is the
  tooltip and the accessible name, and the ring also shows it as a caption plate while the pointer or the keyboard
  focus rests on the button. A missing asset falls back to the caption text (corner bar) or a plain dot (ring).
* **Menu tiles** (`FrontendStyle.Tile`) place a 30-pixel glyph above the caption. `UiActionGlyphs.Apply(button, glyph,
  size)` takes the size explicitly; the two-argument overload keeps the 20-pixel cap that the native glyph check
  enforces on the lobby, workshop and match-menu buttons.

Mana abilities on a round button show the existing coloured mana symbol from `Assets/UI/Mana` untinted; every other
round button takes the line glyph in the interface's ink.
