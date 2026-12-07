namespace OpenHolidayIsland.Core.Ui;

/// <summary>
/// Texts that the interface sets itself (not from the TEXTE files of the installation, which come in the language of
/// the installation). With the English version of the game the fonts translate them on drawing and measuring; text the
/// data files do not carry stays German otherwise. Not original: the original has no such strings.
/// </summary>
public static partial class UiText
{
    private static readonly Dictionary<string, string> English = new(StringComparer.Ordinal)
    {
        ["Abreißen"] = "Demolish",
        ["Alle Gebäude dieser Liste renovieren"] = "Renovate all buildings of this list",
        ["Altes Spiel fortsetzen"] = "Continue old game",
        ["Auf Ausschnitt zentrieren"] = "Centre on the view",
        ["Auktion wartet"] = "Auction waits",
        ["Automatische Renovierung"] = "Automatic renovation",
        ["Automatische Renovierung:"] = "Automatic renovation:",
        ["Autosave (Beenden)"] = "Autosave (quit)",
        ["Außerhalb der Karte."] = "Outside the map.",
        ["Bauen"] = "Build",
        ["Bauen · "] = "Build · ",
        ["Besitzer"] = "Owner",
        ["DATEIMENÜ"] = "FILE MENU",
        ["Das Debug-Menü gibt es nur in der modernen Oberfläche."] = "The debug menu only exists in the modern interface.",
        ["Das gehört Ihnen selbst."] = "You own this yourself.",
        ["Der Saboteur ist unterwegs."] = "The saboteur is on the way.",
        ["Der Tag der Abrechnung"] = "The day of reckoning",
        ["Ein Spiel von:"] = "A game by:",
        ["Einnahmen / Monat"] = "Income / month",
        ["Eintritt: DM"] = "Admission: DM",
        ["Es gibt noch keinen Spielstand."] = "There is no saved game yet.",
        ["Es läuft schon ein Verkauf."] = "A sale is already running.",
        ["F5 sichert"] = "F5 saves",
        ["Fenster: Deckkraft"] = "Windows: opacity",
        ["Fertig"] = "Done",
        ["Fertig in"] = "Ready in",
        ["Flughäfen"] = "Airports",
        ["Fluß"] = "River",
        ["Freies Spiel"] = "Free game",
        ["GEBÄUDEÜBERSICHT"] = "BUILDINGS",
        ["Gebäude"] = "Buildings",
        ["Gebäude …"] = "Buildings …",
        ["Gebäudeart"] = "Kind of building",
        ["Gebäudeumrandung"] = "Building outline",
        ["Gebäudeumrandung:"] = "Building outline:",
        ["Gebäudeübersicht"] = "Buildings",
        ["Gebühren: DM"] = "Fees: DM",
        ["Geht nicht!"] = "Not possible!",
        ["Geld leihen"] = "Borrow money",
        ["Gelände-Tooltip nach Sekunden"] = "Terrain tooltip after seconds",
        ["Geräusche"] = "Sounds",
        ["Gesamtvermögen"] = "Total worth",
        ["Geschäfte"] = "Shops",
        ["Gespeicherte Spiele"] = "Saved games",
        ["Glückwunsch! Sie haben das Ziel erreicht."] = "Congratulations! You have reached the goal.",
        ["Größe auto"] = "Size auto",
        ["Guthaben"] = "Balance",
        ["Guthaben − Schulden"] = "Balance − debts",
        ["Gäste"] = "Guests",
        ["Hier nicht anwendbar."] = "Not applicable here.",
        ["Hilfe an Knöpfen"] = "Help on buttons",
        ["Holiday Island verlassen?"] = "Leave Holiday Island?",
        ["Häfen"] = "Harbours",
        ["Häuser"] = "Houses",
        ["Höchstgebot"] = "Highest bid",
        ["Höchstschuld"] = "Maximum debt",
        ["Höhe"] = "Height",
        ["Ihr Spiel wird in der High-Score Tabelle eingetragen!"] = "Your game is entered in the high score table!",
        ["Im Fernseher ansehen"] = "Watch on the television",
        ["In diesem Szenario gibt es keine Hotels."] = "There are no hotels in this scenario.",
        ["Jahresbilanz zeigen"] = "Show annual balance",
        ["Kapazität"] = "Capacity",
        ["Kapazität:"] = "Capacity:",
        ["Kategorie (Sterne)"] = "Category (stars)",
        ["Kein Zuschlag."] = "No sale.",
        ["Keine Nachrichten."] = "No news.",
        ["Klang intern"] = "Internal sound",
        ["Klicken zum Zuschlagen"] = "Click to knock down",
        ["Klicken, um weiterzuspielen"] = "Click to continue playing",
        ["Kosten / Monat"] = "Costs / month",
        ["Kosten im Monat:"] = "Costs per month:",
        ["Kredit tilgen"] = "Pay off loan",
        ["Laden fehlgeschlagen"] = "Loading failed",
        ["Lage der Dinge"] = "State of affairs",
        ["Land absenken"] = "Lower land",
        ["Land anheben"] = "Raise land",
        ["Land zu Wasser"] = "Land to water",
        ["Langsam (1)"] = "Slow (1)",
        ["Lautstärke:"] = "Volume:",
        ["Lebenshaltung im Monat"] = "Cost of living per month",
        ["Lebenshaltungskosten im Monat"] = "Cost of living per month",
        ["Löschen"] = "Delete",
        ["Mausrad verschiebt die Karte"] = "Mouse wheel scrolls the map",
        ["Mausrad zoomt"] = "Mouse wheel zooms",
        ["Mehr Kredit gibt es nicht."] = "There is no more credit.",
        ["Meine Gebäude"] = "My buildings",
        ["Menüpreis: DM"] = "Menu price: DM",
        ["Miete / Woche"] = "Rent / week",
        ["Miete DM/W"] = "Rent DM/W",
        ["Moderne Oberfläche"] = "Modern interface",
        ["Moderne Oberfläche (nicht im Original)"] = "Modern interface (not in the original)",
        ["Neue Gebäude"] = "New buildings",
        ["Neue Insel würfeln"] = "Roll a new island",
        ["Neuer Spielstand"] = "New saved game",
        ["Neuere Nachricht"] = "Newer message",
        ["Neues Spiel"] = "New game",
        ["Nicht genug Geld."] = "Not enough money.",
        ["Nichts zu tilgen."] = "Nothing to pay off.",
        ["Normal (2)"] = "Normal (2)",
        ["Normalgröße (0)"] = "Normal size (0)",
        ["Oberfläche"] = "Interface",
        ["Oberflächengröße (0 = auto)"] = "Interface size (0 = auto)",
        ["Palme abreißen"] = "Remove palm",
        ["Pause (Leertaste)"] = "Pause (space)",
        ["Preis: DM"] = "Price: DM",
        ["Renovierung alle Jahre (0 = nie)"] = "Renovation every n years (0 = never)",
        ["Renovierungskosten %"] = "Renovation costs %",
        ["Schließen"] = "Close",
        ["Schnell (3)"] = "Fast (3)",
        ["Schutz vor Katastrophen:"] = "Protection from catastrophes:",
        ["Sie haben das Ziel nicht erreicht."] = "You have not reached the goal.",
        ["Spiel beenden?"] = "Quit the game?",
        ["Spiel laden"] = "Load game",
        ["Spiel starten"] = "Start game",
        ["Spielstand geladen."] = "Game loaded.",
        ["Spielstände"] = "Saved games",
        ["Steht schon zum Verkauf."] = "Already for sale.",
        ["Steht zum Verkauf"] = "For sale",
        ["Straße abreißen"] = "Remove road",
        ["Straße auf Gras"] = "Road on grass",
        ["Straße auf Gras-Sand"] = "Road on grass and sand",
        ["Straße auf Sand"] = "Road on sand",
        ["Straße bauen"] = "Build road",
        ["Straßenanschluss"] = "Road connection",
        ["Unterkünfte"] = "Lodgings",
        ["Vergrößern (+, Strg+Rad)"] = "Zoom in (+, Ctrl+wheel)",
        ["Verkleinern (-, Strg+Rad)"] = "Zoom out (-, Ctrl+wheel)",
        ["Versicherung gegen Katastrophen"] = "Insurance against catastrophes",
        ["Veränderung der Lagequalität"] = "Change of the quality of location",
        ["Von dieser Art besitzen Sie noch nichts."] = "You do not own any of this kind yet.",
        ["Wasser zu Land"] = "Water to land",
        ["Weicher Film"] = "Soft film",
        ["Wer bietet?"] = "Who bids?",
        ["Werbekosten im Monat:"] = "Advertising costs per month:",
        ["Wird in wenigen Tagen versteigert."] = "Will be auctioned in a few days.",
        ["Wirklich löschen?"] = "Really delete?",
        ["Wirklich?"] = "Really?",
        ["Zeit bis"] = "Time until",
        ["Ziel"] = "Goal",
        ["Ziel wählen"] = "Choose goal",
        ["Zinsen % im Jahr"] = "Interest % per year",
        ["Zinssatz in Prozent im Jahr"] = "Interest rate in percent per year",
        ["Zuletzt: "] = "Last: ",
        ["Zum Ausschnitt"] = "To the view",
        ["Zur Auktion"] = "To the auction",
        ["Zur Übersicht"] = "To the overview",
        ["Zurücksetzen"] = "Reset",
        ["jedes Jahr, je nach Zustand"] = "every year, depending on condition",
        ["jährlich"] = "yearly",
        ["keine Computergegner"] = "no computer opponents",
        ["1 Computergegner"] = "1 computer opponent",
        ["laufendes Jahr"] = "current year",
        ["vergangenes Jahr"] = "last year",
        ["Älter"] = "Older",
        ["‹ Älter"] = "‹ Older",
        ["Neuer ›"] = "Newer ›",
        ["Ältere Nachricht"] = "Older message",
        ["Übergang Gras-Sand"] = "Grass-sand transition",
        ["Übersicht"] = "Overview",
        ["Übersichtskarte"] = "Overview map",
        ["ÜBERSICHTSKARTE"] = "OVERVIEW MAP",
        ["übrige"] = "other",
        ["Springe hin"] = "Go there",
        ["Schaden"] = "Damage",
        ["Verkaufen"] = "Sell",
        ["Renovieren"] = "Renovate",
        ["Renovierung:"] = "Renovation:",
        ["Hoehe:"] = "Height:",
        ["Ihr Vermögen beträgt"] = "Your fortune is",
        ["Im letzten Jahr kamen"] = "Last year came",
        ["In der Endabrechnung haben Sie"] = "In the final account you scored",
        ["Punkte erreicht."] = "points.",
        ["Weiterspielen"] = "Continue",
        ["Abbruch"] = "Cancel",
        ["Plazierung"] = "Place",
        ["Datum"] = "Date",
        ["Punkte"] = "Points",
        ["Geld"] = "Money",
        ["Name"] = "Name",
        ["Grundspiel"] = "Base game",
        ["Erweiterung"] = "Expansion",
        ["Highscores sind noch nicht umgesetzt."] = "High scores are not available.",
    };

