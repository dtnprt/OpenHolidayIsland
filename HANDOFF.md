# OpenHolidayIsland – Übergabe

## Aktueller Auftrag

Zuerst einen vollständigen Asset Viewer bauen, erst danach die Spiellogik
erweitern. Der Viewer soll Objekte und ihre Eigenschaften (insbesondere Häfen
wie im Screenshot) anzeigen und Export ermöglichen. Originaldaten gehören nur
in eine lokal installierte Holiday-Island-Kopie, nicht ins Repository.

## Bestand und Datenbefunde

- Plattformneutraler Kern: `src\OpenHolidayIsland.Core`, .NET 10; CLI zum Laden einer
  Installation und eines Szenarios: `src\OpenHolidayIsland.Launcher`.
- `HAUSDATA.DAT`: 136 Gebäude, jeweils zehn Integerfelder plus Name. Die
  nullbasierten Felder 1 und 3 sind als Bauzeit und Monatskapazität belegt;
  alle weiteren Werte sollten bis zur Verifikation als rohe Felder gezeigt
  werden.
- `HAUSDATA`-Indizes 88–107 sind Hafen 1–5 mit vier Richtungen je Stufe.
- `HAUSNR.DAT`: 127 Records mit acht Integerfeldern; Einträge 0–126 folgen
  derselben Objektindexierung wie `HAUSDATA`. Der dritte Zahlenwert ist der
  Startindex in `HAUSPOS.DAT`; Hafen 1 SO beginnt bei Index 522.
- `HAUSPOS.DAT`: 816 Records mit zwölf Integerfeldern. Der Originalcode lädt
  über `FUN_1048_2dff` die ersten 673 in den Runtime-Puffer. Feldsemantik und
  Atlas-/Crop-Zuordnung vor einer automatischen Verknüpfung am Renderer prüfen.
- Lokale Hausatlanten: `GFXHAUS1.BMP` 440x625, `GFXHAUS5.BMP` 760x610,
  `GFXHAUS6.BMP` 320x335, `GFXHAUS9.BMP` 760x480. Sie liegen unter
  `data\HOLIDAY\CD\GRAFIK`.
- Referenzstellen zur Sprite-Auswertung: `FUN_1048_2dff`/`FUN_1048_2ed8`
  (Tabellenladen), Renderzugriffe auf `_DAT_1110_54f6` ab Exportzeile 9577
  sowie die Gebäudepfade um 27300–27530 in `ghidra\src\HOLIDAY.EXE.c`.

## Empfohlener nächster Schritt

Eine kleine ASP.NET-Core-Webanwendung ohne externe UI/CDN-Abhängigkeit, nur an
`127.0.0.1` gebunden. Sie sollte:

1. die lokale Installation auswählen/öffnen und die Gebäude aus `HAUSDATA`
   durchsuchbar listen;
2. alle zehn Werte, belegte Eigenschaftsnamen, `HAUSNR`- und
   `HAUSPOS`-Referenzen sowie Atlasvorschauen zeigen;
3. Objektmetadaten als JSON/CSV und erst nach verifizierter Feldzuordnung
   einzelne Sprites als PNG exportieren.

Die neun Runtime-Grids, Objektpool, BMP-/Audio-/Video-Headerleser und
Gebäudekatalog sind bereits im Core vorhanden. Der vollständige Tick und die
grafische Engine sind noch nicht implementiert. Keine Spiellogik vor dem
nutzbaren Asset Viewer ergänzen.

## Linux-Start

Benötigt wird das .NET 10 SDK. Die kommerziellen Spieldaten sind lokal aus der
Original-CD/Installation bereitzustellen; sie werden von Git ausgeschlossen.

```sh
dotnet restore OpenHolidayIsland.sln
dotnet test OpenHolidayIsland.sln
dotnet format OpenHolidayIsland.sln --verify-no-changes --no-restore
dotnet run --project src/OpenHolidayIsland.Launcher -- /pfad/zur/Holiday-Installation CD/SZENARIO/GELD.HIS
```

`GameDataInstallation` erkennt `CD/DATA` oder `DATA` und löst historische
Pfade ohne Beachtung der Groß-/Kleinschreibung auf.
