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

## Phase 3 – Gebäude und Ausbau

- Kleines Büro, Werkstatt, Lager; Umzug und Mietverträge.
- Möbel und Werkbänke frei platzieren (Rasterbau), Strom- und Netzwerk-Infrastruktur.
- Erste Serverecke mit physischer Verkabelung (Patchpanel, Switch, Rack).

## Phase 4 – Mitarbeiter

- Bewerbungen, Einstellung, Gehalt, Fähigkeiten, Müdigkeit und Zufriedenheit.
- Mitarbeiter übernehmen Aufträge an eigenen Werkbänken (dafür ist die Logik schon befehlsbasiert, siehe Architektur).

## Phase 5 – Karrierezweige und XP-Shop

- Techniker, Netzwerk, Server, Web, Software, KI als Zweige mit eigenen Auftragstypen.
- XP-Shop: dauerhafte Freischaltungen (Werkzeuge, schnellere Diagnosen, bessere Kunden).

## Phase 6 – Rechenzentrum, Drohnen und Roboter

- Serverräume mit Kühlung, Stromkosten, Ausfällen und SLA-Verträgen.
- Lieferdrohnen und Wartungsroboter als Automatisierung.

## Phase 7 – Software, Anti-Cheat und KI-Labor

- Eigene Softwareprodukte entwickeln und verkaufen.
- Eigenes Anti-Cheat-Produkt als Spielmechanik (Forschung, Kunden, Erkennungsrate) – im Spiel bewusst nicht
  unfehlbar dargestellt.
- KI-Labor als Endgame-Forschung.

## Phase 8 – Konkurrenz und Weltmarkt

- KI-Konkurrenten, Ausschreibungen, Übernahmen, internationale Standorte.

## Phase 9 – NEXUS CONNECT (Multiplayer)

- Koop-Firma mit Freunden: Unity Lobby + Relay, Netcode for GameObjects, server-autoritativ.
- Die Simulation läuft nur auf dem Host; Clients schicken `Command`s, der Host prüft und verteilt `SimEvent`s
  (siehe [ARCHITECTURE.md](ARCHITECTURE.md)).
- Lobby und Relay sind Unity-Dienste mit Kontingenten; der Einzelspieler bleibt davon unabhängig und offline.
- Cheat-Schutz serverseitig über Befehlsprüfung, ohne invasive Überwachung der Spieler-PCs.

## Bekannte offene Punkte

- Balancing: Nach Phase 2 hat ein perfekter Bot nach 13 Spieltagen rund 4.000–6.000 €. Mit echten Spieltests nachjustieren.
- Grafik ist Platzhalter-Geometrie (Boxen) mit Licht und Nachbearbeitung; echte Modelle kommen später.
- Sounds sind synthetisch erzeugt.
