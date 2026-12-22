# Qidian · Start-Manager (QiDian Startup Manager)

> [简体中文](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [한국어](README.ko.md) · [Русский](README.ru.md) · [繁體中文](README.zh-TW.md) · **Deutsch**

Ein einziger Ort für alles, was Windows automatisch startet. Windows verteilt die Startpositionen auf die Run-Schlüssel der Registrierung, die Autostart-Ordner, die Anmelde- und Starttrigger der Aufgabenplanung sowie die automatisch startenden Windows-Dienste. Qidian führt sie alle in einer Liste zusammen und ergänzt eine **fünfte Startquelle: gehosteter Start** – ein eigener Hintergrunddienst von Qidian startet Ihre Programme in der von Ihnen festgelegten Reihenfolge mit Verzögerungen.

> Version 1.26.1 · Einzelne exe-Datei · Keine Fremdabhängigkeiten · Windows 7 SP1 / 8 / 8.1 / 10 / 11 · Eingebaut: 简体中文 / 繁體中文 / English / 日本語 / 한국어 / Русский / Deutsch

[![Release](https://img.shields.io/github/v/release/JujuMLQwQ/QiDian-Startup-Manager?color=7C5CFF&label=release)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/JujuMLQwQ/QiDian-Startup-Manager/total?color=3BA55D&label=downloads)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/releases)
[![Stars](https://img.shields.io/github/stars/JujuMLQwQ/QiDian-Startup-Manager?color=F5A524&label=stars)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/stargazers)
[![Build](https://img.shields.io/github/actions/workflow/status/JujuMLQwQ/QiDian-Startup-Manager/build.yml?branch=main&label=build)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/actions/workflows/build.yml)
[![License](https://img.shields.io/badge/license-MIT-2F81F7)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%207%20%E2%86%92%2011-0078D4)](docs/%E5%85%BC%E5%AE%B9%E6%80%A7%E8%AF%B4%E6%98%8E.md)

<a href="https://github.com/JujuMLQwQ/QiDian-Startup-Manager">
  <img src="docs/card.svg" alt="启点 · 启动管理器 QiDian Startup Manager" width="830"/>
</a>

![Hauptfenster (dunkel · vereinfachtes Chinesisch)](_probe/page_list.png)

![Einstellungsseite (eingebettete Seite)](_probe/page_settings.png)

![Seite „Über“](_probe/page_about.png)

![Aktionsprotokoll (Terminal-Optik)](_probe/page_log.png)

![Hauptfenster (English)](_probe/en/page_list.png)

## Fünf Startquellen

| Quelle | Abdeckung | Hinweise |
| --- | --- | --- |
| Registrierung | Run und RunOnce in HKCU / HKLM, Run/RunOnce in HKLM Wow6432Node sowie Policies\Explorer\Run | Der Standardweg der meisten Installationsprogramme |
| Autostart-Ordner | Autostart-Ordner des Benutzers und gemeinsamer Ordner | Liest Ziel und Argumente von .lnk, bei .url die Adresse |
| Aufgabenplanung | Anmeldetrigger, Starttrigger | Definitionen werden über schtasks /query /xml gelesen |
| Dienste | Windows-Dienste im HKLM-Dienste-Schlüssel (standardmäßig nur automatisch startende, umschaltbar auf alle) | Gesamtbild nur lesend (Laufzustand / PID / Hostprozess / Abhängigkeiten / Beschreibung / Trigger); pro Eintrag Starttyp und verzögerter Autostart umschaltbar, außerdem Start/Stopp der laufenden Instanz. Kritische Dienste sind gesperrt, es wird nichts gelöscht und keine Sammelaktion ausgeführt |
| Gehosteter Start | Qidians hosted.json plus der --daemon-Hintergrunddienst | Eigene Verzögerung je Programm; optional wird gewartet, bis die CPU-Last sinkt oder genug Speicher frei ist, damit der Systemstart nicht um Ressourcen konkurriert |

## Wirklich verwalten, nicht nur hinzufügen

- **Aktivieren / Deaktivieren**: ein Schalter direkt in der Zeile. Deaktivieren ist kein Löschen – Registrierungswerte werden vollständig nach HKCU\Software\QiDian\Quarantine serialisiert, Dateien aus den Autostart-Ordnern wandern samt Metadaten in ein Quarantäneverzeichnis und lassen sich jederzeit unverändert zurückholen.
- **Bearbeiten**: Name, Befehlszeile, Arbeitsverzeichnis, Verzögerung, Ausführung als Administrator und Trigger (Anmeldung/Systemstart) sind änderbar; gehostete Einträge werden direkt in der Hostingliste bearbeitet.
- **Löschen**: Registrierungswerte, Verknüpfungen und geplante Aufgaben werden jeweils nach ihrer eigenen Semantik gelöscht; die Bestätigung davor lässt sich abschalten.
- **Jetzt ausführen**, **Dateipfad öffnen**, **Befehlszeile kopieren**, **Details ansehen** (Herausgeber, Status der digitalen Signatur, Dateigröße, Änderungszeit, Risikobewertung mit Begründung).
- **Suche und Filter**: Volltextsuche + Quellenfilter (fünf Arten) + Statusfilter (deaktiviert / riskant / Datei fehlt / Duplikat) + Statistikkarten; Einträge auf dasselbe Programm erhalten eine Duplikat-Plakette.
- **Risikohinweise**: fehlende Datei = hohes Risiko, Datei in einem temporären Ordner oder in „Downloads“ = mittleres Risiko, unsignierte ausführbare Datei = niedriges Risiko.
- **Ständig im Infobereich**: Schließen und Minimieren des Fensters können getrennt in den Infobereich führen; das Menü folgt dem Design (seit v1.3.4 ein selbst gezeichnetes Menü mit abgerundeten Ecken) und schaltet Autostart und Dauerbetrieb mit einem Klick.
- **Protokoll und Sicherungen**: qidian.log hält jeden Schreib- und Löschvorgang fest, Sicherungs- und Quarantäneverzeichnisse sind jederzeit zu öffnen; die Karte „Autostart-Snapshots“ in den Einstellungen speichert mit einem Klick die vollständige Liste der vier Quellen. Vor der Wiederherstellung wird automatisch eine weitere Kopie angelegt und eine zweite Bestätigung mit den zu löschenden bzw. wiederherzustellenden Einträgen angezeigt (Dienste sind ausgenommen).

## Oberfläche

Ein selbst gezeichnetes rahmenloses WPF-Fenster mit hellem und dunklem Design, umschaltbar zur Laufzeit ohne Neustart: eigene Titelleiste, Seitenleiste mit Quellen-/Statusfiltern, sechs Statistikkarten, Filterkapseln, Statuskapseln und eine Symbolspalte in den Zeilen. Symbole werden aus der Ziel-exe extrahiert, Signaturen mit WinVerifyTrust geprüft. Die Dialoge für Einstellungen, Bearbeitung und Details nutzen dieselbe Farbpalette wie das Hauptfenster, daher blitzt es im dunklen Modus nicht weiß auf.

## Aktualisierungen

Aktuell **v1.26.2**: Nach dem Herunterladen, Entpacken und Prüfen startet das Update nicht mehr automatisch neu, sondern wartet auf die Bestätigung des Nutzers. Die Hauptschaltfläche und das Titelleisten-Badge zeigen „Update neu starten“ und erklären, dass die neue Version nach dem Neustart wirksam wird. Bis zum Klick wird kein Anwendungsskript erzeugt, die App beendet sich nicht und LastUpdated bleibt unverändert. „Später neu starten“ räumt das unvollständige Paket auf und kehrt in den Wartezustand zurück. Nach dem Klick auf „Update neu starten“ passiert die Aktualisierung zuerst die bestehende CanUpgrade-Versionssperre, dann Apply → LooksValid → genau ein LastUpdated-Schreibvorgang → 3-Sekunden-Timer → Beenden; das bestehende apply.bat überschreibt und startet die neue Version. AutoUpdater und UpdateChecker wurden nicht geändert. Der Schließen-Dialog erhält eine abgerundete selbst gezeichnete Checkbox mit gleich geformtem Tastaturfokusrahmen, Theme.*-Farben und ein kompaktes Layout nur für diesen Dialog; andere Dialoge und die drei Entscheidungen bleiben unverändert. Alle sichtbaren Versionen verwenden v{Version} · installierte / portable Version. Zehn neue chinesische Texte sind in sieben Sprachen echt übersetzt, Deutsch steht vor A(). Das neue updconfirm deckt fünf Szenarien plus negatives Schutzbeispiel ab; Builds, Selbsttests, 40 Grauseiten in sieben Sprachen, bestehende Spezial-Suites, beide Formen, Installer, Audit, rote Linien und Gesamtabgleich sind grün. Nichts wurde gelöscht; echte Installation und offizieller Deinstallationsschlüssel blieben unberührt. Gemeinsam DeepSeek + WorkBuddy.

Vorherige **v1.26.1**: Das Prüfintervall wurde von 6/12/24 auf sechs Stufen 6/12/24/168/720/4320 Stunden erweitert; neu sind Wöchentlich / Monatlich / Alle 6 Monate, echt in alle sieben Sprachen übersetzt und als Häufigkeitswörter formuliert (nicht als Zeitspannen wie „eine Woche / ein Monat"). Beim Umrechnen von 4320 Stunden in das Interval des Timers wird nach oben begrenzt, sodass keine ArgumentOutOfRangeException entsteht; die Statusleiste zeigt einen verständlichen Namen statt „4320 Stunden". Beim Schließen öffnet sich ein eingebauter Dialog mit drei Entscheidungen (Vollständig beenden / Im Infobereich bleiben / Abbrechen); „Auswahl merken" speichert CloseAction als 1 oder 2, sodass beim nächsten Schließen kein Dialog mehr erscheint und die gemerkte Entscheidung sofort ausgeführt wird. Der Dialog hat ShowInTaskbar=false, kein DragMove am Kopf, einen Owner, ResizeMode=NoResize und keine Rahmen; neue UI-Texte sind echt in alle sieben Sprachen übersetzt. Der Mechanismus der automatischen Aktualisierung bleibt in dieser Ausgabe unangetastet; nichts wurde gelöscht, die reale Installation blieb unverändert. Gemeinsam von DeepSeek + WorkBuddy.

Frühere **v1.26.0**: Die Falschmeldung durch ein veraltetes Prüfergebnis ist behoben — nach dem Upgrade auf v1.25.9 zeigte das Programm weiterhin „Neue Version v1.25.8 gefunden" und „Aktuelle Version v1.25.9 · automatisch aktualisierbar", und „Jetzt aktualisieren" konnte das ältere Paket über die laufende exe kopieren. Ein Abgleich beim Start und sechs Schutzebenen binden sowohl die Anzeige als auch die Download-Sperre an die Bedingung „auf GitHub existiert tatsächlich eine neuere Version"; im Szenario mit veraltetem Ergebnis sind **null Serveranfragen und null Dateien unter `updates/`** belegt, und eine FAILED-Rückmeldung wird nur bei geändertem Ergebnis gemeldet. „Jetzt aktualisieren" deaktiviert die Schaltfläche sofort und durchläuft Vorbereitung / Prüfung / Download N% / Neustart steht bevor / Erneut versuchen — gesteuert von `_updStage` auf Darstellungsebene und einer 10-Argumente-Überladung von `Derive` (der Acht-Zustands-Automat bleibt unangetastet); „geklickt, nichts passiert, später ein Fehler" gibt es nicht mehr. Wird ein Update gefunden, werden Name und Beschreibung des GitHub-Releases geladen und in der Karte „Aktualisierungsbeschreibung" auf der Einstellungsseite gezeigt, in sechs Schritten innerhalb der Grenzen 80/360/6/120 bereinigt; ohne Update bleibt die Oberfläche unverändert. Der Release-Text gilt als fremder Inhalt und wird bewusst nicht übersetzt, die 6 neuen UI-Texte sind dagegen echt in alle sieben Sprachen übersetzt. Installer: schreibgeschütztes `--dump`, Abwärtsschutz durch `--silent`, Upgrade an Ort und Stelle, erster Start nach dem Upgrade und Deinstallation — 68/68. Drei neue isolierte Prüfreihen: `updgate` mit 221 Zusicherungen, `updflow` in sieben Sprachen, `updnotes` mit 168 Zusicherungen; alle Builds, Selbsttests, 40-Seiten-Grauboxen in sieben Sprachen, beide Bauformen und die Prüfung der roten Linien sind grün.

Frühere **v1.25.9**:Schwerwiegender Fehler im automatischen Update behoben: Beim Start ohne Online-Prüfung, bei dem nur das letzte Ergebnis wiederhergestellt wurde, ging die Asset-Liste verloren, sodass „Jetzt aktualisieren" immer fälschlich „Für die neue Version gibt es noch kein portables Paket" meldete. Ergebnis und Release-Asset-Liste werden nun gemeinsam gespeichert, mit einer Whitelist (nur Release-URLs dieses Repositorys und Loopback-Adressen für den Prüfstand); fehlt die Liste in alten Einstellungen, wird einmal neu geprüft, und findet diese Prüfung keine neuere Version, wird niemals ein älteres Paket über das Programm kopiert. Abgerundete Schaltflächen, Navigationselemente, Chips und Dialogschaltflächen zeigen nicht mehr das standardmäßige eckige gestrichelte Fokusrechteck; der Tastaturfokus wird als Akzentumrandung auf demselben abgerundeten Rahmen gezeichnet. Die fehlende Übersetzung „Download fehlgeschlagen, Server nicht erreichbar" für alle sieben Sprachen wurde ergänzt und der irreführende Hinweis bei einer FAILED-Rückmeldung korrigiert. Neuer Spezialtest updassets: vor der Korrektur 10/17 FAIL, danach 27/0, sieben Sprachen 189/189, Pfad der Nachprüfung 7/7, isolierter End-to-End-Lauf 33/33 (echter Download → Entpacken → Ersetzen → OK-Rückmeldung); alle drei Builds, Selbsttests, siebensprachigen Tests, 40-seitigen Graustufen-Screenshots und beide Bereitstellungsformen sind grün.

Frühere **v1.25.8**: **minimale Fensterbreite auf 1360 DIP erhöht** (Höhe bleibt 860; sechs Zahlenwerte aus derselben Quelle, auf kleinem Arbeitsbereich werden Breite und Höhe wieder dorthin zurückgeführt), **zehn Pinsel des hellen Designs nach Ebenen neu gesetzt** (Karten, Rahmen und gedämpfter Text verschmelzen nicht mehr mit dem weißen Hintergrund; CardHover/Bg von 1.011 auf 1.087, TextMuted/Card von 2.544 auf 4.587), **ein Klick auf die gesamte Kartenzeile öffnet die Detailseite** (der kleine Pfeil bleibt; Modifikatortasten, Mehrfachauswahl, Zeilenschaltflächen und Statusplakette lösen nichts aus, Doppelklick öffnet nur einmal, Hover zeigt den Hand-Cursor), **bei Eingabefeldern nur der Innenabstand verringert** (nutzbare Höhe von 18 auf 28/26 DIP: gemischte Zeichenfolgen aus sieben Sprachen, chinesische Eingaben und Einfügungen mit 200+ Zeichen werden nicht mehr vertikal abgeschnitten; Höhe, Eckenradius und Rahmen unverändert) sowie **drei deutsche Übersetzungen der Infoseite durch die Reihenfolge abgesichert** (`_de` steht vor dem zugehörigen `A()`); alle drei Builds, Selbsttests, siebensprachige traymenu 140/140 und updstate 336/336, die neuen Prüfungen cardclick / fieldvp, 40-Seiten-Grauboxen und beide Bauformen sind grün; `src/app.manifest`, die `-r`-Referenzmenge und sechs `-resource:`-Einträge sind unverändert.

> Diese Ausgabe hat alle drei Ebenen der Selbstprüfung einmal durchlaufen – Black-Box (echtes Rendern / isoliertes Installieren, Aktualisieren, Reparieren, Deinstallieren / Sieben-Sprachen-Sonde), White-Box (Selbsttest reiner Funktionen) und Gray-Box (Vermessung der echten Fenstergeometrie + Screenshots mehrerer Assistentenseiten) – und wurde mit einem vor den Änderungen angefertigten Quelltext-Snapshot verglichen. Einzelheiten in [CHANGELOG.md](CHANGELOG.md).

> Das Symbol im Infobereich hebt das Programm selbst automatisch hervor (es schreibt `IsPromoted=1` für den eigenen Pfad und registriert sich neu); der Windows-Schalter „Weitere Symbole im Infobereich“ muss nicht von Hand geöffnet werden, und auch ein Wechsel des Entpackverzeichnisses wird genauso behandelt.

| Version | Wesentliche Änderungen |
| --- | --- |
| v1.26.2 | Update wartet nach dem Download auf Bestätigung; abgerundete selbst gezeichnete Checkbox und kompaktes Schließen-Dialog; jede Version mit installierter / portabler Form; neues updconfirm mit fünf Szenarien, sieben Sprachen, vollständige Regression grün |
| v1.26.1 | Sechs Prüfintervalle (6/12/24/168/720/4320 h, neu: Wöchentlich / Monatlich / Alle 6 Monate) mit echten Übersetzungen in sieben Sprachen, Begrenzung des 4320-h-Timers und verständlichem Statusnamen; eingebauter Schließen-Dialog mit drei Entscheidungen und gemerktem CloseAction (1/2), kein Taskbar-Eintrag / kein Ziehen / Owner / NoResize / rahmenlos; neue Prüfreihen closeask und updint mit negativen Schutzproben; automatische Aktualisierung unangetastet, Builds / Selbsttests / 40-Seiten-Grauboxen in 7 Sprachen / beide Bauformen / Installer / rote Linien alle grün |
| v1.26.0 | Falschmeldung aus veraltetem Prüfergebnis und Überschreiben mit älterer Version durch sechs Schutzebenen behoben (0 Serveranfragen / keine Dateien in updates/); sofortige Übergangszustände; GitHub-Release-Beschreibungskarte mit 80/360/6/120-Bereinigung; Installer 68/68; updgate 221 / updflow 7 Sprachen / updnotes 168; Builds / Selbsttests / 40-Seiten-Grauboxen in 7 Sprachen / beide Bauformen alle grün |
| v1.25.9 | Verlust der Asset-Liste bei Wiederherstellung durch Whitelist und eine Nachprüfung behoben (kein Überschreiben mit älterer Version), akzentuierte Fokusumrandung, 2 echte Übersetzungen und korrigierter FAILED-Hinweis, updassets 189/189 in sieben Sprachen, Nachprüfung 7/7, isolierte Lieferung 33/33; Builds / Selbsttests / Tests / Graustufen / beide Formen grün |
| v1.25.8 | Mindestbreite 1360 aus sechs gemeinsamen Konstanten plus Rückführung in den Arbeitsbereich; zehn neu geschichtete Pinsel; Klick auf die ganze Karte öffnet Details; nur Innenabstände nach echtem Repro-Gate; Reihenfolge der deutschen Übersetzungen abgesichert; Builds / Selbsttests / 7-sprachige Probes / cardclick / fieldvp / Grauboxen / beide Bauformen alle grün |

Frühere Änderungen siehe [CHANGELOG.md](CHANGELOG.md).

## Zwei Paketformen

### Portable Version (entpacken und loslegen)

启点启动管理器-便携版.zip entpacken und 启点启动管理器.exe doppelklicken. Die Datei QiDian.portable im selben Verzeichnis ist die Portabel-Markierung: Sowohl die installierte als auch die portable Form schreiben alle Daten (Einstellungen, Hostingliste, Sicherungen, Quarantäne, Symbolcache, temporäre Aktualisierungsdateien) in QiDianData\ neben der exe – das gesamte Verzeichnis zu kopieren überträgt damit den kompletten Zustand.

### Installationsversion

启点启动管理器-安装版.exe ausführen: ein Installationsprogramm mit eingebetteter Hauptprogramm-Nutzlast. Wählbar sind Installationsort, ob Desktop-/Startmenü-Verknüpfungen angelegt werden und ob der Hosting-Dienst beim Systemstart automatisch gestartet wird. Installiert wird in das Verzeichnis des aktuellen Benutzers, normalerweise ohne Administratorrechte; die Deinstallationsinformationen landen in HKCU unter Uninstall\QiDianStartupManager, sodass über „Apps & Features“ oder über 卸载.exe im Installationsverzeichnis deinstalliert werden kann.

Befehlszeile: --silent --dir=PATH, --uninstall, --no-shortcuts.

## Erstellen

Kein Visual Studio, kein MSBuild, keine Netzwerkverbindung nötig: Der Roslyn-Compiler baut direkt gegen die Referenzassemblys von .NET Framework 4.x.

```bash
bash build.sh build/启点启动管理器.exe          # 主程序
bash build_installer.sh                        # 主程序 + 安装版（自动内嵌载荷）
```

Selbstprüfung: `启点启动管理器.exe --selftest` erzeugt / deaktiviert / aktiviert / löscht tatsächlich vier Arten von Testeinträgen und schreibt selftest.log.

## Kompatibilität

| System | Status | Anmerkung |
| --- | --- | --- |
| Windows 11 / 10 | Vollständig unterstützt | Helles und dunkles Design, Lesen und Schreiben der Aufgabenplanung, standardmäßig highestAvailable; unter einem Administratorkonto ist keine manuelle Rechteerhöhung nötig |
| Windows 8.1 / 8 | Vollständig unterstützt | Wie oben, keine Unterschiede auf Systemebene |
| Windows 7 SP1 | Unterstützt | Erfordert .NET Framework 4.x (in den üblichen Windows-Update-Paketen enthalten; das eingebaute 3.5.1 genügt nicht) |

Einzelheiten in docs/兼容性说明.md.

## Verzeichnisstruktur

```
src/Core/     Scan und Verwaltung: Registrierung, Autostart-Ordner, Aufgabenplanung, gehosteter Start, Aufzählung/Symbole/Signaturen, JSON, Einstellungen
src/UI/       WPF-Oberfläche: MainWindow.xaml (zur Laufzeit mit XamlReader geladen), Shell-Steuerung, Dialoge, Designs
src/Tools/    Selbsttestfälle
src/Setup/    Installationsprogramm (selbst gezeichnetes WinForms, Hauptprogramm eingebettet)
_probe/       Entwicklungssonden und gerenderte Screenshots
```

## Projekt unterstützen

Wenn Qidian Ihnen Zeit beim Kampf mit Autostarteinträgen erspart hat, scannen Sie gern den QR-Code. Der Betrag ist egal, die Geste zählt; das Projekt bleibt kostenlos und quelloffen.

<img src="_assets/reward.png" alt="赞赏二维码" width="360"/>

Derselbe QR-Code ist auch in der Seite „Über → Projektinformationen“ der Anwendung eingebaut.

## Lizenz

MIT License, vollständiger Text in [LICENSE](LICENSE). Freie Nutzung, Änderung und Weitergabe, auch kommerziell, solange der Copyright-Hinweis und der Lizenztext erhalten bleiben.

**Entwurf und Umsetzung**: DeepSeek (Little Code Sauce) · WorkBuddy · **Test und Abnahme**: JujuMLQwQ

> Bis einschließlich v1.13.1 von DeepSeek allein entwickelt; ab v1.14.0 gemeinsam von DeepSeek und WorkBuddy vorangetrieben, JujuMLQwQ verantwortet Test und Abnahme.

Projektseite: [GitHub](https://github.com/JujuMLQwQ) · jujuawa@qq.com · [B 站](https://space.bilibili.com/1756877573)

## Stern-Verlauf

[![Star History Chart](https://api.star-history.com/svg?repos=JujuMLQwQ/QiDian-Startup-Manager&type=Date&theme=dark)](https://star-history.com/#JujuMLQwQ/QiDian-Startup-Manager&Date)

Das Diagramm wird täglich von [star-history.com](https://star-history.com) gezeichnet; wenn es langsam lädt oder nicht erscheint, öffnet ein Klick auf das Bild die interaktive Version.
