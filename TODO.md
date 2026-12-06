# TODO

## Frontend (SDL3)

- [x] Umstieg von Godot auf SDL3 und .NET 10 nach `PLAN_ENGINE.md`
- [ ] Abnahmeliste in `PLAN_ENGINE.md` von Hand abhaken (Ton, Touchpad, Zoom, 4K), unter Linux und Windows
- [ ] Optional: Gitea-Actions-Lauf für Tests und Pakete

## Moderne Oberfläche

Eigene Oberfläche über der Originalkarte, umschaltbar auf das reine Original (Optionen „Oberfläche“).
Umsetzung im Kern (`Ui/Modern/`, `Ui/Windows/*.Modern.cs`), ohne SDL; Prüfung kopflos mit
`Tools ui … shot=` (`modern=0|1`).

- [x] Glatte Schrift, Milchglas, Schatten, flache Bedienelemente
- [x] Startmenü, Hauptbildschirm (Kennzahlen, Dock, Hinweise), alle Fenster
- [x] Oberfläche getrennt von der Karte skalieren (große Bildschirme)
- [ ] Fernseher: Mund und Augen der Sprecherin (`TVANIM`), Auge-Taste „Ort zeigen“
- [ ] Ein- und Ausblenden der Fenster, gleitendes Zoomen
- [ ] Farbebenen auf der Karte (Auslastung, Zustand, Lage, Anschluss) und Problemliste
- [ ] Dauerhafte Minikarte, Rückgängig beim Bauen

## Aktuell: Gameplay

Stand 2026-12-03. Test-Spielstände für den Ablauf: `dotnet run --project src/OpenHolidayIsland.Tools -- testsave ../private/data/cd
<Speicherordner>` (`Test-Ablauf`, `Test-Ziel`).

