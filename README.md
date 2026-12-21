# NEXUS IT

**BUILD YOUR OWN TECHNOLOGY EMPIRE** – eine IT-Wirtschaftssimulation in der Ich-Perspektive für Windows-PC (Unity 6).

Du startest in einer heruntergekommenen Garage mit 250 € auf dem Konto, einem Schraubendreher und einem alten Büro-PC.
Du nimmst Reparaturaufträge an, findest den Fehler, tauschst Teile, lieferst aus – und zahlst rechtzeitig die Miete.

![Werkbank nach bestandenem Funktionstest](docs/img/werkbank.png)

## Stand: Phase 12.1 – 3D-Modelle, Online-Verbindung und Beitritts-Code

Was jetzt im Spiel steckt:

- **Begehbare Garage** in der Ich-Perspektive (WASD, Maus, Shift zum Sprinten; Gamepad geht auch).
- **Interaktion** mit allem, was man ansieht: `E` / `F` / `R`, manche Aktionen muss man halten (Fortschrittsbalken).
- **Alter Büro-PC als Terminal**: Aufträge annehmen, Teile und Werkzeug kaufen, Finanzen ansehen, Garage renovieren.
- **Reparaturaufträge**: Der Kunde beschreibt das Symptom. Du stellst den PC auf die Werkbank, steckst den Diagnose-Stick an,
  schraubst die Seitenwand ab, baust defekte Teile aus und passende ein (CPU und RAM müssen zur Mainboard-Generation passen,
  der Kühler muss vor der CPU runter), installierst das Betriebssystem neu oder entfernst Viren, drückst den Netzschalter und
  stellst das reparierte Gerät ins Abholregal. Der Kunde zahlt, schnelle Arbeit gibt einen Expressbonus.
- **Bank**: Kredite mit Zinsen und Tagesraten, vorzeitige Tilgung.
- **Teilemarkt** mit täglich schwankenden Preisen; **Gebrauchtteile** sind billiger, aber jedes fünfte ist kaputt.
- **Kundenbewertungen** und **Stammkunden**, die öfter anrufen und besser zahlen.
- **Anbau mit Serverraum**: Möbel im Bau-Modus auf einem Raster platzieren (Werkbänke, Server-Racks), Switches und Server
  einbauen, Patchkabel von Port zu Port bis zum Glasfaser-Router stecken. Online-Server bringen stündlich Hosting-Geld,
  kosten aber Strom. Zu viel Last lässt die Sicherung fliegen.
- **Inventar** (`Tab`): Werkzeug und Teile; defekte Altteile verkaufst du an der Schrottkiste.
- **Geld, Miete und Mahnwesen**: Alle 2 Tage werden 300 € Miete fällig. Wer nicht zahlen kann, bekommt
  Zahlungserinnerung → Mahnung (+30 €) → Inkasso (+90 €) → Pfändung (Arbeitswerkzeug bleibt geschützt) → Insolvenz,
  wenn auch die Pfändung nicht reicht. Gilt für Miete und Kreditraten. Schulden kann man am Terminal begleichen.
- **Sichtbarer Fortschritt**: XP und Firmenlevel, Ruf (bessere Kunden, mehr Anfragen) und als erstes Ziel die
  **Garagen-Renovierung** (1.200 €, Level 2, Ruf 30): helleres Licht, gestrichene Wände, zweite Werkbank, Firmenlogo.
  Danach der **Anbau** (2.500 €, Level 3, Ruf 35) und der erste Server.
- **Hauptmenü, Pause, Einstellungen** (Lautstärke, Maus-Empfindlichkeit), **Speichern/Laden** in 3 Slots plus Autosave.
- **Mitarbeiter** (ab Level 2, Terminal → *Personal*): Jeden Morgen gibt es neue Bewerbungen. IT-Techniker holen sich
  angenommene Aufträge aus dem Eingangsregal, reparieren sie an ihrer eigenen Werkbank (fehlende Teile kaufen sie zum
  Marktpreis) und stellen sie ins Abholregal. Ein Serveradmin schaltet nach Überlast die Sicherung wieder ein, baut notfalls
  einen Server aus und bringt mehr Hosting-Geld. Jeder hat Können, Tempo, Gehalt, Motivation und Müdigkeit; Schulungen und
  Beförderungen machen das Team besser. Ohne Gehalt sinkt die Stimmung, bei Motivation 0 wird gekündigt. Mitarbeiter
  arbeiten sichtbar in der Garage, kommen morgens durchs Tor und gehen abends heim.
- **Karriere & XP-Shop** (Terminal → *Karriere*): Verdiente XP gibst du für dauerhafte Freischaltungen in drei Zweigen aus
  – Technik, Unternehmen, Netzwerk & Server –, dein Level sinkt dabei nicht. Die Meister-Stufe gibt es nur in einem Zweig.
  Mit *Hosting-Verträge* mieten Firmen deine Server für mehrere Tage und zahlen nach Verfügbarkeit. Jede Freischaltung hängt
  als Urkunde an der Garagenwand.
