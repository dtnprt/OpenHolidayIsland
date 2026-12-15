<p align="center"><img src="docs/logo/logo-lang-wortmarke-hell.svg" alt="OpenHolidayIsland" width="600"></p>

# OpenHolidayIsland

Neuimplementierung der Engine von **Holiday Island** (1996). OpenHolidayIsland liest die Originaldaten einer
lokalen Installation (Grafik, Tabellen, Texte, Szenarien, Ton) und stellt die Oberfläche im Original-Look dar.

Website mit Anleitung und Downloads: <https://dtnprt.github.io/openholidayisland/>

<p align="center"><img src="docs/screenshots/hero.png" alt="Eine Ferieninsel in der modernen Oberfläche" width="900"></p>

## Bilder

| | |
|---|---|
| <img src="docs/screenshots/build.png" alt="Baumenü"> | <img src="docs/screenshots/finance.png" alt="Finanzen"> |
| Baumenü mit Vorschau, Preis und Kapazität | Finanzen: Werbung, Renovierung, Versicherung, Kredit |
| <img src="docs/screenshots/overview.png" alt="Übersichtskarte"> | <img src="docs/screenshots/original.png" alt="Original-Look"> |
| Übersichtskarte mit Besitzern, Lage, Natur und Auslastung | Die Oberfläche im Original-Look |
| <img src="docs/screenshots/options-original.png" alt="Optionen im Original-Look"> | <img src="docs/screenshots/english.png" alt="Englische Fassung"> |
| Optionen des Originals, dazu der Schalter zur modernen Oberfläche | Läuft auch mit den Daten der englischen Fassung |

Alle Bilder zeigen die Grafik einer eigenen Installation des Originalspiels; das Repository enthält keine Spieldaten.

## Voraussetzungen

- Eine Kopie der Originaldaten (Ordner mit `DATA`, `GRAFIK`, `TEXTE`, `SZENARIO`, `SOUND`, `MUSIK`, …),
  z. B. unter `data/cd`; eine Installation mit Erweiterung (Ordner `UPGRADE`, zwölf Szenarien) unter
  `data/cd-ext` hat Vorrang
