[English](README.md) · [Deutsch](README.de.md) · **Español** · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

# TCGE VCard

<img src="docs/screenshots/es/table.webp" width="960" height="540" alt="Una partida de VCard en el escenario de concierto: las cartas de ambos jugadores en el suelo y la mano en el borde inferior.">

VCard, el juego de cartas coleccionables de VTubers, para tu ordenador: partidas contra el bot o con amigos por la red en un escenario de concierto de noche, con dos lecciones y un taller de mazos.

[![Ver la presentación](docs/screenshots/es/presentation.webp)](https://noa3.github.io/TCGE-VCard/es/#video)

**[Ver la presentación](https://noa3.github.io/TCGE-VCard/es/#video)**

543 de 549 cartas funcionan exactamente como están impresas. Contadas por nombre: una carta solo cuenta si se ejecuta todo su texto impreso.

**Descarga:** la [última versión](https://github.com/Noa3/TCGE-VCard/releases/latest) incluye paquetes para Windows, macOS, Linux, Android, cada uno con su suma SHA-256.

- **Windows** – Requisitos: Windows 10 o posterior, 64 bits; gráficos con Direct3D 12 o Vulkan 1.0. El paquete de Windows no está firmado. Puede que Windows SmartScreen muestre «Windows protegió su PC»: elige «Más información» y después «Ejecutar de todas formas».
- **macOS** – Requisitos: macOS 12 o posterior en Mac con Intel, macOS 13 o posterior en Mac con Apple silicon; gráficos con Metal 3. El paquete de macOS no está notarizado por Apple, por eso macOS detiene el primer inicio. Abre después «Ajustes del Sistema» > «Privacidad y seguridad» y elige «Abrir igualmente». Hasta macOS 14 basta con hacer clic en la app con la tecla Control pulsada y elegir «Abrir».
- **Linux** – Requisitos: Una distribución de Linux de 2019 o posterior, 64 bits; gráficos con Vulkan 1.0. Descomprime el archivo y abre el programa que contiene.
- **Android** – Requisitos: Android 9 o posterior; gráficos con Vulkan 1.0. Android pregunta una vez si tu navegador o tu gestor de archivos puede instalar apps; permíteselo para esta instalación.

Página del proyecto: https://noa3.github.io/TCGE-VCard/es/

## Imágenes

### Decide sobre las cartas

Las cartas que pueden hacer algo se iluminan. Cuando el juego pregunta algo, las respuestas posibles aparecen como cartas.

<img src="docs/screenshots/es/decision.webp" width="960" height="540" alt="Una decisión en una partida de VCard: las cartas que se pueden elegir aparecen una al lado de otra.">

### Aprende jugando

Las lecciones explican cada paso mientras lo juegas tú.

<img src="docs/screenshots/es/lesson.webp" width="960" height="540" alt="La primera lección de VCard: una indicación explica la siguiente jugada en la mesa.">

### Taller de mazos

Busca en el catálogo, arma mazos y guárdalos para tu próxima partida.

<img src="docs/screenshots/es/workshop.webp" width="960" height="540" alt="El taller de mazos de VCard con el catálogo de cartas.">

### El resultado

Al final ves quién ha ganado y puedes jugar otra ronda enseguida.

<img src="docs/screenshots/es/result.webp" width="960" height="540" alt="La pantalla de resultado tras una partida de VCard.">

### El menú

Todo empieza en un menú: partida, lecciones, taller de mazos y repeticiones.

<img src="docs/screenshots/es/menu.webp" width="960" height="540" alt="El menú principal de VCard con mosaicos ilustrados delante del escenario vacío de noche.">

## Compilar y probar

Requiere el SDK de .NET 10 y el runtime de .NET 8 (las bibliotecas usan `net8.0`). El juego se abre en Godot 4.8 con .NET: importa `src/TCGEngine.Client/project.godot`, compílalo y ejecútalo.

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

VCard y sus cartas pertenecen a su editor y a sus artistas. Este juego no incluye imágenes de cartas: muestra cada carta con un anverso dibujado propio y solo descarga imágenes cuando un jugador las pide.

Todos los derechos reservados por Noa3. Prohibidos la minería de textos y datos y el entrenamiento de IA (art. 4.3 de la Directiva (UE) 2019/790).
