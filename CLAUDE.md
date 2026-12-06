# CLAUDE.md

Orientierung für Claude Code in diesem Repository. Details und Belege stehen in `ANALYSE.md` (Reverse-Engineering-Notizen, Stand/Fortschritt) und `HANDOFF.md` (Übergabe, Linux-Start). Diese Datei nicht duplizieren, sondern dort nachlesen.

## Projekt

**OpenHolidayIsland** (früher `OpenHoliday`/`libholiday`): Neuimplementierung der Engine von *Holiday Island* (1996, Win16/Delphi-1-Programm, deutsche Version + Erweiterung + englische Version). Das ist **keine** mechanische Übersetzung des Decompilats, sondern eine neue C#-Engine, die die Originaldaten einer lokalen Installation einliest. `OpenHolidayIsland.App` (SDL3) ist nur das Frontend.

Sprache: Doku, Kommentare und Commit-Nachrichten sind Deutsch; Code-Bezeichner Englisch (Legacy-Dateinamen/Begriffe wie `HAUSPOS`, `GROUNDNR` bleiben Original).

## Ordner: öffentlich und privat

Der Entwicklungsordner hat zwei Teile: `public/` ist das GitHub-Repository (dieser Ordner), `private/` liegt daneben und ist
**nicht** Teil davon: Originaldaten (`private/data`), Ghidra-Export (`private/ghidra`), `private/otvdm`, Referenzbilder
(`private/screenshots`), Anleitungen mit Spielbildern (`private/docs`), Disc-Abbild (`private/tools`), SoundFont und Pakete.
Pfade mit `../private/` in diesen Dateien gelten, wenn man in `public/` arbeitet; wer das Repository allein geklont hat,
braucht eine eigene Installation (`--install=PFAD` oder `OPENHOLIDAYISLAND_DATA`). Nie etwas aus `private/` in `public/`
ablegen (keine Originaldateien, keine Bilder, kein Decompilat, keine Auszüge in Tests oder Doku).

Commits: ohne Co-Autor-Zeile und ohne Hinweis auf Claude (Wunsch des Besitzers).

## Layout

| Pfad | Inhalt |
|---|---|
| `src/OpenHolidayIsland.Core` | Frameworkunabhängiger Kern (net10.0): `Platform/` (Eingaberegeln, Skalierung, Pfade, Startoptionen), `Data/` (Installation, case-insensitiver Dateisystem-Adapter, Reader), `World/`, `Graphics/` (Atlanten, `IsoMapRenderer`, Übersichtskarte), `Media/` (BMP/WAV/MIDI/AVI, MIDI-Synthesizer, SoundFont-Musik über MeltySynth, `AudioMixer`/`GameAudio`), `Simulation/` (`GameState`: Monatsabrechnung nach Original in `GameState.Settlement.cs`, Ziele, Straßen, Gelände, Speichern), `Ui/` (**komplette Spieloberfläche im Original-Skin**, rendert in einen Framebuffer) |
| `src/OpenHolidayIsland.Launcher` | Headless-CLI: lädt Installation + Szenario |
| `src/OpenHolidayIsland.Tools` | Entwickler-CLI: `render`, `grids`, `sprite`, `crop`, `bmp2png`, `cells`, `play`, `roads`, `roadcheck`, `harborcheck`, `iso` (Disc-Image entpacken) … siehe `Program.cs` |
| `src/OpenHolidayIsland.AssetViewer` | WPF-Viewer (net10.0-windows) + `wwwroot`; nur Windows |
| `src/OpenHolidayIsland.App` | Das Spiel (Programm `OpenHolidayIsland`): dünner SDL3-Host (`ppy.SDL3-CS`), zeigt den Framebuffer von `GameUi`, leitet Eingaben weiter, gibt den Mischer aus |
| `run-linux.sh`, `publish.sh`, `publish.ps1` | Bauen/Starten unter Linux, eigenständige Pakete nach `dist/` |
| `tests/OpenHolidayIsland.Core.Tests` | xUnit-Tests des Kerns |
| `../private/ghidra/` | Ghidra-Projekt + Export `src/HOLIDAY.EXE.c` (~97k Zeilen, 3 MB), `.h`, `strings.tsv` |
| `../private/otvdm/` | winevdm zum Ausführen des Originals (Win16) auf 64-bit-Windows |
| `../private/data/` | Originaldaten/Installationen (`cd`, `installdir`, `cd-en`, `cd-ext`, …); das Spiel nimmt ohne `--install` zuerst `cd-ext` |
| `../private/screenshots/` | `krnl386_*` = Original unter otvdm; `VirtualBox_xp_*` = Original in Windows-XP-VM (Verhaltens-/Layoutreferenz); weitere Referenzbilder |

## Befehle

