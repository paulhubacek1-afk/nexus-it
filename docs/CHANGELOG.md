# Changelog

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
