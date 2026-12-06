# OpenHolidayIsland / OpenHolidayIsland – Analyse-Notizen

Stand: 2026-11-23

Dieses Dokument sammelt die bisherigen Untersuchungsergebnisse zur Reimplementierung
der Holiday-Island-Engine. Ziel ist eine Engine, die lokal vorhandene Originaldaten
einliest; Original-Assets sollen nicht mit der Engine ausgeliefert werden. Frontend ist
ein eigener SDL3-Host (`src/OpenHolidayIsland.App`).

## Projektbestand

- `data\HOLIDAY\` ist die installierte Spielversion. Sie umfasst 973 Dateien
  (ca. 213,6 MB). Spieldaten liegen unter `CD\DATA`, `CD\GRAFIK`, `CD\MAPS`,
  `CD\SZENARIO`, `CD\SOUND` und verwandten Verzeichnissen; zusätzlich gibt es
  benutzerspezifische Karten unter `MAPS\`.
- `data\Holiday Island (1996)(DE)\` enthält zusätzlich die Installationsdistribution
  (863 Dateien, ca. 208,2 MB).
- `ghidra\HolidayIsland.rep\` ist ein Ghidra-Projekt. Das Programm darin ist
  `HOLIDAY.EXE`. Der Export `ghidra\src\HOLIDAY.EXE.c` ist ca. 3,13 MB und hat
  97.684 Zeilen; `HOLIDAY.EXE.h` ist ca. 191 KB. Der C-Export enthält etwa
  2.549 Funktionen mit überwiegend generischen `FUN_...`-Namen.
- `ghidra\src\ExportStringAddresses.java` exportiert definierte Strings per
  Ghidra-Headless; `ghidra\src\strings.tsv` enthält 628 Strings mit Adresse,
  Datentyp und Wert (Strings ab fünf Zeichen).
- `references\openHI\` ist ein LÖVE2D-Prototyp von 2015, keine vollständige Engine.

## Ausführbare Datei und Laufzeit

- `data\HOLIDAY\HOLIDAY.EXE` hat die Signatur `NE` am MZ-Header-Offset `0x100`.
  Es ist ein 16-bit-Windows-NE-Programm, kein PE32/PE64-Programm.
- Der Ghidra-Einstieg `entry` (Exportzeile 1484) initialisiert Win16-Komponenten
  (`INITTASK`, `GETMODULEHANDLE`, `GETMODULEUSAGE`) und ruft Spielroutinen auf.
- Die String-Tabelle enthält `Borland Delphi` mit Copyright-Jahr 1995 sowie
  Delphi/VCL-typische Klassen- und Formnamen wie `TBaumenue`, `THauptschirm`,
  `TAuktionsform`, `TStartform`, `TOptionenform`, `TGeldmenuform` und
  `TUebersichtsmap2`. Event-Namen wie `FormCreate`, `FormShow`, `Timer1Timer`,
  `FilmPanelClick` und `PausebildClick` belegen eine formular- und
  ereignisgesteuerte Win16-Anwendung. Das passt zu Delphi 1; eine exakte
  Compiler-Version ist durch diese Strings allein nicht bewiesen.
- Die Datei-Prüfung `FUN_1100_08e1` delegiert an `FUN_1100_08ab`; der dekompilierte
  Code dieser Pfade enthält DOS-Interrupt-Aufrufe `int 21h`. Diese Abhängigkeit muss
  in einer modernen Engine durch portable Dateioperationen ersetzt werden.
- Der Code verwendet Win16-Global-Heap-Funktionen wie `GLOBALALLOC`/`GLOBALLOCK`
  sowie Multimedia-APIs: `MCISENDCOMMAND`, `MCIGETERRORSTRING` und
  `WAVEOUTGETVOLUME`/`WAVEOUTSETVOLUME`. Eingebettete Filterstrings nennen WAV,
  MIDI und Video for Windows. Audio-/Videowiedergabe ist daher an eine eigene
  plattformneutrale Laufzeitschicht zu entkoppeln.
- `FUN_1000_17bc` (Exportzeile 1818) enthält wiederholte Ressourcen-/Dateiprüfungen
  und Initialisierung im Umfeld der Musikwiedergabe. Die konkreten Prüfpfade sind
  noch nicht vollständig den String-Adressen zugeordnet.
- In `FUN_1088_0324` und `FUN_1090_2ce5` wird ein Array mit 40-Byte-Einträgen
  (`0x28`-Stride) bearbeitet. Sicher zugeordnete Felder: Typcode bei `+0x08`,
  Verhaltenscode bei `+0x17`, ein inkrementierter 32-Bit-Timer bei `+0x1a` und
  zwei Koordinatenpaare bei `+0x00`/`+0x02` und `+0x22`/`+0x24`. Das erste Paar
  wird für die isometrische Positionierung verwendet; das zweite wird beim
  Entfernen eines Objekts zum Aktualisieren des Karten-Overlays gelesen.
  `LegacyObjectRecord` stellt beide Paare sowie Typ, Verhalten und Timer bereit;
  die übrigen Felder bleiben opak.
- Die mitgelieferte `README.TXT` beschreibt historische Anforderungen wie
  256-Farben-Grafik, mindestens 640x480 (800x600 empfohlen), VESA-Unterstützung
  sowie getrennte MIDI-Musik und digitale Soundeffekte.

## Daten und Ressourcen

- Die installierte Version enthält 39 `.DAT`-Dateien unter `CD\DATA`. Beispiele:
  `GROUNDNR.DAT`, `GROUNPOS.DAT`, `GFXPOS.DAT`, `HAUSDATA.DAT`, `HAUSNR.DAT`,
  `HAUSPOS.DAT`, `ANIMDAT1.DAT` und `EREIGNIS.DAT`.
- Einige Tabellen sind lesbarer, zeilenorientierter Text mit Spalten aus Zahlen
  und Beschriftungen; andere Dateien müssen separat untersucht werden.
- Unter `CD\MAPS` liegt `TUTORIAL.MAP`; unter `MAPS` liegen `LAST.MAP` und eine
  weitere `TUTORIAL.MAP`. Die sechs Szenariodateien unter `CD\SZENARIO` haben die
  Endung `.HIS` und sind binär. Ihr vollständiges Format ist noch nicht ermittelt.
- Die ausführbare Datei enthält Ressourcennamen und Verzeichnisse wie `Maps\`,
  `Szenario\`, `Grafik\`, `Sound\` und `SoundLo\`, außerdem Namen von `.DAT`,
  `.MAP`, `.HIS`, `.BMP`, `.WAV`, `.MID` und `.AVI`-Dateien. Es gibt auch Strings
  zu CD-/Setup-Hinweisen; die genaue Laufzeitprüfung ist noch nicht kartiert.
- Die adressierte String-Tabelle enthält `Last.map` bei `1110:02e3`, MIDI-Namen
  ab `1110:15ad` sowie MCI-Gerätetypen und den WAV/MIDI/AVI-Dateiauswahldialog
  im Segment `1308`. Die Strings zeigen Ressourcenkategorien und UI-Labels, aber
  noch nicht, welche konkreten Funktionen jede Datei laden.
- Die Grafikdaten enthalten 322 BMP-Dateien. `CD\GRAFIK\GFXGROUN.BMP` ist
  936x610 Pixel, 8-bit und unkomprimiert. Die anderen BMP-Header wurden ebenfalls
  als 8-bit-BI_RGB-Dateien erkannt.
- Der `CD`-Baum enthält 351 WAV-, 10 MIDI- und 46 AVI-Dateien (23 je
  `FILMHI`/`FILMLO`-Variante); zusätzliche installierte Laufzeitverzeichnisse
  enthalten weitere bzw. doppelte WAV- und MIDI-Dateien.
- Die untersuchten Texttabellen sind nicht alle gleich aufgebaut:
  `GROUNDNR.DAT` hat zwei Integer-Spalten und optionale `{...}`-Annotationen;
  `GROUNPOS.DAT` und `GFXPOS.DAT` haben sechs Integer-Spalten;
  `HAUSDATA.DAT` hat zehn Integer-Spalten, anschließend einen Namen und am Ende
  mehrzeilige Beschreibungstexte. `HAUSDATA.DAT` enthält 136 numerische Datensätze
  plus 13 nichtnumerische Textzeilen. Daher werden Tabellenzeilen zunächst
  generisch geparst und unbekannte Textzeilen erhalten, statt diese zu verwerfen.
- Die ersten sieben Bytes aller neun untersuchten `.MAP`-/`.HIS`-Dateien sind
  gleich strukturiert: Längenbyte `05`, ASCII-Version `1.000`, Nullbyte. Der
  erste Runtime-Grid-Block beginnt bei absolutem Offset `0x1147`.
- Im Decompilat sind neun separat allozierte 251x251-Byte-Felder erkennbar
  (`0xf619` Bytes je Feld). `FUN_1000_0c6a` liest neun solche Felder in der
  Reihenfolge der Globals `DAT_1110_5500` bis `DAT_1110_5520` (Schrittweite vier).
  Die sequenziellen Lesegrößen ordnen diese Folge den neun Dateiblöcken ab
  `0x1147` zu; der letzte Block endet bei `0x8b828`.
  `RuntimeGrids[0..8]` entspricht somit `DAT_1110_5500`, `5504`, `5508`, `550c`,
  `5510`, `5514`, `5518`, `551c`, `5520`. Die Namen der einzelnen Layer sind
  darüber hinaus noch nicht fachlich geklärt.
  `FUN_1000_3d54` verwendet den Zeilenstride 251 und greift nur für Koordinaten
  1 bis 249 auf `DAT_1110_551c` bzw. das übergebene Feld zu. Weitere Puffer
  (`0xf714`, `0x3e04`) existieren, sind aber nicht als Kartenlayer identifiziert.
- `FUN_1098_01c0` validiert Objektpositionen: an derselben Zelle müssen
  `DAT_1110_5504 == 2`, `DAT_1110_550c == 0x10`, `DAT_1110_551c == 0xff` und
  `DAT_1110_5508 == 0xff` gelten. Die Dateizuordnung ergibt dafür die
  Runtime-Grid-Indizes 1, 3, 7 und 2 in derselben Feldreihenfolge. Die Getter
  verwenden teils vertauschte Argumente, ergeben aber dieselbe
  `row * 251 + column`-Adresse. `LegacyMapRules.IsObjectPositionValid` prüft
  diese vier Layer direkt über die Runtime-Grids; außerhalb des Spielbereichs
  1..249 liefert sie `false`. Für `GELD.HIS` erfüllen 43.379 Zellen diese
  belegte Regel. Weitere Bewegungs-, Bau- oder Tickregeln sind noch nicht
  hinreichend belegt.
- Die neun absoluten Blockstarts sind `0x1147`, `0x10760`, `0x1fd79`, `0x2f392`,
  `0x3e9ab`, `0x4dfc4`, `0x5d5dd`, `0x6cbf6` und `0x7c20f`. Der Namensslot an
  `0x1146` hat in allen neun installierten Dateien die Länge null; der erste
  Rasterblock beginnt unmittelbar danach. Damit ist der zuvor vermutete
  Offsetkonflikt mit einem vollständig reservierten letzten Namensslot
  aufgelöst.
- `DAT_1110_6fd6` ist ein Laufzeitobjektpuffer mit `0xfa28` Bytes und
  40-Byte-Stride (1.601 Slots). `FUN_1088_868c` initialisiert Slots 1 bis 1.600.
  `FUN_1088_8a07` liest zuerst `0x14` Bytes und danach den 64.040-Byte-Pool.
  Die Loaderfolge in `FUN_1048_2a19` liest ohne Seek sequenziell aus derselben
  Datei: 6 Bytes, `0x9facf` Bytes in `FUN_1000_0c6a`, `0x76b` in
  `FUN_1068_32b5`, `0x2a2` in `FUN_1010_0d4c` einschließlich Unterfunktion und
  `0x44b` in `FUN_1008_539f`. Damit beginnt der `0x14`-Byte-Block bei
  `0xa092d` und der Objektpool bei absolutem Offset `0xa0941`. Dieser Offset
  und die vollständigen 1.601 Slots passen in allen neun installierten
  `.MAP`-/`.HIS`-Dateien. `LegacyScenarioReader` extrahiert den Block;
  `GameSession` hält ihn als `LegacyObjectPool`. `LegacyObjectRecord` macht die
  belegten Codes, den Timer und Rasterkoordinaten lesbar; alle übrigen
  Record-Felder bleiben unverändert roh. Da der Originalcode Slots anhand des
  Codes bei `+0x17` mit Wert null als frei auswählt, iteriert
  `EnumerateAllocatedRecords` über die belegten Slots 1 bis 1.600.

## Referenz `openHI`

- `grafik.lua` lädt nur `GRAFIK\GFXGROUN.BMP`, macht Schwarz transparent und legt
  neun 62x32-Quads fest.
- `main.lua` erzeugt ein zufälliges 200x200-Kachelraster. Die isometrische
  Platzierung entspricht `x = mapX + (y-x)*31`,
  `y = mapY + (x+y)*16 - offset`.
- Der Prototyp enthält einfache Kamerabewegung, aber keinen Parser für `.DAT`,
  `.MAP` oder `.HIS`, keine echte Karte und keine Spielsimulation.

## Original-Screenshots

- `screenshots\krnl386_000.png` zeigt den Startdialog mit Spielername/Farbe,
  Schwierigkeitsgrad und Inselparametern.
- `screenshots\krnl386_001.png` zeigt die Szenarioauswahl samt Kurzbeschreibung.
- `screenshots\krnl386_002.png` zeigt die Spielkarte mit Datum/Kontostand,
  Werkzeugleiste und einem Bau-Dialog. Dieser listet Angebote und zeigt
  Preis, Bauzeit, Unterhalt, Kapazität und Umsatz sowie „Bauen/Schließen“.
  Die Bilder dienen als Verhaltens-/Layoutreferenz; Originalgrafik bleibt lokal.

## Konsequenzen für die Reimplementierung

1. Datenzugriff auf einen vom Nutzer gewählten Installationsordner ausrichten;
   die Engine soll keine Original-Assets bündeln.
2. Einen Dateisystemadapter verwenden, der historische Pfade und gemischte
   Groß-/Kleinschreibung robust auflöst. Das ist besonders wichtig auf Linux und
   macOS, deren Dateisysteme üblicherweise case-sensitive sind.
3. Parser, Weltmodell und Simulation vom Rendering-Framework trennen. Godot kann
   die Darstellung übernehmen, muss aber nicht den Kern festlegen.
4. Zuerst einen lokalen Asset Viewer für Objekte, Eigenschaften und Grafiken
   fertigstellen; erst danach Spiellogik und Simulation anhand von
   Ghidra-Referenzen und Originalverhalten erweitern.
5. Win16/DOS-Dateizugriffe, Global-Heap-Aufrufe, MCI, WaveOut, VESA/GDI und
   Windows-spezifische Dialog-/Eingabepfade nicht direkt portieren, sondern durch
   moderne Plattformadapter ersetzen.

## C#-Neuentwicklung

C# ist für eine Reimplementierung geeignet. Das Ziel ist eine neue Engine, keine
mechanische Übersetzung des Delphi-/Win16-Decompilats:

- Den portablen Kern als eigenständige C#/.NET-Bibliothek strukturieren:
  Dateisystemadapter, Parser, Weltmodell, Simulation und Audio-/Medien-Schnittstellen.
- Rendering und Eingabe hinter einer Frontend-Schicht halten. Godot mit C# kann
  dieses Frontend bilden, ist aber nicht erforderlich und sollte nicht in die
  Parser- oder Simulationslogik hineinreichen.
- Für `.DAT`, `.MAP` und `.HIS` explizite Lesertypen mit Tests verwenden. Binärdaten
  mit festgelegter Byte-Reihenfolge und festen Integergrößen behandeln; Textdaten
  mit passender Legacy-Kodierung dekodieren.
- Die alte Win16-UI, VESA/GDI-Ausgabe, DOS-Dateisuche sowie MCI/WaveOut durch
  moderne Abstraktionen ersetzen, nicht nachahmen.
- Das konkrete Framework erst nach Festlegung der Zielplattformen auswählen:
  C#/.NET ermöglicht plattformübergreifenden Code, aber Rendering, Medien und
  Veröffentlichung hängen weiterhin vom gewählten Frontend und dessen Plattform-
  Unterstützung ab.

### Implementierungsstand

- `OpenHolidayIsland.sln` enthält `OpenHolidayIsland.Core` als frameworkunabhängige
  Klassenbibliothek und `OpenHolidayIsland.Core.Tests` als Testprojekt (beide .NET 10).
- `GameDataInstallation` erkennt die beiden bekannten Installationslayouts
  `CD\DATA` und `DATA`.
- `GameDataFileSystem` löst relative Pfade segmentweise case-insensitiv auf,
  akzeptiert `/` und `\` als Trenner und verweigert absolute Pfade sowie
  `.`/`..`-Segmente. Mehrdeutige Pfade werden als Fehler gemeldet.
- `GameDataCatalog` lädt beim Sessionstart alle `.DAT`-Dateien unter `CD\DATA`
  bzw. `DATA` mit Windows-1252 und erhält pro Zeile den Originaltext sowie den
  führenden Zahlenpräfix. Das sind generische Daten, noch keine fachlich
  interpretierten Spielregeln.
- `LegacyNumericTableReader` liest eine vorgegebene Anzahl Integer-Spalten,
  erhält Annotationen sowie nichtnumerische Kopf-/Fußzeilen und meldet beschädigte
  numerische Zeilen. `LegacyTextEncodings.Windows1252` dekodiert deutsche Alttexte.
- `LegacyBuildingCatalog` interpretiert `HAUSDATA.DAT` als zehn Zahlenfelder plus
  Namen und erhält nichtnumerische Textzeilen. Die zweite Zahl passt beim
  Hafen-Datensatz zur im Screenshot gezeigten Bauzeit; die vierte zur Kapazität.
  Die übrigen Zahlen sind noch nicht fachlich zugeordnet.
- `LegacyMapVersionPrefix` liest den bestätigten Längen-/Versionspräfix, ohne
  unbekannte Headerfelder als Kartendimensionen auszugeben. `LegacyScenarioReader`
  liest die festen Texttabellen, neun Runtime-Grid-Blöcke und den rohen
  Objektpool; weitere Felder und Simulationsregeln sind noch offen.
- `LegacyMapGrid` bildet ein einzelnes verifiziertes Laufzeitfeld mit dem
  251-Byte-Stride und dem belegten Spielbereich 1..249 ab. Die neun Felder sind
  als `GameSession.RuntimeGrids` in Dateireihenfolge verfügbar und entsprechen
  den Globals `DAT_1110_5500` bis `DAT_1110_5520` in 4-Byte-Schritten.
- `LegacyScenarioReader` liest den Versionspräfix und zwei Tabellen mit je neun
  längenpräfixierten Textfeldern aus `.HIS`-/`.MAP`-Dateien. Die Tabellen beginnen
  relativ zum Ende des Versionspräfixes bei `0x3f` und `0x93f`; die Slotgröße ist
  `0x100` Byte. Diese Offsets und Texte sind in allen neun installierten
  `.HIS`-/`.MAP`-Dateien geprüft. Die Werte sehen nach Spieler-/Gegnernamen aus,
  ihre genaue Rollenbeziehung ist aber nicht belegt. Der Parser liest neun
  gleich große Blöcke mit je `0xf619` (63.001) Bytes ab Offset `0x1147` und
  den Objektpool ab `0xa0941`. Die Grid-Reihenfolge entspricht der globalen
  Ladefolge; unbekannte Layersemantik und Bytes nach den Grids bleiben erhalten.
- `GameSession.Start` lädt eine Szenariodatei relativ zum Installationsordner.
  Dazu lädt sie die Datentabellen, den Building-Katalog, neun Runtime-Grids und
  den Objektpool. Die Session stellt außerdem die belegte Objektpositionsprüfung
  bereit.
  `OpenHolidayIsland.Launcher` ist bewusst ein plattformübergreifender, fensterloser
  CLI-Einstieg. `LegacySimulationState` kann den belegten Timer-Schritt für
  Verhaltenscodes 7 bis 9 ausführen; vollständiger Tick und Rendering fehlen.
  Lokaler Start:
  `dotnet run --project src\OpenHolidayIsland.Launcher -- data\HOLIDAY CD\SZENARIO\GELD.HIS`.
- Header-Reader für BMP, RIFF/WAVE, MIDI und AVI sind ergänzt. Die WAV-Auswertung
  liest Format-/Datenchunks und INFO-Metadaten; bekannte fehlerhafte Größenfelder
  in nachgestellten INFO-LIST-Chunks werden markiert, statt die Audiodaten zu
  verwerfen. Ein BMP mit zu groß deklariertem Dateiende liefert weiterhin seine
  Headerdaten und wird als abgeschnitten ausgewiesen.
- `IndexedBitmapReader` dekodiert unkomprimierte 8-Bit-BMPs inklusive Palette
  und normalisiert sowohl bottom-up- als auch top-down-Zeilen. Damit ist das
  lokale `GFXGROUN.BMP` (936x610, 256-Farben-Palette) ohne Grafikbibliothek als
  Pixelatlas lesbar; die Zuordnung der Runtime-Grids zu den Tiles bleibt offen.
- Prüfung auf dem lokalen .NET 10 SDK: alle 57 xUnit-Tests bestanden;
  `dotnet format OpenHolidayIsland.sln --verify-no-changes --no-restore` ist sauber.
  Zusätzlich die C#-Reader mit den lokalen Originaldateien ausgeführt:
  `HAUSDATA.DAT` ergab 136 numerische Zeilen und 13 erhaltene Textzeilen,
  `GROUNDNR.DAT` 95 Zeilen; Tutorial-MAP und GELD.HIS liefern beide Version `1.000`
  und positionieren den Stream nach sieben Bytes.
- Die Objektpositionsprüfung ist mit den Runtime-Grid-Indizes 1, 3, 7 und 2
  verbunden und über `GameSession.IsObjectPositionValid` erreichbar. Der
  Objektpool wird am belegten Offset `0xa0941` mit 1.601 40-Byte-Slots geladen;
  weitere Record-Felder bleiben unbekannt.
- Der aktuelle Launcherstart mit `GELD.HIS` lädt alle 39 Tabellen aus `CD\DATA`,
  136 Building-Definitionen, alle 18 Textslots, neun 251x251-Runtime-Grids und
  den Objektpool. Das bleibt ein headless Start des Kerns, keine grafische
  Spielsitzung.

### Vollständiger Scan der relevanten installierten Spieldateien

Am 2026-11-23 wurden die Reader über alle passenden Endungen im installierten
`data\HOLIDAY` ausgeführt. Die Zahlen beziehen sich auf die gesamte Installation,
also einschließlich doppelter Ressourcen unter `CD\` und den installierten
Laufzeitverzeichnissen:

| Endung | Erfolgreich | Gesamt | Aussage des Parsers |
|---|---:|---:|---|
| `.DAT` | 40 | 40 | Zeilen und führende Zahlenpräfixe; unbekannte Textteile bleiben erhalten |
| `.MAP` / `.HIS` | 9 | 9 | Versionspräfix, Namenstabellen, neun Grids und roher Objektpool; Tail erhalten |
| `.BMP` | 322 | 322 | BMP-/DIB-Header; `CD\GRAFIK\GFXGROU2.BMP` meldet abgeschnittene Payload |
| `.WAV` | 427 | 431 | WAV-Header; vier Dateien sind keine RIFF/WAVE-Dateien |
| `.MID` | 20 | 20 | MIDI-Header und Track-Verzeichnis, keine Event-Decodierung |
| `.AVI` | 46 | 46 | RIFF-Grenzen und Top-Level-Chunks/LISTs |

Die vier Dateien `HIGHSCOR.WAV` (zwei unter `CD\`, zwei installierte Kopien)
beginnen nicht mit `RIFF`; ihr Inhalt enthält stattdessen lesbaren Highscore-Text
und ist als eigenes, noch unbekanntes Highscore-Format zu behandeln. Die beiden
Texttabellen aller `.HIS`-/`.MAP`-Dateien liegen nach dem Versionspräfix bei
relativen Offsets `0x3f` und `0x93f`; neun Slots pro Tabelle sind jeweils `0x100`
Byte voneinander entfernt. Die Strings sind als längenpräfixierte Windows-1252-
Texte lesbar (z.B. `Spieler1`, `keiner`); die Bedeutung der zwei Tabellen ist
noch nicht gesichert. Mehrere echte WAV-Dateien haben am Dateiende ein `LIST/INFO`,
dessen Größenfeld größer als die
verbleibenden RIFF-Daten ist oder den Sentinel `0xffffffff` enthält. Ihre
INFO-Unterchunks sind innerhalb der tatsächlichen RIFF-Grenze lesbar; der Reader
markiert diesen Legacy-Fall und bewahrt die erkannten Unterchunk-IDs.

Der Scan verarbeitet die 40 `.DAT`-Dateien mit dem generischen Textparser; er
weist damit nicht nach, dass jede Tabelle semantisch interpretiert ist. Die neun
Grid-Blöcke und der rohe Objektpool sind nun im Runtime-Modell verfügbar; weitere
Layerbedeutungen und Payload-Felder bleiben unaufgeschlüsselt. Der neue Launcher
lädt Szenario und Datentabellen, aber noch keine sichtbare Spielschleife.
Installer-Komponenten, gepackte
Setup-Dateien, Win16-Programme/Bibliotheken, Hilfedateien und sonstige Endungen
wurden nicht als Spieldatenformate geparst. Innerhalb des `CD`-Baums liegen
39 `.DAT`, 1 `.MAP`, 6 `.HIS`, 322 `.BMP`, 351 `.WAV`, 10 `.MID` und 46 `.AVI`;
die höheren Gesamtsummen entstehen durch zusätzliche bzw. doppelte installierte
Dateien.

Die nun genauer zugeordneten Getter in `FUN_1098_01c0` prüfen vier Globals
(`DAT_1110_5504`, `DAT_1110_550c`, `DAT_1110_551c`, `DAT_1110_5508`), also
Runtime-Grid 1, 3, 7 und 2. Der Index `0` von `FUN_1000_3d54` bezeichnet dabei
Runtime-Grid 7 (`DAT_1110_551c`), nicht das erste der neun Felder. Die Bedingung
ist im Abschnitt „Daten und Ressourcen“ dokumentiert und im Kern umgesetzt.
Die vollständige fachliche Semantik der Felder bleibt offen.

## Grenzen des aktuellen Decompiler-Exports

Der C-Export ist Pseudocode, kein wiederherstellbarer Originalquelltext. Namen,
Typen und Far-Pointer-Aufteilung sind teils ungenau; globale Daten sind häufig nur
als `DAT_...` deklariert und initialisierte Stringwerte fehlen. Die ergänzende
String-Liste enthält Adressen und Werte, aber keine XRefs. Für eine belastbare
Zuordnung von Dateinamen zu Ladefunktionen müssen die Referenzen auf die
String-Adressen noch aus Ghidra ermittelt werden.

## Fortschritt

- 2026-11-23: Repository, Originaldistribution, installierte Version, `openHI` und
  Ghidra-Export inventarisiert; Win16-NE-Format und erste Laufzeitabhängigkeiten
  untersucht.
- 2026-11-23: `strings.tsv` per Ghidra 12.2 Headless erzeugt. Das bestehende
  Ghidra-Projekt war zunächst gesperrt; der erfolgreiche Export erfolgte durch
  temporären Headless-Import von `data\HOLIDAY\HOLIDAY.EXE`. Das Originalprojekt
  wurde dabei nicht geändert. Die Liste bestätigt Delphi/VCL-Formulare, MCI- und
  MIDI-Texte sowie `Last.map`. Ghidra meldete bei der Analyse einige Pcode-Warnungen
  zu nicht vorhandenen Speicherbereichen im Segment `1100`; der Import und der
  String-Export waren trotzdem erfolgreich. Diese Warnungen sind bei späteren
  Codefluss-Schlüssen zu berücksichtigen.
- 2026-11-23: C#/.NET als geeignete Sprache für eine saubere Engine-Neuentwicklung
  bewertet; Frontend/Framework bleiben offen.
- 2026-11-23: Erstes C#-Grundgerüst angelegt. Installationserkennung und
  case-insensitiver, relativ begrenzter Datei-Resolver implementiert; Tests decken
  beide Installationslayouts, gemischte Groß-/Kleinschreibung, fehlende Dateien
  und Pfadtraversal ab.
- 2026-11-23: Tabellensamples und neun `.MAP`-/`.HIS`-Header direkt verglichen.
  Numerische Tabellen haben variable feste Spaltenzahlen mit optionalen Textteilen;
  `HAUSDATA.DAT` enthält zusätzlich einen Textfuß. Den generischen Reader und
  Windows-1252-Decodierung ergänzt. Der bestätigte 7-Byte-Kartenversionspräfix ist
  implementiert; die Binärfelder danach bleiben bewusst opak. Die C#-Reader liefen
  erfolgreich gegen die lokale Installation. Die automatische Ghidra-String-XRef-
  Abfrage lieferte keine Referenzen und wurde nicht als Beleg für Feldsemantik
  verwendet. Nächster Schritt: tatsächliche Loaderfunktionen untersuchen, um
  Kartenfelder und Layer zu benennen, bevor `Map`-Modell und Simulation hinzukommen.
- 2026-11-23: Decompiler-Zugriffe auf `DAT_1110_551c` belegen ein 251x251-Byte-
  Laufzeitfeld mit Index `row * 251 + column` und Spielkoordinaten 1..249.
  `FUN_1030_2c5f` und `FUN_1088_868c` allozieren gemeinsam neun solcher Felder.
  `LegacyMapGrid` implementiert diese generische Laufzeitstruktur; keine Behauptung
  über Dateireihenfolge oder Layersemantik. Zusätzlich ist der 1.601-Slot-
  Laufzeitobjektpuffer mit 40-Byte-Stride belegt; zu diesem frühen Stand war
  dessen Serialisierung noch nicht nachgewiesen.
- Als nächster Analysepunkt: XRefs der Datei-/Ressourcenstrings zu den
  Loaderfunktionen herstellen und deren `.DAT`-/`.MAP`-/`.HIS`-Verarbeitung
  nachvollziehen.
- 2026-11-23: BMP-/RIFF-/WAV-Reader toleranter für die auf den Originaldateien
  beobachteten Legacy-Größenfelder gemacht; MIDI-/AVI-Reader ebenfalls über alle
  installierten passenden Dateien ausgeführt. Der Gesamtscan der relevanten
  Endungen ergab die oben aufgeführten Resultate. `HIGHSCOR.WAV` ist ein
  fehlbenanntes/andersartiges Highscore-Format und bleibt bis zur Untersuchung
  seiner Laufzeit-Laderoutine unparsed.
- 2026-11-23: `.HIS`-/`.MAP`-Header weiter zerlegt: bei allen neun installierten
  Dateien zwei Tabellen mit je neun längenpräfixierten Namen an festen Slot-
  Offsets bestätigt; übrige Bytes bleiben unverändert erhalten. `GameSession`
  und ein CLI-Launcher laden jetzt ein Szenario aus der Installation. Die
  Launcher-Ausführung mit `GELD.HIS` war erfolgreich; die grafische Darstellung
  und Simulation stehen noch aus.
- 2026-11-23: Eine erste Grid-Offsetannahme (`0x10760`) wurde korrigiert.
  Die sequenzielle Laderoutine und alle neun lokalen `.HIS`-/`.MAP`-Dateien
  bestätigen neun 63.001-Byte-Blöcke ab `0x1147`; ihre Reihenfolge ordnet sich
  direkt den Globals `DAT_1110_5500` bis `DAT_1110_5520` zu. Die
  Objektpositionsregel verwendet damit Runtime-Grids 1, 3, 7 und 2.
- 2026-11-23: Die sequenziellen Lesegrößen der Laderoutine belegen den
  Objektpool-Offset `0xa0941`. Der rohe 1.601-Slot-Pool wird jetzt zusammen mit
  den Grids geladen und in `GameSession` verfügbar gemacht.
- 2026-11-23: `LegacyObjectRecord` decodiert die belegten Felder für Typ- und
  Verhaltenscode, den 32-Bit-Timer und beide Koordinatenpaare. Unbekannte
  Record-Bytes bleiben über `RawData` verfügbar. Der Pool kann belegte Slots
  über den Verhaltenscode auflisten. Die Iteration läuft in allen neun
  `.HIS`-/`.MAP`-Dateien; GELD.HIS enthält 56 belegte Records.
- 2026-11-23: `LegacySimulationState` erstellt eine unabhängige Kopie von Grids
  und Objektpool. Der erste reproduzierbare Simulationsschritt erhöht unter
  expliziter Aktivierung die 32-Bit-Timer der Records mit Verhaltenscode 7, 8
  oder 9, wie im Einstieg von `FUN_1090_2ce5` belegt. Andere Update- und
  Platzierungslogik bleibt offen.
- 2026-11-23: Die Original-Screenshots dokumentieren Start-/Szenarioauswahl und
  den Bau-Dialog. `LegacyBuildingCatalog` modelliert die 136 zehnspaltigen
  Einträge aus `HAUSDATA.DAT`; Bauzeit und Monatskapazität sind als erste
  Screenshot-geprüfte Felder benannt. Preis-/Unterhalts-/Umsatzformeln sind
  noch offen.
- 2026-11-23: `GameDataCatalog` lädt beim fensterlosen Sessionstart alle 39
  Tabellen aus `CD\DATA` generisch und mit Windows-1252. Die Session enthält
  damit nun Szenario, neun Runtime-Grids, den Objektpool und Tabellen; eine
  semantische Auswertung der übrigen Simulationstabellen folgt noch.

## Asset-Viewer: Vorarbeit und nächster Arbeitsschritt

- Der Asset Viewer ist noch nicht implementiert. Er soll vor weiterer
  Spiellogik fertiggestellt werden und ausschließlich lokal installierte
  Originaldaten lesen.
- `HAUSDATA.DAT` enthält 136 Gebäudeeinträge mit je zehn Zahlenfeldern und
  Namen. Die Einträge 88 bis 107 sind die vier Richtungen der fünf Hafenstufen
  („Hafen 1“ bis „Hafen 5“). Bauzeit und Monatskapazität sind als Felder 1 und 3
  (nullbasiert) im aktuellen Kern benannt; die übrigen Felder müssen im Viewer
  zunächst unverändert und ohne erfundene Feldnamen angezeigt werden.
- `HAUSNR.DAT` enthält 127 numerische Einträge mit acht Zahlenfeldern und
  Annotationsnamen. Die Zeilen 0 bis 126 entsprechen den ersten 127
  `HAUSDATA.DAT`-Einträgen. Der dritte Zahlenwert verweist bei den Hafen-
  Einträgen auf den Beginn der zugehörigen `HAUSPOS.DAT`-Records; z.B. beginnt
  `HAUSNR`-Eintrag 88 bei Position 522.
- `HAUSPOS.DAT` enthält 816 numerische Einträge mit zwölf Zahlenfeldern.
  `FUN_1048_2dff` liest 673 Records (Indizes 0 bis 672) in den Laufzeitpuffer;
  die Zuordnung der zwölf Felder zu Atlas, Quellrechteck und Zielversatz ist
  noch anhand der Renderfunktionen zu verifizieren. Bis dahin keine
  Sprite-Zuordnung aus Feldpositionen erraten.
- Die lokalen Hausgrafik-Atlanten sind `GFXHAUS1.BMP` (440x625),
  `GFXHAUS5.BMP` (760x610), `GFXHAUS6.BMP` (320x335) und
  `GFXHAUS9.BMP` (760x480). Die Originaldateien bleiben außerhalb des
  Repositorys.
- Als Viewer-Ziel ist eine plattformübergreifende, lokal gebundene Web-UI
  geeignet: Objektliste mit Suche, vollständige Eigenschaftsansicht,
  Atlasvorschau und Export von Metadaten (JSON/CSV) sowie verifizierten
  Spriteausschnitten. Keine externen Assets/CDNs und keine Spielsimulation,
  bevor dieser Viewer nutzbar ist.

## Grafik-Pipeline (2026-11-23, verifiziert durch Rendering)

`OpenHolidayIsland.Core.Graphics` rendert die Karte pixelgenau wie das Original (Referenz:
Renderfunktion um `HOLIDAY.EXE.c` Zeile 27040-27700, `FUN_1050_*`). Tool:
`dotnet run --project src/OpenHolidayIsland.Tools -- render ../private/data/cd SZENARIO/GELD.HIS out.png 31 106`.

- **Tabellenformat** (`HAUSPOS`, `HAUSNR`, `GROUNPOS`, `GROUNDNR`, `STRASPOS`, `FLUSSPOS`):
  feste 5-Zeichen-Spalten, Rest der Zeile ist Kommentar; nur die ersten N Zeilen sind Datensätze
  (673/127/141/95/45/40), danach Dokumentation. Fehlende Spalten lesen sich als 0
  (`LegacyFixedColumnTableReader`).
- **HAUSPOS** (12 Felder, Kopfzeilen der Datei): Höhe, Breite, x, y, Maske-x, Maske-y,
  y-Anhebung, x-Versatz, Besitzer?, Fundament?, Ground?, Spriteinfo. Feld 10 = 1: darunter
  zuerst die Bodenkachel zeichnen.
- **HAUSNR** (Index = Gebäudetyp im Layer 2): Feld 2 = erster HAUSPOS-Index, Feld 6 = Anzahl
  Teilsprites (Mehrfeld-Gebäude: Layer 4 enthält die Teilnummer), Feld 7 = Atlas.
- **Atlas-IDs**: 0 `GFXPALM2`, 1 `GFXHAUS1`, 2 `GFXHAUS6`, 4 `GFXHAUS5`, 7 `GFXGROUN`,
  9 `GFXHAUS9`, 15 `GFXFLUG` (über Sprite-Ausdehnungen verifiziert).
- **Maske**: Silhouette im selben Atlas (schwarz = deckend, weiß = transparent); Original blittet
  AND mit Maske, dann OR mit Sprite.
- **Grids** (Dateireihenfolge): 0 Höhe, 1 Bodentyp (0 Sand, 1 Gras, 2 Meer/Küste, 4 Sand-Gras-
  Übergang, 10-54 Straße -> `STRASPOS[t-10]`, 55-94 Fluss -> `FLUSSPOS[t-55]`), 2 Gebäudetyp
  (255 = keins, 12 = Palmen), 3 Hangform 0-18 (16 = flach), 4 Variante/Teilnummer.
  Bodenkachel = `GROUNDNR[gruppe*19+form]` -> (Anzahl, Start) in `GROUNPOS`.
- **Projektion** (Rotation 0): Kachel (row,col) hat links oben `x = 32*(row-col)`,
  `y = 16*(row+col)`; Anhebung `9*Höhe + Formlift`, Formlift = Spritehöhe - 32.
  Gebäude: `y - (9*maxEckhöhe + Feld6)`, `x + Feld7`; Maximum der vier Eckhöhen (`FUN_1030_1fdb`).
- Rotationen 1-3 stehen in `DARSTELL.DAT` (Delphi-Quelltext der Korrekturtabellen), sind noch
  nicht umgesetzt.
- **Offen**: Fundament-Sprites an Hängen (HAUSPOS Feld 9), Animations-/Besitzer-Overlays
  (Feld 8, `ANIMDAT*.DAT`), Layer 5-8, Objektpool-Figuren, Bodentypen 3 und >= 5, Gebäude
  auf Typ-Ebene für Brücken/Häfen prüfen.

## Spiellogik-Prototyp (2026-11-23)

`OpenHolidayIsland.Core.Simulation` (`GameRules`, `GameState`) und die damalige Godot-Oberfläche machen eine
erste spielbare Schleife möglich. Belegt aus den Daten:

- **HAUSNR**: Feld 3 = Zeilen, Feld 4 = Spalten, Feld 6 = Teilsprites. Teilnummer im Variantenlayer:
  `(col - col0) * zeilen + (row - row0)`; bei Einzelfeld-Gebäuden mit Varianten ist die Nummer eine Zufallsvariante.
- **HAUSDATA** (Kopfzeilen der Datei): Bauzeit in Tagen, Menge, Einheit, Kapazität, Kategorie (Sterne),
  Gebäudeart (0 Haus, 1 Hotel, -1 Kulisse), Baubarkeit-Flags, Lagequalität.
- **HAUSPREI**: Preis, Unterhalt/Monat, Einnahmen (pro Gast/Monat bei Betten, sonst Maximum/Monat).
- **BAUMENU**: je Kategorie 20 Zeilen à 4 Spalten (vier Ansichtsrichtungen desselben Gebäudes).
- Baustelle = Gebäudetyp 31, Palme = 12 (beim Bauen überbaubar).

**Platzhalter, nicht Original**: Startgeld (10 Mio. DM), Startdatum, Belegungs-/Gästemodell,
Baubarkeitsregeln (nur ebene Sand-/Grasfelder gleicher Höhe). Nicht umgesetzt: Straßen, Brücken,
Häfen, Rotation, Figuren, Ereignisse, Szenarioziele, Speichern.

## Englische Version und Erweiterung (2026-11-23)

Beide liegen als Disc-Images vor und wurden mit `Iso9660Image` (Core) bzw.
`dotnet run --project src/OpenHolidayIsland.Tools -- iso <image> extract <ordner>` entpackt:
`.bin` (MODE1/2352) der Erweiterten Version und `.mdf` (2352) der englischen ISO-Version.

- **Gleiche Spieldaten**: `DATA/*.DAT` mit den Zahlentabellen (HAUSPOS, HAUSNR, GROUNPOS, ...) sind in
  beiden Sprachen identisch, ebenso Grafiken und Szenarien. Sprachabhängig sind `TEXTE/*.TXT`
  (z. B. `HAUSNAME.TXT`: Zeile = Gebäudetyp), die Menütexte `DATA/BAUMENU|GELDMENU|INFOBOX|MODATYP.DAT`
  (Kategorienamen!), einzelne Bilder (`CREDITS.BMP`), die Sprachordner (`SPRADEU1-3` deutsch,
  `SPRACHE1-3` englisch, enthalten Sprachausgabe-WAVs) und `SETUP.*`.
- **Erweiterung = Ordner `UPGRADE`** (auf beiden Discs): sechs neue Szenarien (`WELTWUND`, `BBONLY`,
  `CAMPER`, `CHALLENG`, `HURRYUP`, `PRWUNDER`), `EREIGN7-12.DAT`, neues `HAUSPREI.DAT` (z. B. Pyramide 30.000
  statt 40.000), `HIGHSCO2.*`, `DATWIN1D.BMP`, Texte. Das Setup kopiert diese Dateien über das Hauptspiel.
  Dazu gehören die neuen Filme `FILMHI/AB*.AVI`. Die erweiterte deutsche Version hat zusätzlich zwei
  CD-Audio-Spuren (Musik) und `AUTORUN`.
- **Umsetzung**: `GameDataInstallation` bevorzugt Dateien aus `UPGRADE` vor `DATA`, listet die Szenarien
  beider Ordner (`EnumerateScenarios`) und liest `TEXTE/*.TXT` (`ReadTextLines`). Gebäudenamen kommen aus
  `HAUSNAME.TXT`. Alle gefundenen Szenarien laden und rendern (geprüft: CHALLENG, CAMPER, BBONLY).
- Fest verdrahtete deutsche Kategorienamen im Baumenü gibt es nicht mehr; versteckte Kategorien werden
  über ihre Position adressiert.

## Häfen (2026-11-23)

HAUSNR 88-107 sind fünf Hafengrößen (Hafen 1-5) mit je vier Ausrichtungen SO, NO, NW, SW. Die Richtung ist die
Wasserseite des Grundrisses: SO = höchste Zeile, NO = niedrigste Spalte, NW = niedrigste Zeile,
SW = höchste Spalte; diese Randfelder (Steg) liegen auf Meer (Bodentyp 2, Küstenhangform, bis eine Stufe
tiefer als das Land), der Rest auf ebenem, freiem Sand/Gras gleicher Höhe (Terminal, Parkplatz).
Die Regeln akzeptieren alle 47 Häfen der 12 mitgelieferten Karten (`Tools harborcheck`). Im Baumenü wählt der
Spieler nur die Größe; die Ausrichtung ergibt sich aus der Küste am Cursor (`GameState.ResolveOrientation`).
Nicht umgesetzt: Brücken und Meeresbrücken (STRASPOS 45-54).

## Original-Oberfläche, Wirtschaft, Gelände (2026-12-02)

### Oberfläche (`OpenHolidayIsland.Core.Ui`)

- **Schrift**: `GRAFIK\FONT.BMP` hat 12 Farbzeilen à 14 px, Zeichenzellen 12 px breit. `FONTDAT1.DAT` bildet den
  Windows-1252-Code auf die Zelle ab, `FONTDAT2.DAT` auf die Breite. Zeile 0 ist schwarz auf Weiß, alle anderen farbig auf Schwarz.
- **Layouttabellen**: `GELDMENU.DAT`, `BILANZ.DAT`, `UEBERMAP.DAT`, `INFOBOX.DAT` und das Ende von `BAUMENU.DAT`
  ("Lage der Dinge") enthalten die Fensterkoordinaten (links, oben, rechts, unten) als Delphi-Konstanten.
- **Werkzeugleiste**: `BUTTOFF.BMP`/`BUTTON.BMP`, Knöpfe 25 px breit bei x = 0,25,50 / 88,113,138 / 176,201,226 /
  264..539 (12 Kategorien = BAUMENU-Reihenfolge) / 577 / 615.
- **Übersichtskarte**: Welt im Maßstab 1/16 (x = 2*(row-col), y = row+col); Farben aus Screenshots gemessen.
- Texte kommen aus `TEXTE\*.TXT`. Koordinaten, die in keiner Tabelle gefunden wurden (Optionen, Start-, Datei-,
  Sabotage-Fenster, Gebäudeübersicht), sind an Screenshots bzw. den Bitmaps vermessen.

### Wirtschaft (belegt)

- `TEXTE\SONSTIGE.TXT`: `Waehrungsfaktor 10`. Alle Beträge aus `HAUSPREI`/`MODATYP` mal 10
  (Screenshot: Stand 10.000 DM, Unterhalt 6.000, Umsatz 9.000).
- `MODATYP.DAT`: Kreditschritt, Höchstschuld, 6 % Zinsen, Lebenshaltung, Kosten für Land/Straßen/Palmen.
- Screenshot-Reihe `VirtualBox_xp_*`: Start 10.000.000 DM Guthaben und Schulden; am 1. jedes Monats 49.990 DM Zinsen
  (Rechnung in Währungseinheiten mit einfacher Genauigkeit) + 2.000 DM Lebenshaltung; Gebäude werden zur Monatsmitte
  (16.) abgerechnet. Gewinn = Auslastung % x Umsatz - Unterhalt (Kiosk 1 % -> -7.830 DM, 2 % -> -7.660 DM).
  Standardpreis eines Kiosks 3,70 DM ~ Umsatz / Kapazität / 30.
- `HAUSDATA` Feld 1/2 = Bauzeit in Anzeigeform (Menge, Einheit: 0/1 Tag(e), 2/3 Woche(n), 4/5 Monat(e));
  Feld 5 = Gebäudeart: 0 Haus, 1 Hotel, 2 Gastronomie, 3 Shop, 4 Sport, 5 Attraktion, 6 Natur, 8 Verleih,
  9 Flughafen, 10 Hafen, 11 Versorgung.
- Die damaligen Platzhalter (Gästezuzug, Auslastung, Verfall, Ruf, Kosten) sind durch die rekonstruierte
  Monatsabrechnung ersetzt, siehe „Monatsabrechnung aus dem Code“.

### Gelände (belegt)

Layer 0 speichert **Eckhöhen**: Zelle (r,c) hat die Ecken (r-1,c-1), (r-1,c), (r,c-1), (r,c). Die Hangform
(Layer 3) ist eine reine Funktion dieser vier Höhen relativ zur niedrigsten (19 Muster, `World/Terrain.cs`);
geprüft ohne Ausnahme über alle Szenarien (`OriginalDataTests`).
Layer 5 = Besitzer, Layer 6 enthält Werte 0..100 (Bedeutung offen).

## Darstellung auf großen Bildschirmen (2026-12-03, nicht Original)

- `ViewScaling.Fit`: Die originale Oberfläche nimmt weiter den größten ganzen Faktor. Die moderne nimmt
  automatisch `Höhe / 900` (1 bis größter ganzer Faktor; 3584×2016 → 2, vorher 4) oder den gewählten Wert
  (`UiSettings.UiScale`). Die moderne Oberfläche zeichnet auch bei gebrochenen Faktoren direkt in Anzeigepunkten
  (`UiCanvas.Scale` ist reell, Kanten werden gerundet, der Schriftatlas enthält die Größen aus
  `ViewScaling.Choices`); erst in 200 % zu zeichnen und zu verkleinern verschmierte dünne Striche. Die originale
  wird mit einem Punkt je Einheit gezeichnet und gefiltert vergrößert. `GameUi.MapEnlargement` hält die Kartengröße auf dem Bildschirm und gilt als Zoom 100 %.
- Filme (432×324) laufen modern bildschirmfüllend (`UiCanvas.DrawFilm`, `UiSettings.Films`): Zeilenraster ab
  2,5 Bildpunkten je Filmzeile, geglättet oder grobe Pixel. Die originale Darstellung bleibt unverändert.

- Währung: Die moderne Oberfläche rechnet in Holiday-Credits (`UiSettings.Credits`); das Zeichen U+E000 (H mit
  zwei durchgehenden Querstrichen) erzeugt `tools/fontatlas/make_atlas.py`. Beträge unverändert, „DM“ in Datentexten wird
  ersetzt (`GameUi.Localize`). Die originale Darstellung bleibt bei DM.
- Vollbild (`UiSettings.Fullscreen`) ist Desktop-Vollbild ohne Moduswechsel. Auto-Save
  (`Ui/GameUi.AutoSave.cs`) ist eine Zugabe: Das Original speichert nur auf Befehl.
- Land erklärt der Tooltip erst, wenn der Zeiger `UiSettings.TooltipSeconds` (0,7 s) ruht.
- Debug-Menü (F12, `Ui/DebugParameters.cs`): Anzeige, Spielstand, Wirtschaft (`MODATYP`), Regeln
  (`SimulationTuning`), Gewichte (`ABRECHNE`), Gäste, Gebäude. Änderungen am Spiel gelten nur für das laufende
  Spiel und werden nicht gespeichert; die Anzeigewerte stehen in `settings.json`.

## Ereignisse und Filme (2026-12-02)

- `EREIGNIS.DAT`: Zeilen mit 12 festen 10-Zeichen-Spalten (Wahrscheinlichkeit, VonWann, BisWann, WieLangSchon,
  Dauer, Mindestkosten, Nachricht davor/jetzt/danach, WasPassiert, Typ, Wer) + Name. Zeiten in Spieltagen.
  Typ 0 Wettbewerb, 1 Auktion, 2 Katastrophe, 3 Pleite, 4 Gratulation, 5 Verkauf, 6 neues Gebäude
  (`WasPassiert` = Gebäudetyp).
- Die Nachrichtennummer ist eine **Gruppe**: `NACHRICH.TXT` Zeilen `1+3g..3+3g` (drei Varianten, `*` am Ende),
  `FILENAME.DAT` Zeile g = Bild (`GRAFIK`), `FILMNAME.DAT` Zeile g = Film (`FILMHI`, "kein" = keiner).
  Geprüft u. a. an Stonehenge (9-11), Surf-WM (7), neuen Gebäuden (67-84).
- Das Bauwerk einer Auktion steht nicht in der Zeile; die Zuordnung Gruppe -> Typ (`GameState.AuctionSubjects`)
  folgt den Namen. Sehenswürdigkeiten kosten laut `HAUSPREI` 1 (Platzierung nach Zuschlag).
- `BAUMENU.DAT`: nur die ersten vier Spalten einer Zeile sind von Anfang an baubar; Hafen 4/5 stehen in Spalte 5-8
  und kommen per Ereignis hinzu (Typ 100, 104).
- Filme: AVI mit Cinepak (`cvid`) und MS-ADPCM-Ton, 25 fps (`Media/CinepakDecoder.cs`, `Media/AviMovie.cs`).
  Die Nachrichtenfilme (335x257) enthalten den Fernsehrahmen bereits.
- Zeitpunkt, Auktionen, Wettbewerbe und Katastrophen: siehe „Auktionen, Ereignisse, Sabotage“.
- Fernseher (2026-12-02): Fenster 352x335 (`TVLEIS` + `TVBILD`, 1048:12e9). `FUN_1048_087f` zeichnet `TVBILD`,
  das Bild (125x125) bei 54,72, das Datum zentriert bei 192,38 in 135 Punkten (Schriftfarbe 9) und den Text bei
  24,214 in 305 Punkten (Farbe 10). Unten Auge (Ort zeigen), links, rechts, aus (Tasten in 1048:26f6).
  `TVRAHMEN` ist nur der leere Rahmen. `TVANIM` (Mund und Augen der Sprecherin) wird noch nicht gezeigt.
  Die Bildnamen mit führendem `X` in `FILENAME.DAT` gibt es als Datei nicht; die Ersatzbilder
  (`NewsWindow.PictureStandIns`) sind nach dem Namen gewählt (nicht belegt).

- Zeichenreihenfolge: Das Gelände aller Felder eines mehrzelligen Gebäudes muss vor dessen erstem Teilsprite
  gezeichnet werden, sonst übermalt das Hanggelände vorderer Felder die Teilsprites (sichtbar an Hotels).

## Wirtschaftsformeln aus dem Code (2026-12-02)

Werkzeug: `tools/NeDisasm` (NE-Disassembler mit aufgelösten Relokationen, Selektoren wie in Ghidra);
der C-Export verliert bei den 32-Bit-Rechnungen die Argumente. Alle Divisionen sind ganzzahlig.

- `1008:55EE` lädt `ABRECHNE.DAT`: 38 Einträge (A, B, Min, Max) in Dateireihenfolge, danach Min-/MaxMiete und
  Min-/MaxPreis[11].
- `1008:539F` liest/schreibt denselben Block (0x44B Bytes) im Spielstand: 1 Byte `DS:004C`, 2, 4, MinMiete,
  MaxMiete, Spanne, MinPreis, MaxPreis, 0x180 Bytes, A, B, Min, Max. In allen sieben mitgelieferten Karten ist
  `DS:004C` = 80 und die Gewichte gleichen `ABRECHNE.DAT` (die Position in der Datei ist variabel; Suche über
  "0, 800, 800").
- `1008:0D10` norm(i, v) = clamp((v - Min) * 100 / (Max - Min), 0, 100)
- `1008:0DE9` skaliere(i, X, Y) = clamp(X * (B - A + A*Y/50) / B, 0, 100)   (Y = 50 ist neutral)
- `1008:0EA1` mische(i, V, W) = clamp(W + ((V - W)*A + B/2) / B, 0, 100)
- `1008:0829` Referenzmiete(q) = MinMiete + Spanne*q/100; `1008:0709` Referenzpreis(k, q) analog mit Min/MaxPreis[k].
- `1008:0863`/`0776` Preiszufriedenheit: x = Referenz*50/Preis (Preis <= 0: 100);
  x >= 50 -> min(x, 100), sonst clamp((x - 25)*2, 0, 100).
- `1008:097F` Mietklasse = clamp((Miete - MinMiete)*10/Spanne, 0, 9); `0907` Preisklasse analog.
- `1008:06B6` Gästedruck(Angebot, Bedarf) = Angebot > 0 ? clamp(Bedarf*50/Angebot, 0, 100) : 0.

- Lagekarte: Dateioffset 0x8B828, 126x126 (nach den neun Rastern). Gebäudeeinfluss `1030:1AE9`: Radius
  clamp(|f-100|/6, 1, 15), Faktor ((f-100)*(R+1-d))/(R+1)+100, Abriss mit Kehrwert, Werte 2..255
  (`World/LocationMap.cs`). Die Formeln sind im Spiel (`GameState.Settlement.cs`).

## Monatsabrechnung aus dem Code (2026-12-02, im Spiel)

### Datensegment der EXE ist gepackt

Das automatische Datensegment (Segment 35, Ghidra-Selektor `1110`) hat das NE-Flag **iterated data**: Die Datei
enthält Datensätze (Wiederholung u16, Länge u16, Bytes). Ghidra entpackt das nicht, **alle Anfangswerte von
`DAT_1110_*` im Export sind daher falsch**. `tools/NeDisasm` entpackt das Segment. Damit belegt:

| Adresse | Inhalt |
|---|---|
| `DS:004C` | 80, Grundwert beider Auslastungsformeln |
| `DS:1333+Besitzer` | Renovierungsintervall in Jahren: Spieler 0 (keine), Gegner 1 |
| `DS:1341+Art` | Abrechnungsklasse je Gebäudeart: Haus/Hotel 0, Gastronomie/Shop/Verleih 1, Sport/Attraktion/Natur/Flughafen/Hafen/Versorgung 2, Art 7: 3 |
| `DS:134C+Art` | Preiskategorie je Gebäudeart; Versorgung nach Typ (`1010:2493`: 32 -> 7, 33 -> 8, 28 -> 9, sonst 10) |
| `DS:1418`/`1438` | Mengen der Typen 111-124 (Veranstaltungen): von der Kundenverteilung ausgenommen |
| `DS:1458` | Menge der Weltwunder (29, 30, 35, 37, 60, 108, 110, 125, 126): Fertigstellung gibt Ruf +30 (`1078:203D`) |

### Daten je Gebäude und Insel

- Gebäude: Zustand 0..127 (neu und nach Renovierung 127), Sterne, Anschluss, Miete je Gast und Monat bzw.
  Monatsumsatz bei Vollauslastung (Währungseinheiten), Gäste/Kunden, Nachfrage, Preisklasse, Zufriedenheit,
  Auslastung. Preis je Kunde und Tag (Groschen) = Umsatz*100/(Kapazität*30) (Kiosk: 1700, 150 -> 3,70 DM).
- **Insel** = zusammenhängende Fläche mit Eckhöhe ≠ 0 (`1078:0B00-0D00` führt Datensätze mit Fläche, Grün und
  Bebauung nach). Gäste, Nachfrage und Inselqualität gelten je Insel; über Wasser reisen keine Gäste.

### Ablauf (`1008:1BF7`, Phasennummern)

1. 4: Zinsen, Werbung, Versicherung, Lebenshaltung. Zins = Kredit/24*Zinssatz/50 (`1078:0466`; 1 000 000 ->
   4999 Einheiten = 49.990 DM wie im Screenshot). Werbung = Stufe * Betten * Werbungskosten (`1008:05D9`).
   Versicherung = Gebäudewert/120 (`1008:062C`).
2. 8: Inselqualität (`1008:0F37`): skaliere(24, 50, Grün) mit Grün = clamp((Grünfelder-Bebauung)*50/Fläche+50);
   dann Einfluss 25 (Preisniveau) und 26-31 (Freizeit, Sport, Natur, Energie, Wasser, Müll: Kapazität*50/Betten).
   Ohne Betten = Grün. Sternqualität je Mietklasse: Einflüsse 32-35 (33-35: Gastronomie-/Shop-/Verleihplätze der
   Preisklasse*50/Betten der Mietklasse). **Originalfehler**: Statt des mittleren Preisniveaus bleibt nur der Wert
   der letzten Schleife stehen (9, wenn Preisklasse 9 belegt ist, sonst 50); das Preisniveau je Klasse (Einfluss 32)
   wird nie geschrieben (neutral 50).
3. 0C-10: Sterne, Mietzufriedenheit, Wunschgäste.
4. 12-18: je Insel Gäste = min(Wunsch, Kapazität der Flughäfen und Häfen), anteilig mit Restübertrag.
5. 1A-20: Einnahmen = Gäste * Miete; Unterhalt; Buchung. 22-34: Gäste je Mietklasse, dann Mischung über die
   Preisklassen mit „Klassenmischung“ aus `MODATYP` (`1078:0780`).
6. 36-3E: übrige Sterne, Preiszufriedenheit, Preisklasse, Wunschkunden: Klasse 1 mit Einflüssen 13-17,
   Klasse 2 mit 18-21, dann 22/23.
7. 40-44: Klasse 1 je Gruppe von Preisklasse 9 abwärts, unversorgte Gäste wandern in die nächste; Klasse 2:
   Kategorien 6-9 (Verkehr, Versorgung) bedienen alle Gäste bis zur Kapazität, sonst bis zur Nachfrage.
8. 46-4E: Auslastung = Kunden*100/Kapazität; Einnahmen = (Auslastung*Umsatz+50)/100; Unterhalt.
9. 50/52: Verfall je Klasse mit „Verfallwahrscheinlichkeit“ (25 %). 58-5C: Ruf = mische(37, Angebot,
   mische(36, Preiszufriedenheit, Ruf)) mit Angebot = clamp(übrige Kapazität*5/Betten) und
   kapazitätsgewichteter Preiszufriedenheit (sonst je 50).
10. 82/84: Gegner erhöhen Preise bei voller Auslastung, senken sie bei Zufriedenheit < 100. Preisschritte
    `1010:1AE2/1C86/1D62/1E05` (auch die Tasten des Spielers).

Eigenheiten, die so im Original stehen: Der Ruf (0..100) geht roh in eine Normierung über 10..200 ein; die
Konjunktur ist als Welle angelegt (`1078:0692`: sin(t/p1)*90 + 127 + sin(t/p2)*37), wird aber nur beim Spielstart
mit t = 0 berechnet (immer 127).

### Jahreswechsel, Schwierigkeit, Ziele

- `1008:4F64` (Januar): Renovierung, wenn Jahr mod Intervall = 0; Kosten (nur Spieler, `1008:0660`) =
  (127-Zustand)*Renovierungskosten*Preis/1000. Die Höchstschuld steigt um 100 000 / 50 000 / 10 000 Einheiten.
- `1078:3271`: Höchstschuld aus `MODATYP` mal 2 / 1 / ½ (leicht/mittel/schwer); Guthaben und Kredit = deren Hälfte.
  `1078:0918`: Spieler Werbung 0, Gegner 7; Ruf 50. `1078:01E7`: Ausgaben der Gegner um 1/6 bzw. 1/3 verbilligt.
- Vermögen (`1008:0C6E`) = Gebäudewert (Preis*Sterne/Kategorie, ohne Sterne Preis*Zustand/127; Baustellen voll)
  + Guthaben - Kredit.
- Ziele, geprüft im Januar (`1008:0297` erreicht, `042B` verloren; Szenarionummer `DS:006E`):

| Nr. | Szenario | erreicht | verloren |
|---|---|---|---|
| 0 | Standardspiel | Jahr 2056 | Vermögen <= -Höchstschuld und letztes Ergebnis < 0 |
| 1 | Money-Maker | Vermögen >= 50 000 000 Einheiten | Jahr 2017 |
| 2 | Touristenfalle | 120 000 Gäste in 12 Monaten | 2017 |
| 3 | Monopolus | alle Gegner pleite | 2017 |
| 4 | Golden Island | 4000 Gäste mit Miete > 320 | 2027 |
| 5 | Surfers Paradise | 4000 Kunden in Surfverleihen (Typ 109) | 2007 |
| 6 | Green Island | 12 000 Gäste in 12 Monaten und mittleres Inselgrün >= 71 | 2017 |

- Szenariostart (`1000:36A0-3935`): Höchstschuld nach Schwierigkeit, Guthaben und Kredit des Spielers = deren
  Hälfte (die Kontostände der Datei werden überschrieben), Zinssatz 6. Dann je Szenarionummer (Sprungtabelle
  `cs:245A`) Gegnerzahl 1/3/7/2/3/0 und die Ereignisliste `EREIGN1-6.DAT` (`cs:2412-244E`). In 1, 4 und 6 stehen
  die neuen Gebäude mit Wahrscheinlichkeit 0, und `1000:21A0` streicht dort zwölf Gebäudetypen aus dem Baumenü
  (111, 113, 121, 126, 37, 60, 30, 29, 125, 35, 108, 110).

### Noch nicht Original bzw. offen

- Die Abrechnung läuft an zwei Tagen (1. und 16.) statt über mehrere Takte verteilt.
- Aus der `.HIS`-Datei werden noch nicht übernommen: Gäste/Auslastung der Gebäude, Inseldatensätze, Baustellen
  außerhalb der Typkarte, Ereignisstand; Geld der Gegner wird gelesen, aber nicht verwendet.

## Computergegner (2026-12-02, im Spiel)

Code in Segment `10A8`, Anschluss an `1008:1BF7` (freie Takte) über `10A8:302E`: je Aufruf ein Gegner, reihum.
Umsetzung in `Simulation/GameState.Opponents.cs`.

- Zahl der Gegner je Szenario (`1000:3769`, `DS:1478`): 1, 3, 7, 2, 3, 0 (Reihenfolge `SZENARIO.TXT`). Besitzer 2..8.
- Start (`10A8:3558`): Zufallsposition 25..224, Strategie „verwalten“, Bauschritt „erste Insel suchen“.
- Strategie (`DS:70CA`, `2D5A`): verwalten = Finanzen, dann mit 1/1000 „pflegen“, sonst „bauen“; bei verweigertem
  Kredit und leerer Kasse 1/100 „pflegen“, sonst 10 Züge warten.
- Bauschritte (`DS:70C6`, `2463`): erste Insel (Zufallsweg, Fläche >= 200) -> Bedarf -> Typ -> Straße suchen
  (100 Schritte ±2, höchstens 20 Versuche) -> Bauplatz (51 Versuche um die Stelle) -> bauen. Ohne Platz:
  Straße verlängern (20 Versuche), dann neue Insel. In einer neuen Siedlung kommt zuerst Verkehr, ohne Straße.
- Bedarf (`0987`, Reihenfolge = Zeilen von `COMPBAU.DAT`): Verkehr, solange Kapazität + im Bau <= Betten; dann mit
  Grenze Betten*3/5 (+ Zufall 50 bzw. 40): Energie (Typ 32), Wasser (33), Müll (28); Natur bei Grünwert + Zufall 20
  <= 51 oder zu wenig Naturkapazität; Attraktion, Shop, Sport, Verleih, Gastronomie; sonst Häuser/Hotels.
- `COMPBAU.DAT`: Spalten Sterne, Art, Art, vier Typen, -1 = beliebig (`03A6`). Angeboten werden Typen mit
  `HAUSDATA` Feld 6 = 0, später die freigeschalteten (2 = erst später, 3 = gar nicht).
- Bauplatz (`1269`, `0CB6`, `11F7`): gleiche Insel; eine eigene Straße muss entlang einer ganzen Seite in höchstens
  3 Feldern Abstand liegen; Häuser nur bei Lagewert >= 180; Flughafen und Versorgung nicht neben eigenen Häusern.
- `HAUSDATA` Feld 7 = Untergrund (0 Sand, 1 Gras, 2 alles außer Meer, 3 nur Meer, 4..7 Häfen; `1030:04E3`),
  gilt für Spieler und Gegner.
- Gegner prüfen beim Bauen ihr Geld nicht (`163B` verwirft den Fehler 0x0E) und leihen danach in Schritten von
  `Kreditgroesse` (`2A60`); über der Höchstschuld wird der Kredit verweigert. Ausgaben auf mittel/schwer um 1/6
  bzw. 1/3 verbilligt, auch Tilgungen (`1078:01E7`).
- Straßen (`14B2`, `1F44`, `1B0A`): Startpunkte rund um das erste Gebäude, dann Stücke von 5 Feldern; am Ende
  weiter geradeaus und nach beiden Seiten.
- Pflege (`2ADE`): unrentables Gebäude mit der geringsten Auslastung; mit 20 % zum Verkauf angeboten (`2F2F`),
  sonst Abriss.
- Pleite (`1008:0002`, Phase 0x64): Vermögen < -Höchstschuld; Meldung „Spieler geht pleite“ mit Angebot
  Gebäudewert*3/5 + 1000. „Monopolus“: alle Gegner pleite.

- Straße am Hang (`1080:2831`): Eine gezogene Strecke nimmt die Hangformen 0/2 nur entlang der Zeilen, 1/3 nur
  entlang der Spalten (Rampe `STRASPOS` 11..14); quer gibt es keine Kachel. Gegner biegen nur auf ebenen Feldern
  ab (`1B0A`: kleinste = größte Eckhöhe). Ein einzelner Klick des Spielers setzt die Rampe immer.

**Nicht Original**: 4 Züge je Spieltag für alle Gegner zusammen; kein Landebnen und keine Brücken; die
Straßenverlegung selbst (`1078:2396`) ist nachempfunden (das Original lässt das Startfeld einer Strecke auch quer
zu); im Standardspiel starten die Gegner mit
demselben Geld wie der Spieler.

## Szenariodatei hinter den Rastern (2026-12-02)

Lade-Reihenfolge `FUN_1048_2a19` mit den Einzelroutinen; geprüft an allen 41 `.HIS`/`.MAP` unter `data/` (deutsch,
englisch, Erweiterung, Tutorial): jeder Gebäudedatensatz passt zur Typkarte (`Data/LegacyScenarioState.cs`).

- `0x9FAD5`: Listen mit je u16-Anzahl: Inseln (0x364 Bytes), Häuser/Hotels (0x2C), übrige Gebäude (0x1B),
  Baustellen (0xD).
- Gebäude: +0 Typ, +1 Sterne, +2 Anschluss, +3 Zeile (u16), +5 Spalte (u16), +7 Zustand 0..127; Miete je Gast
  und Monat bei +0x12 (Häuser) bzw. Monatsumsatz bei +0x16 (übrige), je u32 in Währungseinheiten. Neubau:
  `1068:1A08` / `1B3E`.
- Dahinter Parameter (`1010:0D4C`, 824 Bytes: Gegnerzahl, Renovierungsintervalle, Kreditschritt, Höchstschuld,
  Zins …), Gewichte (`1008:539F`) und weitere Blöcke. Der Block an der früher angenommenen festen Stelle
  `0xA0941` liegt tatsächlich in den Listen; der Objektpool (`LegacyObjectPool`) folgt erst nach den Gewichten
  (Leser noch nicht umgestellt, im Spiel unbenutzt).
- Konten: Block beginnt 1174 Bytes vor Dateiende: 0x19B Bytes Wirtschaft, 0x88 Bytes je Besitzer (+0..7 Werbung,
  +0x30..0x37 Ruf, `1078:0918`), 8 Bytes, dann je 8 u32 Guthaben, Kredit, letzte Zinsen, unbekannt.
  Probe: Kredit 1 000 000, Zins 4999.

**Straßenanschluss** (`1030:1706`, `15D2`): Ringe mit Abstand 1..4 um die Grundfläche; erster Ring mit einem Feld
derselben Insel, das Straße (Bodenwert 10..58) oder Flughafen/Hafen ist. Wert aus `DS:6508` (`MODATYP`
„Angeschlossenumrechnung“): 100 / 80 / 55 / 30, sonst 0. Stimmt für 668 von 685 Gebäuden der sechs Szenarien und
des Tutorials; die Abweichungen sind Gebäude neben Straßen mit gespeichertem Wert 0/30 (vermutlich nicht
nachgeführt).

## Auktionen, Ereignisse, Sabotage (2026-12-02, im Spiel)

### Ereignisse (`1010:3084`, Sprungtabelle `1010:3076`)

- An jedem Tag in `VonWann..BisWann` beginnt ein Ereignis, wenn `random(65000)+1 < Wahrscheinlichkeit` (`1000:3D9E`),
  höchstens einmal. Typ 0: Nachricht und sofort Auktion. Typ 1: Nachricht, nach `Dauer` zweite Nachricht und
  Auktion. Typ 2 (Option `DS:0065`): Katastrophe, nach `Dauer` Entwarnung. Typ 3 Pleite: Auktion nach 5 Tagen.
  Typ 5 Verkauf: Nachricht 21, Auktion nach 5 Tagen. Typ 6: neues Gebäude.
- Verkauf und Pleite werden über `1010:3006` angemeldet; Verkäufer sind der Spieler (`1038:268E`) und die Pflege
  der Gegner (`10A8:2F2F`). Preis: bis 10 Währungseinheiten Einnahmen*2, sonst Preis/4. Konkursmasse
  (`1008:4BBF`): Gebäudewert*3/5 + 1000. Glückwünsche zum Vermögen (`1008:4C1B`): 100 000, 1 und 10 Mio. Einheiten.

### Auktion (`1028:08AC`, `0DDE`)

- Limit je Gegner (`10A8:0373/0221/0167`): 0 bei Pleite, bei eigenen Verkäufen, bei verweigertem Kredit (außer
  Konkursmasse; Merker `[70D6]` so gedeutet); sonst Mittel = Guthaben - Kredit + Höchstschuld, bei Preis > Mittel
  0, sonst Preis + `random(1000)`*(min(Mittel, 3*Preis) - Preis)/999.
- Gebot (`1028:15EF`): Preis += Preis/20. Erst nach dem ersten Gebot wird ausgerufen (`1977`: nach mehr als 10
  Takten mit 1/20), beim dritten Ruf fällt der Hammer. Gegner (`1AFC`): zufälliger Besitzer, nicht der
  Führende, 1/30 je Takt, wenn sein Limit über dem Preis liegt.
- Aussteigen (`0C82`): Reicht ein Limit über den Preis, bis zu 101 Versuche Preis + `random(20)`*Preis/20 mit
  zufälligem Besitzer; sonst wird eine Konkursmasse (Gruppe 22) abgerissen.
- Zuschlag (`08E7`): Gruppe -> (Ergebnisnachricht, Typ): 1→(2,29), 10→(11,30), 13→(14,60), 16→(17,35), 19→(20,37),
  51→(52,108), 54→(55,125), 57→(58,126), 60→(61,110), 7→(37,113), 8→(40,111), 85→(86,121), 6→(39,-), 21→41,
  22→42. `10A0:0691`: Besitzer 0 schaltet für alle frei, 1 Baumenü des Spielers, Gegner bauen es (`10A8:2CC1`).
- Fenster: `AUKTLEIS` (Titel), `AUKTBILD` bei y 16 (Nachrichtenbild 125x125 bei 54,42), `AUKTFENS` bei y 251,
  Breite 340. `AUKTANIM`/`AUKTHAND` (`0221`) animieren Auktionator und Hammer.

### Katastrophen

- Sturmflut (`10A0:0B49`): zerstört, wo die niedrigste Ecke unter 2 liegt (`1030:208D`), außer Typen 12 und 36
  (Menge `DS:1358`). Erdbeben (`0D09`/`0D1C`): 100 Zufallsfelder. Versicherung: halber Preis je Gebäude des
  Spielers. Ölpest (`074D`): flaches Meerfeld mit Land in zwei Feldern Abstand, Lagefaktor 50, Radius 30
  (`1030:185D`), Zahlung Gebäudewert/100. Gezahlt wird mit der Entwarnung, wenn beim Beginn versichert.

### Wettbewerbe (`10A0:02AD`, `1442`)

Drei Plätze; Beginn mit dem Aufstellen. Tennis 60 Tage (111→112, Lage 160 Radius 1, Ruf +50, Nachricht 88), Surf-WM
113..116, 60 Tage (Ruf +50, Nachricht 87), Misswahl 121/122, 30 Tage (Ruf +30, Nachricht 89); danach Rückbau.

### Sabotage (`10A0:1F65`, `1D5E`)

- Nur das Formular des Spielers ruft sie auf (`1028:3DA9`); Gegner sabotieren nie. Kosten und Ziele aus
  `SABOTAGE.TXT`. 30 % scheitern: je zur Hälfte Saboteur verschwunden (Nachricht 28) oder ertappt (Ruf -50).
- Fünf Plätze (`DS:705A`), Dauer je Art 120, 10, 90, 120, 90, 90, 10, 10, 10 Tage; Ablauf `10A0:117E`: Piranhas,
  Stinkbombe, Ratten Lage 60 Radius 1; Hai Nachricht 4 und Lage 60 Radius 10; Sprengladung Nachricht 23 bei Rest 9;
  Schmierseife zerstört den Flughafen bei der nächsten Landung (`1090:5186`, Nachricht 66); Bauzeit setzt die
  Baustelle zurück; Rufmord Ruf -50.

### Streichen im Baumenü

In den Szenarien 1, 4 und 6 fehlen die zwölf Typen aus `1000:21A0`.

### Nicht Original

Takt der Auktion (0,1 s), Texte und Anordnung im Auktionsfenster, keine Bewegung von Auktionator und Hammer;
Verkäufe des Spielers werden ohne Fenster entschieden; Glückwünsche zu Gästezahlen; Absturz bei Schmierseife nach
zufälligen 1..30 Tagen (es gibt noch keine Flugzeuge); der Ölteppich selbst ist nicht zu sehen; offene Auktionen
verfallen mit dem nächsten Tag und werden nicht gespeichert.

## Erweiterungsszenarien (2026-12-03, im Spiel)

**Installationsarchiv.** `_FILES.1` („SUNFLOWERS INSTALLATION FILE“) ist LZHUF (Okumura, Ring 4096 mit
Leerzeichen gefüllt, F = 60, MSB zuerst). Verzeichnissätze zu 135 Bytes (Nummer u16 bei Name-16, Endposition u32
bei Name-5, Pascal-Name); Daten eines Eintrags = (Ende des vorigen + 1) bis (Ende + 1). Probe: die so entpackte
Grund-`HOLIDAY.EXE` ist bytegleich mit `../private/data/installdir/HOLIDAY.EXE`. Die erweiterte EXE ist 689 436 Bytes groß,
36 Segmente (Daten 1118); spätere Segmente liegen gegenüber der Grundversion um 8 höher. Adressen unten gelten
für die erweiterte EXE.

**Szenarionummer** `DS:006E`: 0 Standard, 1..6 Grundszenarien, 7 Tutorial, 8 `WELTWUND`, 9 `CAMPER`, 10 `BBONLY`,
11 `PRWUNDER`, 12 `HURRYUP`, 13 `CHALLENG`. Gegner (`1010:1973`): 1, 3, 7, 2, 3, 0 / 4, 3, 7, 4, 0, 5.
Ereignisse: 1..6 `EREIGN1-6`, 8..13 `EREIGN7-12`.

| Nr | Ziel erreicht (`1008:0555`) | verloren, wenn Jahr (`1008:075F`) |
|---|---|---|
| 8 | genau eine Insel mit Fläche >= 42 (`1008:0317`) | 2016 |
| 9 | >= 5000 Gäste auf eigenen Zeltplätzen, Typ 0 (`1008:0134`) | 2011 |
| 10 | Jahr 2021 | nur Pleite |
| 11 | >= 9 eigene Gebäude aus `DS:1458` (29,30,35,37,60,108,110,125,126) mit Auslastung >= 80 (`1008:036E`) | 2026 |
| 12 | Jahr 2001 | nur Pleite |
| 13 | auf jeder Insel Unterkunftsgäste des Spielers > Gäste der Insel / 2 (`1008:03FC`) | 2026 |

Pleite = Vermögen < -Höchstschuld und letztes Monatsergebnis < 0 (`1008:0002`).

**Baumenü in der Szenariodatei.** 76 916 Bytes hinter den vier Listen (ab `0x9FAD5`) stehen 12 Anzahlbytes und
12 × 20 Zeilen zu vier int16 (Ansichtsrichtungen, -1 leer). Geprüft an allen 12 Szenarien und `TUTORIAL.MAP`.
Money-Maker, Golden Island, Green Island, Nordfriesland, Hurry Up und PR-Wunder haben 82 Einträge (alles ab
Start), Challenge 81 (ohne Freiheitsstatue), die übrigen 52. `1010:0201` streicht in 1, 4, 6, 8, 12, 13 die
zwölf Wunder/Stadien, `1010:01D5` in 11 nur 111, 113, 121. `HAUSDATA` Feld 6 = 1 (einmalig) verschwindet aus dem
Menü, sobald der Spieler das Gebäude baut (`1080:1DB1` → `1018:26CE`).

**Nur 10 („B & B only“).** Hotelkategorie des Spielers gesperrt (`1018:32FC`, `1020:2F3F`); Gegner wählen aus der
Zeile Häuser/Hotels nur die ersten sieben Typen (`10B0:0002`). `10B0:0011` (Gegnerposition aus dem
Besitzerraster) entfällt für 9, 10, 12.

**Dialoge und Texte.** `STARTSZ1.BMP`: vier Spalten zu drei Szenarien; Knöpfe bei x = 5/119/251/374,
y = 219/236/253 (`1058:4855-4AC6`), 13 × 13 Bildpunkte aus `STRAKN2(P)`. `DATWIN1D.BMP` hat gegenüber `DATWIN1C`
einen Knopf mehr (y = 157, Text `_TXTLoeschen_`). `SZENARIO.TXT` (Zeile ab 0): 1..6 bei 2(n-1), 8..13 bei
13 + 2(n-8). `SCHLUSS.TXT` (Zeile ab 1): 3 gewonnen, 4 verloren; ab 6 Erfolgssätze für Standard, Tutorial und die
Szenarien, danach die Sätze des Scheiterns (8 Einträge, mit Erweiterung 14). Abspannfilm (`1070:1358`):
`ABrente` (Standard), `ABgeld`, `ABleute`, `ABking`, `ABluxus`, `ABsurfer`, `ABoeko`; `ABFries`, `ABCamper`,
`ABBBonly`, `ABPRWund`, `ABHurry`, `ABChalle`; verloren `ABPleite` mit `pleite.mid`.

**Umsetzung.** `ScenarioDefinition` (`Simulation/ScenarioGoal.cs`), `LegacyScenarioState.BuildMenu`,
`GameState.BuildMenuRows`. Nicht Original bzw. offen: Gegnerposition aus dem ersten eigenen Feld; Rückfrage beim
Löschen; Reihenfolge Bilanz/Meldung/Film am Spielende; die Beschränkung der Gegner in 10 ist als „keine Hotels“
umgesetzt; CD-Audio und `endeloop.mid` fehlen (`gewonn.mid`/`pleite.mid` und Highscore: siehe unten). Gegenüberstellung der Discs:
`../private/docs/erweiterung.html` (enthält Originalbilder).

## Spielende, Punktabrechnung und Highscore (2026-12-06)

- `HIGHSCOR.WAV` (Grundspiel) und `UPGRADE/HIGHSCO2.WAV` (Erweiterung) sind keine Klänge, sondern die Tabelle:
  4690 Byte = 10 Plätze × 7 Ziele × 67 Byte, Platz für Platz (`Platz*0x1D5 + Ziel*0x43`, Sortierung `1040:1853`, ein
  Blasensortieren, das nur bei „kleiner“ tauscht). Satz: Name (Pascal-String, 20 Zeichen), Datum (+0x15), Punkte als
  int32 (+0x2A), Geld als Pascal-String (+0x2E). Die mitgelieferten Dateien enthalten nur leere Plätze (Längenbyte 0) mit
  Füllbytes dahinter; `Data/HighscoreTable.cs` liest daher nur nach dem Längenbyte.
- Ziel 0 = Standardspiel, 1 bis 6 = Szenarien (`DS:006E`, Reihenfolge der Kontrollkästchen in `HIGHSCOR.BMP`: drei links,
  drei in der Mitte, Standardspiel rechts). Neuer Eintrag (`1040:1BDF`): überschreibt Platz 10 des Ziels, sortiert danach;
  Löschen (`1040:1CA7`) leert ein Ziel. Das Original überschreibt Platz 10 auch mit weniger Punkten; hier wird ein Eintrag,
  der den letzten Platz nicht übertrifft, verworfen (nicht Original).
- Eingetragen wird nur bei gewonnenem Spiel (`1008:0512`): Name `DS:0A02`, Datum, Geld (`1008:0C6E`, = Gesamtvermögen),
  Punkte `1010:0FAA` (`FUN_1030:0F19` = max, `0F53` = min, `1108:14E1` = Division):
  `(min(Vermögen/90000, 100) + min(Gäste im letzten Jahr/1800, 100) + Ruf) / 3`, dann je Stufe `max(x-Abzug, x/2)`:
  leicht erst -10 (Flag `DS:133C`, bei leichter Stufe gesetzt, `1060:0637` setzt es auch für eine unbekannte Dialogoption)
  und dann -20, mittel -10, schwer nichts (`DS:008C` = 0/1/2).
- Das Schlussformular (`TSchlussform`, 432×320 `SCHLUSS.BMP`, Knöpfe `SCHLKN`/`SCHLKNPR`) zeigt „Ihr Vermögen beträgt …
  DM. Im letzten Jahr kamen … Urlauber. In der Endabrechnung haben Sie … Punkte erreicht. Ihr Spiel wird in der High-Score
  Tabelle eingetragen!“ (`SCHLUSS.TXT`) mit „Weiterspielen“ und „High-Score“. Die Anordnung der Texte ist nicht belegt
  (keine Referenzaufnahme), die Spaltenbreiten der Tafel (128 Bildpunkte) stammen aus `1040:1D49`.

## Aufbau der Spielstanddatei (Ladereihenfolge, 2026-12-06)

`FUN_1048_2a19` (Laden) ruft 26 Routinen nacheinander auf; jede liest ihre Blöcke mit `1108:0CB7(Größe, Ziel)` in
Datensegmentadressen (`DS:xxxx`), das Speichern (`1048:2BAE`) spiegelt sie. Gelesen wird als flache Folge, deshalb lässt sich
die Datei aus dem Decompilat Block für Block abzählen (Versionspräfix 6 Bytes `05 "1.000"` + 1 Byte). Bis zu den Listen stimmt die
Summe: `0x9FAD5` ist der Anfang der Inselliste.

| Datei ab | Inhalt (Routine) |
|---|---|
| `0x06` | Kopf: Zahl- und Schalterwerte (`1000:0C6A`), u. a. bei `0x07` ein Wort (`DS:009E`: 0x0D GELD, 0x1C Tutorial, 0x07 LAST), `0x09/0x0D/0x11` je dwords (`DS:6330/6334/6338`, 0x1F/0x13/0x32), Bauschalter `0x15..0x25`, Besitzernummern `0x26..0x2D`, Schwierigkeitswerte `0x31..0x45` |
| `0x46` | zwei Tabellen 0x800 und 0x900 Bytes, ein Byte, dann die neun Raster zu je 251×251 Bytes |
| `0x9ED3A` | `DS:552C..5534` (Wort, Byte, 2×Wort, Wort), danach 0xA7C Bytes (`DS:5536`) und 0x29F Bytes (`DS:6090`) |
| `0x9FAD5` | Listen: Inseln, Häuser, übrige Gebäude, Baustellen (`1068:32B5`), mit Schleifen |
| dahinter | Parameter 824 Bytes (`1010:0D4C`), Gewichte 0x180 (`1008:539F`), Blöcke 0xFA28, 0x1D60, 0x194, 0xBA0 (`1088:8A07`), 0x780, 0x100 ×6 und 0x215 (`10A8:32EC`), Tabellen 0x140/0x1B0/0x140/0x1B0/0x318/0x240 (`1050:313A`), 0x854, 0x3C28 (`1070:3BF8`), 0x1CD8 (`1048:25EA`), 0x19B Wirtschaft (`1078:34AD`) und 0x15E (`10A0:23C9`); Schleifenlängen noch nicht aufgelöst |

**Folgerung:** Alle mitgelieferten Dateien (`.HIS`, `.MAP`, auch `installdir/MAPS/LAST.MAP`) sind Startzustände (siehe unten:
sie tragen ein eigenes Startdatum), keine laufenden Spiele; `LAST.MAP` ist die zuletzt erzeugte Zufallsinsel. Für Datum, Gäste, laufende Aufträge und Gegnerzustand
fehlt deshalb eine Vergleichsdatei. Das Laden eines echten Spielstands lässt sich erst überprüfen, wenn einer vorliegt (im Original
über „Speichern“ erzeugt). Der Leser für Listen und Konten (`LegacyScenarioState`) trägt schon für alle Startdateien.

## Brücken (2026-12-06, Vorarbeit)

- Gebäudetyp 11 = Brücke (über Flüsse), 52 = Meeresbrücke (`HAUSNAME`). In den mitgelieferten Karten kommt nur Typ 52 vor
  (`KOENIG.HIS`: Zeile 20, Spalten 93..96, und Spalte 186, Zeilen 98..102); jedes Feld trägt einen eigenen Bodenwert 95..104
  (Rampen und Mittelstücke, `STRASPOS` Zeilen 45..54). Der Renderer zeichnet sie bereits richtig.
- Die Brücken werden im Original nicht aus dem Baumenü gesetzt: das Straßenwerkzeug plant einen Weg zwischen Start und Ziel
  und legt Brücken selbst an. Einstieg `1078:2396` (Spieler: Länge begrenzt, Kosten werden gebucht), Planung `1080:3216`
  (1566 Zeilen im Decompilat, mit Hilfsroutinen). Fehler 14 (zu lang), 15 „Brücke im Weg“, 31 „Brückenbau hier nicht
  möglich“ (Ziel ist Fluss 0x37..0x5E ohne passenden Schalter). Für die vier Drehungen gibt es Umrechnungstabellen
  (`1050:0997`, Typ 11 und 0x34).
- Offen: Planungsroutine nachbauen (Weglänge, Kosten, Rampenwahl, Höhenregeln), danach Straßenwerkzeug der Oberfläche
  (heute Zelle für Zelle) und die Computergegner umstellen.

**Gegenprobe (2026-12-06):** Das Layout des Source Ports von BockwurstWilly (`HolidayIsland-SourcePort`, `src/save/layout_gen.inc`,
aus derselben Ladeprozedur erzeugt) stimmt mit der hier abgezählten Blockfolge überein: die ersten 111 Blöcke sind gleich
(Kopf, Tabellen, neun Raster), und alle großen Blöcke dahinter (0x16C, 0x180, 0xFA28, 0x1D60, 0x194, 0xBA0, 0x780, 0x215,
0x140/0x1B0/0x140/0x1B0/0x318/0x240, 0x854, 0x3C28, 0x1CD8, 0x19B, 0x15E) kommen mit denselben Größen vor. Unterschied: die
Listen (Inseln 0x364, hier zweimal) und sechs Blöcke zu 0x100 behandelt dieses Projekt in eigenen Schleifen außerhalb der
Tabelle. Es wurde nur dieses Datenlayout verglichen, kein Code übernommen (andere Lizenz).

### Startdatum, Monatsrhythmus und Gegenprobe der Bilanz (2026-12-06, mit dem Referenzport unter Linux)

- **Szenariostart** = Datei laden (`LoadMap`) plus Nacharbeit: Schwierigkeit (`DS:008C`), Höchstschuld `DS:64CE` (leicht ×2, schwer ÷2),
  Startgeld `DS:64D6` = Höchstschuld / 2, Zahl der Computerspieler und Ereignisliste. **Das Datum bleibt das der Datei**, ebenso der
  Versicherungsschalter `DS:0072` (nur das Erweiterungsszenario 6 setzt ihn zurück).
- **Tageszähler** `DS:653A` (dword): in allen 13 Dateien 24162 Bytes vor dem Dateiende, Tag des Jahres 1996 (1 = 1. Januar):
  GELD 6, KOENIG 16, OEKO 11, URLAUBER 29, SURFER 37, LUXUS 107, TUTORIAL 15. `DS:0072` (Versicherung) steht ein Byte vor der
  Inselliste (`0x9FAD4`) und ist nur bei OEKO gesetzt. Beides wird jetzt gelesen (`LegacyScenarioState.StartDay`, `Insured`), das Spiel
  beginnt am Tag der Datei und ohne die frühere Abrechnung zum 1. Januar.
- **Monatsrhythmus des Originals:** Je Spieltag laufen fünf Monatsschritte (`1048`-unabhängig, `MonthStep`), ein Monat hat also
  5 × Tage Schritte. Schritt `0x00` am 1. des Monats (Statistik leeren, Vermögen/Zinsen/Werbung/Versicherung buchen), `0x06..0x1E`
  Gäste der Unterkünfte, `0x20` (am 7.) Ergebnis der Unterkünfte buchen, `0x32..0x48` Gäste der Betriebe, `0x4E` (am 16.)
  Ergebnis der übrigen Betriebe buchen, `0x50/0x52` Abnutzung (17.), `0x58..0x5C` Ruf (19.-20.), `0x64` Prüfung der Spieler (am 25.),
  `0x82/0x84` Preisanpassung der Gegner (28./29.). Der Schrittzähler wird aus der Datei geladen und läuft unabhängig vom Kalender
  weiter; dadurch laufen bei einem Szenario, das mitten im Zyklus gespeichert wurde (OEKO: 11. Januar bei Schritt `0x20`), die ersten
  Buchungen am 11. und 20. Januar und zählen nur die bis dahin angesammelten Werte (Einnahmen 0, Hotelunterhalt 1 651 000 statt 2 021 000 DM).
  Wir buchen alles am 16. und ohne diesen Anlaufeffekt (offen, siehe TODO).
- **Gegenprobe (Referenzport und eigene Simulation, OEKO, ohne Eingriff):** In jedem vollen Monat stimmen Unterkunftsertrag
  (2 077 200 DM), Hotelunterhalt (2 021 000), Gastronomie (412 000 / 360 000), übrige Betriebe (1 363 580 / 941 000), Werbung (784 000),
  Zinsen (49 990) und Versicherung samt Lebenshaltung (428 320) auf die Mark genau überein. Über vier Monate weicht die Summe um 0,2 % ab
  (Buchungszeitpunkte innerhalb des Monats); die einmalige Anlaufabweichung im ersten Monat (Referenz -4,1 Mio. DM) erklärt sich aus dem
  gespeicherten Schrittzähler und der Versicherung (389 090 statt 426 320 DM im ersten Monat). GELD, KOENIG, SURFER (keine Gebäude): -51 990 DM.
- **Cheats:** Der Referenzport simuliert ohne Abweichungen vom Original; seine bewussten Abweichungen (`fixes.cpp`) betreffen nur Fenster,
  Dateinamen und einen Absturz im Tutorial. Der Handicap-Ausgleich der Computerspieler (ein Sechstel bzw. Drittel ihrer Ausgaben
  zurück, `DS:008C` = 1/2, `seg34:14e1`) ist Original und bei uns schon enthalten.



## Gegnergeld im Vergleich mit dem Referenzport (2026-12-06)

URLAUBER nach 385 Tagen: Referenzport Gegner 0,08 bis 1,3 Mio. DM (je nach Seed), eigene Fassung 0,35 bis 0,58 Mio. DM; die frühere Abweichung (4 bis 12 Mio.) bestätigt sich nicht. Die Original-KI baut keine Meeresbrücken (`ai.cpp` ohne Brückenpfad).
