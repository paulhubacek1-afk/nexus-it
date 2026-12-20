# Architektur

## Schichten

```
Assets/NexusIT/Scripts/
├── Core/     NexusIT.Core      reine C#-Simulation, keine Unity-Abhängigkeit (noEngineReferences)
├── Game/     NexusIT.Game      Unity-Welt: Spieler, Interaktion, PC-Darstellung, Audio, Speichern
├── UI/       NexusIT.Game      HUD, Terminal, Inventar, Menüs (uGUI + TextMeshPro, aus Code gebaut)
└── Editor/   NexusIT.Editor    Szenen-Generator, Play-Test-Probe
Assets/NexusIT/Tests/EditMode   NUnit-Tests der Simulation
```

### Core – die Simulation

- `GameState` ist der komplette Spielstand (serialisierbar, Geld in Cent als `long`).
- `Simulation` verändert den Zustand **nur** über `Execute(Command)` und die Zeit (`Tick`, `AdvanceMinutes`).
  Jede Änderung meldet ein `SimEvent`.
- `Command` ist ein flaches Struct (Typ, Ziel, Steckplatz, Item, Spieler-ID): leicht zu speichern, zu protokollieren und
  übers Netz zu schicken.
- Zufall kommt aus einem eigenen xorshift-Generator, dessen Zustand im Spielstand liegt: gleicher Seed und gleiche Befehle
  ergeben dasselbe Spiel (ein Test prüft das).
- Inhalte (Teile, Werkzeuge, PC-Modelle, Kundennamen) stehen in `ContentDatabase` (`DefaultContent.cs`). Im Projekt liegen sie
  zusätzlich als ScriptableObject (`ContentDatabaseAsset`), damit Designer sie im Inspector ändern können.
- Zahlen zum Balancing stehen gesammelt in `Balance.cs`.

### Game – die Welt

- `GameRoot` hält die Simulation, steuert Menüzustände (Titel, Spielen, Pause, Ende) und ist der einzige Weg, Befehle
  auszuführen (`GameRoot.Execute`).
- Views (`ComputerView`, `PartSocketView`, `WorkbenchStation` …) lesen den Zustand und hören auf `SimEvent`s;
  sie verändern den Zustand nie direkt.
- Interaktion: Alles Benutzbare erbt von `Interactable` und liefert pro Frame seine Optionen (`E`/`F`/`R`, optional halten).
  `PlayerInteractor` wählt per Raycast das Ziel: Feste Objekte schlagen Ablagezonen; leere Steckplätze im eigenen PC
  schlagen dessen Gehäuse.
- Speichern: JSON (JsonUtility) in `persistentDataPath/saves`, geschrieben über eine Temp-Datei und dann getauscht.

## Neue Inhalte hinzufügen

- **Neues Teil oder PC-Modell**: Eintrag in `DefaultContent.cs` (oder im ContentDatabase-Asset). Fehlerbilder und Texte
  ergeben sich aus dem Teiletyp.
- **Neue Aktion**: einen `CommandType` plus Factory in `Commands.cs` anlegen, in `Simulation.Execute` prüfen und ausführen,
  einen Test schreiben, dann in einem `Interactable` als Option anbieten.
- **Neues Gebäude oder Ausbaustufe**: `GarageLevelVisual` an Objekte hängen (min/max Level); Logik in `Simulation.UpgradeGarage`.
- **Neues Möbelstück oder Gerät**: Eintrag in `DefaultContent.cs` (`FurnitureDef` bzw. `DeviceDef`). Das Modell baut
  `FurnitureView` bzw. `DeviceView` aus Grundformen; Regeln (Raster, Strom, Netzwerk) stehen in `Simulation.Facility.cs`.

## Anbau, Raster und Netzwerk (Phase 3)

- `FacilityState` im Spielstand: platzierte Möbel (Rasterzelle, Drehung), Geräte im Rack (Einschub), Kabel (zwei Port-Enden;
  Gerät 0 ist der Glasfaser-Router), Stromkreis-Stufe, Sicherung, Stromzähler.