- [x] Monatsabrechnung aus dem Code: Gäste je Insel, Transport, Inselqualität, Ruf, Preise, Verfall, Kosten (`ANALYSE.md`)
- [x] Schwierigkeitsgrade, Jahreswechsel, Szenarioziele, Ereignislisten der sechs Szenarien
- [x] Balance gegen das Original geprüft (Referenzport, `private/ref`): OEKO in vollen Monaten auf die Mark gleich, GELD/KOENIG/SURFER -51 990 DM
- [ ] Monatsrhythmus des Originals: Unterkünfte am 7., übrige Betriebe am 16., Kosten am 1., Schrittzähler aus der Datei (Anlaufeffekt im ersten Monat); heute alles am 16.
- [x] Startdatum und Versicherungsschalter aus der Szenariodatei (Tageszähler 24162 Bytes vor dem Ende)
- [x] Straßenanschluss nach Original (`1030:1706`)
- [x] Anfangswerte (Zustand, Preise, Sterne, Werbung, Ruf) aus der `.HIS` lesen
- [x] Szenario 1, 4, 6: zwölf Gebäudetypen aus dem Baumenü streichen (`1000:21A0`)
- [ ] Originale Spielstände laden: Dateiaufbau und Blockfolge stehen in `ANALYSE.md` (Abschnitt „Aufbau der Spielstanddatei“); es fehlt ein echter, im Original gespeicherter Spielstand als Vergleich (alle mitgelieferten Dateien sind Startzustände), danach Datum, Gäste, Aufträge und Gegner übernehmen
- [x] Computergegner (Bauen, `COMPBAU.DAT`, Straßen, Geld, Pleite), damit „Monopolus“ gewinnbar wird
- [x] Computergegner: Verkaufsangebote
- [ ] Computergegner: Land ebnen, Brücken; Zugtakt mit dem Original vergleichen
- [x] Untergrund je Gebäude (`HAUSDATA` Feld 7: Sand/Gras) auch für den Spieler prüfen
- [x] Auktionen mit Mitbietern, Sabotage, Wirkung von Wettbewerben und Katastrophen
- [ ] Test des Ablaufs von Hand mit den Test-Spielständen
- [x] Auktion: Zurufe „zum ersten/zweiten/dritten“ (`SPRADEU1/ZUM1..3`), Hammerklang `AUKHA8B`, Hände der Bieter (`AUKTHAND`, 22 Schritte wie `seg6:15ef`)
- [x] Option „Auktion wartet“: Knopf „Starten“ vor dem Startgebot (klassisch und modern)
- [ ] Auktion: Animation der modernen Oberfläche; Hände nur aus dem Code geprüft (kein Bildschirmfoto mit Geboten)
- [x] Figurenebene (`Figure`, ANIMDAT1, Atlanten GRANIM2/AUTO/GROUNDAN): Wale, Haie (Sabotage) und Ölteppiche (Ölkatastrophe) laufen im Takt von zehn Schritten je Sekunde
- [x] Boote (0x20/0x21, Pfade aus ANIMDAT4) an Häfen und landende Flugzeuge mit Schatten (Arten 7..9) an Flughäfen; vereinfacht: Flugbahn gerade, nicht die Bahnen des Originals
- [x] Schiffe (0x22..0x24) fahren gerade auf einen Hafen zu, warten und fahren zurück (vereinfacht: kein Start an der Kartenecke; nur im Test geprüft)
- [x] Autos (0x11..0x16) der Betriebe Fahrradverleih/Autosalon/… fahren von Zelle zu Zelle auf Straßen, Anzahl nach Auslastung (vereinfacht: ohne Fahrspuren und Fahrwegtabellen des Originals, Blickrichtung der Bilder nicht im Bild geprüft)
- [ ] Weitere Figuren: Besucher, Bauarbeiter, Hubschrauber, Start der Flugzeuge, Bahnen der Flugzeuge wie im Original
- [x] Erweiterungsszenarien: Ziele, `EREIGN7-12`, Baumenü aus der `.HIS`, Startdialoge, Abspannfilme, Löschen
- [ ] Erweiterungsszenarien von Hand durchspielen (Ziele sind nur kurz kopflos geprüft)
- [x] Brücken: Flussbrücken (Straße über Boden 0x3B..0x3E im rechten Winkel) und Meeresbrücken (Ziehen von einer Wasserrampe zur gegenläufigen am anderen Ufer, Boden 95..100) wie im Original, gegen den Referenzport geprüft; die Wegsuche gibt es dort nicht, das Original legt gerade Linien
- [x] Meeresbrücken abreißen (ganze Brücke, kostenlos wie im Original)
- [x] Computergegner bauen keine Brücken: die Original-KI (`ai.cpp`) kennt keine; nichts zu tun
- [ ] Kartendrehung, Figuren und Animationen
- [ ] Fundament-Sprites an Hängen
- [x] Flüsse im Inselgenerator (Fließregeln und Kacheln des Originals, Richtung zum Meer gelenkt); Rest des Generators (Formen, Hügel nach `MAPERSTE.DAT`) bleibt unser eigener
- [ ] Inselformen nach `MAPERSTE.DAT`; Einstellung „Flüsse“ nur im modernen Startdialog möglich (der klassische Dialog hat im Original keinen Regler dafür, Zahl bleibt `IslandOptions.Rivers` = 2)

## Erweiterung (Reste)

- [x] Dateimenü der Grundversion: `DATWIN1C` (EXE `1040:12B1`) statt `DATWIN1B`, Pfeile wie bei `DATWIN1D` aufgesetzt
- [ ] Audio-CD-Spuren der erweiterten Disc abspielen; `endeloop.mid` (Verwendung ungeklärt)
- [x] `gewonn.mid`/`pleite.mid` zu Schlussformular und Abspannfilm
- [x] Spielende: Punktabrechnung, Highscore-Tafel (`HIGHSCOR`/`HIGHSCO2`), Schlussformular (Anordnung nicht gegen das Original geprüft)
- [ ] Mitwirkende (Abspann) nach dem Spielende

