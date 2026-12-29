# Menu frames

Project-original nine-patch drawings for the screens outside a match; no downloaded artwork. Plain SVG, imported as
`DPITexture` so that they stay sharp when the interface is scaled. `FrontendStyle` is the only consumer.

| Source | Use | Fixed border |
| --- | --- | --- |
| `panel.svg`, `panel-featured.svg` | Surfaces and dialogs; the outer 8 px are shadow | 36 px |
| `action*.svg`, `primary*.svg`, `danger*.svg` | Buttons by state; `danger` leaves or gives something up | 14 px |
| `focus.svg` | Keyboard focus of a button | 14 px |
| `picture.svg`, `picture-hover.svg` | Rim over a picture; the filled corners cut the picture off | 26 px |

A look's own folder (with its README) holds the same names for that look. `UiPalette.Frames`
names the folder of a look.