- **Rechenzentrum, Drohne und Roboter**: Server erzeugen Abwärme. Ventilator und Klimagerät kühlen, sonst drosseln
  die Server (ab 35 °C) oder schalten ab (ab 45 °C). Hardware verschleißt und fällt aus – am Rack reparieren oder warten.
  SLA-Verträge zahlen mehr, haben aber Vertragsstrafen. Der Wartungsroboter fährt selbst zu defekten Servern, die
  Lieferdrohne bringt Fernkunden aus ganz Österreich. Ein Wandmonitor zeigt Temperatur und Zustand.
- **Software, Anti-Cheat und KI-Labor** (Terminal → *Software*): Entwickler programmieren an eigenen Arbeitsplätzen
  Kassensystem, Praxisverwaltung und Shop-Baukasten, die sich täglich verkaufen. *NEXUS Guard* ist dein Anti-Cheat für
  Spielestudios – mit einer ehrlich geschätzten Erkennungsrate, die ohne neue Signaturen sinkt, und Fehlalarmen, wenn
  du zu streng einstellst. GPU-Cluster im KI-Labor forschen bis zum eigenen Produkt **NEXUS AI**.
- **Konkurrenz und Weltmarkt** (ab Level 8, Terminal → *Markt*): drei Konkurrenten mit eigenem Stil kämpfen um
  Marktanteile, starten Preisschlachten und bringen Konkurrenzprodukte. Du bietest bei öffentlichen Ausschreibungen,
  eröffnest Standorte von Linz bis London, kaufst Firmen und – wenn sie schwach genug sind – auch Konkurrenten.
  Eine Weltkarte an der Garagenwand zeigt dein Netz.
- **NEXUS CONNECT – Koop für bis zu 4 Spieler**: Pausemenü → *Online öffnen* macht dein laufendes Spiel zum Host
  und zeigt einen **6-stelligen Beitritts-Code**. Mitspieler geben ihn unter *NEXUS CONNECT* ein – das läuft über
  Unitys Vermittlungsserver (Relay) und klappt ohne Portfreigabe, VPN oder öffentliche IP, mit anonymer Anmeldung im
  Hintergrund. Daneben gibt es die **direkte Verbindung** ohne Online-Dienst: im Heimnetz, per `IP:7777` oder
  NX-Einladungscode, mit automatischer Portfreigabe per UPnP und Erkennung von VPN-Programmen.
  Alle arbeiten in derselben Firma; der Host rechnet, prüft jede Aktion und speichert. Der Host ist vertrauenswürdig –
  spielt mit Leuten, die ihr kennt.
- **Figuren und Modelle**: Mitarbeiter und Mitspieler mit Gesicht, Frisur, Händen und Gelenken, die gehen und tragen;
  gerundete Kanten an allen Objekten, Oberflächen mit Struktur (Holz, Beton, Lochwand …), detailliertes PC-Gehäuse.
- **Soundtrack**: drei eigene Musikstücke – Titelthema „Nexus Rising“, „Garage Hours“ am Tag und „Server Glow“ ab 20 Uhr –
  mit Überblendung, eigenem Lautstärkeregler (Einstellungen → Musik) und Absenken bei besonderen Momenten.
  Dazu Schritte, Tastaturtippen am Computer und ein Benachrichtigungston für neue Aufträge.
- **Startsequenz und Animationen**: Studio-Logo-Video, „NEXUS OS“-Boot mit Glitch-Logo, animierter Titel,
  Röhrenmonitor-Terminal, einfliegendes HUD, Tageskarte, Garagentor, Funken und Staub, Notbeleuchtung.
- **Webstudio (ab Level 3)**: Websites für Betriebe aus der Gegend selbst in HTML und CSS schreiben – im eigenen Editor
  mit Syntax-Hervorhebung, Dateien, Konsole mit Zeilennummern, Prüfliste der Kundenwünsche und einer Vorschau, die aus
  den echten Dateien gerendert wird. Die Dateien liegen auch auf der Festplatte und lassen sich im Browser öffnen.
- **Erste Schritte**: Bis zum ersten ausgelieferten Auftrag zeigt eine Karte immer den nächsten Handgriff.
- **Einstellungen**: Lautstärken, Maus, Grafikstufe (Niedrig/Mittel/Hoch), Vollbild, VSync, FPS-Anzeige und
  frei belegbare Tasten.
- Einzelspieler komplett **offline** spielbar. Keine Konten. Koop im Heimnetz ohne Online-Dienst; der Beitritts-Code
  nutzt die kostenlose Stufe von Unity Relay.

