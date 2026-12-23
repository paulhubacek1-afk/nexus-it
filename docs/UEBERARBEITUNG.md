# NEXUS IT: Überarbeitung und Spieltests

Die Werkstatt bleibt der Kern: **Auftrag → Diagnose → Reparatur → Test → Bezahlung.**
Neue Mechaniken kommen dann, wenn man sie braucht. Bestehende Spielstände, Werkzeuge,
Firmenfortschritt und die Wirtschaftswerte außerhalb des Einstiegs bleiben erhalten.

## In diesem Stand

- **Einstieg:** Ein markierter, optionaler Auftrag zeigt den ganzen Ablauf ohne Teilekauf und gibt mehr Zeit.
  Andere Aufträge bleiben frei wählbar. Die Anleitung nennt immer den nächsten Handgriff, das Ziel und die
  aktuell belegte Taste. Im Blickfeld markiert sie das passende Objekt, bei Reparaturen den konkreten
  Steckplatz (beim Kühler-Einbau den Prozessor) bzw. den Netzschalter. Die erste Auszahlung zeigt, wie es
  mit der Miete weitergeht. Tipps lassen sich weiterhin abschalten.
- **Werkbank:** Die Ersatzteilauswahl bietet nur passende, nicht bereits als defekt bekannte Teile an.
  Der Guide erklärt auch Kühler, Antivirus-USB und die Diagnose von Gebrauchtteilen.
  Halteaktionen brechen beim Zielwechsel ab. Nach Öffnen oder Umbauen ist erneut ein geschlossener
  Funktionstest nötig, bevor ein Gerät abgegeben werden kann.
- **Serverraum:** Ein eigener Guide beginnt im Anbau und führt vom Rack über Kauf und Einbau zum
  ersten Online-Server. Er berücksichtigt einen bereits gekauften Server, belegte Racks und fehlenden Strom.
  Beim Platzieren bleiben die Tasten sichtbar; freie Einschübe und Kabelanschlüsse werden markiert.
- **Speichern und Koop:** Ein fehlgeschlagenes Autosave schließt das laufende Spiel nicht. Fehler sind
  im Menü sichtbar. Geräte getrennter Gäste bleiben nicht beim nächsten Nutzer derselben Gast-ID
  hängen, sondern kehren auf einen freien Platz zurück. Ältere Spielstände werden weiter gelesen.
  Im Koop müssen alle denselben neuen Build verwenden (Protokoll 4).
- **Neustart ohne Verlust:** Der Neustart nennt die bisherige Firma und sichert ihren Autosave vor
  dem Wechsel. Unter „Spielstand laden → Vorherige Firma“ lässt sich die letzte Sicherheitskopie
  wiederherstellen; auch dabei bleibt der aktuelle Autosave als weitere Kopie erhalten. Ältere
  Kopien bleiben im Ordner `saves/previous-companies`, manuelle Slots werden nicht verändert.
  Schlägt die Sicherung fehl, wird das Spiel nicht ersetzt.
- **Hosting:** Verträge und gewonnene Ausschreibungen teilen sich dieselben Server. Beide
  Terminal-Bereiche zeigen Online-Kapazität, die jeweiligen Reservierungen und freie Server.
  Ein Angebot bindet erst nach Zuschlag Kapazität. Überbuchte alte Spielstände zeigen die
  fehlenden Server an. Preise, stündliche Verfügbarkeit normaler Verträge und die
  morgendliche Prüfung öffentlicher Hosting-Aufträge bleiben unverändert.
- **Webstudio:** HTML/CSS bleibt frei bearbeitbar. Gesendete Änderungen gelten erst nach Bestätigung
  durch den Host als gespeichert; weitere lokale Änderungen bleiben erhalten. Bei einem Fehler
  wird nicht mit einer alten Version veröffentlicht. Ändert sich der Stand zwischen Prüfung und
  Abgabe, lehnt der Host die Abgabe ab. Fristen gelten minutengenau; nach Ablauf bleibt der
  Entwurf lesbar und als separates lokales Projekt exportierbar, aber ohne weitere Auszahlung.

## Nächste Schritte für den vollständigen Spieltest