## Ideen (nicht im Original, nur moderne Oberfläche)

Reihenfolge: erst spielbar und vertrauenswürdig (Balance, siehe „Aktuell: Gameplay“), dann Neues.

Vorgeschlagenes Paket für die nächste Runde:

- [x] Zielanzeige: Fortschritt zum Szenarioziel (Kennzahlenfeld „Ziel“, `GameState.GoalPercent`); restliche Jahre fehlen noch
- [ ] Bauvorschau: erwartete Lage, Anschluss und Gewinn am Mauszeiger
- [ ] Problemliste „Was läuft schief?“: Gebäude ohne Gäste, ohne Straße oder in schlechtem Zustand, Inseln mit zu
  wenig Flugzeug- oder Schiffsplätzen (zusammen mit den Farbebenen unter „Moderne Oberfläche“)

Weitere Ideen:

- [ ] Vorspulen bis zum nächsten Ereignis
- [ ] Spielstände mit Vorschaubild, Datum und Vermögen
- [ ] Erklärende Gäste: „Zu teuer“, „Keine Gaststätte in der Nähe“
- [ ] Statistik am Spielende mit Verlauf und Vergleich zu den Gegnern (passt zum Highscore)
- [ ] Szenario-Editor: Insel formen, Ziel festlegen, speichern
- [ ] Fertige Pakete für Linux und Windows aus einem Gitea-Lauf (siehe „Frontend“)

## Spieldaten einrichten

- [ ] Das Spiel richtet seine Daten selbst ein: aus einem bereitgestellten Disc-Image oder einer CD die benötigten
  Dateien lesen und sauber ablegen (eigener Datenordner je Fassung, Grundversion, Erweiterung `UPGRADE`, Englisch),
  mit Auswahl beim ersten Start, wenn keine Daten gefunden werden, mit Fortschritt und Prüfung auf Vollständigkeit
  - vorhanden: Leser für `.iso`/`.bin`/`.mdf` (`Data/Iso9660Image.cs`, bisher nur `Tools iso … extract`)
  - offen: CD-Laufwerk bzw. eingehängte CD erkennen; gepackte Installationsarchive der Disc (`_FILES.1`) prüfen
    und gegebenenfalls entpacken; CD-Audio-Spuren mit übernehmen

## Englisch

- [ ] Erweiterung auf Englisch: Die englische Disc (`../private/data/cd-en/UPGRADE`) enthält Szenarien, `SZENARIO.TXT`,
  `SCHLUSS.TXT` und `SONSTIGE.TXT` bereits englisch (Währung £, Faktor 4, „North Indies“ statt Nordfriesland).
  Prüfen, was darüber hinaus fehlt, und das übersetzen
- [x] Feste Texte der Oberfläche (rund 200, `Ui/UiText.cs`) werden mit englischer Fassung übersetzt (Schrift und `Localize`)
- [ ] Noch deutsch: zusammengesetzte Texte (`$"..."`), Debug-Menü, Texte der moderneren Fenster mit eigenen Sätzen; Spracheinstellung unabhängig von der Disc
- [ ] Money Maker englisch: Der Text nennt £180.000.000; Ziel in der englischen EXE nachlesen

## Währung

- [x] Holiday-Credits mit eigenem Zeichen (H mit zwei Strichen) in der modernen Oberfläche, umschaltbar auf DM
- [ ] Englische Fassung: Pfund und Umrechnungsfaktor (`SONSTIGE.TXT`) als weitere Wahl
- [ ] Beträge in Filmen und Sprachausgabe bleiben DM

## Spielstände

- [x] Auto-Save (monatlich/quartalsweise/jährlich, mehrere Stände, zusätzlich beim Beenden)
- [x] Vollbild als gespeicherte Einstellung (F11, Alt+Enter, Optionen, `--fullscreen`)

## Musik