    // Texts of the newer windows (modern look, problems, layers, options).
    private static readonly (string German, string English)[] Modern =
    [
        ("Aus", "Off"), ("Auslastung", "Occupancy"), ("Zustand", "Condition"), ("Anschluss", "Connection"), ("Lage", "Location"),
        ("Keine Farbebene", "No colour layer"), ("Wie voll Ihre Gebäude sind", "How full your buildings are"),
        ("Wie gut Ihre Gebäude erhalten sind", "How well your buildings are kept"),
        ("Wie nah Ihre Gebäude an einer Straße liegen", "How close your buildings are to a road"),
        ("Wie gut sich ein Feld für Unterkünfte eignet", "How well a field suits lodgings"),
        ("an der Straße", "by the road"), ("keine Straße", "no road"), ("Keine Straße in der Nähe", "No road nearby"),
        ("Probleme", "Problems"), ("Urlauber", "Tourists"), ("Urlauber.", "tourists."), ("Ruf", "Reputation"), ("Ziel", "Goal"),
        ("Guthaben", "Balance"), ("Guthaben:", "Balance:"), ("Monat", "Month"), ("Baustellen", "Building sites"),
        ("Preis", "Price"), ("Preis:", "Price:"), ("Bauzeit", "Constr. time"), ("Bauzeit:", "Constr. time:"),
        ("Unterhalt", "Upkeep"), ("Unterhalt:", "Upkeep:"), ("Kapazität", "Capacity"), ("Miete:", "Rent:"), ("Miete/Wo.", "Rent/wk"),
        ("Umsatz", "Turnover"), ("Umsatz:", "Turnover:"), ("Drehen", "Rotate"), ("Tage", "days"), ("Tagen", "days"),
        ("Karte wählen, dann auf die Insel klicken", "Choose a card, then click on the island"),
        ("Karte wählen, dann auf die Insel tippen", "Choose a card, then tap the island"),
        ("Karte links herum drehen (Q)", "Rotate the map left (Q)"), ("Karte rechts herum drehen (E)", "Rotate the map right (E)"),
        ("Minikarte: klicken oder ziehen (N blendet sie aus)", "Minimap: click or drag (N hides it)"), ("Kompass", "Compass"),
        ("Mitwirkende", "Credits"), ("Die Mitwirkenden des Originals von 1996", "The makers of the original of 1996"),
        ("Nachrichten", "News"), ("Ort zeigen", "Show place"), ("Zurück", "Back"), ("Verzichten", "Decline"), ("Ausschalten", "Switch off"),
        ("Auktion", "Auction"), ("Auktion starten", "Start auction"), ("Mindestgebot", "Minimum bid"), ("Startgebot", "Opening bid"),
        ("Bieten", "Bid"), ("Aussteigen", "Drop out"), ("Starten", "Start"),
        ("Finanzen", "Finances"), ("FINANZEN", "FINANCES"), ("Bilanz", "Balance sheet"), ("Verlauf", "History"), ("Einnahmen", "Income"),
        ("Einnahmen:", "Income:"), ("Ausgaben", "Expenses"), ("Gesamtbilanz", "Overall balance"), ("Gesamtbilanz:", "Overall balance:"),
        ("Kredit", "Loan"), ("Leihen", "Borrow"), ("Tilgen", "Pay off"), ("Schulden", "Debts"), ("Schulden:", "Debts:"),
        ("Werbung", "Advertising"), ("Werbung:", "Advertising:"), ("Versicherung", "Insurance"), ("Schreibtisch", "Desk"),
        ("Gewinn", "Profit"), ("Hotels", "Hotels"), ("Gastronomie", "Catering"), ("Sport", "Sport"), ("Attraktionen", "Attractions"),
        ("Natur", "Nature"), ("Verleih", "Rental"), ("Versorgung", "Supply"), ("Sortieren", "Sort"), (" (auf)", " (up)"), (" (ab)", " (down)"),
        ("Hinspringen", "Go there"), ("Alle neuwertig", "All as new"), ("Neuwertig", "As new"), ("Baustelle", "Building site"),
        ("Feld", "Field"), ("Qualität  ·  Lage", "Quality  ·  location"), ("Besitzer:", "Owner:"), ("Kosten:", "Costs:"),
        ("Auslastung:", "Occupancy:"), ("Zustand:", "Condition:"), ("Sand", "Sand"), ("Grasland", "Grassland"), ("Ozean", "Ocean"), ("Ufer", "Shore"),
        ("Was läuft schief?", "What is going wrong?"), ("Alles in Ordnung.", "All is well."), ("Alle zeigen", "Show all"), ("Zuklappen", "Collapse"),
        ("Alle diese Gebäude renovieren", "Renovate all these buildings"), ("Kein Flughafen und kein Hafen", "No airport and no harbour"),
        ("Zu wenig Flug- und Schiffsplätze", "Too few seats by air and sea"), ("Sportanlagen", "Sports grounds"), ("Naturangebote", "Nature offers"),
        ("reicht nicht", "is not enough"), ("reichen nicht", "are not enough"), ("1 Problem", "1 problem"),
        ("Optionen", "Options"), ("Ton", "Sound"), ("Musik", "Music"), ("Sprachausgabe", "Speech"), ("Nacheinander", "In turn"),
        ("Wiederholen", "Repeat"), ("Alle Stücke nacheinander oder nur das gewählte", "All pieces in turn or only the chosen one"),
        ("Spielgeschwindigkeit", "Game speed"), ("Keine", "None"), ("Auktionen", "Auctions"), ("Sabotage", "Sabotage"),
        ("Gratulationen", "Congratulations"), ("Sonstiges", "Other"), ("Minikarte", "Minimap"), ("Animationen", "Animations"),
        ("Katastrophen", "Catastrophes"), ("Vollbild", "Full screen"), ("Modern", "Modern"), ("Original", "Original"),
        ("Knopfleiste", "Button bar"), ("Links", "Left"), ("Rechts", "Right"), ("Oben", "Top"), ("Unten", "Bottom"),
        ("Pixelfilm", "Pixel film"), ("Zeilenfilm", "Line film"), ("Nach Updates suchen", "Check for updates"),
        ("Vorabversionen", "Pre-releases"), ("Spielstand von selbst sichern", "Save the game by itself"),
        ("Holiday-Credits oder DM", "Holiday Credits or DM"), ("Währung: DM", "Currency: DM"), ("Alle Parameter (F12)", "All parameters (F12)"),
        ("Lädt die neue Fassung, prüft sie und startet das Spiel neu", "Loads the new version, checks it and restarts the game"),
        ("Lade …", "Loading …"), ("Fertig, Neustart …", "Done, restarting …"), ("Fehlgeschlagen", "Failed"),
        ("Pause", "Pause"), ("Speichern", "Save"), ("Laden", "Load"), ("Beenden", "Quit"), ("Schnellspeicher", "Quick save"),
        ("Spielstand des Originals geladen.", "Saved game of the original loaded."),
        ("Spielstände des Originals werden hier nicht gelöscht.", "Saved games of the original are not deleted here."),
        ("Rückgängig gemacht.", "Undone."), ("Nichts rückgängig zu machen (nur am selben Spieltag).", "Nothing to undo (only on the same day)."),
        ("Endabrechnung", "Final account"), ("Spielende", "End of game"), ("Standardspiel", "Standard game"), ("Szenarien", "Scenarios"),
        ("Inselform:", "Island shape:"), ("Relief:", "Relief:"), ("Landmenge:", "Land:"), ("Flüsse:", "Rivers:"),
        ("Computergegner:", "Computer opponents:"), ("Schwierigkeitsgrad:", "Difficulty:"), ("Farbe:", "Colour:"), ("Name:", "Name:"),
        ("  ·  ohne Hotels", "  ·  no hotels"), ("OpenHolidayIsland  ·  neue Engine für das Spiel von 1996", "OpenHolidayIsland  ·  new engine for the game of 1996"),
        ("Spielziele/Szenarien", "Goals/scenarios"), ("Anwendbar auf:", "Applies to:"), ("Sabotieren", "Sabotage"),
        ("Nachrichten:", "News:"), ("Sonstiges:", "Other:"), ("Spielgeschwindigkeit:", "Game speed:"), ("Jahresbilanz", "Annual balance"),
        ("Buttonhilfe", "Button help"), ("Url./M", "tour./m"),
        ("aus", "off"), ("monatlich", "monthly"), ("quartalsweise", "quarterly"), ("jährlich", "yearly"), ("Weicher Film", "Soft film"),
        ("ohne", "none"), ("versichert", "insured"), ("keine", "none"), ("niemand", "nobody"),
        ("flach", "flat"), ("bergig", "hilly"), ("wenig", "little"), ("viel", "much"), ("mittel", "medium"),
        ("leicht", "easy"), ("schwer", "hard"),
        ("gut", "good"), ("schlecht", "poor"), ("leer", "empty"), ("voll", "full"), ("neu", "new"), ("verfallen", "decayed"),
        // debug menu
        ("Anzeige", "Display"), ("Auto-Save: aufbewahrte Stände", "Auto-save: kept saves"), ("Spielgeschwindigkeit (0..1)", "Game speed (0..1)"),
        ("Auto-Größe: Bildzeilen je Stufe", "Auto size: lines per step"), ("Film: Tiefe der Zeilen", "Film: depth of lines"),
        ("Film: Helligkeit mit Zeilen", "Film: brightness with lines"), ("Film: Zeilen ab Punkten je Zeile", "Film: lines from pixels per line"),
        ("Touchpad: Punkte je Raste", "Touchpad: points per notch"), ("Spielstand", "Game state"), ("Werbestufe", "Advertising level"),
        ("Versichert (0/1)", "Insured (0/1)"), ("Wirtschaft", "Economy"), ("Währungsfaktor", "Currency factor"),
        ("Werbungskosten-Faktor", "Advertising cost factor"), ("Kreditschritt", "Loan step"), ("Höchstschuld (Grundwert)", "Maximum debt (base)"),
        ("Fundament", "Foundation"), ("Gewerbe", "Business"), ("Regeln", "Rules"), ("Gegner: Züge je Tag", "Opponents: moves per day"),
        ("Gegner: kleinste Insel", "Opponents: smallest island"), ("Gegner: Felder je Straßenstück", "Opponents: fields per road piece"),
        ("Gegner: Lagewert für Häuser", "Opponents: location for houses"), ("Auktion: Pause vor dem Aufruf", "Auction: pause before the call"),
        ("Auktion: Aufruf 1 zu N", "Auction: call 1 in N"), ("Auktion: Gebot 1 zu N", "Auction: bid 1 in N"),
        ("Sabotage: Fehlschlag %", "Sabotage: failure %"), ("Sabotage: Rufverlust", "Sabotage: loss of reputation"),
        ("Sabotage: Lagewirkung", "Sabotage: effect on location"), ("Sabotage: Hai-Umkreis", "Sabotage: shark radius"),
        ("Wettbewerb: Lagewirkung", "Contest: effect on location"), ("Erdbeben: Einschläge", "Earthquake: hits"),
        ("Ölpest: Lagewirkung", "Oil slick: effect on location"), ("Ölpest: Umkreis", "Oil slick: radius"),
        ("Ziel Weltwunder: Auslastung %", "Wonder goal: occupancy %"), ("Gewichte", "Weights"), ("Klassenmischung: Teiler", "Class mix: divisor"),
        ("Debug", "Debug"), ("Auf", "Up"), ("Shift: 10-fach · nicht gespeichert", "Shift: tenfold · not saved"), ("alt", "old"),
        ("Spielstand wählen", "Choose a saved game"), ("Spielstand des Originals", "Saved game of the original"), ("Keine Angaben", "No details"), ("Karte", "Map"),
        ("Vorspulen bis zum nächsten Ereignis …", "Fast forward to the next event …"), ("Bis zum nächsten Ereignis (4)", "To the next event (4)"),
        ("Statistik", "Statistics"), ("Statistik …", "Statistics …"), ("Statistik und Gegner …", "Statistics and rivals …"), ("Gesamtvermögen", "Total worth"), ("Rangliste", "Ranking"), ("Betten", "Beds"), ("Gebäude", "Buildings"), ("Verlauf und Vergleich mit den Gegnern", "History and comparison with the rivals"), ("Noch kein Verlauf – er beginnt mit der ersten Monatsabrechnung.", "No history yet – it starts with the first monthly settlement."), ("Spielstände abgleichen", "Sync saved games"), ("Abgleich …", "Sync …"), ("Abgleich", "Sync"), ("Gleiche ab …", "Syncing …"), ("Adresse des Servers", "Server address"), ("Gerät koppeln", "Pair device"), ("Jetzt abgleichen", "Sync now"), ("Trennen", "Disconnect"), ("Von selbst abgleichen", "Sync automatically"), ("Dieser hier", "This one"), ("Vom Server", "From the server"), ("Abbrechen", "Cancel"), ("Fertig", "Done"), ("Schließen", "Close"), ("Auf einem anderen Gerät öffnen und den Code eingeben:", "Open on another device and enter the code:"), ("Das Spiel wartet auf die Bestätigung …", "Waiting for confirmation …"), ("Auf zwei Geräten geändert – welcher Stand gilt?", "Changed on two devices – which one counts?"), ("Spielstände liegen im Ordner", "Saved games are in the folder"), ("Hält die Spielstände auf mehreren Geräten gleich (Campsite-Server, nicht Original).", "Keeps saved games equal on several devices (Campsite server, not original)."), ("Das Gerät bekommt einen Code, den man auf der Seite des Servers bestätigt; kein Passwort nötig.", "The device gets a code to confirm on the server's page; no password needed."), ("Spielstände mit einem Server abgleichen", "Sync saved games with a server"), ("Dieses Gerät abmelden; die Spielstände bleiben", "Sign this device out; the saved games stay"), ("Gekoppelt", "Paired"), ("Getrennt", "Disconnected"), ("Abgeglichen", "Synced"), ("Kopple …", "Pairing …"),
        ("Miete zu hoch für die Qualität", "Rent too high for the quality"), ("Preis zu hoch für die Qualität", "Price too high for the quality"), ("Insel zu wenig attraktiv", "Island not attractive enough"), ("Zu wenig Gastronomie, Läden, Verleih", "Too few restaurants, shops, rentals"), ("Zu viel Angebot für die Gäste", "Too much on offer for the guests"), ("Ruf zu schlecht", "Reputation too poor"), ("Zu wenig Werbung", "Too little advertising"), ("Schwache Konjunktur", "Weak economy"), ("Flug- und Schiffsplätze fehlen", "Too few flight and ship seats"), ("Zu teuer, weil die Straße fehlt", "Too expensive without a road"), ("Zu teuer für den Zustand", "Too expensive for its condition"), ("Gäste nächsten Monat", "Guests next month"), ("Kunden nächsten Monat", "Customers next month"),
        ("fehlt", "is missing"), ("fehlen", "are missing"), ("beträgt", "amounts to"), ("NEU", "NEW"),
    ];