```sh
dotnet restore OpenHolidayIsland.sln
dotnet test OpenHolidayIsland.sln                                    # xUnit
dotnet format OpenHolidayIsland.sln --verify-no-changes --no-restore # muss sauber sein
dotnet run --project src/OpenHolidayIsland.Launcher -- ../private/data/cd CD/SZENARIO/GELD.HIS   # Installationsordner + Szenario
dotnet run --project src/OpenHolidayIsland.Tools -- render ../private/data/cd SZENARIO/GELD.HIS out.png 31 106
```

`OpenHolidayIsland.sln` enthält auch das WPF-Projekt; auf Nicht-Windows `OpenHolidayIsland.Linux.slnf` benutzen.

Spiel starten: `./run-linux.sh` bzw. `dotnet run -c Release --project src/OpenHolidayIsland.App`. Datenordner per `--install=PFAD`, Env `OPENHOLIDAYISLAND_DATA`, sonst `../private/data/cd-ext` vor `../private/data/cd`. Weitere Optionen: `--scenario=NAME`, `--scale=N`, `--nointro`, `--screenshot=DATEI`. Ohne Bildschirm/Soundkarte: `SDL_VIDEO_DRIVER=dummy`, `SDL_AUDIO_DRIVER=disk` mit `SDL_AUDIO_DISK_OUTPUT_FILE=DATEI` (rohes S16, Stereo, 44100 Hz).

**Oberfläche kopflos prüfen** (bevorzugt, vergleicht direkt mit `../private/screenshots/`):

```sh
dotnet run -c Release --project src/OpenHolidayIsland.Tools -- ui ../private/data/cd size=800x600 scenario=SZENARIO/GELD.HIS key=Escape key=Finance shot=out.png
dotnet run -c Release --project src/OpenHolidayIsland.Tools -- ui ../private/data/cd modern=0 scenario=SZENARIO/GELD.HIS key=Escape click=125,47 shot=original.png
```

Schritte siehe `src/OpenHolidayIsland.Tools/UiScript.cs`.

## Arbeitsregeln

