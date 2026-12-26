# Localization

The texts of TCGE VCard in five languages: English (`en`), German (`de`), Japanese (`ja`), Simplified Chinese
(`zh_CN`) and Spanish (`es`). The files are embedded into the client assembly and read at start.

| file | what it holds |
|---|---|
| `ui.<locale>.json` | the client's own texts, one flat object of stable keys (1680 keys); every language has the same keys |
| `server-texts.templates.json` | every text the server and the rules module send, as a .NET composite template (`{0} draws a card.`), with the file it comes from (576 templates) |
| `server-texts.<locale>.json` | the translation of each template (576 translated) |
| `server-texts.deferred.json` | templates that stay English on purpose for now |

## Rules

- A key is named in the code as a string literal (`UiLocalization.Text("lobby.title")`, or `text = "lobby.title"` in a
  scene). A key put together at run time (`$"lobby.format.{id}"`) is named by its literal start.
- A new key goes into all five `ui.<locale>.json` at once. The test `UiCatalogueCoverageTests` fails when a key the
  code uses is missing in one of them, or when the five files do not hold the same keys.
- A text the server cannot find a translation for is shown exactly as it was sent: English stays on the wire.
- Card names, player names and numbers inside a sent text are never translated.

These files were produced for this repository from the catalogues of the source project: they hold the keys and
templates this repository's code uses.