- `AnnexGrid` rechnet Rasterzellen in Weltkoordinaten um. Der Bau-Modus fragt `Simulation.CanPlace` für die Vorschau
  und schickt erst beim Aufstellen einen `PlaceFurniture`-Befehl, den die Simulation noch einmal prüft.
- Online ist ein Gerät, wenn eine Breitensuche vom Router über Kabel es erreicht; nur Switches leiten weiter.
  Das wird nach jeder Änderung und jede Spielminute neu berechnet und als `ServerStatus`-Ereignis gemeldet.
- `FacilityController` baut Möbel, Geräte, Ports und Kabel aus dem Zustand. Platzierte Werkbänke melden ihren Ablageplatz
  und ihren Monitor beim `WorldController` an, damit PCs dort wie auf den festen Werkbänken stehen.

## Mitarbeiter (Phase 4)

- `EmployeeState` im Spielstand (Liste `employees`, Bewerber in `applicants`); Logik in `Simulation.Staff.cs`.
  Bewerber werden jeden Morgen deterministisch aus dem Spielstand-Zufall erzeugt.
- Jede Spielminute in der Arbeitszeit: Ein freier Techniker nimmt den angenommenen Auftrag mit der knappsten Frist aus dem
  Eingangsregal, stellt den PC auf seine Werkbank und arbeitet `workTotal` Einheiten ab (Tempo × Motivation × Müdigkeit).
  Am Ende tauscht er alle defekten Teile (erst Lager, sonst Neuteil zum Marktpreis), repariert das System und stellt den PC ins
  Abholregal – derselbe `Deliver`-Weg wie beim Spieler. Fehlt Geld oder ein USB-Stick, ist er „blockiert“ und versucht es erneut.
- Die Werkbank eines Technikers gehört ihm: Spielerbefehle auf diesem Platz werden abgelehnt.
- Gehälter laufen morgens über denselben Mahnweg wie Miete und Kreditrate.
- `StaffController` erzeugt pro Mitarbeiter eine `EmployeeView` (Figur aus Grundkörpern) und gibt ihr den Standplatz an der
  Werkbank. Die Figur zeigt nur an, was die Simulation entscheidet.

## Karriere (Phase 5)

- `Perks.cs` definiert die Freischaltungen (Zweig, Stufe, XP, Geld, Mindestlevel, Anbau nötig). `company.perks` speichert die
  gekauften, `company.xpSpent` die ausgegebenen XP; das Level rechnet weiter mit allen verdienten XP.
- Die Wirkungen stehen als kleine Eigenschaften in `Simulation.Career.cs` (z. B. `UsedDefectChance`, `DeviceWatts`,
  `ExpressPercentOfDeadline`) und werden an den bestehenden Stellen abgefragt.
- Hosting-Verträge: Angebote jeden Morgen, stündlich bekommen die Verträge in Unterschriftsreihenfolge ihre Server
  (online im Netzwerk), morgens wird anteilig nach verfügbaren Stunden bezahlt.
- `CertificateWall` zeigt pro Freischaltung eine Urkunde in der Garage.

## Rechenzentrum (Phase 6)

- `Simulation.DataCenter.cs`: Klima, Verschleiß, Reparatur, Wartungsroboter, Drohnen-Landeplatz.
  - Jede Spielminute nähert sich `roomTempC` dem Zielwert `22 °C + (Abwärme − Kühlung) × 0,012` an (Zeitkonstante 45 min).
  - Stündlich verlieren laufende Geräte Zustand (`health`); unter 70 % können sie ausfallen (`failed`).
    Ausgefallene oder überhitzte Geräte leiten kein Netzwerk weiter (`UpdateNetwork`).
  - Der Roboter ist ein kleiner Zustandsautomat (`RobotStatus`: Docked → Moving → Working → Returning) im Spielstand.
    `RobotController` (Szene) fährt den sichtbaren Roboter per Breitensuche über freie Rasterzellen.
  - Fernaufträge sind normale Aufträge mit `remote = true`; `SimEventType.DroneFlight` startet die Flug-Animation
    im `DroneController`.
