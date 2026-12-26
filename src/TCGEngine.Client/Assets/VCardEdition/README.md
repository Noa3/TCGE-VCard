# VCard edition: name plate and icon

Drawn by the art tools' `VCardEdition/build.py`; change the numbers there and run it again. Everything is made for this project:
two footlights make the V, with the star of the VCard card back between them. The lettering is Oxanium (SIL Open Font
License 1.1, `Assets/UI/Fonts/Oxanium-OFL.txt`), written as outlines, so nobody needs the font to see it.

| File | Use |
| --- | --- |
| `name-plate.svg`, `name-plate.png` | "TCGE VCard": the head of the entry menu, a web page, a store entry |
| `icon.svg`, `icon-1024/512/256/192/48.png` | Application icon |
| `icon.ico` | Windows, 16 to 256 px |
| `icon.icns` | macOS, 16 to 1024 px |
| `android-foreground/background/monochrome.svg` and `.png` | Android adaptive icon, 432 px (108 dp at xxxhdpi); the mark stays inside the middle 66 dp |

The `.svg.import` files are versioned: they keep the drawings sharp at every interface size (`DPITexture`).
| `boot-splash.png` | Boot splash, 2400x1080, drawn by the art tools' `VCardEdition/splash.py` and named by `edition.json` `godot_project` (`application/boot_splash/*`, stretch rule "Cover": the middle 1190x1000 always shows). Another edition only needs its own picture and the same four settings in its `edition.json`. |
| `confetti-strips/squares/stars/blur/glint.png` | Sprite sheets of the menu's falling confetti (24 frames each, 8x3 of 64 px), drawn by the art tools' `VCardEdition/confetti.py`; `Scenes/Frontend/VCardConfetti.tscn` holds the particle settings |