- **Core bleibt SDL-frei.** Parser, Weltmodell, Simulation, Oberfläche und Eingaberegeln dürfen nichts aus `SDL.*` kennen; SDL nur in `src/OpenHolidayIsland.App`.
- **Nur Belegtes benennen.** Unbekannte Felder bleiben roh/opak (`RawData`, „Feld N“); keine Semantik raten. Belege = Decompilat-Stelle (`FUN_xxxx_yyyy`, Exportzeile), Screenshot oder verifiziertes Rendering. Neue Erkenntnisse mit Beleg in `ANALYSE.md` ergänzen; Platzhalter (Startgeld, Gästemodell, Baubarkeitsregeln) als „nicht Original“ kennzeichnen.
- **Legacy-Eigenheiten erhalten:** Texte Windows-1252, feste 5-Zeichen-Spalten in `HAUSPOS`/`HAUSNR`/`GROUNPOS`/`GROUNDNR`/`STRASPOS`/`FLUSSPOS` (Rest der Zeile = Kommentar), unbekannte Text-/Fußzeilen nicht verwerfen, Pfade case-insensitiv und `/`+`\` tolerant über `GameDataFileSystem` (nie rohe `File.*`-Pfade aus Daten).
- **Win16/DOS-Abhängigkeiten nicht portieren** (int 21h, Global-Heap, MCI, WaveOut, VESA/GDI) – durch moderne Adapter ersetzen.
- **Neue Reader/Regeln mit Test** in `tests/OpenHolidayIsland.Core.Tests`; Tests laufen auch ohne Originaldaten, wo möglich (synthetische Fixtures).
- **Auflösung:** `UiCanvas` rechnet in Spiel-Einheiten; die moderne Oberfläche rendert mit `GameUi.PixelScale` Bildpunkten je Einheit, auch gebrochen (1,25; Rechtecke über `ToPixels` runden, nie Größen mit `Scale` multiplizieren und abschneiden). Nie direkt in `canvas.Target` rechnen, ohne `Scale` zu beachten; kopflos prüfen mit `screen=3584x2016,125` oder `pixelscale=2`, Zeiten mit `bench=40`.
- **Zwei Oberflächen:** Die originale Darstellung bleibt originalgetreu; Neues (nicht Original) gehört in die moderne (`UiWindow.Modern.cs` liefert Bausteine, Schriftatlas aus `tools/fontatlas`).
- Rendering gegen das Original prüfen: `Tools render` und die Screenshots in `../private/screenshots/` vergleichen.
- Hinweis aus `HANDOFF.md`: erst Asset Viewer fertigstellen, dann Spiellogik erweitern.

## Wichtige Formate und Befunde (Kurzfassung)

- Das Datensegment der `HOLIDAY.EXE` ist NE-„iterated data“: Anfangswerte von `DAT_1110_*` im Ghidra-Export sind falsch; mit `tools/NeDisasm … dump 1110:…` lesen.
- `.MAP`/`.HIS`: 7-Byte-Versionspräfix (`05 "1.000" 00`), zwei Namenstabellen (je 9 Slots à 0x100 B, relativ ab 0x3f/0x93f), **neun 251×251-Byte-Grids** ab `0x1147` (Index `row*251+col`, Spielfeld 1..249), Objektpool (1601 × 40 B) ab `0xa0941`.
- Grids: 0 Höhe, 1 Bodentyp, 2 Gebäudetyp (255 = keins, 12 = Palme, 31 = Baustelle), 3 Hangform (16 = flach), 4 Teilnummer/Variante; 5–8 noch offen.
- Rendering: Kachel links oben `x = 32*(row-col)`, `y = 16*(row+col)`, Höhenanhebung 9 px/Stufe; Sprites aus Atlanten (`GFXGROUN`, `GFXHAUS1/5/6/9`, `GFXPALM2`, `GFXFLUG`) mit AND-Maske, dann OR-Sprite. Rotationen 1–3 (`DARSTELL.DAT`) noch nicht umgesetzt.
- Hinter den Rastern: Gebäudelisten ab `0x9FAD5`, Kontenblock 1174 Bytes vor Dateiende (`Data/LegacyScenarioState.cs`); der Objektpool-Offset `0xa0941` ist falsch.
- Gebäudedaten: `HAUSDATA` (Bauzeit, Kapazität, Art …), `HAUSNR`→`HAUSPOS` (Sprites), `HAUSPREI` (Preis/Unterhalt/Einnahmen), `BAUMENU` (4 Ansichtsrichtungen je Eintrag), Namen aus `TEXTE/HAUSNAME.TXT`.
- Erweiterung = Ordner `UPGRADE` auf den Discs (überschreibt `DATA`; `GameDataInstallation` bevorzugt ihn). Zahlentabellen sind in DE und EN identisch, nur Texte/Menüs/Sprachordner unterscheiden sich.
- `HIGHSCOR.WAV` ist kein WAV, sondern ein eigenes Highscore-Format.

## Stand (2026-12-03)

Läuft: Start- und Szenariodialog, Hauptfenster mit Werkzeugleiste, Baumenü, Bauen/Abreißen/Straßen/Land heben und senken, Finanzen (Schreibtisch, Bilanz, Graphen), Gebäudeübersicht, Übersichtskarte (5 Ansichten), Optionen, Pause, Dateimenü (eigenes Speicherformat `.ohsave`), Info-Boxen, Geräusche, Musik (eigener Synthesizer oder SF2-Bank), Vorspann und Nachrichtenfilme (eigener Cinepak-Dekoder), die aus dem Code rekonstruierten Computergegner (`GameState.Opponents.cs`) und die Monatsabrechnung (Gäste je Insel, Inselqualität, Ruf, Preise, Verfall), Schwierigkeitsgrade, Szenarioziele aller zwölf Szenarien (mit Erweiterung, Baumenü aus der `.HIS`, Abspannfilme), Ereignisse aus `EREIGNIS.DAT`/`EREIGN1-12.DAT` (neue Gebäude, Auktionen mit Mitbietern, Wettbewerbe, Katastrophen), Gebäudeverkauf und Sabotage nach Original (Test-Spielstände: `Tools testsave`), Zoom und seitliches Scrollen, moderne Oberfläche als Vorgabe (Knopfleiste an jedem Rand; Größe, Filmdarstellung und Mausrad-Zoom einstellbar; Holiday-Credits; Debug-Menü F12; `Ui/Modern/`, je Fenster `Ui/Windows/*.Modern.cs`; Umschalter `UiSettings.Modern`, ohne ihn reine Original-Optik – beide Wege beim Ändern eines Fensters pflegen), Standardspiel mit eigenem Inselgenerator (`World/IslandGenerator.cs`, nicht Original; ohne Flüsse).

Offen: Auktionsanimation, Punktabrechnung/Highscore, CD-Audio, englische Fassung, originaler Inselgenerator mit Flüssen, Figuren/Animationen (`ANIMDAT*`), Rotationen (`DARSTELL.DAT`), Brücken, Fundament-Sprites an Hängen, Laden originaler Spielstände, Milchglas und Einblenden der Fenster (Stufen 2/3 in `TODO.md`). Das SDL-Frontend ist unter Linux (Wayland und X11) gestartet und mit eingespeisten Ereignissen geprüft; eine Abnahme von Hand (`PLAN_ENGINE.md`) und ein Test unter Windows stehen aus.
