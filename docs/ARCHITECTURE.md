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

## NEXUS CONNECT (Phase 9)

Eigene kleine Netzwerkschicht in `Core/` (nur `System.Net.Sockets`, keine Pakete, keine Threads – alles wird aus dem
`Update` abgefragt):

- `NetProtocol`: Nachrichtenrahmen `[int32 Länge][Typ][Daten]`, Binärformat für `Command`, `StateHash` (Ganzzahl-Felder
  plus RNG-Zustand und Gerätepositionen), Grenzen (Größe, Rate, Spielerzahl), `NetConnection` mit Rahmen-Parser.
- `NetHost` läuft neben der Host-`Simulation`: `AfterTick()` direkt nach `Sim.Tick` schickt `Tick(minute)` und jede
  volle Stunde `Hash`; `ExecuteLocal` und Client-Befehle laufen über `Apply` (ausführen und als `CmdApplied` an alle).
  Die Spieler-ID kommt aus der Verbindung. Wer geht, löst `ReleaseCarried` aus.
- `NetClient` hält eine Kopie der Simulation, die nie selbst tickt: `Tick` → `AdvanceMinutes`, `CmdApplied` →
  `Execute`. Weicht der `Hash` ab, schickt der Client `ResyncRequest` und bekommt einen `Snapshot`.

Warum das synchron bleibt: Die Simulation ist deterministisch (Zufall aus dem gespeicherten RNG-Zustand) und
Host und Client wenden dieselben Schritte in derselben Reihenfolge an. Gleitkomma-Unterschiede zwischen Rechnern
sind möglich; dann greift der stündliche Abgleich.

Im Spiel (`Game/`): `GameRoot` hat `NetMode` (Offline, Host, Client). Auf dem Client schickt `Execute` den Befehl nur
ab und meldet „gesendet“; die echte Rückmeldung kommt mit `OwnCommandApplied`. `NetSerializer` packt Snapshots
(Spielstand-JSON + gzip). `NetPresence` schickt die eigene Position 10× pro Sekunde und baut die Figuren der anderen;
`WorldController` hängt getragene Geräte an deren Hand.

Cheat-Schutz: Jede Regel wird auf dem Host in der Simulation geprüft, ein Client kann also nur gültige Befehle für
sich selbst schicken. Gegen einen manipulierten Host hilft das nicht – der Host ist die Instanz, der alle vertrauen.
Es wird nichts auf den Rechnern der Spieler überwacht.

## Webstudio (Phase 10)

- `Core/WebDoc.cs`: kleine eigene HTML- und CSS-Engine ohne Pakete.
  - `WebHtml.Parse` baut einen `WebNode`-Baum mit Zeilennummern und sammelt `WebIssue`s.
  - `WebCss.Parse` liest Regeln mit `CssSelector` (Typ, Klasse, ID, Nachfahren, Spezifität).
  - `WebPage.Load` lädt eine Seite samt verlinkter Stylesheets und prüft Links.
  - `WebPage.Style` rechnet die Kaskade (UA-Standard, Regeln nach Spezifität und Reihenfolge, `style`-Attribut,
    Vererbung) zu einem `WebStyle`.
- `Core/Web.cs` und `Simulation.Web.cs`:
  - Aufträge (`WebJob` mit `WebRequirement`s und `WebFile`s).
  - `WebCatalog.Check` bewertet die Dateien.
  - Befehle `AcceptWebJob`, `SaveWebFile`, `DeleteWebFile` und `PublishWebJob`. Sie laufen über das Netz wie alle
    anderen; Text ist auf `WebFiles.MaxChars` begrenzt.
- `Game/Web/`:
  - `WebSyntax` färbt Code als TMP-Rich-Text, jedes Stück in `<noparse>`, damit die Zeichen genau dem Eingabetext
    entsprechen.
  - `WebPreview` baut aus `WebPage` uGUI-Blöcke (Layout-Gruppen, Rahmen) und TMP-Zeilen mit `<link>`.
  - `WebExport` schreibt nach `persistentDataPath/websites/`.
- `UI/WebStudioUI.cs`:
  - Der Editor ist ein `TMP_InputField` mit unsichtbarem Text. Darüber liegt als Kind derselbe Text gefärbt und
    scrollt mit; die Zeilennummern folgen der Scrollposition.
  - Prüfung und Vorschau laufen 0,35 s nach der letzten Eingabe.

## Feinschliff (Phase 11)

- `Core/Tutorial.cs`: `Tutorial.Step(sim, playerId)` leitet den nächsten Schritt nur aus dem Spielstand ab und
  speichert nichts. Tasten stehen als `{E}`, `{F}`, `{R}` im Text. `TutorialTests` lässt einen Bot nur den Anweisungen
  folgen.
