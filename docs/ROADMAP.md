# Roadmap

Jede Phase endet mit einem startbaren, spielbaren Stand. Was getestet wurde, steht pro Phase im [CHANGELOG](CHANGELOG.md).

## Phase 1 – Garage-Prototyp ✅

Begehbare Garage, Ich-Perspektive, Interaktion, Terminal, Inventar, Reparaturaufträge, Geld, Miete, Mahnwesen bis zur
Insolvenz, XP und Level, Ruf, Garagen-Renovierung, Menüs, Speichern/Laden.

## Phase 2 – Wirtschaft vertiefen ✅

Bankkredite mit Zinsen und Tagesraten, Mahnwesen für Miete und Raten, Pfändung vor der Insolvenz (Arbeitswerkzeug
geschützt), schwankender Teilemarkt, Gebrauchtteile mit verstecktem Risiko, Kundenbewertungen und Stammkunden,
höhere Miete nach der Renovierung.

Offen für später: Dispo, Insolvenzverfahren mit Neustart statt Spielende, Teile-Restlaufzeiten, echte Spieltests fürs Balancing.

## Phase 3 – Gebäude und Ausbau ✅

Anbau mit Büro und Serverraum hinter der Garage, Bau-Modus mit 1-m-Raster (Werkbänke und Server-Racks frei platzieren,
drehen, abbauen), Switches und Server im Rack, Patchkabel von Port zu Port bis zum Glasfaser-Router, eigener Stromkreis mit
Sicherung und Ausbaustufen, Hosting-Einnahmen pro Stunde und tägliche Stromrechnung.

Offen für später: Umzug in ein eigenes Gebäude mit Mietvertrag, Lager und Werkstatt als eigene Räume, Patchpanel,
Kabelwege an der Wand, Kühlung und Hitze im Serverraum.

## Phase 4 – Mitarbeiter ✅

Täglich neue Bewerbungen ab Level 2, Einstellung und Entlassung, Tagesgehalt, Können (1–5), Tempo, Motivation und Müdigkeit,
Schulungen und Beförderungen (Junior → Fachkraft → Senior → Teamleitung). IT-Techniker holen sich angenommene Aufträge aus dem
Eingangsregal und reparieren sie an der eigenen Werkbank, ein Serveradmin hält den Serverraum am Laufen. Mitarbeiter sind als
Figuren in der Welt zu sehen, kommen morgens durchs Tor und gehen abends.

Offen für später: weitere Rollen aus dem Konzept (Netzwerk-Admin, Programmierer, Webdesigner, Support, Buchhaltung,
Projektmanagement) mit den Systemen, die sie brauchen; Aufträge gezielt zuweisen; Wege um Hindernisse (Mitarbeiter laufen
heute auf festen Wegpunkten und weichen dem Spieler nicht aus); echte Figurenmodelle und Animationen.

## Phase 5 – Karrierezweige und XP-Shop ✅

XP-Shop „Karriere“ mit drei Zweigen (Technik, Unternehmen, Netzwerk & Server) zu je drei Stufen. Ausgegebene XP senken das
Level nicht; die dritte Stufe (Meister) gibt es nur in einem Zweig. Neuer Auftragstyp Hosting-Verträge (Bezahlung nach
Verfügbarkeit). Jede Freischaltung hängt als Urkunde an der Garagenwand.

Offen für später: Zweige Web, Software und KI mit eigenen Auftragstypen, sobald es die Systeme dafür gibt (Phase 7);
Werkzeug-Freischaltungen, die neue Arbeitsschritte bringen (z. B. Messgeräte).

## Phase 6 – Rechenzentrum, Drohnen und Roboter ✅

Der Anbau wird zum kleinen Rechenzentrum: Raumtemperatur aus Abwärme minus Kühlung (Standventilator, Klimagerät),
Drosselung ab 35 °C, Notabschaltung ab 45 °C. Server verschleißen (bei Hitze schneller) und fallen aus; der Spieler
repariert oder wartet sie am Rack. SLA-Verträge zahlen mehr, kosten aber Vertragsstrafe pro Ausfallstunde.
Automatisierung: Wartungsroboter mit Ladestation (fährt selbst zu defekten Servern) und Lieferdrohne mit Landeplatz
(bringt Fernkunden, die mehr zahlen). Ein Monitor an der Wand zeigt den Zustand des Serverraums.

Offen für später: eigenes Rechenzentrums-Gebäude mit mehr Fläche, USV/Notstrom, Drohnen für Teile-Expresslieferungen.

## Phase 7 – Software, Anti-Cheat und KI-Labor ✅