| Bereich | Was im Spiel zu prüfen ist | Woran es gut genug ist |
| --- | --- | --- |
| Erste Spielsitzung | Zwei Erstspieler starten unabhängig, wählen je den Einstiegsauftrag und liefern ab; einmal mit neuer Tastenbelegung und einmal mit Controller. Mitten in einem Auftrag speichern und laden. | Beide kommen ohne externe Anleitung zur Zahlung. Das markierte Ziel und die Tasten passen. Der geladene Auftrag setzt am richtigen Schritt fort. |
| Werkstatt und Fehlerfälle | CPU samt Kühler, falsche RAM-Generation, gebrauchtes defektes Teil, Virenscan, offenes Gehäuse, Abbruch einer Halteaktion beim Zielwechsel. | Jeder Fehler ist verständlich und behebbar. Ungeprüfte Geräte kommen nicht ins Abholregal. |
| Wirtschaft und Ausbau | Mehrere Spieltage ohne Kredit testen: Aufträge, erste Miete, Renovierung, Personal, Serverraum. Kosten und Folgekosten vor teuren Käufen prüfen. | Die erste Miete ist erreichbar; die nächste sinnvolle Investition ist klar. Bestehende Spielstände behalten Geld, Besitz und Freischaltungen. |
| Spätere Module | Je einen vollständigen Ablauf für Hosting-Vertrag, Webstudio, Software und Weltmarkt testen. Danach nur dort weitere Hilfen einbauen, wo Testspieler stecken bleiben. | Man versteht den ersten sinnvollen Schritt jedes Moduls, ohne ein Handbuch im Spiel zu lesen. |
| Windows und Koop | Auf zwei Windows-PCs über getrennte Internetanschlüsse denselben Build starten. Code eingeben, gemeinsam ein Gerät bewegen/reparieren, Gast mit Gerät trennen, erneut verbinden und den Host-Spielstand neu laden. Zusätzlich Schreibfehler im Pausenmenü prüfen. | Beide Geräte zeigen denselben Zustand; Aufträge gehen beim Verbindungsabbruch nicht verloren. Speicherfehler lassen die Sitzung zur Wiederholung offen. Erst dann den Build als spielgetestet freigeben. |

**Prüfstand:** 135 automatisierte C#-Tests bestanden. Core und Spielcode kompilieren gegen die
Unity-Bibliotheken des vorhandenen Windows-Builds. Unity-Editor, Windows-Spielstart und ein
Relay-Spiel über zwei echte Internetanschlüsse wurden damit nicht geprüft.

Für den Controller-Test: Terminal öffnen (der erste Auftrag darf dadurch noch nicht angenommen werden),
nach Loslassen mit der UI navigieren, den Einstiegsauftrag auswählen und prüfen, dass ein Listen-Refresh
den Fokus nicht auf ein anderes Angebot verschiebt.

Für den Webstudio-Test mit einem Level-3-Spielstand: einen Auftrag annehmen, HTML/CSS ändern,
speichern, schließen und wieder öffnen. Im Koop während einer ausstehenden Speicherbestätigung
weiter tippen, dann Speichern ablehnen oder die Verbindung trennen: der Entwurf muss erhalten
bleiben. Veröffentlichung erst nach Bestätigung; bei Konflikt erneut prüfen. Separat einen Auftrag
mittags annehmen, bis zur exakten Frist spielen und kontrollieren, dass kein weiterer Erlös möglich,
der Entwurf aber exportierbar ist. Eine erfolgreiche Website darf nur einmal bezahlt werden.

Vor einem Windows-Test mit vorhandenen Spielständen das Spiel schließen und den Ordner
`%USERPROFILE%\AppData\LocalLow\NEXUS IT\NEXUS IT\saves` separat sichern.
Auch ein Testbuild in einem anderen Ordner verwendet denselben Autosave.

Zusätzliche Spieltests: Firma A speichern, Firma B im Hauptmenü starten, zwei normale Autosaves
abwarten und „Vorherige Firma“ laden. Firma A muss zurückkommen, Firma B als letzte Sicherung
erhalten sein. Auf einem **isolierten Testprofil** die Archive-Erstellung durch eine Datei namens
`previous-companies` im Saves-Ordner blockieren und prüfen, dass ein Neustart mit Meldung
abgelehnt wird. Manuelle Spielstände vergleichen.
Für Hosting: drei Online-Server, laufender öffentlicher Auftrag für zwei Server, anschließend
normalen Vertrag für zwei Server ablehnen und Vertrag für einen Server annehmen. An beiden
Stellen muss ein freier Server vor dem Abschluss und null danach angezeigt werden. Umgekehrte
Reihenfolge, Auszahlung am nächsten Morgen und physischer Netzwerkausfall gesondert prüfen.

Der vorhandene Windows-Download ist noch der alte Build. Er enthält diese Änderungen nicht.
