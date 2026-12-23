# Changelog

## Werkstatt-Überarbeitung (Entwicklungsstand)

- Optionaler Einstiegsauftrag ohne Einkauf, fünf kontextuelle Schritte mit Zielmarkierung und
  passenden Eingaben, eigener Einstieg in den Serverraum nach dem Anbau.
- Geräte gelten nur nach einem aktuellen Funktionstest mit geschlossenem Gehäuse als abgabebereit.
  Ersatzteile sind nach Kompatibilität gefiltert; Halteinteraktionen brechen beim Zielwechsel ab.
- Menü zeigt Speicherfehler, ohne das laufende Spiel beim fehlgeschlagenen Autosave zu schließen.
  Beim Trennen zurückgelassene Geräte bekommen keinen neuen Gast als Besitzer.
- Koop: Protokoll 4. Der vorhandene Windows-Download enthält noch den vorherigen Stand.
  Offene Tests stehen unter [Überarbeitung](UEBERARBEITUNG.md).
- Webstudio: Änderungen erst nach bestätigtem Host-Befehl als gespeichert markieren, ältere
  Entwürfe nicht unbemerkt veröffentlichen, lokale Sicherung bei fehlgeschlagenem Speichern oder
  Fristablauf. Abgaben enden minutengenau; abgeschlossene Entwürfe sind weiter exportierbar.

## Phase 12.1 – Beitritts-Code über Unity Relay (2026-12-21)

### Neu

- **Online spielen mit jedem Internetanschluss.** Beim *Online öffnen* holt das Spiel einen 6-stelligen
  **Beitritts-Code** (z. B. `K7QX2M`) und zeigt ihn groß im Pausemenü. *Code kopieren* legt ihn in die Zwischenablage.
  Mitspieler tippen ihn unter *NEXUS CONNECT* ein. Bindestriche und Kleinbuchstaben sind egal.
- **So funktioniert es:**
  - Host und Mitspieler verbinden sich beide *nach außen* zu einem Vermittlungsserver von Unity (Unity Relay),
    der die Daten weiterreicht.
  - Dafür braucht es keine Portfreigabe, kein VPN und keine eigene öffentliche IP; auch Mobilfunk und CGNAT
    funktionieren.
  - Verbindung: DTLS (verschlüsseltes UDP).
- **Keine Konten:** Das Spiel meldet sich im Hintergrund anonym bei Unity an.
- **Direkte Verbindung bleibt** (Heimnetz, NX-Einladungscode, IP-Adresse) und braucht weiterhin keinen Online-Dienst.
  Einzelspieler bleibt komplett offline.
- **Verständliche Fehlermeldungen**, z. B. „Diesen Beitritts-Code gibt es nicht (mehr)“, „Keine Verbindung zum
  Vermittlungsserver (blockiert eine Firewall UDP?)“. Bricht die Verbindung des Hosts zum Server ab, holt das Spiel
  einmal automatisch einen neuen Code.

### Technik

- Neue austauschbare Leitung `INetLink` im Core:
  - TCP (wie bisher).
  - Eine Speicher-Leitung für Tests.
  - Im Spiel `TransportPipe` über Unity Transport, mit einem zuverlässigen, geordneten Kanal und Paketen von
    1100 Byte.
  - Das NEXUS-CONNECT-Protokoll ist unverändert: Host-Autorität, Prüfsummen, Rate-Limits gelten genauso.
- Pakete: Multiplayer Services 2.6.0 (bringt Unity Transport 2.7.5, Authentication, Core mit).
- Das Projekt ist mit einem Unity-Cloud-Projekt verknüpft (nötig für Relay).
- Kosten: Unity Relay hat eine kostenlose Stufe. Die genauen Grenzen stehen im Unity-Dashboard und wurden hier
  nicht geprüft. Für Koop mit bis zu 4 Spielern ist der Verbrauch gering.

### Getestet

- **2 neue Tests**:
  - Beitritt, Befehle, Zeit und Verlassen über eine Leitung statt TCP.
  - Ein Spielstand, der in kleinen Paketen mit begrenztem Sendefenster übertragen wird, kommt vollständig und in der
    richtigen Reihenfolge an.
- Insgesamt 124 Core-Tests (dotnet) und 119 Unity-Tests bestanden.
- **Unity Transport im Editor**: Host und Client über echtes UDP (ohne Relay dazwischen). Ergebnis:
  - Beitritt nach 0,4 s.
  - Gleicher Spielstand (Prüfsumme), ein Befehl des Clients wird ausgeführt, das Verlassen wird erkannt.
- **Unity Relay, echt (im Play Mode):**
  - Anonyme Anmeldung klappt.
  - Der Server vergibt echte Beitritts-Codes (z. B. `6PPM9L`), und der Code wird beim Beitreten gefunden.
- **Nicht getestet:**
  - **Die Datenverbindung über den Relay-Server.** Die Cloud-Umgebung, in der entwickelt wird, lässt keine
    Verbindungen am eigenen Proxy vorbei. Der Relay-Server war deshalb nicht erreichbar, und das Spiel meldet das
    korrekt (Bild unten).
  - Auf einem normalen PC ist diese Sperre nicht da. Der erste echte Test ist also: zwei PCs, zwei Internetanschlüsse.
- Windows-Build erstellt.

![Pausemenü: Verbindung zum Vermittlungsserver wird aufgebaut](img/relay-verbinden.png)

## Phase 12 – 3D-Modelle und Online-Verbindung (2026-12-21)

### Neu

- **Echte Menschen statt Kisten.** Mitarbeiter und Koop-Mitspieler haben jetzt einen Körper:
  - Kopf mit Gesicht (Augen, Brauen, Nase, Mund, Ohren) und vier Frisuren (kurz, lang, Dutt, Kappe).
  - Arme mit Ellbogen und Händen samt Fingern, Beine mit Knien und Schuhen.
  - Gehen mit gebeugten Knien, Tragehaltung mit angewinkelten Armen.
  - Hautfarben und Haarfarben gemischt, Kleidung nach Rolle; Mitspieler tragen eine Jacke in ihrer Spielerfarbe.
- **Abgerundete Kanten überall.** Alle Möbel, Regale, Geräte und Kartons haben echte gerundete Kanten statt
  scharfer Würfelkanten. Die Kollision bleibt eine einfache Box, damit sich nichts verhakt.
- **Oberflächen mit Struktur.** Neun selbst erzeugte, nahtlose Texturen mit Normal-Maps:
  - Beton, Putz, Holz, Metall, Stoff, Karton, Lochwand (mit echten Löchern), Kunststoff und Gummi.
  - Bildschirme, Lampen und Glas bleiben glatt.
- **Detaillierter PC.**
  - Vorne: Laufwerksschächte mit Auswurftaste, Lüftungsgitter, USB- und Audio-Anschlüsse.
  - Oben: Lüftungsschlitze.
  - Hinten: Lüfter mit Gitter, I/O-Blende mit bunten Anschlüssen, Slotblenden, Netzteil mit Lüfter, Buchse und
    rotem Schalter.