- Möbel haben jetzt `watts` und `coolingWatts`; Kühlgeräte und die Roboter-Ladestation belasten den Stromkreis.
- SLA: `HostingContract.slaPercent` und `penaltyPerHourCents`, abgerechnet morgens in `ContractsMorning`.

## Software und KI-Labor (Phase 7)

- `Software.cs`: Katalog (`SoftwareCatalog`) mit Produkten (`SoftwareDef`) und Forschungsstufen (`ResearchDef`).
- `Simulation.Software.cs`:
  - Team: Der n-te Entwickler arbeitet am n-ten `furn_devdesk`. `DeveloperMinute` (8–20 Uhr) addiert Punkte auf
    die eine laufende `DevTask`; `FinishTask` legt ein `SoftwareProduct` an oder erhöht dessen Version.
  - Verkauf: `SoftwareMorning` bucht `DailySales` (Basis × Qualität × 0,92^Tage seit dem letzten Update, mindestens 15 %, bei NEXUS AI 60 %).
  - NEXUS Guard: `detection` erodiert täglich (`GuardMorning`), gedeckelt durch `GuardCap`;
    `GuardEffectiveDetection` addiert 5 % je Strenge-Stufe. Fehlalarme sind Zufallsereignisse pro Kunde und Tag.
  - KI-Labor: `ResearchHour` addiert `ResearchPerHour` (12 je GPU-Cluster, 0 bei Überlast oder Überhitzung);
    die letzte Stufe legt das Produkt `sw_ai` an. Effekte der Stufen werden über `HasResearch(id)` in Staff,
    Career und DataCenter abgefragt.
- Szene: `DevDeskScreens` lässt Code scrollen, solange der zugehörige Entwickler arbeitet.

## Konkurrenz und Weltmarkt (Phase 8)

- `Market.cs`: Katalog der Konkurrenten (`RivalDef`, mit Stil und Wachstumsgrenze), Städte (`CityDef`), Auftraggeber.
- `Simulation.Market.cs` (alles in `MarketMorning`, ab `Balance.MarketUnlockLevel`):
  - Marktmacht: `PlayerPower` gegen `RivalState.power`; Anteile = Macht / Summe. Konkurrenten wachsen logistisch
    bis `maxPower` und lösen zufällige Ereignisse aus (Preisschlacht, Produkt, Büro, Datenpanne).
  - Wirkungen auf andere Systeme: `JobBudgetPercent` (Preisschlacht, in `OfferJob`) und `SoftwareCompetition`
    (Faktor in `DailySales`).
  - Ausschreibungen (`TenderState`): offen → am Stichtag `Award` (Punktzahl = Ansehen × (100 / Preis)²) → täglich
    `DeliverTender` mit `TenderRequirementMet`.
  - Standorte (`BranchState`), Tochterfirmen (`SubsidiaryState`, auch für gekaufte Konkurrenten).
- Szene: `WorldMapView` baut die Punktraster-Karte zur Laufzeit aus `EuropeOutline` (ein Mesh, nur Emission)
  und setzt Stecknadeln bei jedem `SimEventType.WorldMarket`. Lokales +z zeigt in den Raum, daher läuft
  Osten nach −x.

## Vorbereitung für Multiplayer (Phase 9)

Die Trennung ist so gebaut, dass NEXUS CONNECT keinen Umbau der Spiellogik braucht:

1. Der Host besitzt die einzige `Simulation`.
2. `GameRoot.Execute` wird zu: Client → `ServerRpc(Command)` → Host prüft mit `Simulation.Execute` → Ergebnis und
   `SimEvent`s per `ClientRpc` an alle.
3. `Command.playerId` steht schon drin (wer trägt welchen PC, `ComputerState.carriedBy`).
4. Clients bekommen beim Beitritt einen Zustands-Snapshot (dasselbe JSON wie der Spielstand).

Weil jede Regel in der Simulation geprüft wird, kann ein manipulierter Client nur gültige Befehle schicken.
Das ist der Kern des Cheat-Schutzes, ohne dass auf Spieler-PCs etwas überwacht werden muss.