- [x] SoundFont (SF2) wahlweise statt des eigenen Synthesizers (MeltySynth, wird beim Abspielen berechnet)
- [ ] Wahl der Bank auch in der originalen Oberfläche (dort gilt die Einstellung bzw. die erste gefundene)
- [ ] Prüfen, ob `GEWONN`/`PLEITE` im Original nur einmal laufen

## Mehrspieler: Voraussetzungen

Die Aufgaben des Netzwerkspiels stehen im Abschnitt „Mehrspieler“ darunter.

- [ ] Klären: abwechselnd an einem Rechner oder über Netzwerk; wie viele Spieler; Zusammenspiel mit Computergegnern
- [ ] Voraussetzung: mehrere Besitzer vollwertig in der Simulation (Geld, Kredit, Werbung je Spieler; heute nur Spieler 1)
- [ ] Voraussetzung: Simulation deterministisch halten und alle Eingriffe als Befehle führen (für Abgleich über Netz)
- [ ] Auktionen und Sabotage zwischen mehreren menschlichen Spielern
- [ ] Netzwerk im Frontend/eigenen Adapter, Kern bleibt frei davon

## Mehrspieler

Nicht im Original (das Spiel kennt nur Computergegner); gehört in die Kern-Simulation und das Frontend, nicht in SDL.

- [ ] TCP-Mehrspieler: mehrere Spieler an einer Insel statt der Computergegner (`GameState.Opponents.cs` ist der Platz, an
  dem ein Mitspieler steht). Zuerst klären: Zuggleichlauf (der Server rechnet die Tage, Clients schicken nur Befehle:
  Bauen, Abreißen, Straße, Gelände, Preise, Gebote, Sabotage) und deterministische Simulation (Seed, feste
  Zufallsfolge; Fließkomma und Reihenfolge der Auswertung prüfen), danach Befehlsprotokoll, Spielstand-Übergabe beim
  Beitritt, Wiederverbinden, Pause/Geschwindigkeit nur gemeinsam
- [ ] Optionaler dedizierter Server: eigenes Projekt (`OpenHolidayIsland.Server`, ohne Oberfläche und Ton), das die
  Simulation allein rechnet; eigene Daten laden (kein Grafik-/Tonmaterial nötig, nur Tabellen, Texte und `.HIS`/`.MAP`)
- [ ] Transport: TCP direkt (LAN) und WebSocket (hinter einem Reverse Proxy), gleiche Nachrichten; Protokoll mit
  Versionsnummer und Längenpräfix, Grenzen für Nachrichtengröße und Befehlsrate
- [ ] Docker-Abbild des Servers (mehrstufig, nicht als root, Datenordner als Volume) und `docker-compose.yml` mit nginx
  als Reverse Proxy (WebSocket-Upgrade, Zeitüberschreitungen, TLS-Abschluss, optional Begrenzung je Adresse)
- [ ] Lobby: Spiel anlegen/beitreten, Szenario und Schwierigkeit wählen, Namen und Farben, Gegner auffüllen;
  Spielerliste und Chat in der modernen Oberfläche
- [ ] Sicherheit: der Server prüft jeden Befehl selbst (Geld, Besitz, Reichweite), kein Vertrauen in Clients; Kennwort
  für Spiele; keine Originaldaten im Abbild (jeder Betreiber bringt seine eigene Installation mit)
- [ ] Tests: Simulation zweimal mit gleicher Befehlsfolge muss gleiche Prüfsumme geben; Protokoll mit synthetischen
  Nachrichten, Zwei-Clients-Test über Loopback

## Auto-Update

Nicht im Original; betrifft die fertigen Pakete (`publish.sh`, `publish.ps1`), nicht den Kern.

- [ ] Beim Start (abschaltbar in den Optionen und per `--no-update-check`) bei GitHub-Releases nachsehen, ob es eine neuere
  Fassung gibt (nur Versionsnummer abfragen, keine Daten senden); Hinweis in der modernen Oberfläche und im Titel