    // Composed texts: {0}, {1} … stand for the parts that change, which are translated in turn.
    private static readonly (string German, string English)[] Templates =
    [
        ("Verbunden mit {0} als {1}", "Connected to {0} as {1}"), ("Abgleich fehlgeschlagen: {0}", "Sync failed: {0}"),
        ("Koppeln fehlgeschlagen: {0}", "Pairing failed: {0}"), ("und {0} weitere", "and {0} more"), ("{0} (pleite)", "{0} (bankrupt)"),
        ("Bauen · {0}", "Build · {0}"), ("Auslastung {0} %", "Occupancy {0} %"), ("Auslastung {0} %   Zustand {1} %", "Occupancy {0} %   Condition {1} %"),
        ("Auslastung ab {0} %", "Occupancy from {0} %"), ("Anschluss {0} %", "Connection {0} %"), ("Lage {0}", "Location {0}"),
        ("Anschluss {0} %: −{1} % Sterne", "Connection {0} %: −{1} % stars"),
        ("Zustand {0} %: −{1} % Sterne, Renovieren hilft", "Condition {0} %: −{1} % stars, renovating helps"),
        ("Qualität {0}   Lage {1}", "Quality {0}   Location {1}"), ("Qualität {0} (Grundwert {1})", "Quality {0} (base {1})"),
        ("Höhe {0}   Lage {1}", "Height {0}   Location {1}"), ("Feld {0}, {1}", "Field {0}, {1}"), ("gehört {0}", "owned by {0}"),
        ("Gewinn {0}", "Profit {0}"), ("Straße   {0}", "Road   {0}"), ("Straße: {0}", "Road: {0}"), ("Zoom {0} %", "Zoom {0} %"),
        ("Farbebene: {0} (L)", "Colour layer: {0} (L)"), ("Baumenü ({0})", "Build menu ({0})"), ("Gebäudeübersicht ({0})", "Buildings ({0})"),
        ("{0} von {1}  ·  Mausrad blättert", "{0} of {1}  ·  wheel scrolls"), ("  ·  Zeilen {0} von {1}", "  ·  lines {0} of {1}"),
        ("{0} Gebäude  ·  Gewinn {1} im Monat", "{0} buildings  ·  profit {1} a month"), ("Alle: {0}", "All: {0}"),
        ("Renovieren  ·  {0}", "Renovate  ·  {0}"), ("Renovieren {0}", "Renovate {0}"), ("Renoviert: {0}", "Renovated: {0}"),
        ("Verkaufen  ·  ab {0}", "Sell  ·  from {0}"), ("üblich {0}", "usual {0}"), ("ab {0}", "from {0}"),
        ("Bieten  ·  {0}", "Bid  ·  {0}"), ("Nächstes: {0}", "Next: {0}"), ("Zuschlag an {0}.", "Sold to {0}."),
        ("{0} bietet.", "{0} bids."), ("{0} zum ersten ...", "{0} going once ..."), ("{0} zum zweiten ...", "{0} going twice ..."),
        ("Konkursmasse von {0}", "Bankrupt estate of {0}"), ("Guthaben {0}", "Balance {0}"),
        ("Zinsen {0} im Monat  ·  höchstens {1}", "Interest {0} a month  ·  at most {1}"), ("in Schritten von {0}", "in steps of {0}"),
        ("{0} im Monat", "{0} a month"), ("{0} im letzten Monat", "{0} last month"), ("zusammen {0} im letzten Monat", "together {0} last month"),
        ("{0} Gebäude mit Verlust", "{0} buildings with a loss"), ("{0} Gebäude mit wenig Gästen", "{0} buildings with few guests"),
        ("{0} Gebäude ohne nahe Straße", "{0} buildings without a road nearby"), ("{0} Gebäude verfallen", "{0} buildings decaying"),
        ("{0}: Straße zu weit weg", "{0}: road too far"), ("{0}: Verlust", "{0}: loss"), ("{0}: kaum Gäste", "{0}: hardly any guests"),
        ("{0}: keine Straße", "{0}: no road"), ("{0}: verfallen", "{0}: decaying"), ("bis −{0} % Sterne", "up to −{0} % stars"),
        ("{0} Probleme", "{0} problems"), ("{0}  ·  Klick springt hin", "{0}  ·  click to go there"),
        ("{0} Gäste wollen kommen, {1} Plätze: {2}", "{0} guests want to come, {1} seats: {2}"),
        ("Kapazität {0}, gut wären {1}: Inselqualität −{2}", "Capacity {0}, {1} would be good: island quality −{2}"),
        ("{0} Computergegner", "{0} computer opponents"), ("Gegner {0}", "Opponent {0}"), ("{0} fertig.", "{0} finished."),
        ("Gespeichert: {0}", "Saved: {0}"), ("Fehler: {0}", "Error: {0}"), ("Auto-Save: {0}", "Auto-save: {0}"),
        ("Auto-Save fehlgeschlagen: {0}", "Auto-save failed: {0}"), ("Deckkraft {0} %", "Opacity {0} %"), ("Größe {0} %", "Size {0} %"),
        ("Auf {0} aktualisieren", "Update to {0}"), ("Neu: {0}", "New: {0}"), ("Währung: {0} Credits", "Currency: {0} Credits"),
        ("{0}: Ziel anklicken (Esc bricht ab).", "{0}: click the target (Esc cancels)."), ("{0} fehlt.", "{0} is missing."),
        ("Szenario {0}", "Scenario {0}"), ("{0} Januar {1}  ·  {2}", "{0} January {1}  ·  {2}"),
        ("Einstellungen nicht gespeichert: {0}", "Settings not saved: {0}"), ("Einstellungen nicht lesbar: {0}", "Settings not readable: {0}"),
        ("High-Score nicht gespeichert: {0}", "High score not saved: {0}"),
        ("Gegner {0}: Guthaben", "Opponent {0}: balance"), ("Gegner {0}: Schulden", "Opponent {0}: debts"),
        ("Verfall % im Monat: {0}", "Decay % a month: {0}"), ("Preisklasse {0}, Mietklasse {1}", "Price class {0}, rent class {1}"),
        ("{0}: Preis", "{0}: price"), ("{0}: Unterhalt", "{0}: upkeep"), ("{0}: Kapazität", "{0}: capacity"),
        ("{0}: Bauzeit (Tage)", "{0}: construction time (days)"),
    ];