Entwickler an eigenen Arbeitsplätzen programmieren Softwareprodukte (Kassensystem, Praxisverwaltung, Shop-Baukasten),
die sich täglich verkaufen und Updates brauchen. NEXUS Guard ist ein Anti-Cheat-Produkt als Spielmechanik: Lizenzen
für Spielestudios, eine geschätzte Erkennungsrate, die täglich sinkt, und eine Strenge-Einstellung mit echten
Fehlalarmen – bewusst nicht unfehlbar dargestellt. Das KI-Labor (GPU-Cluster) forscht in fünf Stufen bis zum eigenen
KI-Produkt NEXUS AI.

Offen für später: Stühle und Sitz-Animation, Software-Aufträge von Kunden, Konkurrenzprodukte am Markt (Phase 8).

## Phase 8 – Konkurrenz und Weltmarkt ✅

Ab Level 8 drei computergesteuerte Konkurrenten mit eigenem Stil (Preisschlachten, Software-Konkurrenz, neue Büros),
öffentliche Ausschreibungen mit Preis-Angeboten und täglicher Lieferpflicht, Standorte in 12 europäischen Städten,
Übernahmen regionaler Firmen und geschwächter Konkurrenten, Marktführerschaft als Ziel. Eine Weltkarte an der
Garagenwand zeigt das eigene Netz und die Konkurrenz.

Offen für später: besuchbare Standorte, Standort-Manager als Mitarbeiter, feindliche Übernahmeversuche der Konkurrenz.

## Phase 9 – NEXUS CONNECT (Multiplayer) ✅

Koop für bis zu 4 Spieler in einer Firma, über eine eigene kleine TCP-Verbindung ohne Online-Dienst. Der Host lässt
als einziger die Simulation laufen; Clients schicken `Command`s und spielen Zeit und Befehle in der Reihenfolge des
Hosts nach, mit stündlichem Prüfsummen-Abgleich. Mitspieler als Figuren mit Namensschild, getragene Geräte sichtbar.

Offen für später: Lobby/Relay für Spiele übers Internet ohne Portfreigabe, verschlüsselte Verbindung, Chat,
Animationen der Figuren, Bewegungs-Vorhersage bei hohem Ping, eigene Rollen/Rechte pro Spieler (z. B. wer Geld
ausgeben darf).

## Phase 10 – Webstudio ✅

Website-Aufträge ab Level 3, eigener HTML/CSS-Editor mit Hervorhebung, Dateien, Konsole und Prüfliste, Vorschau, die
aus den echten Dateien gerendert wird, Export auf die Festplatte und Öffnen im Browser.

Offen für später: Bilder aus einer kleinen Bibliothek, JavaScript-Aufträge mit Sandbox, Float/Grid in der Vorschau,
Mitarbeiter, die Websites bauen, Hosting-Verträge mit monatlicher Zahlung.

## Phase 11 – Feinschliff ✅

Erste-Schritte-Anleitung für den ersten Auftrag, frei belegbare Tasten (Tastatur), Grafikstufen für schwächere PCs,
Vollbild/Fenster, VSync und FPS-Anzeige.

Offen für später: Balancing mit echten Spieltests, Gamepad-Belegung, freie Wahl der Auflösung, Fehlerbehebungen aus
Rückmeldungen.

## Phase 12 – 3D-Modelle und Online-Verbindung ✅

Menschliche Figuren für Mitarbeiter und Mitspieler (Gesicht, Frisuren, Gelenke, Geh- und Tragebewegung), gerundete
Kanten an allen Objekten, selbst erzeugte Texturen mit Normal-Maps, detailliertes PC-Gehäuse. Online: automatische
Portfreigabe per UPnP, Einladungscodes, Erkennung von VPN-Programmen und CGNAT mit klaren Hinweisen.

Offen für später: Figuren mit Skinning und echten Animationen, Test mit echten Routern.

## Phase 12.1 – Beitritts-Code (Unity Relay) ✅

Online-Koop über einen 6-stelligen Code und Unitys Vermittlungsserver – ohne Portfreigabe und VPN. Die direkte
Verbindung bleibt erhalten. Offen: erster Test mit zwei PCs an verschiedenen Anschlüssen; WebSocket-Weg für Netze,
die UDP sperren.

## Bekannte offene Punkte

- Balancing: Nach Phase 2 hat ein perfekter Bot nach 13 Spieltagen rund 4.000–6.000 €. Mit echten Spieltests nachjustieren.
- Grafik ist prozedural (gerundete Grundformen, erzeugte Texturen), keine handmodellierten Assets. Figuren ohne Skinning.
- Internet-Koop: Beitritts-Code (Relay) bis zur Code-Vergabe getestet, die Datenverbindung über den Relay-Server noch nicht (Cloud-Umgebung blockiert sie). UPnP nur mit simuliertem Router getestet.
- Sounds und Musik sind synthetisch erzeugt (eigene Kompositionen, `Tools/audio/compose.py`). Echte Aufnahmen könnten sie später ersetzen.