- **Online spielen ohne Basteln (soweit möglich).** Beim *Online öffnen*:
  - **Automatische Portfreigabe per UPnP:** Das Spiel bittet den Router, Port 7777 (TCP) freizugeben.
    Beim Schließen wird die Freigabe wieder entfernt.
  - **Einladungscode** `NX-XXXX-XXXX-XXX`: Er enthält Adresse und Port. Mit *Einladungscode kopieren* im Pausemenü
    landet er in der Zwischenablage. Mitspieler fügen ihn unter *NEXUS CONNECT* statt einer IP ein; Tippfehler wie
    O statt 0 werden verziehen, eine Prüfziffer fängt falsche Codes ab.
  - **VPN-Erkennung:** Läuft beim Host Tailscale, ZeroTier, Radmin VPN, Hamachi oder WireGuard, zeigt das Pausemenü
    die VPN-Adresse an und bevorzugt sie für den Einladungscode.
  - **Klare Statusanzeige:** Heimnetz-Adresse, VPN, Internet-Adresse und ob die Freigabe geklappt hat.
    Hängt der Anschluss hinter CGNAT (keine eigene öffentliche IPv4, häufig bei Mobilfunk und manchen
    Glasfaseranbietern) oder ist UPnP aus, sagt das Menü das und nennt die Auswege: Port am Router freigeben oder
    ein kostenloses VPN-Programm wie Tailscale, ZeroTier oder Radmin VPN.

### Kein eingebautes VPN – warum

Ein echtes VPN braucht einen Netzwerktreiber mit Administratorrechten und meist einen Vermittlungsserver.
Das kann ein Spiel nicht selbst mitbringen, ohne einen bezahlten Dienst zur Pflicht zu machen. Deshalb nutzt
NEXUS IT ein VPN-Programm, das schon installiert ist, und versucht vorher die Portfreigabe automatisch.

### Geändert

- Der Netzwerkcode spricht mit dem Router über eigenes, schlankes HTTP auf IPv4. Unitys `HttpClient` öffnet
  immer einen IPv6-Socket und scheitert damit auf PCs mit abgeschaltetem IPv6; er würde außerdem einen
  System-Proxy benutzen, den es im Heimnetz nicht braucht.
- Versionszeile: „Phase 12 · Modelle & Online“.

### Getestet

- **7 neue Tests**:
  - Einladungscode hin und zurück, verzeihende Eingabe, falsche Prüfziffer.
  - Erkennung von VPN-, CGNAT-, Heimnetz- und öffentlichen Adressen.
  - Auslesen der Router-Beschreibung.
  - HTTP-Antworten mit fester Länge und in Stücken (chunked).
  - Ein **simulierter Router** (kleiner HTTP-Server im Test): Die Freigabe klappt, und die gesendeten Werte
    stimmen (Port, Protokoll, eigene Adresse). Beim Schließen wird die Freigabe gelöscht. Eine Ablehnung (Fehler 718)
    wird verständlich gemeldet; ohne Router steht „nicht erreichbar“ da.
- Insgesamt 122 Core-Tests (dotnet) und 117 Unity-Tests bestanden.
- **Im Spiel (Editor, Play Mode):**
  - Werkbank, PC von vorne und hinten, Mitarbeiter und Mitspieler-Figuren angesehen.
  - Online geöffnet: In der Cloud-Umgebung gibt es keinen Router, das Menü meldet korrekt
    „Kein Router mit UPnP gefunden“ und zeigt Ausweg und Einladungscode.
- Windows-Build erstellt.
- **Nicht getestet:**
  - **UPnP mit einem echten Router.** Getestet ist nur der simulierte Router. Router unterscheiden sich; manche
    lehnen Freigaben ab oder haben UPnP ab Werk aus.
  - Verbindung über ein echtes Tailscale-/ZeroTier-/Radmin-Netz (die Erkennung ist nach Adressbereich und
    Adaptername getestet, nicht mit installierter Software).
  - Bildrate mit den neuen Modellen auf echten PCs (die Cloud rendert in Software).

### Noch offen

- Die Figuren sind aus Grundformen zusammengesetzt (kein Skinning, keine Motion-Capture-Animationen).
- Balancing mit echten Spieltests.
- Code-Signatur für die .exe (ohne sie warnt Windows SmartScreen beim ersten Start).

## Phase 11 – Feinschliff (2026-12-21)

### Neu

- **Erste Schritte:** Bis zum ersten ausgelieferten Auftrag zeigt eine Karte unter dem Firmenkasten immer den
  nächsten Handgriff (8 Schritte), zum Beispiel:
  - Auftrag annehmen und den PC aus dem Eingangsregal holen.
  - Auf die Werkbank stellen, Diagnose, Seitenwand ab.
  - Defektes Teil ausbauen (bei der CPU erst den Kühler), Ersatz kaufen bzw. einbauen.
  - Software reparieren, Seitenwand zu, Funktionstest, Abholregal.

  Die Karte liest alles aus dem Spielstand ab: Sie funktioniert auch mit geladenen Spielständen und im Koop.
  Abschaltbar unter Einstellungen → *Erste Schritte*.
- **Tastenbelegung** (Einstellungen → *Tastenbelegung …*):
  - Änderbar sind die drei Interaktionstasten, Inventar, Sprinten und die Laufrichtungen.
  - Ist eine Taste schon belegt, tauschen die beiden Aktionen ihre Tasten. *Standard* stellt alles zurück.
  - Alle Tastenhinweise im Spiel zeigen die aktuelle Belegung: Hinweise am Fadenkreuz, Hilfezeile, Bau-Modus,
    Terminal-Texte und die Erste-Schritte-Karte.
  - Die Gamepad-Belegung bleibt fest.
- **Grafik & Anzeige:**
  - Qualitätsstufen *Niedrig / Mittel / Hoch*. *Niedrig* rendert mit 75 % Auflösung, Schatten nur bis 12 m mit
    512er-Schattenkarte und ohne Nachbearbeitung; *Mittel* rendert mit 90 % Auflösung und Schatten bis 25 m.
  - Weitere Schalter: Vollbild/Fenster, VSync (aus: Limit 240 FPS) und FPS-Anzeige.
  - Die Stufen ändern nur eine Kopie der Render-Einstellungen; die Projektdatei bleibt unberührt.

### Geändert

- Feste Bildrate von 144 FPS entfernt; jetzt entscheidet VSync.
- Versionszeile im Hauptmenü stimmt wieder (stand noch auf Phase 9).

### Getestet

- **7 neue Tests**, davon 6 Durchläufe mit verschiedenen Spielständen: Ein Bot macht nur, was die Erste-Schritte-Karte
  sagt, und liefert damit jedes Mal den ersten Auftrag aus. Er bleibt nie hängen und wird nie zu einem unmöglichen
  Schritt geschickt. Insgesamt 115 Core-Tests (dotnet) und 110 Unity-Tests bestanden.
- **Im Spiel (Editor, Play Mode):**
  - Neues Spiel: Die Karte zeigt Schritt 1. Nach Annehmen, Aufheben und Abstellen zeigt sie Schritt 4 („F halten“).
  - Einstellungsmenü und Tastenbelegungs-Bildschirm angesehen.
  - Über das Menü Inventar auf K gelegt (Klick, Tastendruck simuliert): Die Hilfezeile zeigt K.
  - Interagieren auf Q gelegt: Ein simulierter Q-Druck löst die Aktion aus, E gehört jetzt zur zweiten Taste, F zu keiner.
  - Belegung bleibt gespeichert, *Standard* setzt sie zurück.
  - Grafik „Niedrig“ und „Hoch“ umgeschaltet: Werte und Nachbearbeitung wechseln, das URP-Asset im Projekt
    bleibt unverändert.
- Windows-Build erstellt.
- **Nicht getestet:**
  - Vollbild/Fenster wechselt nur im fertigen Spiel und wurde nicht ausprobiert.
  - Echte Bildraten auf schwachen PCs: Die Cloud-Umgebung rendert in Software, ihre FPS-Werte sagen nichts.
  - Tastenbelegung mit echter Tastatur unter Windows und mit anderen Tastaturlayouts.

### Noch offen

- Balancing mit echten Spieltests.
- Bessere 3D-Modelle statt Boxen.
- Gamepad-Belegung ändern.
- Auflösung frei wählen.

