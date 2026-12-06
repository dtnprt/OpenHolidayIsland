# Plan: von Godot auf eine eigene Laufzeit umsteigen

Stand: 2026-12-02. **Umgesetzt** (Schritte 0 bis 5) mit SDL3 über `ppy.SDL3-CS`; Godot ist entfernt.
Offen sind die Abnahme von Hand (Liste unten), ein Test unter Windows und der optionale Actions-Lauf.
Abweichung vom Plan: Godot wurde vor der Abnahme entfernt (über Git wiederherstellbar). Der folgende Text ist
der ursprüngliche Plan.

## Ausgangslage

Die eigentliche Engine ist schon eigen: `OpenHolidayIsland.Core` liest die Daten, simuliert, zeichnet die ganze
Oberfläche in Software in einen RGBA-Framebuffer (`Ui.GameUi`) und dekodiert Ton und Filme.

Godot erledigt nur noch (zusammen ca. 470 Zeilen in `godot/scripts/`):

| Aufgabe | heute |
|---|---|
| Fenster, Vollbild, ganzzahlige Skalierung | `GameRoot` |
| Framebuffer anzeigen (eine Textur) | `GameRoot.Present` |
| Maus, Rad, Tasten, Texteingabe, Touchpad-Gesten | `GameRoot` |
| Datenordner und Spielstandordner finden | `GameRoot` |
| Geräusche, Musikschleife, Filmton | `AudioPlayer` |

Dafür braucht es heute den Godot-Download (ca. 100 MB), eine zweite Projektstruktur und `net8.0` neben `net10.0`.

## Ziel

Ein normales .NET-Programm `OpenHolidayIsland` ohne Editor und ohne Godot, als eigenständiges Paket für Linux und
Windows baubar (`dotnet publish --self-contained`). Nutzer brauchen dann nur das Paket und die Originaldaten.

Nicht Ziel: Neuschreiben der Oberfläche, 3D/Shader-Effekte, eigene Fenster- oder Audiotreiber.

## Entscheidung: Plattformschicht

| Variante | Bewertung |
|---|---|
| **SDL3 über C#-Bindings (Empfehlung)** | Fenster, Eingabe, Texteingabe, Audio, Benutzerordner aus einer Hand; X11 und Wayland; klein |
| SDL2 über Bindings (z. B. Silk.NET) | sehr erprobt, aber die ältere Linie |
| raylib-cs | sehr einfach, schwächer bei Texteingabe, Gesten und Mehrmonitor/HiDPI |
| Silk.NET mit GLFW + OpenGL + OpenAL | mehr eigener Code ohne Gewinn für ein 2D-Framebuffer-Spiel |
| MonoGame / Avalonia | bringen wieder ein großes Framework mit |
| X11/Wayland/Win32/ALSA direkt | viel Aufwand, viele Fehlerquellen, kein Nutzen |

"Eigene Engine" heißt damit: Spiel, Darstellung, Mischer und Oberfläche gehören uns; SDL ist nur der Treiber zum
Betriebssystem.

## Zielstruktur

```
src/OpenHolidayIsland.Core     unverändert, plus: Platform/ (Eingabeabbildung, Skalierung, Pfadsuche), Media/AudioMixer
src/OpenHolidayIsland.App      neu: SDL-Host (Fenster, Ereignisse, Textur, Audioausgabe)
src/OpenHolidayIsland.Tools    unverändert (kopflose Prüfung der Oberfläche)
godot/                   entfällt am Ende
```

## Schritte

Jeder Schritt endet mit einem lauffähigen Stand und einem Commit. Godot bleibt bis Schritt 5 benutzbar.

### 0. Machbarkeitsprobe
- Bindings-Paket auswählen und prüfen: Lizenz, gepflegt, liefert native Bibliotheken für `linux-x64` und `win-x64` mit.
- Minimalprogramm: Fenster, ein Frame aus `GameUi.Render()`, Mausklick.
- `dotnet publish -r linux-x64 --self-contained` und auf einem echten Linux starten.
- **Fertig, wenn** das Startbild unter Windows und Linux erscheint. Sonst auf SDL2 ausweichen.

### 1. Frontend-Logik in den Core ziehen
- Skalierungsberechnung, Tastenbelegung (inkl. WASD gegen Texteingabe), Maus/Rad-Regeln (Strg, Shift, Kipprad),
  Gestenschwellen und Datenordnersuche aus `GameRoot` in `Core/Platform` verschieben.