    private static readonly List<(System.Text.RegularExpressions.Regex Pattern, string English)> Patterns = Compile();

    private static readonly Dictionary<string, string> Done = new(StringComparer.Ordinal);
    private static readonly Lock Gate = new();

    private static bool _english;
    private static string _currency = "DM";

    private static List<(System.Text.RegularExpressions.Regex, string)> Compile()
    {
        foreach (var (german, english) in Modern)
        {
            English.TryAdd(german, english);
        }

        // longer templates first, so that "Auslastung {0} %   Zustand {1} %" wins over "Auslastung {0} %"
        return [.. Templates.OrderByDescending(t => t.German.Length).Select(t => (Pattern(t.German), t.English))];
    }

    private static System.Text.RegularExpressions.Regex Pattern(string template)
    {
        var parts = System.Text.RegularExpressions.Regex.Split(template, @"\{(\d)\}");
        var pattern = new System.Text.StringBuilder("^");
        for (var i = 0; i < parts.Length; i++)
        {
            pattern.Append(i % 2 == 0 ? System.Text.RegularExpressions.Regex.Escape(parts[i]) : $"(?<p{parts[i]}>.+?)");
        }

        return new System.Text.RegularExpressions.Regex(pattern.Append('$').ToString(), System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    }

    /// <summary>
    /// Chooses the language of the strings of the interface: true for the English version of the game, whose
    /// currency (from HAUPTSCH.TXT) also takes the place of "DM" in them.
    /// </summary>
    public static void UseEnglish(bool english, string currency = "DM")
    {
        lock (Gate)
        {
            _english = english;
            _currency = currency;
            Done.Clear();
        }
    }

    public static string Translate(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!_english || text.Length == 0)
        {
            return text;
        }

        lock (Gate)
        {
            if (Done.TryGetValue(text, out var known))
            {
                return known;
            }

            var result = Words(text);
            if (Done.Count > 4096)
            {
                Done.Clear();
            }

            Done[text] = result;
            return result;
        }
    }

    private static string Words(string text)
    {
        if (!English.TryGetValue(text, out var result))
        {
            result = text;
            foreach (var (pattern, english) in Patterns)
            {
                var match = pattern.Match(text);
                if (match.Success)
                {
                    result = System.Text.RegularExpressions.Regex.Replace(english, @"\{(\d)\}", m => Words(match.Groups["p" + m.Groups[1].Value].Value));
                    break;
                }
            }
        }

        return _currency == "DM" ? result : GermanMark().Replace(result, _currency);
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"\bDM\b")]
    private static partial System.Text.RegularExpressions.Regex GermanMark();
}