## Phase 10 – Webstudio (2026-12-21)

### Neu

- **Websites für Kunden selbst programmieren (ab Level 3).** Im Terminal unter *Software → Webstudio* kommen jeden
  Morgen Anfragen von Betrieben aus der Gegend (Café, Tischlerei, Musikschule, Werkstatt, Praxis …) mit Text,
  Kontaktdaten und 3–7 Wünschen, z. B. „Seitentitel enthält …“, „Liste mit mindestens 4 Leistungen“,
  „mailto-Link auf …“, „eigene Hintergrundfarbe für &lt;body&gt; per CSS“, „Unterseite kontakt.html, verlinkt“.
  Höchstens zwei Aufträge gleichzeitig, Abgabe in 3 Tagen; wer zu spät ist, verliert Ruf.
- **Eigener Code-Editor (NEXUS WEBSTUDIO)**:
  - Syntax-Hervorhebung für HTML und CSS, Zeilennummern, Speichern mit Strg+S.
  - Dateiverwaltung: Projektordner pro Auftrag, Dateien anlegen und löschen (bis 6 `.html`/`.css`).
  - Konsole mit Fehlern und Hinweisen samt Zeilennummer; ein Klick springt an die Stelle.
    Beispiele: „&lt;/span&gt; ohne öffnendes &lt;span&gt;“, „Link auf kontakt.html – diese Seite gibt es nicht“,
    fehlende Doppelpunkte oder ungültige Farben im CSS.
  - Live-Prüfliste der Kundenwünsche mit Prozentwert.
- **Echte Vorschau aus den echten Dateien.** Die Vorschau parst HTML und CSS (Selektoren mit Klassen, IDs und
  Nachfahren, Spezifität, `style`-Attribut) und baut die Seite daraus auf. Es ist kein Screenshot und keine Attrappe.
  Links zwischen eigenen Seiten lassen sich in der Vorschau anklicken.
