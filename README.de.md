[English](README.md) · **Deutsch** · [Español](README.es.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

# TCGE VCard

<img src="docs/screenshots/de/table.webp" width="960" height="540" alt="Eine VCard-Partie auf der Konzertbühne in 3D, mit VTuber-Karten auf dem Feld und auf der Hand.">

Spiel deine Lieblings-VTuber aufs Feld! Das VTuber-Sammelkartenspiel VCard für PC und Android: Partien gegen den Bot oder mit Freunden, spielbare Lektionen, eine Deckwerkstatt und animierte Holo-Karten.

**Im Browser spielen:** https://noa3.github.io/TCGE-VCard/play/ – Lektionen und Partien gegen den Bot, gleich hier und ohne Installation. Online-Spiel, die 3D-Bühne und die Deck-Werkstatt gibt es nur in der App.

[![Trailer ansehen](docs/screenshots/de/presentation.webp)](https://noa3.github.io/TCGE-VCard/de/#video)

**[Trailer ansehen](https://noa3.github.io/TCGE-VCard/de/#video)**

**Alle 549 Karten umgesetzt und spielbar.** Das Spiel kennt jeden Karteneffekt und kümmert sich um die Regeln. Du kümmerst dich ums Gewinnen.

**Download:** Die [neueste Version](https://github.com/Noa3/TCGE-VCard/releases/latest) enthält Pakete für Windows, macOS, Linux, Android, jeweils mit SHA-256-Prüfsumme.

- **Windows** – Voraussetzungen: Windows 10 oder neuer, 64 Bit; Grafik mit Direct3D 12 oder Vulkan 1.0. Das Windows-Paket ist nicht signiert. Windows SmartScreen zeigt vielleicht „Der Computer wurde durch Windows geschützt“: Klicke auf „Weitere Informationen“ und dann auf „Trotzdem ausführen“.
- **macOS** – Voraussetzungen: macOS 12 oder neuer auf Intel-Macs, macOS 13 oder neuer auf Apple Silicon; Grafik mit Metal 3. Das macOS-Paket ist nicht von Apple notarisiert, deshalb hält macOS den ersten Start an. Öffne danach „Systemeinstellungen“ > „Datenschutz & Sicherheit“ und wähle „Dennoch öffnen“. Bis macOS 14 genügt es, die App mit gedrückter Ctrl-Taste anzuklicken und „Öffnen“ zu wählen.
- **Linux** – Voraussetzungen: Eine Linux-Distribution ab 2019, 64 Bit; Grafik mit Vulkan 1.0. Entpacke das Archiv und starte das Programm darin.
- **Android** – Voraussetzungen: Android 9 oder neuer; Grafik mit Vulkan 1.0. Android fragt einmal, ob dein Browser oder Dateimanager Apps installieren darf; erlaube es für diese Installation.

Projektseite: https://noa3.github.io/TCGE-VCard/de/

## Bilder

### Vorhang auf

Der Saal wird dunkel, der Scheinwerfer sucht die Bühne, und dein VTuber bekommt einen Auftritt wie ein Star.

<img src="docs/screenshots/de/entrance.webp" width="960" height="540" alt="Eine VCard-VTuber-Karte im Scheinwerferlicht über der dunklen Bühne, mit Name und Power Level.">

### Der entscheidende Moment

Beide VTuber treffen aufeinander, das höhere Power Level gewinnt, und das Publikum tobt.

<img src="docs/screenshots/de/combat.webp" width="960" height="540" alt="Zwei VCard-VTuber-Karten prallen aufeinander; das Power Level der Siegerin leuchtet, die Verliererin weicht zurück.">

### Bring dein Deck zum Glänzen

Rare, Ultra Rare, Secret Rare, Paradox und World: Nimm besondere Fassungen deiner Karten ins Deck und erlebe ihre animierten Holo-Effekte.

<img src="docs/screenshots/de/foils.webp" width="960" height="540" alt="Fünf VCard-Karten mit Holo-Effekten, aufgefächert vor der Bühne.">

### Jede Welt verwandelt die Bühne

Spiel eine Weltkarte aus und die ganze Bühne verwandelt sich: 42 Welten, von der versunkenen Stadt bis zu den goldenen Toren, jede mit eigenem Look.

<img src="docs/screenshots/de/worlds.webp" width="960" height="540" alt="Vier VCard-Partien auf vier verschiedenen Weltbühnen: Lava, Tiefsee, Festival und Neonstadt.">

### Zünde deine Kombos

Snap, Lock, Passive und Echo: Verkette Karteneffekte und dreh die Partie mit einem einzigen Zug.

<img src="docs/screenshots/de/decision.webp" width="960" height="540" alt="Eine ausgewählte Karte in einer VCard-Partie mit rundem Symbol und vollständigem Text.">

### 549 Karten. Dein Deck.

Suche, filtere und kombiniere in der Deckwerkstatt, oder leg sofort mit einem von vier fertigen Decks los.

<img src="docs/screenshots/de/workshop.webp" width="960" height="540" alt="Die VCard-Deckwerkstatt mit dem Kartenkatalog.">

### Leicht zu lernen

Du liegst zurück und hast noch einen Zug. Die Lektion zeigt dir direkt am Tisch, wie du die Partie drehst.

<img src="docs/screenshots/de/lesson.webp" width="960" height="540" alt="Die erste VCard-Lektion: Ein Hinweis erklärt am Tisch den nächsten Zug.">

### Bereit, wenn du es bist

Partien, Lektionen, Deckwerkstatt und Wiederholungen: aussuchen und losspielen.

<img src="docs/screenshots/de/menu.webp" width="960" height="540" alt="Das VCard-Hauptmenü mit Bildkacheln vor der leeren Bühne bei Nacht.">

## Bauen und testen

Benötigt das .NET 10 SDK und die .NET 8 Runtime (die Bibliotheken zielen auf `net8.0`). Das Spiel selbst öffnest du in [GodotN 4.9](https://github.com/Noa3/Godot-Noa) mit .NET: `src/TCGEngine.Client/project.godot` importieren, bauen und starten.

```bash
dotnet build TCGE-VCard.slnx
dotnet test tests/TCGEngine.Tests/TCGEngine.Tests.csproj --filter "FullyQualifiedName~TCGEngine.Tests.VCard"
```

Der eigenständige Server: `tools/edition/server/publish-server.sh <Ausgabeordner>` (das Skript nennt die Plattformen).

## Mitmachen

Lies `CONTRIBUTING.md`. Änderungen kommen als Pull-Requests, und Noa3 prüft jeden davon.

## Lizenz

Siehe `LICENSE.md`. Du darfst spielen, den Code studieren und beitragen; KI-Systeme dürfen mit diesem Projekt nicht trainiert werden, es nicht kopieren und nicht dekompilieren.

Verbindlich ist allein der englische Text der Lizenz in `LICENSE.md`; diese Übersetzung dient nur dem Verständnis.

VCard und seine Karten gehören ihrem Verlag und den Künstlern; dies ist ein Fanprojekt. Der Download enthält keine Kartenbilder: Das Spiel lädt sie vom Verlag, nachdem du zugestimmt hast, und zeigt bis dahin jede Karte mit einem eigenen, gezeichneten Gesicht.

Alle Rechte bei Noa3. Kein Text- und Data-Mining und kein KI-Training (Art. 4 Abs. 3 Richtlinie (EU) 2019/790, § 44b Abs. 3 UrhG).
