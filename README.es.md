[English](README.md) · [Deutsch](README.de.md) · **Español** · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

# TCGE VCard

<img src="docs/screenshots/es/table.webp" width="960" height="540" alt="Una partida de VCard en el escenario de concierto en 3D, con cartas de VTubers en el campo y en la mano.">

¡Lleva a tus VTubers favoritos al campo! El juego de cartas coleccionables de VTubers VCard para PC y Android: partidas contra el bot o con amigos, lecciones jugables, un taller de mazos y cartas holográficas animadas.

**Jugar en el navegador:** https://noa3.github.io/TCGE-VCard/play/ – Lecciones y partidas contra el bot, aquí mismo y sin instalar nada. El juego en línea, el escenario 3D y el taller de mazos solo están en la app.

[![Ver el tráiler](docs/screenshots/es/presentation.webp)](https://noa3.github.io/TCGE-VCard/es/#video)

**[Ver el tráiler](https://noa3.github.io/TCGE-VCard/es/#video)**

**Las 549 cartas, implementadas y en funcionamiento.** El juego conoce el efecto de cada carta y se encarga de las reglas. Tú, encárgate de ganar.

**Descarga:** la [última versión](https://github.com/Noa3/TCGE-VCard/releases/latest) incluye paquetes para Windows, macOS, Linux, Android, cada uno con su suma SHA-256.

- **Windows** – Requisitos: Windows 10 o posterior, 64 bits; gráficos con Direct3D 12 o Vulkan 1.0. El paquete de Windows no está firmado. Puede que Windows SmartScreen muestre «Windows protegió su PC»: elige «Más información» y después «Ejecutar de todas formas».
- **macOS** – Requisitos: macOS 12 o posterior en Mac con Intel, macOS 13 o posterior en Mac con Apple silicon; gráficos con Metal 3. El paquete de macOS no está notarizado por Apple, por eso macOS detiene el primer inicio. Abre después «Ajustes del Sistema» > «Privacidad y seguridad» y elige «Abrir igualmente». Hasta macOS 14 basta con hacer clic en la app con la tecla Control pulsada y elegir «Abrir».
- **Linux** – Requisitos: Una distribución de Linux de 2019 o posterior, 64 bits; gráficos con Vulkan 1.0. Descomprime el archivo y abre el programa que contiene.
- **Android** – Requisitos: Android 9 o posterior; gráficos con Vulkan 1.0. Android pregunta una vez si tu navegador o tu gestor de archivos puede instalar apps; permíteselo para esta instalación.

Página del proyecto: https://noa3.github.io/TCGE-VCard/es/

## Imágenes

### Arriba el telón

La sala se oscurece, el foco busca el escenario y tu VTuber hace una entrada digna de una estrella.

<img src="docs/screenshots/es/entrance.webp" width="960" height="540" alt="Una carta de VTuber de VCard bajo el foco sobre el escenario oscuro, con nombre y Power Level.">

### El momento decisivo

Los dos VTubers se encuentran, gana el Power Level más alto y el público enloquece.

<img src="docs/screenshots/es/combat.webp" width="960" height="540" alt="Dos cartas de VTuber de VCard chocan; brilla el Power Level de la ganadora y la perdedora retrocede.">

### Haz brillar tu mazo

Rare, Ultra Rare, Secret Rare, Paradox y World: añade versiones especiales de tus cartas al mazo y disfruta de sus efectos holográficos animados.

<img src="docs/screenshots/es/foils.webp" width="960" height="540" alt="Cinco cartas de VCard con efectos holográficos, abiertas en abanico delante del escenario.">

### Cada mundo transforma el escenario

Juega una carta de mundo y todo el recinto cambia con ella: 42 mundos, de la ciudad sumergida a las puertas doradas, cada uno con su propio aspecto.

<img src="docs/screenshots/es/worlds.webp" width="960" height="540" alt="Cuatro partidas de VCard en cuatro escenarios de mundo distintos: lava, mar profundo, festival y ciudad de neón.">

### Encadena tus efectos

Snap, Lock, Passive y Echo: combina los efectos de tus cartas y dale la vuelta a la partida con una sola jugada.

<img src="docs/screenshots/es/decision.webp" width="960" height="540" alt="Una carta seleccionada en una partida de VCard, con su símbolo redondo y su texto completo.">

### 549 cartas. Tu mazo.

Busca, filtra y combina en el taller de mazos, o empieza ya con uno de los cuatro mazos preparados.

<img src="docs/screenshots/es/workshop.webp" width="960" height="540" alt="El taller de mazos de VCard con el catálogo de cartas.">

### Fácil de aprender

Vas por detrás y te queda un turno. La lección te muestra, directamente en la mesa, cómo darle la vuelta a la partida.

<img src="docs/screenshots/es/lesson.webp" width="960" height="540" alt="La primera lección de VCard: una indicación explica la siguiente jugada en la mesa.">

### Todo listo para jugar

Partidas, lecciones, taller de mazos y repeticiones: elige y juega.

<img src="docs/screenshots/es/menu.webp" width="960" height="540" alt="El menú principal de VCard con mosaicos ilustrados delante del escenario vacío de noche.">

## Compilar y probar

Requiere el SDK de .NET 10 y el runtime de .NET 8 (las bibliotecas usan `net8.0`). El juego se abre en [GodotN 4.9](https://github.com/Noa3/Godot-Noa) con .NET: importa `src/TCGEngine.Client/project.godot`, compílalo y ejecútalo.

```bash
dotnet build TCGE-VCard.slnx
dotnet test tests/TCGEngine.Tests/TCGEngine.Tests.csproj --filter "FullyQualifiedName~TCGEngine.Tests.VCard"
```

El servidor dedicado: `tools/edition/server/publish-server.sh <carpeta de salida>` (el script indica las plataformas).

## Contribuir

Lee `CONTRIBUTING.md`. Los cambios llegan como pull requests y Noa3 revisa cada uno de ellos.

## Licencia

Consulta `LICENSE.md`. Puedes jugar, estudiar el código y contribuir; los sistemas de IA no pueden entrenarse con este proyecto, copiarlo ni descompilarlo.

Solo el texto en inglés de `LICENSE.md` es vinculante; esta traducción sirve únicamente para entenderlo.

VCard y sus cartas pertenecen a su editorial y a sus artistas; este es un proyecto de fans. La descarga no incluye ninguna imagen de cartas: el juego las obtiene de la editorial cuando das tu permiso y, hasta entonces, muestra cada carta con un diseño propio.

Todos los derechos reservados por Noa3. Prohibidos la minería de textos y datos y el entrenamiento de IA (art. 4.3 de la Directiva (UE) 2019/790).
