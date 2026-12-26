**English** · [Deutsch](README.de.md) · [Español](README.es.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

# TCGE VCard

<img src="docs/screenshots/en/table.webp" width="960" height="540" alt="A VCard match on the concert stage: both players&#x27; cards on the floor, the hand at the bottom edge.">

The VTuber trading card game VCard as a game for your computer: matches against the bot or with friends over the network, on a concert stage at night, with two lessons and a deck workshop.

[![Watch the presentation](docs/screenshots/en/presentation.webp)](https://noa3.github.io/TCGE-VCard/#video)

**[Watch the presentation](https://noa3.github.io/TCGE-VCard/#video)**

543 of 549 cards work exactly as printed. Counted by card name: a card counts only when its whole printed text is carried out.

**Download:** the [latest release](https://github.com/Noa3/TCGE-VCard/releases/latest) has packages for Windows, macOS, Linux, Android, each with its SHA-256 checksum.

- **Windows** – Requires: Windows 10 or later, 64-bit; graphics with Direct3D 12 or Vulkan 1.0. The Windows package is not signed. Windows SmartScreen may show “Windows protected your PC”: choose “More info”, then “Run anyway”.
- **macOS** – Requires: macOS 12 or later on Intel Macs, macOS 13 or later on Apple silicon; graphics with Metal 3. The macOS package is not notarised by Apple, so macOS stops the first start. Then open System Settings > Privacy & Security and choose “Open Anyway”. Up to macOS 14 it is enough to Control-click the app and choose “Open”.
- **Linux** – Requires: A Linux distribution from 2019 or later, 64-bit; graphics with Vulkan 1.0. Unpack the archive and start the program inside it.
- **Android** – Requires: Android 9 or later; graphics with Vulkan 1.0. Android asks once whether your browser or file manager may install apps; allow it for this installation.

Project page: https://noa3.github.io/TCGE-VCard/

## Pictures

### Decide on the cards

Cards that can do something light up. When the game asks a question, the possible answers are shown as cards.

<img src="docs/screenshots/en/decision.webp" width="960" height="540" alt="A decision in a VCard match: the cards to choose from are shown side by side.">

### Learn by playing

The lessons explain each step while you play it yourself.

<img src="docs/screenshots/en/lesson.webp" width="960" height="540" alt="The first VCard lesson: a hint explains the next move at the table.">

### Deck workshop

Search the catalogue, put decks together and keep them for your next match.

<img src="docs/screenshots/en/workshop.webp" width="960" height="540" alt="The VCard deck workshop with the card catalogue.">

### The result

At the end you see who won and can play another round at once.

<img src="docs/screenshots/en/result.webp" width="960" height="540" alt="The result screen after a VCard match.">

### The menu

Everything starts from one menu: match, lessons, deck workshop and replays.

<img src="docs/screenshots/en/menu.webp" width="960" height="540" alt="The VCard main menu with picture tiles in front of the empty stage at night.">

## Build and test

Requires the .NET 10 SDK and the .NET 8 runtime (the libraries target `net8.0`). The game itself opens in Godot 4.8 with .NET: import `src/TCGEngine.Client/project.godot`, build and run.

```bash
dotnet build TCGE-VCard.slnx
dotnet test tests/TCGEngine.Tests/TCGEngine.Tests.csproj --filter "FullyQualifiedName~TCGEngine.Tests.VCard"
```

The dedicated server: `tools/edition/server/publish-server.sh <output folder>` (the script lists the platforms).

## Contributing

Read `CONTRIBUTING.md`. Changes arrive as pull requests, and Noa3 reviews each of them.

## Licence

See `LICENSE.md`. You may play, study and contribute; AI systems may not be trained on this project, copy it or decompile it.

VCard and its cards belong to their publisher and artists. This game does not include any card pictures; it shows every card with its own drawn face, and fetches pictures only when a player asks for them.

All rights reserved by Noa3. No text and data mining and no AI training (Article 4(3) Directive (EU) 2019/790).