![Renovierte Garage](docs/img/garage-renoviert.png)

![Mitarbeiter und Mitspieler als Figuren mit Gesicht, Händen und Gelenken](docs/img/figuren.png)

![Werkbank mit gerundeten Kanten, Holzmaserung und Lochwand](docs/img/werkbank-modelle.png)

![PC-Gehäuse von hinten: Lüfter, I/O-Blende, Slotblenden, Netzteil](docs/img/pc-rueckseite.png)

![Pausemenü beim Online-Spiel: Status, Ausweg und Einladungscode](docs/img/online-status.png)

![Startsequenz: NEXUS OS bootet](docs/img/intro-nexus.png)

![Eine Technikerin repariert selbstständig an Werkbank 2](docs/img/mitarbeiter.png)

![Zwei Entwickler programmieren an ihren Arbeitsplätzen](docs/img/entwickler.png)

![NEXUS Guard im Terminal: ehrliche Erkennungsrate, Strenge, Studio-Lizenzen](docs/img/nexus-guard.png)

![Weltkarte an der Garagenwand: Zentrale, eigene Standorte und Büros der Konkurrenz](docs/img/weltkarte.png)

![Markt-Tab: Marktanteile der Konkurrenten](docs/img/markt-tab.png)

![NEXUS CONNECT: Mitspieler Ben mit Namensschild, oben links die Spielerliste](docs/img/koop-host.png)

![Ein Mitspieler trägt ein Gerät durch die Garage](docs/img/koop-tragen.png)

![Beitreten im Hauptmenü, mit Fehlermeldung bei falscher Adresse](docs/img/nexus-connect.png)

![Erste Schritte: die Karte zeigt den nächsten Handgriff](docs/img/erste-schritte.png)

![Einstellungen mit Grafik und Anzeige](docs/img/einstellungen.png)

![Tastenbelegung](docs/img/tastenbelegung.png)

![NEXUS WEBSTUDIO: Code, Prüfliste und Vorschau einer fertigen Kundenseite](docs/img/webstudio.png)

![Konsole mit Fehlern und Zeilennummern](docs/img/webstudio-fehler.png)

![Dieselben Dateien im echten Browser](docs/img/webstudio-browser.png)

## Steuerung

Standardbelegung; die Tastatur-Tasten lassen sich unter Einstellungen → *Tastenbelegung* ändern.

| Taste | Aktion |
|---|---|
| WASD / linker Stick | Laufen (Shift: sprinten) |
| Maus / rechter Stick | Umsehen |
| E / F / R | Interaktionen (stehen am Fadenkreuz) |
| R an einem leeren Steckplatz | anderes Teil aus dem Inventar wählen |
| Tab oder I | Inventar |
| Bau-Modus: E / R / F | aufstellen / drehen / abbrechen |
| Kabel in der Hand: R | Kabel fallen lassen |
| Esc | Pause / Terminal schließen / Bau-Modus abbrechen |
| Strg+S im Webstudio | Dateien speichern |

## Projekt öffnen und bauen

- Unity **6000.3.31f1** (Unity 6.3 LTS), URP.
- Projekt in Unity öffnen, Szene `Assets/NexusIT/Scenes/Garage.unity` starten.
- Die Szene wird komplett aus Code erzeugt: Menü **NEXUS IT → Garage-Szene neu bauen**.
  Ohne Editor-Fenster:

  ```bash
  unity run . -- -executeMethod NexusIT.EditorTools.NexusSceneBuilder.BuildFromCommandLine
  ```

- Windows-Build: *File → Build Profiles → Windows* oder

  ```bash
  unity build . --target StandaloneWindows64 -o Builds/Windows/NexusIT.exe
  ```

## Tests

- 36 EditMode-Tests für die Spiellogik (`Assets/NexusIT/Tests/EditMode`):

  ```bash
  unity test . --mode EditMode
  ```

- Play-Tests laufen mit `PlaytestProbe` (Editor-Code): Er stellt den echten Spieler vor echte Objekte und löst
  deren Interaktionen aus. So werden Fadenkreuz-Auswahl, Optionen und Aktionen geprüft, nur der Tastendruck selbst wird ersetzt.

![Bau-Modus im Anbau](docs/img/bau-modus.png)

Was in jeder Phase wirklich getestet wurde und was nicht, steht in [docs/CHANGELOG.md](docs/CHANGELOG.md).

## Weiter lesen

- [docs/UEBERARBEITUNG.md](docs/UEBERARBEITUNG.md) – Überarbeitung, offene Spieltests und Abnahmekriterien
- [docs/ROADMAP.md](docs/ROADMAP.md) – Phasen 1 bis 12
- [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) – Aufbau, Erweiterung, Multiplayer-Vorbereitung
- [docs/CHANGELOG.md](docs/CHANGELOG.md) – Änderungen und Testprotokoll
