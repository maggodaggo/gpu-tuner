# GPU Tuner

[English](README.md) | **Deutsch**

[![Build](https://github.com/maggodaggo/gpu-tuner/actions/workflows/build.yml/badge.svg)](https://github.com/maggodaggo/gpu-tuner/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/maggodaggo/gpu-tuner)](https://github.com/maggodaggo/gpu-tuner/releases/latest)
[![Lizenz: MIT](https://img.shields.io/badge/Lizenz-MIT-green.svg)](LICENSE)

Ein kleines, übersichtliches Windows-Werkzeug für **NVIDIA-GeForce-RTX**-Grafikkarten: Treiberprofile (global oder pro Spiel), DLSS-Override und Modell-Presets, Power-Limit, Resizable BAR und Windows-Spieleinstellungen. Dazu kommen ein **eingebauter Benchmark** und eine **FPS-Messung im Spiel**, damit du siehst, was jede Änderung wirklich bringt.

Eine einzige EXE, keine Installation, Oberfläche auf Deutsch und Englisch.

> ⚠️ **Nutzung auf eigenes Risiko.** GPU Tuner ändert Einstellungen von Treiber, Grafikkarte und Windows. Bitte lies vor der Nutzung den [Haftungsausschluss](DISCLAIMER.md#haftungsausschluss-und-nutzungshinweise). Er muss beim ersten Programmstart bestätigt werden.

![Übersicht](docs/screenshots/overview-de.png)

## Funktionen

| Reiter | Was er macht |
|---|---|
| **Übersicht** | Live-Werte (Temperatur, Takt, Verbrauch, Auslastung, Lüfter), Kartendaten, PCIe-Anbindung, Resizable-BAR-Status, Power-Limit-Bereich. **Schnell-Optimierung** mit einem Klick. |
| **Leistung** | Die leistungsrelevanten 3D-Einstellungen der NVIDIA-Systemsteuerung: Energieverwaltungsmodus, niedrige Latenz, V-Sync, FPS-Limit, Texturfilterung, Shader-Cache-Größe und mehr. ★ markiert den empfohlenen „Best Performance“-Wert. |
| **DLSS** | **Override** für DLSS Super Resolution und Ray Reconstruction (neuestes DLSS-Modell aus dem Treiber), erzwungene Modell-Presets (z. B. Preset K für RTX 20/30), erzwungene Qualitätsstufe, DLAA, Frame-Generation-Override (RTX 40/50). |
| **Freischalten** | **Power-Limit** bis zum Maximum anheben, das das Karten-BIOS erlaubt (auf Wunsch bei jeder Anmeldung), **Resizable BAR pro Spiel erzwingen**, Smooth Motion (experimentell). |
| **Windows** | Hardwarebeschleunigte GPU-Planung, Spielmodus, Optimierungen für Spiele im Fenstermodus, Game DVR aus, Energiesparplan (Höchst- bzw. Ultimative Leistung). |
| **Benchmark** | Eingebauter DirectX-11-GPU-Benchmark (feste Auflösung, Ø FPS, 1 % / 0,1 % Low, Takt, Temperatur, Verbrauch) und automatischer **A/B-Test**: vorher → Best Performance → nachher. |
| **Spiel messen** | Frametime-Messung eines laufenden Spiels mit Intel PresentMon, z. B. um DLSS-Presets oder ReBAR an/aus direkt im Spiel zu vergleichen. |
| **Sicherung** | Automatische Komplettsicherung aller NVIDIA-Profile vor der ersten Änderung, Originalwerte pro Profil wiederherstellen, Komplettsicherungen zurückspielen. |

Einstellungen gelten wahlweise **global** oder für **ein einzelnes Spiel**. Vorhandene NVIDIA-Spielprofile werden automatisch verwendet.

<details>
<summary>Weitere Screenshots</summary>

![Leistung](docs/screenshots/performance-de.png)
![Haftungsausschluss](docs/screenshots/disclaimer-de.png)

</details>

## Voraussetzungen

- Windows 10 oder 11, 64 Bit
- NVIDIA-GeForce-Grafikkarte (empfohlen RTX 20/30/40/50, GTX 16 mit weniger Funktionen) und ein aktueller NVIDIA-Treiber
- .NET Framework 4.8 (in Windows 10/11 bereits enthalten)
- Administratorrechte (nötig für Treiberprofile und Power-Limit)

## Herunterladen und starten

1. `GpuTuner.exe` aus dem [neuesten Release](https://github.com/maggodaggo/gpu-tuner/releases/latest) herunterladen und in einen beliebigen Ordner legen, z. B. `D:\Tools\GpuTuner\`.
2. Rechtsklick auf die Datei → **Eigenschaften** → Häkchen bei **Zulassen** → OK.
3. Starten. Zeigt SmartScreen „Der Computer wurde durch Windows geschützt“: auf **Weitere Informationen** → **Trotzdem ausführen** klicken (die EXE ist nicht signiert). Die UAC-Abfrage bestätigen.
4. Haftungsausschluss lesen und akzeptieren. Dort lässt sich auch die Sprache wählen.

**Empfohlene erste Schritte:** im Reiter *Benchmark* den A/B-Test laufen lassen, dann über **+ Spiel hinzufügen …** deine Spiele anlegen und DLSS pro Spiel einstellen.

## Sicherheit

- Vor der ersten Änderung wird eine **Komplettsicherung aller NVIDIA-Profile** in `%LOCALAPPDATA%\GpuTuner\Backups\` angelegt, zusätzlich die Originalwerte jedes geänderten Profils.
- Einstellungen, die dein installierter Treiber nicht kennt, werden mit Hinweis **übersprungen**, statt abzubrechen.
- Das Power-Limit lässt sich nur **innerhalb des vom Karten-BIOS erlaubten Bereichs** setzen. Kein Übertakten, keine Spannungsänderung, kein Firmware-Flashen.
- Das UEFI-Projekt *windows-gpu-unlock* ist **nicht** enthalten (es braucht Secure Boot aus, ein selbst gebautes EFI-Programm und Firmware-Abzüge). Der Reiter *Freischalten* erklärt es nur.

## Häufige Fragen

**Eine Einstellung wird als „kennt dein Treiber nicht – übersprungen“ gemeldet.**
Manche IDs (z. B. niedrige Latenz „Ultra“, neuere ReBAR-Variante) gibt es nur in bestimmten Treiberversionen. Alles andere wird trotzdem gespeichert.

**„Resizable BAR erzwingen“ ist ausgegraut.**
Resizable BAR ist in deinem System noch nicht aktiv (BAR1 = 256 MiB). Im Mainboard-BIOS *Above 4G Decoding* und *Re-Size BAR Support* einschalten und *CSM* ausschalten (Windows muss auf einer GPT-Platte installiert sein). Frühe RTX-30-Karten brauchen eventuell zusätzlich ein VBIOS-Update vom Kartenhersteller.

**Wo liegen meine Daten?**
In `%LOCALAPPDATA%\GpuTuner\`: Einstellungen, Sicherungen, Benchmark-Ergebnisse (`results.csv`), `error.log`.

**Wie mache ich alles rückgängig?**
Reiter *Sicherung* → *Sicherung wiederherstellen …* → Datei `NVIDIA-Profile_ORIGINAL_….nvdrs` wählen. Windows-Einstellungen schaltest du im Reiter *Windows* zurück.

## Selbst bauen

Das Projekt wird unter Linux (oder WSL) mit Mono und MinGW-w64 zu einer einzelnen Windows-EXE gebaut:

```sh
sudo apt-get install -y mono-complete g++-mingw-w64-x86-64 python3
./build.sh            # -> out/GpuTuner.exe
```

Testmodus ohne NVIDIA-Treiber (simulierter Treiber im Speicher):

```sh
GT_MOCK=1 GT_SELFTEST=1 mono out/GpuTuner.exe   # Logik-Selbsttest
GT_MOCK=1 mono out/GpuTuner.exe                  # Oberfläche mit simulierter GPU
```

GitHub Actions baut bei jedem Push. Tags `v*` erzeugen automatisch ein Release mit angehängter EXE.

### Übersetzungen

Die Quelltexte sind deutsch. Die englischen Texte stehen in `tools/translations_en.py`. Der Build bricht ab, wenn ein Oberflächentext keine Übersetzung hat. Pull Requests für weitere Sprachen sind willkommen.

## Danksagung

- Treiber-Einstellungs-IDs: [NVIDIA NVAPI](https://github.com/NVIDIA/nvapi) (MIT) und [NVIDIA Profile Inspector](https://github.com/Orbmu2k/nvidiaProfileInspector) (MIT)
- Messung im Spiel: [Intel PresentMon](https://github.com/GameTechDev/PresentMon) (MIT, nicht enthalten, wird vom Nutzer selbst heruntergeladen)

Siehe [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

## Marken

GPU Tuner ist ein unabhängiges Projekt. Es steht in keiner Verbindung zur NVIDIA Corporation, zu Microsoft oder zu Intel und wird von diesen weder unterstützt noch geprüft. NVIDIA, GeForce, RTX, DLSS und G-SYNC sind Marken oder eingetragene Marken der NVIDIA Corporation. Alle anderen Marken gehören ihren jeweiligen Inhabern.

## Lizenz

[MIT](LICENSE): frei nutzbar, änderbar und weitergebbar. Bereitstellung „wie besehen“ ohne Gewähr, siehe auch den [Haftungsausschluss](DISCLAIMER.md#haftungsausschluss-und-nutzungshinweise).