- `Game/NexusInput.cs`: `Rebindable` listet die änderbaren Tastatur-Bindungen.
  - `StartRebind` nutzt `PerformInteractiveRebinding`; ist die Taste schon vergeben, wird getauscht.
  - Die Belegung wird als JSON in den PlayerPrefs (`nx_binds`) gespeichert.
  - `KeyName` und `Fill` liefern die aktuellen Tastennamen für alle Texte; `BindingsVersion` meldet Änderungen.
- `Game/GameSettings.cs`: Grafikstufe, Vollbild, VSync, FPS-Anzeige, Tipps.
  - Die Stufen ändern eine zur Laufzeit erzeugte Kopie des URP-Assets (`QualitySettings.renderPipeline`):
    Renderskalierung, Schattenweite und -auflösung.
  - Die Nachbearbeitung wird pro Kamera umgeschaltet.

## Modelle und Online-Verbindung (Phase 12)

- `Game/Models/MeshKit.cs`: `RoundedBox(size, radius)` baut eine Box mit echten gerundeten Kanten (zwischengespeichert
  pro Größe). `Prim.Box` nutzt sie automatisch (`Prim.Rounded`), der Collider bleibt eine einfache Box.
- `Game/Models/HumanModel.cs`: `HumanModel.Build(parent, HumanLook)` setzt eine Figur aus gerundeten Boxen, Kapseln und
  Kugeln zusammen und liefert ein `HumanRig` mit Gelenken (Schultern, Ellbogen, Hüfte, Knie). `HumanRig.Pose` bewegt
  Gehen und Tragen. Genutzt von `EmployeeView` und `NetPresence`.
- `Editor/TextureForge.cs`: erzeugt beim Szenenbau nahtlose Albedo- und Normal-Maps (`Textures/Surfaces`) und weist sie
  den Materialien nach Namen zu. Neue Oberfläche: Eintrag in der Zuordnung ergänzen.
- `Core/NetReach.cs` (ohne Unity, getestet mit dotnet):
  - `InviteCode`: IPv4 + Port als 48 Bit in Crockford-Base32 mit Prüfziffer.
  - `NetReach.Classify`: Heimnetz / VPN / öffentlich / CGNAT anhand von Adresse und Adaptername.
  - `UpnpPortMapper`: SSDP-Suche, Gerätebeschreibung, SOAP `AddPortMapping`/`GetExternalIPAddress`/`DeletePortMapping`.
    Eigener HTTP-Client über IPv4 (siehe Changelog), alle `await` mit `ConfigureAwait(false)`, damit Aufrufe vom
    Unity-Hauptthread nicht blockieren.
- `Game/Net/OnlineReach.cs`: startet die Freigabe im Hintergrund beim *Online öffnen*, sammelt die Adressen der
  Netzwerkkarten und baut den Statustext und den Einladungscode fürs Pausemenü. `NetClient.ParseAddress` versteht
  Einladungscodes.

## Beitritts-Code über Unity Relay (Phase 12.1)

- `Core/NetLink.cs`: `INetLink` ist eine geordnete, zuverlässige Byte-Leitung. `NetConnection` liest und schreibt
  Frames darüber. Implementierungen: `SocketLink` (TCP), `MemoryLink` (Tests; auch Puffer für paketbasierte Leitungen
  mit `TakeOutgoing`/`ReturnOutgoing`/`Deliver`). `NetHost.Accept(link)` nimmt Clients an, die nicht über den TCP-Port
  kommen; `NetClient.Connect(link)` tritt über eine Leitung bei (Zeitlimit `LinkConnectTimeoutSeconds`).
- `Game/Net/TransportPipe.cs`: ein `NetworkDriver` von Unity Transport mit `ReliableSequencedPipelineStage`
  (Fenster 128, beide Seiten gleich). Pro Verbindung ein `MemoryLink`; `Pump` (jeden Frame) liefert Empfangenes ab und
  schickt Ausgehendes in 1100-Byte-Paketen, bei vollem Fenster später. `HostDirect`/`ClientDirect` (UDP ohne Relay)
  dienen zum Testen auf einem Rechner.
- `Game/Net/RelayOnline.cs`: anonyme Anmeldung (`UnityServices`, `AuthenticationService`), `CreateAllocationAsync`
  + `GetJoinCodeAsync` beim Host, `JoinAllocationAsync` beim Client, Verbindungsart `dtls`. Läuft komplett auf dem
  Hauptthread; `GameRoot.Update` ruft `Pump`. Fällt die Relay-Verbindung des Hosts aus (`AllocationInvalid`), gibt es
  einen neuen Versuch, danach eine Meldung.
- Voraussetzung: Das Projekt ist mit einem Unity-Cloud-Projekt verknüpft (`cloudProjectId` in den ProjectSettings).
  Unity-Dienste starten nur im Play Mode bzw. im fertigen Spiel.