- [.NET SDK 10](https://dotnet.microsoft.com/download) (zum Bauen; fertige Pakete brauchen kein .NET)

SDL3 (Fenster, Eingabe, Ton) kommt über das NuGet-Paket `ppy.SDL3-CS` mit.

## Installation unter Windows

Jedes Release enthält `OpenHolidayIsland-<version>-win-x64-setup.exe` (Windows 10 oder 11). Der Installer richtet das Spiel
ohne Administratorrechte für den angemeldeten Benutzer ein; die Deinstallation lässt Spielstände und Spieldaten stehen.
Er ist nicht signiert, Windows meldet deshalb „Der Computer wurde durch Windows geschützt“: über „Weitere Informationen“
und „Trotzdem ausführen“ geht es weiter.

Die Spieldaten bringt er nicht mit. Liegen sie neben dem Installer, übernimmt er sie (nur, wenn es noch keine gibt):

- ein Ordner `cd-ext`, `cd` oder `cd-en` (auch unter `data\`) wird nach `%APPDATA%\OpenHolidayIsland\data` kopiert;
- sonst richtet das Spiel die Daten aus einem Abbild der CD ein (`.cue`, `.iso` oder `.mdf` neben dem Installer);
- ohne beides fragt das Spiel beim ersten Start nach einem Abbild.

## Starten

```sh
./run-linux.sh                       # Linux, Daten aus data/cd-ext bzw. data/cd
./run-linux.sh --install=/pfad/zur/installation
./run-linux.sh --scenario=SURFER     # direkt in ein Szenario
```

Windows:

```powershell
dotnet run -c Release --project src/OpenHolidayIsland.App -- --install=C:\Pfad\zur\Installation
```

| Option | Wirkung |
|---|---|
| `--install=PFAD` | Datenordner (sonst `OPENHOLIDAYISLAND_DATA`, `data/cd-ext` oder `data/cd`) |
| `--import=ABBILD` | Spieldaten einmalig aus einem Abbild der CD einrichten (`.iso`, `.bin`, `.cue`, `.mdf`), danach startet das Spiel |
| `--import-only` | mit `--import`: nur einrichten und beenden (so ruft der Installer es auf) |
| `--scenario=NAME` | direkt in ein Szenario starten |
| `--scale=N` | feste ganzzahlige Skalierung |
| `--fullscreen`, `--window` | im Vollbild bzw. im Fenster starten |
| `--nointro` | Vorspann überspringen |
| `--touch` | Fingerbedienung (nicht Original): Tippen klickt, Ziehen schiebt die Karte (mit Straße/Abriss: malt), zwei Finger zoomen, langes Drücken bricht das Werkzeug ab; alles so groß wie möglich. Die Maus spielt dabei einen Finger. Auf Touchscreens schaltet sich der Modus beim ersten Finger selbst ein |
| `--no-update-check` | beim Start nicht nach einer neuen Version suchen (auch in den Optionen abschaltbar; gesendet wird nichts, es wird nur die öffentliche Release-Liste gelesen; Pakete werden per SHA-256 geprüft) |
| `--screenshot=DATEI` | Fensterinhalt speichern und beenden |

Einstellungen liegen unter `~/.local/share/OpenHolidayIsland/saves` bzw. `%APPDATA%\OpenHolidayIsland\saves`, die
Spielstände darin im Unterordner `games` (Stände älterer Versionen werden beim Start dorthin verschoben). Gibt es den
Ordner noch nicht, werden die Spielstände der früheren Godot-Version beim ersten Start übernommen.

## Pakete bauen

```sh
./publish.sh linux-x64 win-x64       # unter Windows: ./publish.ps1
```

Den Windows-Installer baut `./installer/build.ps1` (Windows mit [Inno Setup](https://jrsoftware.org/isdl.php)).

Die Pakete unter `dist/` enthalten die .NET-Laufzeit und SDL3, aber keine Spieldaten. Diese gehören nach
`data/cd-ext` bzw. `data/cd` neben das Programm oder werden mit `--install=PFAD` angegeben.
Am einfachsten richtet das Spiel sie selbst aus einem Abbild der eigenen CD ein:
`OpenHolidayIsland --import=holiday.iso` kopiert die benötigten Dateien (ohne Setup) in den Benutzerordner
(`~/.local/share/OpenHolidayIsland/data`, unter Windows `%APPDATA%\OpenHolidayIsland\data`), danach genügt ein
Start ohne Angaben. Bei einem `.cue` werden auch die Audiospuren übernommen (die erweiterte deutsche Disc hat zwei); sie erscheinen in
der Musikauswahl der modernen Optionen als „CD-Track 1“ und „CD-Track 2“. Im Original spielte sie ein eigenes
Programm der Disc ab.

## Android (Vorschau)

`./build-android.sh` baut eine APK nach `dist/android/` (braucht den .NET-Workload `android` und ein Android-SDK; ohne
Workload im System-.NET z. B. `DOTNET=~/.dotnet/dotnet ./build-android.sh`). Es ist derselbe SDL-Host wie am Rechner;
Bedienung wie bei `--touch`. Die Spieldaten kommen in den App-Ordner, erreichbar per USB:
`Android/data/io.github.dtnprt.openholidayisland/files/OpenHolidayIsland/` – entweder ein Abbild der CD (`.cue` mit
`.bin`, `.iso`, `.mdf`), das beim Start eingerichtet wird, oder die Ordner der CD als `data/cd-ext`. Auf einem Gerät noch
nicht erprobt; die Touch-Oberfläche nach Entwurf ist in Arbeit.

## Bedienung

| Eingabe | Wirkung |
|---|---|
| Linksklick | Knöpfe, Bauen, Information zu Feld oder Gebäude |
| Rechtsklick | Werkzeug ablegen |
| Rechte/mittlere Taste ziehen, Pfeile, WASD (Shift: schneller) | Karte verschieben |
| Mausrad | Karte hoch/runter |
| Shift + Mausrad, Mausrad kippen, Touchpad | Karte links/rechts |
| Strg + Mausrad, `+` / `-`, Zwei-Finger-Zoom | Zoom (25 % bis 400 %) |
| Option „Mausrad zoomt“ | Mausrad und Strg + Mausrad tauschen über der Karte die Rollen |
| `0` | Zoom 100 % (Normalgröße) |
| Q / E, Kompass unten rechts | Karte drehen |
| Leertaste | Pause |
| 1 / 2 / 3 | Spielgeschwindigkeit |
| 4 | Vorspulen bis zur nächsten Meldung, höchstens ein Jahr (nur moderne Oberfläche) |
| F / M / G / B / O | Finanzen / Übersichtskarte / Gebäudeübersicht / Baumenü / Optionen |
| R / X / I | Straße / Abreißen / Information |
| L | Farbebene wechseln: Auslastung, Zustand, Anschluss, Lage (nur moderne Oberfläche) |
| P, Kennzahl „Probleme“ | Problemliste „Was läuft schief?“, Klick springt hin (nur moderne Oberfläche) |
| N | Minikarte neben den Zoom-Knöpfen ein/aus; Klick oder Ziehen springt hin (nur moderne Oberfläche) |
| Z | Letzten Bau-, Straßen-, Abriss- oder Geländeschritt rückgängig machen, nur am selben Spieltag (nur moderne Oberfläche) |
| F5 | Schnellspeichern |
| F11, Alt+Enter | Vollbild ein/aus (bleibt gespeichert; auch in den Optionen der neuen Oberfläche) |
| Optionen → „Währung“ | Holiday-Credits (Zeichen: H mit zwei Strichen, nur moderne Oberfläche) oder DM |
| F12 (oder Optionen → „Debug …“) | Debug-Menü: alle Parameter ansehen und ändern (nur moderne Oberfläche) |
| Esc | Fenster schließen / Werkzeug ablegen |

## Auto-Save

Das laufende Spiel wird zu jedem Monatsbeginn gesichert (`Autosave 1` ist der neueste von drei Ständen) und beim
Beenden oder bei „Neues Spiel“ als `Autosave (Beenden)`. In den Optionen der neuen Oberfläche: monatlich,
quartalsweise, jährlich oder aus; die Anzahl der Stände steht im Debug-Menü. Ein verlorenes Spiel überschreibt nichts.

## Spielstände abgleichen

Mit einem [Campsite](https://github.com/dtnprt/campsite)-Server bleiben die Spielstände auf mehreren Geräten gleich
(nicht im Original). In der Spielstandliste der modernen Oberfläche „Abgleich …“ wählen, die Adresse des Servers
eingeben und „Gerät koppeln“: Das Spiel zeigt einen Code, den man auf der Seite des Servers bestätigt. Danach wird beim
Start, nach jedem Speichern, nach dem Auto-Save und beim Beenden im Hintergrund abgeglichen (abschaltbar). Abgeglichen
wird nur der Ordner `games`, nie die Einstellungen. Wurde ein Stand auf zwei Geräten geändert, fragt das Fenster, welcher
gilt. Der Zugang liegt in `saves/campsite/credentials`; „Trennen“ löscht ihn. Unverschlüsseltes `http://` geht nur zu
diesem Rechner (Testserver).

## Musik mit SoundFont

Ohne weiteres spielt ein eingebauter, schlichter Synthesizer die MIDI-Titel. Besser klingt es mit einer
General-MIDI-Bank im Format **SF2** (SFZ und SF3 gehen nicht). Die Datei in einen dieser Ordner legen:

- `~/.local/share/OpenHolidayIsland/soundfonts/` (Windows: `%APPDATA%\OpenHolidayIsland\soundfonts\`)
- `soundfonts/` neben dem Programm
- Linux zusätzlich `/usr/share/soundfonts/`, `/usr/share/sounds/sf2/`

Die erste gefundene Bank wird benutzt; in den Optionen der neuen Oberfläche lässt sich neben „Musik“ eine andere
oder der interne Klang wählen. Empfohlen: [FluidR3](https://musical-artifacts.com/artifacts/1229) (151 MB, Spiegel
<https://archive.org/details/fluidr3-gm-gs>; unter Arch auch das Paket `soundfont-fluid`), erprobt ebenso mit
[GeneralUser GS](https://github.com/mrbumpy409/GeneralUser-GS) (31 MB). FluidR3 liegt im Repository unter
`soundfonts/` (Lizenzangaben der Quellen uneinheitlich, vor einer Weitergabe prüfen); zum Benutzen in einen der
Ordner oben kopieren. Das Abspielen übernimmt [MeltySynth](https://github.com/sinshu/meltysynth)
(MIT-Lizenz).

## Moderne und originale Oberfläche

Vorgabe ist eine neue Oberfläche über der Originalkarte: Startmenü mit Inselvorschauen, schwebende
Kennzahlen und Werkzeugdock, Baumenü mit Bildkarten, Gebäudekarte (Preis ändern, renovieren, abreißen),
Finanzen mit Diagrammen, sortierbare Gebäudeliste, glatte Schrift und Milchglas-Fenster. Sie nutzt Grafik und
Texte des Originals, ist aber **nicht im Original**.

Nur in der neuen Oberfläche (Optionen): die Größe von Fenstern und Knöpfen (automatisch ein Faktor je
900 Bildzeilen, sonst 100 % bis soviel wie in das Fenster passt; die Karte behält dabei ihre Größe) und die
Darstellung der Filme, die bildschirmfüllend laufen (Gelände erklärt die neue Oberfläche am Mauszeiger,
ohne Fenster): mit Zeilenraster („Zeilenfilm“), nur geglättet oder in
groben Pixeln. `--scale=N` legt die Vergrößerung fest vor.

Die originale Darstellung gibt es weiterhin: in den Optionen unter „Oberfläche“ auf „Original“ stellen.
Zurück geht es dort unten in den Optionen oder auf dem Startbildschirm unten rechts.

Die Schrift der neuen Oberfläche ist ein vorgerenderter Atlas aus Source Sans 3 (SIL Open Font License,
`src/OpenHolidayIsland.Core/Ui/Modern/FONT-LICENSE.md`).

## Entwicklung

```sh
dotnet test OpenHolidayIsland.Linux.slnf     # unter Windows auch: dotnet test OpenHolidayIsland.sln
```

Die Monatsabrechnung (Gäste, Inselqualität, Ruf, Preise, Kosten) und die Szenarioziele sind aus dem
Originalcode rekonstruiert. Auch die Computergegner folgen dem Originalcode. Nicht alles ist Original oder vorhanden:
Brücken, einige Figuren (Hai, Ölteppich, Flugzeuge) und das Laden originaler Spielstände fehlen noch;
Sabotage, Auktionen mit Mitbietern, Ereignisse, Highscore und Spielende sind dabei. Der Vorspann lässt sich mit einem Klick überspringen
oder mit `--nointro` abschalten.

## Lizenz und Hinweise

OpenHolidayIsland steht unter der **GNU General Public License, Version 3 oder später** (siehe `LICENSE`). Das gilt auch
für die Logos in `docs/logo`.

- Holiday Island ist ein Spiel von 1996. Dieses Projekt ist unabhängig und hat keine Verbindung zu den Herstellern.
  Spieldaten, Grafiken, Töne und Filme des Originals gehören nicht zum Projekt und werden nicht mitgeliefert; man braucht
  eine eigene Kopie des Spiels.
- Die Schrift der modernen Oberfläche (Source Sans, SIL Open Font License) liegt mit ihrer Lizenz unter
  `src/OpenHolidayIsland.Core/Ui/Modern/FONT-LICENSE.md`. SDL3 steht unter der zlib-Lizenz und kommt über das NuGet-Paket
  `ppy.SDL3-CS` (MIT). Die Campsite-Bibliothek in `src/Campsite` steht unter der MIT-Lizenz (`src/Campsite/LICENSE`).
- Beiträge sind willkommen; mit einem Beitrag stimmst du zu, dass er unter derselben Lizenz steht. Code aus Projekten mit
  anderer, nicht GPL-kompatibler Lizenz bitte nicht übernehmen (Dateiformate und Formeln als Fakten dagegen schon).

