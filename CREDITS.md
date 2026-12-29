# Credits

## Card data

`src/TCGEngine.Games.VCard/Data/vcard-cards.json` and `vcard-effect-types.json` hold the names,
numbers, power levels, elements and printed rules text of the VCard cards, generated from the
publisher's published card list. The game, its cards and their texts belong to their publisher;
the files are included so the rules can be played and tested, not as a licence to the cards. No
card illustration, logo or other picture is part of this tree.

## Pictures and models

The stage, the menu pictures, the card backs and frames, the icons and the name plate were made for this project. No card
illustration is part of this tree or of a release.

## Sounds and music

The songs of the VCard table and menu were generated on the author's computer with [ACE Music](https://acemusic.ai) v1 Flash. The
card sounds, the call to your turn and the build-up before a combat are layered from takes made with MOSS-SoundEffect v2.0 (Apache 2.0).
In the packages the card sounds, the call to your turn and the sounds of the coin are layered from takes made with
[ElevenLabs](https://elevenlabs.io) Sound Effects. Its terms allow them inside a game but not as separate files, so they are not in
this repository; a game built from it plays the sounds described above instead.
The voice that reads the lessons aloud in the packages is made with ElevenLabs text to speech, with speakers of its voice library:
it is a generated voice, not a person reading. It is not in this repository either; without it the lessons are silent.
No recording, melody, name or voice of a real artist was given to a model.

The people who cheer, groan and clap and the ice in the clash of a combat are recordings which their authors have given to everyone
under [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/). Thank you to lentikula, AlaskaRobotics, Breviceps, CHallSmith,
phmiller42 and Joseph Sardin (BigSoundBank).
`Assets/Audio/Soundscape/vcard/provenance.json` lists every recording with its source, and what the models were asked for.

The one neutral background piece (`Assets/Audio/Soundscape/neutral/music.wav`) was made on the author's computer
with the music model ACE-Step 1.5; `music-provenance.json` beside it has the details.

## Fonts

Oxanium and Cinzel, both under the SIL Open Font License 1.1. The licences lie beside the fonts in
`src/TCGEngine.Client/Assets/UI/Fonts`.

## Engine and libraries

The game is built with GodotN 4.9, which is based on Godot Engine (MIT), and with .NET (MIT); the Mac package with Godot 4.8 itself. Every release carries `THIRD-PARTY-NOTICES.txt` with the licence texts
of everything by others that is inside it.
