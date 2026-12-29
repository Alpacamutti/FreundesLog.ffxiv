# FreundesLog

Dalamud-Plugin für FFXIV: zeigt, wann (und soweit bekannt wo) du jemanden als Freund hinzugefügt hast.

## Auf GitHub veröffentlichen
1. Leeres, **öffentliches** Repository anlegen (ohne README).
2. In diesem Ordner:
   ```
   git remote add origin https://github.com/DEINNAME/FreundesLog.git
   git push -u origin main
   ```
3. Wenn der Build unter „Actions“ grün ist:
   ```
   git tag v0.1.0
   git push origin v0.1.0
   ```

## Installieren
Im Spiel `/xlsettings` → Experimental → Custom Plugin Repositories, diese URL hinzufügen und speichern:

    https://github.com/Alpacamutti/FreundesLog.ffxiv/releases/latest/download/repo.json

Dann `/xlplugins` öffnen und **FreundesLog** installieren.

## Benutzen
Einmal die Freundesliste öffnen (erst dann lädt das Spiel die Daten), danach `/freundeslog`.

## Grenzen
- Der Ort wird nur erkannt, wenn das Plugin beim Hinzufügen lief (Verlauf: 60 Tage). Sonst bitte selbst eintragen.
- Gemeint ist das Gebiet, in dem **du** dich zum Zeitpunkt des Zeitstempels befunden hast.
- Dass der Zeitstempel des Spiels das Hinzufügedatum ist, ist noch nicht im Spiel geprüft.
- Bei mehreren Charakteren: nach einem Wechsel die Freundesliste neu öffnen.
- Neue Version: `<Version>` in der `.csproj` erhöhen, dann neuen Tag pushen.

Plugins von Drittanbietern verstoßen gegen die Nutzungsbedingungen von FFXIV. Nutzung auf eigenes Risiko.