- [ ] Download des passenden Pakets (Linux/Windows, Architektur), Prüfsumme (SHA-256 aus dem Release) und Signatur prüfen,
  erst dann ersetzen; bei Fehlern bleibt die alte Fassung unverändert (Sicherungskopie, Rückfall beim nächsten Start)
- [ ] Ersetzen im laufenden Betrieb: kleiner getrennter Aktualisierer, der das Spiel beendet, die Dateien tauscht und neu
  startet (Windows: laufende Dateien sind gesperrt); Spielstände und Einstellungen im Benutzerordner bleiben unberührt
- [ ] Kanäle „stabil“ und „Vorabversion“; Versionsnummer aus dem Build (`<Version>`) in Titel und Info-Fenster
- [ ] GitHub-Actions-Lauf, der bei einem Tag die Pakete baut, Prüfsummen erzeugt und das Release anlegt
- [ ] Tests: Versionsvergleich, Ablehnung bei falscher Prüfsumme, Abbruch ohne Netz (Spiel startet trotzdem)

## Switch-Port

Nicht im Original. Als Homebrew-Anwendung (`.nro`, Atmosphère/libnx), nicht für den offiziellen Shop; jeder bringt seine
Originaldaten selbst auf die SD-Karte (wie am PC, nichts davon gehört in das Paket oder das Repository).

- [ ] Machbarkeit klären: Der Kern (`OpenHolidayIsland.Core`, net10.0, SDL-frei) braucht eine .NET-Laufzeit, die es für
  Horizon (aarch64) nicht gibt. Wege prüfen: Kern nach C++/C nachbauen, NativeAOT oder Mono auf Horizon zum Laufen bringen,
  oder den Kern über eine schmale C-Schnittstelle einbinden; Aufwand und Wartung (zwei Fassungen) vergleichen, bevor etwas
  begonnen wird
- [ ] Frontend: SDL3 wird für Switch-Homebrew angeboten (Fenster, Ton, Gamepad); Auflösung 1280×720 (Handheld) und 1920×1080
  (angedockt), Skalierung der Oberfläche über die vorhandene Auflösungslogik (`GameUi.PixelScale`)
- [ ] Bedienung: Zeiger mit linkem Stick, Karte scrollen mit rechtem Stick, Tasten für die Kurzbefehle, Touchscreen als
  Zeiger (Tippen, Ziehen, Zwei-Finger-Zoom); Eingaberegeln liegen schon im Kern (`Platform/`), nur eine Zuordnung nötig
- [ ] Speicher und Zeit: 4 GB Arbeitsspeicher, Atlanten und Filme nicht komplett vorhalten; Filme (Cinepak) und
  SoundFont-Musik auf der Konsole messen
- [ ] Gamepad-Oberfläche: das ganze Spiel ohne Maus und Tastatur bedienbar (für die Switch, aber auch am PC mit Controller):
  Fokus statt Mauszeiger in allen Fenstern (Richtungstasten/linker Stick springen zwischen Schaltflächen, A = klicken,
  B = zurück/schließen, X/Y = Bauen/Abriss usw.), Kartenzeiger mit Stick und Rasteraufnahme auf Zellen, Schultertasten für
  Werkzeugwechsel und Zoom, Radialmenü oder Schnellleiste für die Werkzeuge, Hinweisleiste mit den belegten Tasten, größere
  Schaltflächen und Schrift (Handheld 720p), Texteingabe über eine Bildschirmtastatur, Belegung einstellbar
- [ ] Gamepad-Tests: Fokusreihenfolge jedes Fensters ohne Maus erreichbar, kein Fenster ohne Ausweg (B schließt immer)
- [ ] Daten: Suchpfad `sdmc:/switch/OpenHolidayIsland/`, Spielstände und Einstellungen dort; Datenprüfung beim Start
- [ ] Paketierung: `.nro` mit Symbol (aus den Logos), Bauskript im Repository, keine Originaldaten

