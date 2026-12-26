[English](README.md) · **Deutsch** · [Español](README.es.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

# TCGE VCard

<img src="docs/screenshots/de/table.webp" width="960" height="540" alt="Eine VCard-Partie auf der Konzertbühne: die Karten beider Spieler auf dem Boden, die Hand am unteren Rand.">

Das VTuber-Sammelkartenspiel VCard als Spiel für deinen Rechner: Partien gegen den Bot oder mit Freunden übers Netzwerk, auf einer Konzertbühne bei Nacht, mit zwei Lektionen und einer Deckwerkstatt.

[![Präsentation ansehen](docs/screenshots/de/presentation.webp)](https://noa3.github.io/TCGE-VCard/de/#video)

**[Präsentation ansehen](https://noa3.github.io/TCGE-VCard/de/#video)**

543 von 549 Karten funktionieren genau so, wie sie gedruckt sind. Gezählt nach Kartennamen: Eine Karte zählt nur, wenn ihr ganzer gedruckter Text ausgeführt wird.

**Download:** Die [neueste Version](https://github.com/Noa3/TCGE-VCard/releases/latest) enthält Pakete für Windows, macOS, Linux, Android, jeweils mit SHA-256-Prüfsumme.

- **Windows** – Voraussetzungen: Windows 10 oder neuer, 64 Bit; Grafik mit Direct3D 12 oder Vulkan 1.0. Das Windows-Paket ist nicht signiert. Windows SmartScreen zeigt vielleicht „Der Computer wurde durch Windows geschützt“: Klicke auf „Weitere Informationen“ und dann auf „Trotzdem ausführen“.
- **macOS** – Voraussetzungen: macOS 12 oder neuer auf Intel-Macs, macOS 13 oder neuer auf Apple Silicon; Grafik mit Metal 3. Das macOS-Paket ist nicht von Apple notarisiert, deshalb hält macOS den ersten Start an. Öffne danach „Systemeinstellungen“ > „Datenschutz & Sicherheit“ und wähle „Dennoch öffnen“. Bis macOS 14 genügt es, die App mit gedrückter Ctrl-Taste anzuklicken und „Öffnen“ zu wählen.
- **Linux** – Voraussetzungen: Eine Linux-Distribution ab 2019, 64 Bit; Grafik mit Vulkan 1.0. Entpacke das Archiv und starte das Programm darin.
- **Android** – Voraussetzungen: Android 9 oder neuer; Grafik mit Vulkan 1.0. Android fragt einmal, ob dein Browser oder Dateimanager Apps installieren darf; erlaube es für diese Installation.

Projektseite: https://noa3.github.io/TCGE-VCard/de/

## Bilder

### Entscheiden auf den Karten

Karten, die etwas tun können, leuchten auf. Stellt das Spiel eine Frage, erscheinen die möglichen Antworten als Karten.

<img src="docs/screenshots/de/decision.webp" width="960" height="540" alt="Eine Entscheidung in einer VCard-Partie: die wählbaren Karten liegen nebeneinander.">

### Lernen beim Spielen

Die Lektionen erklären jeden Schritt, während du ihn selbst spielst.

<img src="docs/screenshots/de/lesson.webp" width="960" height="540" alt="Die erste VCard-Lektion: Ein Hinweis erklärt am Tisch den nächsten Zug.">

### Deckwerkstatt

Durchsuche den Katalog, stell Decks zusammen und heb sie für die nächste Partie auf.

<img src="docs/screenshots/de/workshop.webp" width="960" height="540" alt="Die VCard-Deckwerkstatt mit dem Kartenkatalog.">

### Das Ergebnis

Am Ende siehst du, wer gewonnen hat, und kannst gleich noch eine Runde spielen.

<img src="docs/screenshots/de/result.webp" width="960" height="540" alt="Der Ergebnisbildschirm nach einer VCard-Partie.">

### Das Menü

Alles beginnt in einem Menü: Partie, Lektionen, Deckwerkstatt und Wiederholungen.

<img src="docs/screenshots/de/menu.webp" width="960" height="540" alt="Das VCard-Hauptmenü mit Bildkacheln vor der leeren Bühne bei Nacht.">

## Bauen und testen

Benötigt das .NET 10 SDK und die .NET 8 Runtime (die Bibliotheken zielen auf `net8.0`). Das Spiel selbst öffnest du in Godot 4.8 mit .NET: `src/TCGEngine.Client/project.godot` importieren, bauen und starten.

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

VCard und seine Karten gehören ihrem Herausgeber und ihren Künstlern. Dieses Spiel enthält keine Kartenbilder; es zeigt jede Karte mit einer eigenen gezeichneten Vorderseite und lädt Bilder nur, wenn ein Spieler sie anfordert.

Alle Rechte bei Noa3. Kein Text- und Data-Mining und kein KI-Training (Art. 4 Abs. 3 Richtlinie (EU) 2019/790, § 44b Abs. 3 UrhG).
