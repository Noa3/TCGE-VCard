**English** · [Deutsch](README.de.md) · [Español](README.es.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

# TCGE VCard

<img src="docs/screenshots/en/table.webp" width="960" height="540" alt="A VCard match on the 3D concert stage with VTuber cards on the field and in the hand.">

Play your favorite VTubers to the field! The VTuber trading card game VCard for PC and Android: matches against the bot or with friends, playable lessons, a deck workshop and animated holo cards.

**Play in your browser:** https://noa3.github.io/TCGE-VCard/play/ – Lessons and matches against the bot, right here, no install. Online play, the 3D stage and the deck workshop are only in the app.

[![Watch the trailer](docs/screenshots/en/presentation.webp)](https://noa3.github.io/TCGE-VCard/#video)

**[Watch the trailer](https://noa3.github.io/TCGE-VCard/#video)**

**All 549 cards implemented and working.** The game knows every card effect and takes care of the rules, so you can concentrate on winning.

**Download:** the [latest release](https://github.com/Noa3/TCGE-VCard/releases/latest) has packages for Windows, macOS, Linux, Android, each with its SHA-256 checksum.

- **Windows** – Requires: Windows 10 or later, 64-bit; graphics with Direct3D 12 or Vulkan 1.0. The Windows package is not signed. Windows SmartScreen may show “Windows protected your PC”: choose “More info”, then “Run anyway”.
- **macOS** – Requires: macOS 12 or later on Intel Macs, macOS 13 or later on Apple silicon; graphics with Metal 3. The macOS package is not notarised by Apple, so macOS stops the first start. Then open System Settings > Privacy & Security and choose “Open Anyway”. Up to macOS 14 it is enough to Control-click the app and choose “Open”.
- **Linux** – Requires: A Linux distribution from 2019 or later, 64-bit; graphics with Vulkan 1.0. Unpack the archive and start the program inside it.
- **Android** – Requires: Android 9 or later; graphics with Vulkan 1.0. Android asks once whether your browser or file manager may install apps; allow it for this installation.

Project page: https://noa3.github.io/TCGE-VCard/

## Pictures

### Raise the curtain

The house goes dark, the spotlight finds the stage, and your VTuber makes an entrance worthy of a star.

<img src="docs/screenshots/en/entrance.webp" width="960" height="540" alt="A VCard VTuber card in the spotlight above the dark stage, with name and Power Level.">

### The deciding moment

Both VTubers meet, the higher Power Level wins, and the crowd goes wild.

<img src="docs/screenshots/en/combat.webp" width="960" height="540" alt="Two VCard VTuber cards clash; the winner&#x27;s Power Level shines, the loser falls back.">

### Make your deck shine

Rare, Ultra Rare, Secret Rare, Paradox and World: put special versions of your cards into your deck and watch their animated holo effects.

<img src="docs/screenshots/en/foils.webp" width="960" height="540" alt="Five VCard cards with holo effects, fanned out in front of the stage.">

### Every World transforms the stage

Play a World card and the whole venue changes with it: 42 Worlds, from the sunken city to the golden gates, each with its own look.

<img src="docs/screenshots/en/worlds.webp" width="960" height="540" alt="Four VCard matches on four different World stages: lava, deep sea, festival and neon city.">

### Combo your effects

Snap, Lock, Passive and Echo: chain card effects and turn the match around with a single play.

<img src="docs/screenshots/en/decision.webp" width="960" height="540" alt="A selected card in a VCard match with its round symbol and its full text.">

### 549 cards. Your deck.

Search, filter and combine in the deck workshop, or start right away with one of four ready-made decks.

<img src="docs/screenshots/en/workshop.webp" width="960" height="540" alt="The VCard deck workshop with the card catalogue.">

### Easy to learn

You are behind, with one turn left. The lesson shows you how to turn the match around, right at the table.

<img src="docs/screenshots/en/lesson.webp" width="960" height="540" alt="The first VCard lesson: a hint explains the next move at the table.">

### Ready when you are

Matches, lessons, deck workshop and replays: pick one and play.

<img src="docs/screenshots/en/menu.webp" width="960" height="540" alt="The VCard main menu with picture tiles in front of the empty stage at night.">

## Build and test

Requires the .NET 10 SDK and the .NET 8 runtime (the libraries target `net8.0`). The game itself opens in [GodotN 4.9](https://github.com/Noa3/Godot-Noa) with .NET: import `src/TCGEngine.Client/project.godot`, build and run.

```bash
dotnet build TCGE-VCard.slnx
dotnet test tests/TCGEngine.Tests/TCGEngine.Tests.csproj --filter "FullyQualifiedName~TCGEngine.Tests.VCard"
```

The dedicated server: `tools/edition/server/publish-server.sh <output folder>` (the script lists the platforms).

## Contributing

Read `CONTRIBUTING.md`. Changes arrive as pull requests, and Noa3 reviews each of them.

## Licence

See `LICENSE.md`. You may play, study and contribute; AI systems may not be trained on this project, copy it or decompile it.

VCard and its cards belong to their publisher and artists; this is a fan project. The download does not include any card pictures: the game loads them from the publisher after you agree, and until then it shows every card with its own drawn face.

All rights reserved by Noa3. No text and data mining and no AI training (Article 4(3) Directive (EU) 2019/790).