- **Echte Dateien auf der Festplatte.** Beim Speichern landen die Dateien in
  `%USERPROFILE%\AppData\LocalLow\NEXUS IT\NEXUS IT\websites\<kunde>-<nr>\`. *Im Browser öffnen* zeigt sie im
  normalen Webbrowser.
- **Veröffentlichen** ab 60 %: Der Kunde zahlt anteilig. Jeder Fehler im Code kostet 5 % (höchstens 30 %).
  Dazu gibt es XP und Ruf.
- Im Koop sehen alle denselben Auftrag. Speichert ein Mitspieler, übernimmt der Editor seine Fassung für alle
  Dateien, die man selbst gerade nicht ändert. Bei gleichzeitigem Bearbeiten derselben Datei gewinnt, wer zuletzt
  speichert.

### Grenzen der Vorschau (ehrlich)

Die Vorschau kann nur einen Teil von HTML und CSS:
- Blöcke und Text, Farben, Schriftgröße, fett, kursiv und unterstrichen, Ausrichtung.
- Hintergrund, Innen- und Außenabstand, Rahmen und Ecken.
- Listen und `display: none`, `inline-block` und `flex` als Reihe.

Sie zeigt keine Bilder (nur einen Platzhalter mit Alt-Text) und führt kein JavaScript aus. Float, Grid, Positionierung,
Webfonts und Media-Queries fehlen. Für die exakte Darstellung gibt es *Im Browser öffnen*.

### Getestet

- **14 neue Tests:**
  - Parser, Entities, Fehler mit Zeilennummern, Kaskade und Spezifität.
  - Fehlende Stylesheets und kaputte Links, Dateinamen.
  - Anfragen erst ab Level 3; die Startvorlage wird abgelehnt, eine vollständige Seite bringt 100 %, und Fehler
    senken die Bezahlung.
  - Datei-Regeln, Fristablauf, höchstens zwei Aufträge.
  - Code über das Netzwerk, alte Spielstände.
  - Insgesamt 108 Core-Tests (dotnet) und 103 Unity-Tests bestanden.
- **Im Spiel (Editor, Play Mode):**
  - Anfrage annehmen öffnet das Studio direkt.
  - Seite mit Fehlern eingegeben: Konsole und Prüfliste stimmen.
  - Unterseite angelegt, CSS geschrieben und gespeichert: Prüfliste 100 %, drei Dateien auf der Platte.
  - Link in der Vorschau führt zur Unterseite.
  - Veröffentlicht: +440 €, XP, Meldung.
  - Markierung und Cursor liegen genau auf dem farbigen Text, auch nach dem Scrollen in einer 56-Zeilen-Datei.
- Dieselben exportierten Dateien in Chromium geöffnet: Die Darstellung entspricht der Vorschau im Spiel.
- **Nicht getestet:**
  - Echtes Tippen mit der Tastatur (Text wurde per Code ins Feld gesetzt).
  - Strg+S und die Tab-Taste.
  - *Im Browser öffnen* unter Windows.
  - Zwei Spieler, die gleichzeitig dieselbe Website bearbeiten.

## Phase 9 – NEXUS CONNECT (2026-12-20)

### Neu

- **Koop-Multiplayer für bis zu 4 Spieler in derselben Firma.** Ein Spieler hostet sein laufendes Spiel
  (Pausemenü → *Online öffnen*), die anderen treten über *NEXUS CONNECT* im Hauptmenü bei (Name und Adresse, z. B.
  `192.168.0.20:7777`). Alternativ per Startparameter: `NexusIT.exe -connect 192.168.0.20:7777 -name Ben`.
- **Der Host entscheidet alles.** Nur der Host lässt die Zeit laufen und führt Befehle aus. Clients schicken jede
  Aktion an den Host und spielen genau das nach, was der Host zurückschickt (Zeit und Befehle in derselben
  Reihenfolge). Jede Stunde vergleicht der Client eine Prüfsumme; weicht sie ab, holt er sich den kompletten Stand neu.
- **Mitspieler sind sichtbar**: einfache Figuren in Spielerfarbe mit Namensschild, die sich flüssig bewegen. Wer ein
  Gerät trägt, trägt es auch bei den anderen sichtbar vor sich.
- Verlässt jemand das Spiel mit einem Gerät in der Hand, stellt der Host es zurück ins Eingangsregal.
- Online läuft die Zeit weiter, auch wenn jemand im Pausemenü ist.
- Nur der Host speichert (Autosave und Slots). Lädt der Host einen Spielstand, bekommen alle den neuen Stand.
- HUD zeigt online die Mitspieler in ihren Farben, das Pausemenü Port, LAN-Adresse und Spielerliste.
- Verbindungsabbrüche führen zurück ins Hauptmenü und nennen den Grund.

### Schutz gegen Mogeln (mit ehrlichen Grenzen)

- Die Spieler-ID kommt aus der Verbindung, nicht aus der Nachricht: Ein Client kann nicht als jemand anderes handeln.
- Jeder Befehl wird auf dem Host von denselben Regeln geprüft wie im Einzelspieler (Geld, Inventar, Voraussetzungen).
- Begrenzungen: höchstens 20 Aktionen pro Sekunde je Client (kurze Spitzen bis 40), Nachrichten vom Client höchstens
  8 KB, unbekannte Befehle und Host-Befehle werden abgelehnt, ungültige Positionen ignoriert, Namen bereinigt.
- **Grenzen:** Der Host ist vollständig vertrauenswürdig – ein veränderter Host kann alles. Spielt nur mit Leuten,
  denen ihr vertraut. Es gibt keine Überwachung der Spieler-PCs und keine Verschlüsselung der Verbindung.

### Bewusst nicht enthalten

- **Kein Online-Dienst (Lobby, Relay, Matchmaking).** Die Verbindung ist direkt (TCP, Port 7777): im selben Netzwerk
  sofort, übers Internet nur mit Portfreigabe am Router oder über ein VPN. Unity Lobby/Relay bräuchte ein eigenes
  Unity-Cloud-Projekt mit Kontingenten und ließ sich hier nicht testen; die Netzwerkschicht ist so gebaut, dass ein
  anderer Transport später angeschlossen werden kann.
- Keine Bewegungs-Vorhersage: Aktionen eines Clients brauchen einen Hin- und Rückweg zum Host, bevor man ihre Wirkung
  sieht (im LAN nicht spürbar, übers Internet je nach Ping).
- Keine Animationen der Figuren, kein Chat, keine Sprachfunktion.

### Getestet

- 12 neue Tests über echte TCP-Verbindungen auf dem eigenen Rechner: Beitritt mit vollständigem Stand; ein ganzer
  Spieltag mit Befehlen von Host und zwei Clients bleibt ohne einen einzigen Abgleich identisch; Client kann nicht
  als Host handeln; getragenes Gerät wird beim Verlassen freigegeben; Host-Befehl abgelehnt; Flut von 200 Befehlen
  wird begrenzt; zu große Nachricht trennt den Client; falsche Version und volles Spiel werden abgelehnt; künstliche
  Abweichung wird erkannt und per Neuladen repariert; Positionen werden weitergereicht, Namen bereinigt;
  Adress-Eingabe; Host beendet → Client wird getrennt. Insgesamt 94 Core-Tests (dotnet) und 89 Unity-Tests bestanden.
- **Zwei echte Spielinstanzen:** Unity-Editor als Host, ein Linux-Build des Spiels als Client (`-connect`).
  Beitritt, Figuren und Namensschilder auf beiden Seiten, drei Spieltage mit Befehlen ohne Abweichung, absichtlich
  verfälschter Host-Stand wurde beim Client repariert (gleicher Kontostand auf beiden Bildschirmen), Host beendet →
  Client landet im Hauptmenü.
- Editor als Client gegen einen Test-Host: Beitritt über das Menü, Fehlermeldung bei falscher Adresse, Auftrag
  annehmen, Gerät aufheben (liegt in den eigenen Händen), abgelehnter Kauf zeigt die Meldung des Hosts, Pausemenü
  hält die Zeit nicht an, Trennen mit Gerät in der Hand gibt es frei, der Client schreibt keinen Autosave.
- Ein dritter Test-Client hat ein Gerät aufgehoben: Es hängt beim Host sichtbar an dessen Figur.
- Windows-Build erstellt. **Nicht getestet:** Spiel über das Internet oder zwischen zwei echten Windows-PCs,
  Verhalten bei schlechter Verbindung (Paketverlust, hoher Ping), Windows-Firewall-Abfrage beim ersten Hosten.

## Phase 8 – Konkurrenz und Weltmarkt (2026-12-20)

### Neu

- **Weltmarkt ab Level 8** (neuer Terminal-Tab „Markt“): Dein Unternehmen spielt jetzt gegen drei computergesteuerte
  Konkurrenten mit eigenem Stil – *ByteWerk GmbH* (billig, Preisschlachten), *Alpen Systems AG* (teuer, gründlich) und
  *Novacore International* (Konzern mit Büros in ganz Europa).
  - Marktanteile aus der „Marktmacht“ (Level, Ruf, Produkte, Mitarbeiter, Standorte, Übernahmen). Die Konkurrenz wächst
    auch, aber gebremst bis an eine Obergrenze.
  - Ereignisse der Konkurrenz: Preisschlacht (3 Tage zahlen Reparaturkunden etwa 10 % weniger), neue Software-Version
    (deine Software im selben Bereich verkauft sich schlechter, wenn sie schwächer ist), neue Büros in Städten,
    Datenpannen (gut für deinen Ruf).
- **Ausschreibungen**: Öffentliche Auftraggeber suchen Wartungsverträge (genug IT-Techniker), Hosting (genug freie
  Server online) oder Software (eigenes Produkt mit Mindestqualität). Du bietest *Günstig* (85 %), *Normal* oder
  *Premium* (115 %). Am Stichtag gewinnt die beste Mischung aus Preis und Ruf – gegen die Angebote der Konkurrenz.
  Gewonnene Aufträge werden jeden Tag geprüft und bezahlt; nach 3 Fehltagen kündigt der Auftraggeber mit Vertragsstrafe.
- **Standorte** in 12 Städten von Linz bis London (je nach Level und Ruf): Eröffnen, in drei Stufen ausbauen, schließen.
  Jeder Standort kostet täglich und bringt Einnahmen abhängig vom Ruf – weniger, wenn ein Konkurrent in derselben Stadt sitzt.
- **Übernahmen**: Kleine Firmen aus der Region kaufen (zahlen täglich Gewinn). Konkurrenten verkaufen erst, wenn sie
  deutlich kleiner sind als du (unter 40 % deiner Marktmacht) – danach gibt es keine Preisschlacht und keine
  Software-Konkurrenz mehr von ihnen.
- **Marktführer**: Wer größer als alle Konkurrenten ist, bekommt einen besonderen Moment, XP und Ruf.
- **Weltkarte** an der Garagen-Rückwand: Punktraster-Karte Europas mit Zentrale, eigenen Standorten samt
  Verbindungslinien, Büros der Konkurrenz in ihren Farben und Marktanteilen. [E] öffnet den Markt im Terminal.
- Das Terminal-Fenster ist etwas breiter, damit der zusätzliche Tab Platz hat.
- Spielstand-Version 8 (ältere Spielstände laden weiter; der Markt öffnet sich beim nächsten Morgen ab Level 8).

### Getestet

- 9 neue Core-Tests: Markt öffnet erst ab Level 8, Anteile ergeben 100 %; Ausschreibung braucht die Voraussetzung,
  günstiges Angebot gewinnt und zahlt täglich plus Bonus; nicht geliefert → Kündigung mit Strafe; schwaches teures
  Angebot verliert gegen einen Konkurrenten; Standort braucht Level und Geld, verdient jeden Morgen, Ausbau und
  Konkurrenz vor Ort wirken; Konkurrenten erst kaufbar, wenn sie schwach sind, danach keine Preisschlacht und keine
  Software-Konkurrenz; regionale Firmen kaufen; Marktführer; alte Spielstände.
  Insgesamt 81 Core-Tests und 77 Unity-Tests bestanden.
- Rechnerische Probe über 80 Spieltage ohne eigene Aktionen: Die Konkurrenz wächst und flacht ab (Novacore etwa 230,
  ByteWerk und Alpen etwa 100), der eigene Anteil sinkt dabei langsam – wer nichts tut, verliert Boden.
- Im Editor gespielt (Level 12, mit Geld vorbereitet): Markt öffnet, vier Standorte eröffnet, einer ausgebaut, eine
  Firma gekauft, auf eine Ausschreibung geboten und den Zuschlag bekommen. Weltkarte, Markt-Tab und die Momente
  („Neuer Standort!“) geprüft. Keine Spielfehler im Log.
- Windows-Build erfolgreich.

### Bekannte Grenzen

- Die Konkurrenten handeln nach einfachen Regeln (Wachstum, zufällige Ereignisse, Gebote), nicht nach einer echten KI.
- Standorte sind reine Zahlen im Terminal und auf der Karte – man kann sie nicht besuchen.
- Die Weltkarte ist eine grobe, handgezeichnete Umrisskarte.
- Balancing über einen ganzen Spieldurchlauf ist nicht geprüft; die Zahlen sind rechnerisch abgeschätzt.

## Phase 7 – Software, Anti-Cheat und KI-Labor (2026-12-20)

### Neu

- **Entwicklerteam** (ab Level 6): Neue Möbel *Entwickler-Arbeitsplatz* (900 €, zwei Monitore) und neue Rolle
  *Entwickler*. Ein Entwickler braucht einen freien Arbeitsplatz, steht dort von 8 bis 20 Uhr und programmiert – auf seinen
  Monitoren scrollt Code. Leistung: (4 + 2 × Können) Punkte pro Arbeitsstunde, mal Tempo.
- **Eigene Software** (Terminal → *Software*): *KassaPlus* (Kassensystem), *MediDesk* (Praxisverwaltung) und *ShopWerk*
  (Shop-Baukasten). Ein Projekt nach dem anderen; die Qualität hängt vom Können des Teams ab. Fertige Produkte verkaufen
  sich jeden Morgen, mit der Zeit weniger – ein Update (neue Version) bringt die Verkäufe zurück.
- **NEXUS Guard (Anti-Cheat)** als Spielmechanik: Spielestudios kaufen Lizenzen pro Tag. Die geschätzte Erkennungsrate
  sinkt jeden Tag, weil Cheats sich anpassen; das Team liefert *Signaturen* (+12 %) und *Verhaltens-Erkennung* (höhere
  Obergrenze). Drei Einstellungen: *Mild*, *Ausgewogen*, *Streng* – strenger erwischt mehr, sperrt aber auch öfter
  ehrliche Spieler (Fehlalarme kosten Zufriedenheit und Ruf). Unzufriedene Studios kündigen.
  Das Spiel sagt offen: Kein Anti-Cheat erkennt alles, die Rate ist eine Schätzung, und NEXUS Guard prüft nur
  Spielserver-Daten, nicht die PCs der Spieler. Es gibt auch mit allen Forschungen höchstens 97 %.
- **KI-Labor** (ab Level 9): *GPU-Cluster* (9.000 €, 1.100 W Strom und Abwärme) forschen rund um die Uhr, solange Strom
  da ist und der Raum nicht überhitzt. Fünf Stufen: Fehlerdiagnose (Techniker +15 %), KI-Kundenservice (mehr Anfragen),
  Intelligente Kühlung (+25 % Kühlleistung), Cheat-Erkennung per KI und als Ziel **NEXUS AI**, ein eigenes KI-Produkt
  mit hohen Dauereinnahmen.
- Spielstand-Version 7 (ältere Spielstände laden weiter).
- Kleinere Korrekturen: Knöpfe im Terminal werden nicht mehr zusammengestaucht; Entwickler-Bewerbungen beschreiben
  ihre eigene Aufgabe.

### Getestet

- 7 neue Core-Tests: Ohne Entwickler und Arbeitsplatz kein Projekt; Projekt wird fertig, verkauft sich täglich
  weniger, Update hebt die Verkäufe; Erkennungsrate sinkt und erreicht nie 100 %; strenge Einstellung erzeugt mehr
  Fehlalarme; Studios zahlen und kündigen bei schlechter Erkennung; Forschung braucht GPU-Cluster und endet mit
  NEXUS AI; alte Spielstände. Insgesamt 72 Core-Tests und 68 Unity-Tests bestanden.
- Im Editor gespielt (Level 10, mit Geld vorbereitet): zwei Arbeitsplätze, zwei Entwickler, zwei GPU-Cluster und ein
  Klimagerät aufgestellt. Entwickler stehen an den Plätzen, Code läuft über die Monitore. KassaPlus fertig entwickelt und
  verkauft, NEXUS Guard entwickelt, Studio-Lizenz vergeben, zwei Forschungsstufen abgeschlossen. Keine Fehler im Log.
- Windows-Build erfolgreich.

### Bekannte Grenzen

- Entwickler stehen am Arbeitsplatz (es gibt noch keine Stühle und keine Sitz-Animation).
- Die Software-Verkäufe sind eine einfache Formel (Qualität und Tage seit dem letzten Update), kein Markt mit Konkurrenz – das kommt in Phase 8.
- NEXUS AI wurde nur im Test freigeschaltet, nicht über einen vollständigen Spieldurchlauf. Das Balancing ist
  rechnerisch geprüft, nicht über viele Spieltage.

## Phase 6 – Rechenzentrum, Drohnen und Roboter (2026-12-20)

### Neu

- **Klima im Serverraum**: Server erzeugen Abwärme, die Raumtemperatur folgt langsam (Abwärme − Kühlung).
  - Ab 35 °C drosseln die Server: Hosting bringt nur noch die Hälfte.
  - Ab 45 °C Notabschaltung, bis der Raum unter 40 °C abgekühlt ist.
  - Neue Möbel: **Standventilator** (150 €, kühlt 500 W) und **Klimagerät** (1.800 €, ab Level 5, kühlt 2.200 W, braucht 450 W).
- **Verschleiß und Ausfälle**: Geräte verlieren pro Betriebsstunde Zustand, bei Hitze schneller. Unter 70 % können sie
  ausfallen (rote LED, Rauch). Am Rack [E]: *Reparieren* (15 % des Gerätepreises) oder *Warten* (bringt den Zustand auf 100 %).
- **SLA-Verträge** (ab Level 5): Hosting-Verträge mit 99 % Verfügbarkeitszusage zahlen 50 % mehr, kosten aber eine
  Vertragsstrafe pro Ausfallstunde und brauchen 99 % für den Abschlussbonus (doppelte XP).
- **Wartungsroboter mit Ladestation** (3.500 €, ab Level 6, einer pro Raum): fährt selbst zu defekten Servern und zu
  allen unter 85 % Zustand, repariert bzw. wartet sie zum halben Teilepreis und fährt zurück zur Ladestation.
- **Lieferdrohne mit Landeplatz** (2.200 €, ab Level 5, im Tab „Ausbau“): Etwa jede dritte Anfrage kommt dann von
  einem Fernkunden (z. B. „Herr Lechner (Graz)“), der 35 % mehr zahlt. Die Drohne landet mit dem Gerät vor dem
  Garagentor und fliegt es nach der Reparatur zurück.
- **Serverraum-Monitor** an der Wand: Temperatur mit Trend, Abwärme und Kühlung, Server online/defekt, schwächster Zustand.
- Terminal „Ausbau“: Klima-Übersicht, Zustand jedes Geräts mit Reparieren/Warten-Knopf, Status des Roboters, Drohnen-Kauf.
- Spielstand-Version 6 (ältere Spielstände laden weiter; vorhandene Geräte starten mit 100 % Zustand).

### Getestet

- 7 neue Core-Tests: Abwärme erwärmt, Kühlung kühlt; Notabschaltung und halbes Einkommen beim Drosseln; Ausfall und
  Reparatur; Roboter repariert zum halben Preis und fährt zurück; Fernkunden nur mit Landeplatz; SLA-Strafe;
  alte Spielstände. Insgesamt 65 Core-Tests und 61 Unity-Tests bestanden.
- Im Editor gespielt: Racks mit 6 Pro-Servern, Klimagerät, Ventilator, Roboter und Drohne aufgebaut. Ein Server ausfallen
  lassen: Der Roboter fährt hin, repariert und kehrt zurück. Fernauftrag angenommen: Die Drohne landet mit Paket vor dem
  offenen Garagentor. Drosselungs-Meldung bei 36 °C. Monitor und Terminal zeigen die Werte. Keine Fehler im Log.
- Windows-Build erfolgreich.

### Bekannte Grenzen

- Der Roboter fährt durch den Spieler hindurch, wenn er im Weg steht (wie die Mitarbeiter).
- Die Drohne holt das Gerät „symbolisch“: Es steht sofort im Eingangsregal, die Animation läuft parallel.
- Balancing von Verschleiß und Temperatur ist nur rechnerisch geprüft, nicht über viele Spieltage.

## Soundtrack (2026-12-20)

- Drei eigene Musikstücke, komplett aus Code erzeugt (`Tools/audio/compose.py`, nur numpy und ffmpeg, keine fremden Samples):
  „Nexus Rising“ (Synthwave, Titel), „Garage Hours“ (Lo-Fi, Tag), „Server Glow“ (Ambient, Nacht ab 20 Uhr bis 7 Uhr).
  Jedes Stück läuft nahtlos in Schleife.
- `Music` spielt das passende Stück, blendet in 3 Sekunden über, wird im Pausenmenü leiser und bei Meilensteinen kurz abgesenkt.
- Neuer Regler „Musik“ in den Einstellungen (wird gespeichert).
- Neue Geräusche: Schritte beim Gehen, Tastaturtippen beim Öffnen des Computers, Benachrichtigungston für neue Aufträge.
- Getestet im Editor: Titel → Tag → Nacht wechseln richtig; 54 Unity-Tests bestanden. Gehört habe ich die Musik nicht
  (keine Lautsprecher in der Cloud); geprüft sind Pegel, Aufbau (Spektrogramm) und die nahtlose Schleife.

## Phase 5 – Karriere und XP-Shop (2026-12-20)

### Neu

- **XP-Shop „Karriere“** im Terminal mit drei Zweigen zu je drei Stufen:
  - **Technik**: Teilekenner (Gebrauchtteile nur noch 8 % defekt), Expressservice (Expressbonus früher und doppelt so hoch),
    Meisterbetrieb (Kunden zahlen 20 % mehr, +25 % XP pro Auftrag).
  - **Unternehmen**: Mundpropaganda (25 % mehr Anfragen, ein Angebot mehr gleichzeitig), Personalentwicklung (Mitarbeiter 10 %
    schneller, Schulungen 30 % billiger), Einkaufsverbund (Ersatzteile 15 % günstiger).
  - **Netzwerk & Server** (braucht den Anbau): Effiziente Netzteile (−20 % Strom), Hosting-Verträge (neuer Auftragstyp),
    Rechenzentrums-Know-how (+25 % Hosting, +20 % Vertragsgeld).
  - Kosten: XP, ab Stufe 2 zusätzlich Geld, dazu ein Mindestlevel. Ausgegebene XP senken das Level nicht.
  - **Spezialisierung**: Die Meister-Stufe gibt es nur in einem Zweig.
- **Hosting-Verträge**: Jeden Morgen zwei Angebote (1–3 Server, 3–7 Tage). Unterschreiben geht nur mit genug freien Servern
  online. Bezahlt wird morgens nach Stunden mit erreichbaren Servern; mehr als 2 Stunden Ausfall am Tag kostet Ruf. Wer am Ende
  95 % Verfügbarkeit schafft, bekommt XP und Ruf.
- **Urkundenwand** in der Garage: Jede Freischaltung hängt als gerahmte Urkunde an der Wand, Meister-Stufen mit Goldsiegel.
- HUD zeigt freie XP, Meister-Freischaltung wird mit einem Moment gefeiert. Terminal-Tabs gekürzt („Ausbau“, „Finanzen“).
- Spielstand-Version 5 (alte Spielstände laden weiter).

### Getestet

- 8 neue Core-Tests (XP-Kosten ohne Levelverlust, Voraussetzungen, nur ein Meister-Zweig, weniger defekte Gebrauchtteile,
  günstigere Teile, weniger Stromlast, Hosting-Vertrag mit 12 Stunden Ausfall zahlt die Hälfte, alte Spielstände).
  Insgesamt 58 Core-Tests und 54 Unity-Tests bestanden.
- Im Editor gespielt: Karriere-Tab, Freischalten, Urkunden an der Wand, Vertrag unterschreiben und im Auftrags-Tab sehen.
- Windows-Build erfolgreich. Nicht getestet: Balancing der XP-Kosten über viele Spieltage.

## Phase 4 – Mitarbeiter (2026-12-20)

### Neu

- **Personal** im Terminal (neuer Tab, ab Firmenlevel 2):
  - Jeden Morgen 3 Bewerbungen. Bessere Bewerber kommen mit besserem Ruf.
  - Jede Person hat Können (1–5), Tempo, Tagesgehalt, Motivation und Müdigkeit.
  - Einstellen, Entlassen, Schulung (Können +1, 4 Stunden weg), Befördern (braucht Erfahrung, +20 % Gehalt, mehr Motivation und Tempo).
- **IT-Techniker** arbeiten selbstständig:
  - Sie brauchen eine eigene Werkbank; eine bleibt immer für dich.
  - Sie holen sich den angenommenen Auftrag mit der knappsten Frist aus dem Eingangsregal, reparieren ihn und stellen ihn ins Abholregal.
  - Ersatzteile nehmen sie aus dem Lager (keine Gebrauchtteile) oder kaufen sie zum Marktpreis; defekte Teile landen auf deinem Schrotthaufen.
  - Weniger Können heißt längere Arbeit und öfter einen zweiten Anlauf.
  - Ohne Geld, Antivirus- oder Installations-USB kommen sie nicht weiter und sagen das.
- **Serveradmin** (ab Anbau, einer pro Serverraum): schaltet die Sicherung nach Überlast wieder ein und baut dafür notfalls den
  neuesten Server aus, +20 % Hosting-Einnahmen, −10 % Stromrechnung.
- **Arbeitstag** 7–20 Uhr. Müdigkeit steigt bei der Arbeit, ab 90 gibt es Pause, nachts erholt man sich.
- **Gehälter** werden morgens abgebucht. Fehlt das Geld, wird es eine Schuld (Mahnwesen wie bei der Miete) und die Motivation
  fällt; eine Pfändung drückt ebenfalls die Stimmung. Bei Motivation 0 wird gekündigt, ein angefangener PC geht ins Eingangsregal zurück.
- **In der Welt**: Mitarbeiter sind als Figuren zu sehen, kommen morgens durchs Garagentor, gehen zu ihrem Platz, schrauben am PC,
  strecken sich in der Pause, verschränken die Arme, wenn etwas fehlt, und gehen abends heim. Über dem Kopf stehen Name und Status.
- Ziel-Leiste nach der Renovierung: „Ersten Techniker einstellen“. Erster Mitarbeiter wird mit einem Moment gefeiert.
- Spielstand-Version 4 (alte Spielstände laden weiter).

### Getestet

- 10 neue Core-Tests (Bewerber, Einstellen, selbstständige Reparatur bis zur Auslieferung, gesperrte Werkbank, Feierabend,
  Gehalt und Schulden, Kündigung, Pause, Schulung/Beförderung, Admin nach Überlast). Insgesamt 50 Core-Tests und 46 Unity-Tests bestanden.
- Im Editor gespielt: Bewerbungen und Team im Terminal, Technikerin läuft zur Werkbank, repariert und liefert aus (Kunde zahlt),
  geht um 20 Uhr nach Hause; Admin läuft in den Serverraum; Speichern und Laden mit Personal.
- Windows-Build erfolgreich. Nicht getestet: Langzeit-Balancing über viele Spieltage, Mitarbeiter an platzierten Werkbänken im Anbau im Spiel.

## Intro und Animationen (2026-12-20)

### Neu

- **Startsequenz** beim Programmstart:
  - Das Designix-Studio-Logo läuft als Video (mit Ton, Lautstärke folgt der Effekt-Einstellung).
  - Danach bootet „NEXUS OS“: Scanlinien, BIOS-Zeilen mit Piepsern, das Logo entschlüsselt sich aus Zeichenrauschen,
    Blitz, Schriftzug und getippte Tagline.
  - Jede Taste, Mausklick oder Gamepad-Taste überspringt den aktuellen Teil.
- **Titelbildschirm**: Das Logo fällt ein und entschlüsselt sich, die Buttons erscheinen nacheinander.
  Alle paar Sekunden flackert das Logo kurz digital.
- **Buttons** wachsen beim Überfahren leicht, zeigen einen Akzentbalken und klicken leise.
- **Terminal** schaltet sich wie ein alter Röhrenmonitor ein (Lichtstrich, Bild klappt auf) und aus.
  Beim Tab-Wechsel blendet der Inhalt weich ein.
- **HUD** fliegt beim Spielstart von den Bildschirmrändern ein. Bei jedem neuen Tag erscheint „TAG N“ mit Wochentag.
- **Garagentor** fährt hoch, wenn ein Kunde einen PC bringt oder abholt. Draußen sieht man Einfahrt, Hecke und Tageslicht.
- **Partikel**: Funken beim Einstecken eines Patchkabels und beim Einbau von Geräten, Staubwolke beim Aufstellen von Möbeln,
  Staubkörner im Licht der Garage.
- **Server** zeigen eine flackernde Netzwerk-Aktivitäts-LED, solange sie online sind.
- **Sicherung fliegt**: Das Licht im Anbau flackert und fällt auf Notbeleuchtung, eine rote Warnleuchte pulsiert.

### Getestet

- Im Editor (Play Mode, Screenshots): Video läuft (Frames zählen hoch), BIOS-Intro, Titel-Animation,
  HUD-Einflug, Terminal-Einschalten, Garagentor, Tageskarte, Notbeleuchtung bei ausgelöster Sicherung, Partikel.
- 40 Core-Tests (dotnet) und 36 EditMode-Tests in Unity bestanden. Windows-Build erfolgreich.
- Nicht getestet: Ablauf und Video-Wiedergabe im Windows-Build selbst, echte Tastendrücke zum Überspringen.

## Phase 3 – Gebäude und Ausbau (2026-12-20)

### Neu

- **Anbau** als dritte Ausbaustufe (2.500 €, Level 3, Ruf 35):
  - Hinter der Garage geht eine Tür in einen 6 × 5 m großen Raum mit Glasfaser-Router und Sicherungskasten.
  - Danach kostet die Miete 700 €.
- **Bau-Modus auf einem 1-m-Raster**:
  - Möbel kaufst du am Terminal (*Ausbau & Server* → *Platzieren*).
  - Eine Vorschau folgt dem Blick und rastet ein: grün, wenn der Platz frei ist; rot mit Grund, wenn nicht.
  - [R] dreht, [E] stellt auf, [F] oder [Esc] bricht ab.
  - Der Durchgang an der Tür bleibt frei.
  - Abbauen (F halten) bringt 50 % zurück.
- **Möbel**:
  - **Werkbank**: ein weiterer Reparaturplatz mit eigenem Diagnose-Monitor, für beliebig viele Geräte gleichzeitig.
  - **Server-Rack** mit 4 Einschüben.
- **Netzwerk und Server**:
  - Geräte: Switch mit 8 Ports, Server „Basis“ (4,50 €/h, 220 W) und Server „Pro“ (11 €/h, 480 W, ab Level 5).
  - Am Rack mit [E] oder [F] einbauen, mit [F] (halten) wieder ausbauen.
  - Patchkabel steckst du von Port zu Port; ein Kabel kostet 5 €.
  - Ein Server ist nur online, wenn er über Kabel den Router erreicht. Nur Switches leiten weiter.
  - Mit [R] lässt du ein Kabel in der Hand fallen. Mit [F] am Port ziehst du es ab.
- **Strom**:
  - Der Stromkreis schafft zuerst 600 W. Der Elektriker verstärkt ihn auf 1.500 W bzw. 4.000 W.
  - Bei Überlast fliegt die Sicherung: Alle Server gehen offline, bis die Last passt und die Sicherung am Kasten wieder drin ist.
- **Laufende Einnahmen und Kosten**:
  - Hosting-Kunden zahlen stündlich für die Minuten, in denen ihr Server online war.
  - Die Stromrechnung (35 ct/kWh) kommt jeden Morgen. Kann sie nicht bezahlt werden, startet das normale Mahnwesen.
- Neues Ziel im HUD: Anbau bauen, dann den ersten Server online bringen (+50 XP).
- Das Inventar zeigt Netzwerkgeräte. Bei einer Pfändung zählen Geräte im Lager zum halben Wert.
- Spielstände von Phase 1 und 2 werden beim Laden ergänzt (Version 3).

### Getestet

- **36/36 EditMode-Tests** in Unity, davon 10 neu:
  - Anbau-Bedingungen
  - Raster mit Durchgang, Überlappung und gedrehten Möbeln
  - Werkbank als Reparaturplatz
  - Server nur mit Kabelweg zum Router online
  - Switch leitet weiter, ein Server nicht
  - Überlast, Sicherung und Stromkreis
  - Stromrechnung
  - Rack-Abbau
  - Level-Sperre und kein Kauf ohne Anbau
  - Speichern und Laden
- **Play-Mode** im Editor mit den echten Interaktionen:
  - Anbau bauen und durch die Tür schauen.
  - Bau-Modus: Die Vorschau ist grün auf freien Feldern und rot im Durchgang; das Rack wird aufgestellt.
  - Server und Switch über die Rack-Einschübe einbauen.
  - Server–Switch–Router über die Ports verkabeln: Der erste Server geht online, und die Hosting-Einnahme kommt.
  - Dritter Server: Die Sicherung fliegt. Erst nach dem Verstärken des Stromkreises lässt sie sich wieder einschalten.
  - Einen Kunden-PC auf die Anbau-Werkbank stellen und dort den Funktionstest machen.
  - Speichern, zum Titel zurück und laden: Möbel, Geräte, Kabel und der PC auf der Anbau-Werkbank sind wieder da.
  - Server über die Interaktion ausbauen: Er landet im Inventar.
  - Keine Skriptfehler in der Konsole.
- Windows-Build gebaut.

### Nicht getestet

- Echte Tasten im Bau-Modus. [R], [F] und [Esc] habe ich nur im Code geprüft, nicht gedrückt: Die Play-Tests ersetzen den Tastendruck.
- Ob die durchsichtige Bau-Vorschau im Windows-Build genauso aussieht wie im Editor.
- Balancing der Server-Einnahmen über viele Spieltage. Ein „Basis“-Server hat sich rechnerisch nach etwa 9 Tagen bezahlt gemacht.
- Ansonsten wie bei den Phasen davor: Start auf Windows, Gamepad, Ton, Optik auf echter Grafikkarte.


## Phase 2 – Wirtschaft (2026-12-20)

### Neu

- **Bank** (neuer Terminal-Tab):
  - Kredite über 500 €, 1.500 € und 4.000 €; die größeren erst ab Level 2 bzw. 3 und mit genug Ruf.
  - 12 % Zinsen, 10 Tagesraten um 08:00, immer nur ein Kredit gleichzeitig.
  - Vorzeitige Tilgung erlässt die halben Restzinsen.
- **Mahnwesen** gilt jetzt für Miete und Kreditraten. Platzen beide am selben Morgen, steigt die Mahnstufe nur einmal.
- **Pfändung statt sofortiger Insolvenz**: Der Gerichtsvollzieher nimmt das Kontoguthaben und Lagerteile zum halben Wert.
  Schraubendreher, Diagnose-Stick und Installations-USB sind als Arbeitswerkzeug geschützt. Ein Überschuss geht zurück aufs
  Konto, der Ruf sinkt um 10. Erst wenn das nicht reicht, folgt die Insolvenz.
- **Teilemarkt**: Jeder Teiletyp schwankt täglich um 08:00 zwischen 75 % und 130 % des Listenpreises.
  Der Shop zeigt Kurs und Trend.
- **Gebrauchtteile** zu 55 % des Marktpreises. Etwa jedes fünfte ist defekt, und das zeigt sich erst im PC.
  Unbekannte Defekte kann man nicht als Schrott verkaufen.
- **Kundenbewertungen**: 5 Sterne für Expresslieferung, 4 für pünktlich, 3 für knapp. Die Bewertung bestimmt den Ruf.
  Kunden mit 4 oder mehr Sternen werden **Stammkunden**: Sie melden sich öfter und zahlen 15 % mehr.
- **Balancing**: Der Ruf hebt die Auftragsbudgets nur noch halb so stark. Die renovierte Garage kostet 450 € Miete.
- HUD zeigt die Kreditrate; der Bereich *Firma & Finanzen* zeigt Durchschnittsbewertung, Stammkunden und Pfändungen.
- Alte Spielstände (Version 1) werden beim Laden ergänzt.

### Behoben

- Der Szenen-Generator hat den Inhaltskatalog nie aktualisiert, wenn er schon existierte; jetzt ist `DefaultContent.cs` die Quelle.
- Das Netzteil „300 W (gebraucht)“ hieß wie die neue Gebraucht-Mechanik und heißt jetzt „300 W Basic“.

### Getestet

- **26/26 EditMode-Tests** in Unity. Neu dazu kamen 11 Wirtschaftstests:
  - Kredit mit Raten und Zinsen, Kreditgrenzen, Sondertilgung
  - geplatzte Rate, doppelte Abbuchung am selben Morgen
  - Pfändung mit Werkzeugschutz, Insolvenz trotz Pfändung
  - Marktband und Marktpreis, versteckte Defekte bei Gebrauchtteilen
  - Bewertung und Stammkunde, Laden alter Spielstände
- **Play-Mode** im Editor: Kredit aufnehmen, Bank- und Shop-Tab (Screenshots), Pfändung mit Meldung im HUD,
  keine Fehler in der Konsole.
- Bot-Balancing über 12 Tage. Ein perfekter Bot liegt am Ende bei rund 4.000–6.000 € (vorher bis 12.000 €).
  Bots, die ihr ganzes Geld früh in die Renovierung stecken, können pleitegehen; dagegen hilft der Kredit.
- Windows-Build gebaut.

### Nicht getestet

- Wie in Phase 1: echte Eingabegeräte, Start auf Windows, Ton, Optik auf echter Grafikkarte.
- Der Gebrauchtteil-Ablauf von Hand im Spiel (die Logik ist per Test abgedeckt).


## Phase 1 – Garage-Prototyp (2026-12-20)

### Neu

- Unity-6.3-Projekt (URP, Input System, Cinemachine, uGUI/TextMeshPro).
- Simulation (`NexusIT.Core`):
  - Aufträge mit festgelegten Fehlern und passenden Symptomtexten.
  - Teiletausch mit Generationsprüfung für CPU und RAM; CPU und Kühler nur in der richtigen Reihenfolge.
  - Betriebssystem neu installieren, Virenentfernung, Funktionstest.
  - Ablagelogik: Eingangsregal, Werkbank, Abholregal, Tragen.
  - Bezahlung mit Expressbonus, XP und Level, Ruf, Miete mit Mahnstufen bis zur Insolvenz, Schulden begleichen,
    Garagen-Renovierung, Schrottverkauf.
- Garage, aus Code erzeugt (`NexusSceneBuilder`), mit Licht- und Materialwechsel bei der Renovierung.
- Steuerung in der Ich-Perspektive, Interaktionssystem mit Halte-Aktionen, Trage-System.
- Terminal (Aufträge, Teilehandel, Firma & Finanzen), Inventar, HUD mit Zielzeile, Hinweisen und Level-Anzeige.
- Titelmenü, Pause, Einstellungen, 3 Speicherplätze plus Autosave, Insolvenz-Bildschirm.
- Synthetische Soundeffekte und Raumklang.

### Beim Play-Test gefundene und behobene Fehler

- Das Fadenkreuz traf beim PC im Regal die Ablagezone statt des PCs.
  Jetzt gewinnen feste Objekte; leere Steckplätze im PC gewinnen gegen dessen Gehäuse.
- Nach dem Abnehmen des Kühlers war die CPU nicht erreichbar, und danach ließ sich der Kühler nicht wieder aufsetzen.
  Jetzt sind leere Steckplätze Ablagezonen, der Kühler wird an der CPU mit `F` aufgesetzt, und die Simulation erzwingt
  die Reihenfolge.
- XP ließen sich durch ständiges Aus- und Einbauen intakter Teile farmen.
  Jetzt gibt es XP nur einmal pro tatsächlich defektem Teil.
- Endlosschleife bei mehr als 5 Meldungen in einem Frame (Toast-Limit mit `Destroy`): Der Editor lief voll und wurde
  beendet. Behoben.
- Die Zielzeile überlappte die Tastenhilfe, das XP-Label brach um, ein Menüknopf war abgeschnitten, der Monitortext lief über.
- Die rote Mietwarnung erschien schon in der ersten Spielminute. Jetzt erscheint sie erst 12 Stunden vor Fälligkeit und nennt
  den fehlenden Betrag.
- Am Eingangs- und Abholregal fehlte Licht (Leuchtstoffröhre ergänzt). Kamera-Dithering gegen Farbstufen eingeschaltet.

### Getestet

- **15/15 EditMode-Tests** in Unity 6000.3.31f1. Sie decken ab:
  - die komplette Reparatur
  - Abholregal-Sperre, kein Kauf ohne Geld, falsche Generation, Festplattentausch
  - CPU/Kühler-Reihenfolge, kein XP-Farming
  - Mahnwesen bis zur Insolvenz, Schuldenzahlung, Renovierung, verpasste Frist
  - Determinismus, 40 zufällige Aufträge, Geldformat
- **Play-Mode-Test im Editor** (Software-Rendering auf Linux, gesteuert per `PlaytestProbe`):
  - Titelbildschirm und neues Spiel
  - Terminal öffnen und Auftrag annehmen (über den echten Button)
  - PC aus dem Regal nehmen und auf die Werkbank stellen
  - Diagnose, Gehäuse öffnen, Kühler/CPU aus- und einbauen, RAM tauschen, falsche CPU-Generation wird abgelehnt
  - Betriebssystem neu installieren, Funktionstest am Netzschalter
  - Abholregal: Bezahlung 132 € inkl. Expressbonus, XP und Ruf steigen
  - Garagen-Renovierung mit sichtbarem Umbau
  - Speichern und Laden (Zustand stimmt danach überein)
  - Inventar, Pausemenü, Insolvenz-Bildschirm
  - Keine Fehler in der Konsole.
- **Balancing** mit einem Bot über 12 Spieltage: Die Renovierung schafft er an Tag 2 bis 4. Das Spätspiel ist zu großzügig
  (siehe Roadmap).

### Nicht getestet

- Echte Tastatur-, Maus- und Gamepad-Eingabe: Im Play-Test wurden Interaktionen ausgelöst, nicht Tasten gedrückt.
  Laufen und Umsehen wurden nicht gespielt.
- Der Windows-Build wurde gebaut, aber nicht auf einem Windows-PC gestartet.
- Ton: Hier gibt es kein Audiogerät, gehört hat ihn niemand.
- Optik auf echter Grafikkarte: Die Screenshots stammen von einem Software-Renderer mit sichtbaren Farbstufen.
