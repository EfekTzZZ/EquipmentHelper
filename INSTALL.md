# EquipmentHelper V3

## Automatisch beim Start aktualisieren

1. [Git für Windows](https://git-scm.com/download/win) mit Git Credential Manager installieren.
2. ExileCore2 schließen und Start-EquipmentHelper.cmd direkt neben Loader.exe legen. Bei umbenannter EXE die Zeile mit loader=Loader.exe anpassen.
3. Über diese CMD starten und beim ersten Zugriff mit EfekTzZZ anmelden. Über die EXE allein erfolgt kein Update.

Der Starter lädt bei jedem Start den aktuellen Stand von main in ein temporäres Verzeichnis und prüft das ZIP gegen SHA256SUMS. Die Prüfsumme erkennt Übertragungsfehler. Wer auf main schreiben kann, kann auch das geladene Plugin ändern. Der Starter ersetzt nur geänderte EquipmentHelper.dll und EquipmentHelper.deps.json in Plugins/Compiled/EquipmentHelper und sichert vorher die betroffenen Dateien unter %LOCALAPPDATA%\EquipmentHelper\Backup. Einstellungen und manuelle Gruppen bleiben erhalten. Keine zweite Kopie unter Plugins/Source installieren. Falls das Update fehlschlägt, stoppt der Starter. Bei fehlender Verbindung kannst du die vorhandene Version direkt über die EXE starten.

## Neue Version bereitstellen

Das ZIP enthält auch Quellcode, Bewertungsdatenbank, Tests und START_V3.txt. Für ein Update die neu gebaute Version mit gleicher Ordnerstruktur als EquipmentHelper.zip und die passende SHA256SUMS gemeinsam auf main einchecken. Die CMD selbst wird lokal nicht automatisch ersetzt.

Prüfsumme im Verzeichnis der ZIP mit PowerShell erzeugen

~~~powershell
(Get-FileHash .\EquipmentHelper.zip -Algorithm SHA256).Hash + '  EquipmentHelper.zip' | Set-Content -Encoding ascii SHA256SUMS
~~~