- Godot benutzt diese Klassen sofort mit, damit sich beide Frontends gleich verhalten.
- **Fertig, wenn** die Regeln Tests haben.

### 2. SDL-Host: Bild und Eingabe
- Streaming-Textur, Nächster-Nachbar-Skalierung, Fenstergröße änderbar, F11 Vollbild, HiDPI.
- Alle Ereignisse an `GameUi`; Texteingabe für den Spielernamen (inkl. Umlaute).
- Nur neu zeichnen, wenn `GameUi.Dirty`; sonst schlafen (spart Akku).
- Parameter wie bisher: `--install`, `--scenario`, `--scale`, `--nointro`, `--screenshot`.
- **Fertig, wenn** man ohne Ton vollständig spielen kann.

### 3. Ton
- Eigener Softwaremischer im Core: Effektstimmen, Musikschleife, Filmton, Lautstärken, Absenken der Musik bei Filmen.
- MIDI weiterhin im Hintergrund über `MidiSynthesizer` rendern.
- SDL liefert nur die Ausgabe (ein Audiostrom).
- **Fertig, wenn** der Mischer Tests hat und Effekte, Musik und Filme wie heute klingen.

### 4. Spielstände, Pakete, Startskripte
- Benutzerordner nach Plattformregeln (Linux `~/.local/share/OpenHolidayIsland`, Windows `%APPDATA%\OpenHolidayIsland`).
- Vorhandene Spielstände und Einstellungen aus dem Godot-Ordner (`.../app_userdata/OpenHolidayIsland/saves`) einmalig übernehmen.
- Skripte `publish.sh` / `publish.ps1`; `run-linux.sh` startet nur noch `dotnet run` bzw. das Paket.
- Optional: Gitea-Actions-Lauf auf dem eigenen Server, der Tests unter Linux ausführt und Pakete baut
  (setzt einen eingerichteten Runner voraus).
- **Fertig, wenn** ein Paket auf einem Linux ohne .NET-Installation startet.

### 5. Godot entfernen
- Abnahmeliste (unten) auf beiden Systemen abhaken, dann `godot/` löschen, `net8.0` aus dem Core nehmen,
  README und CLAUDE.md anpassen.

## Abnahmeliste

- [ ] Vorspann mit Ton, per Klick überspringbar
- [ ] Startdialog, Namenseingabe, Szenario- und Standardspiel
- [ ] Bauen, Abreißen, Straße ziehen, Land heben/senken
- [ ] Scrollen (Tasten, rechte Maustaste, Rad, Shift+Rad, Touchpad), Zoom (Strg+Rad, +/-, 0)
- [ ] Alle Fenster verschieben und schließen, moderne und originale Oberfläche umschalten
- [ ] Geräusche, Musikwechsel, Nachrichtenfilme, Lautstärkeregler
- [ ] Speichern, Laden, alte Godot-Spielstände
- [ ] Fenstergröße, Vollbild, Skalierung auf 1080p und 4K

## Risiken

| Risiko | Gegenmaßnahme |
|---|---|
| Linux bisher ungetestet (kein Linux/WSL auf dem Entwicklungsrechner) | schon in Schritt 0 auf echtem Linux prüfen; VM, WSL oder Runner einrichten |
| Bindings unreif oder ohne native Bibliotheken | Probe in Schritt 0; Ausweichweg SDL2 |
| Fingergesten je nach SDL-Version und System eingeschränkt | Zoom bleibt über Rad, Tasten und Knöpfe erreichbar |
| Software-Rendering bei 4K | ganzzahlige Skalierung hält den Framebuffer klein; Kartenebene wird schon zwischengespeichert |
| Knackser beim Ton | Mischer mit festem Puffer, kein Rendern im Audio-Rückruf |

## Aufwand

Überschaubar, weil nur die ca. 470 Zeilen Frontend ersetzt werden; grob 600 bis 900 Zeilen neuer Code. Das größte
Unbekannte ist nicht der Code, sondern die Prüfung auf echten Linux-Systemen.

## Offene Entscheidungen

1. SDL3 (Empfehlung) oder SDL2?
2. Gibt es ein Linux-System oder eine VM zum Testen, bzw. soll ein Runner auf dem Gitea-Server eingerichtet werden?
3. macOS mitliefern? (kostet wenig Code, aber Testaufwand)
