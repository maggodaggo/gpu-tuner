# GPU Tuner

**English** | [Deutsch](README.de.md)

[![Build](https://github.com/maggodaggo/gpu-tuner/actions/workflows/build.yml/badge.svg)](https://github.com/maggodaggo/gpu-tuner/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/maggodaggo/gpu-tuner)](https://github.com/maggodaggo/gpu-tuner/releases/latest)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

A small, clear Windows tool for **NVIDIA GeForce RTX** graphics cards: driver profiles (global or per game), DLSS override and model presets, power limit, Resizable BAR, Windows gaming settings – with a **built-in benchmark** and **in-game FPS measurement** so you can see what each change actually does.

One single EXE, no installation, German and English user interface.

> ⚠️ **Use at your own risk.** GPU Tuner changes driver, graphics card and Windows settings. Please read the [disclaimer](DISCLAIMER.md) before use – it must be accepted when the program starts for the first time.

![Overview](docs/screenshots/overview-en.png)

## Features

| Tab | What it does |
|---|---|
| **Overview** | Live values (temperature, clocks, power, load, fan), card details, PCIe link, Resizable BAR status, power limit range. One-click **quick optimization**. |
| **Performance** | The NVIDIA Control Panel 3D settings that matter for performance: power management mode, low latency mode, V-Sync, FPS limit, texture filtering, shader cache size and more. ★ marks the recommended "Best Performance" value. |
| **DLSS** | DLSS Super Resolution / Ray Reconstruction **override** (newest DLSS model from the driver), forced model presets (e.g. preset K for RTX 20/30), forced quality mode, DLAA, Frame Generation override (RTX 40/50). |
| **Unlock** | Raise the **power limit** up to the maximum allowed by your card's BIOS (optionally at every sign-in), **force Resizable BAR** per game, Smooth Motion (experimental). |
| **Windows** | Hardware-accelerated GPU scheduling, Game Mode, optimizations for windowed games, Game DVR off, power plan (High / Ultimate performance). |
| **Benchmark** | Built-in DirectX 11 GPU benchmark (fixed resolution, average FPS, 1 % / 0.1 % lows, clock, temperature, power) and an automatic **A/B test**: before → Best Performance → after. |
| **Measure game** | Frame time measurement of any running game via Intel PresentMon – compare DLSS presets, ReBAR on/off etc. directly in the game. |
| **Backup** | Automatic full backup of all NVIDIA profiles before the first change, restore of original values per profile, restore of full backups. |

Settings can be applied **globally** or to a **single game** (existing NVIDIA game profiles are reused automatically).

<details>
<summary>More screenshots</summary>

![Performance](docs/screenshots/performance-en.png)
![DLSS](docs/screenshots/dlss-en.png)
![Benchmark](docs/screenshots/benchmark-en.png)

</details>

## Requirements

- Windows 10 or 11, 64-bit
- NVIDIA GeForce graphics card (RTX 20/30/40/50 recommended, GTX 16 works with fewer features) and a current NVIDIA driver
- .NET Framework 4.8 (already included in Windows 10/11)
- Administrator rights (needed to change driver profiles and the power limit)

## Download and start

1. Download `GpuTuner.exe` from the [latest release](https://github.com/maggodaggo/gpu-tuner/releases/latest) and put it in a folder of your choice, e.g. `D:\Tools\GpuTuner\`.
2. Right-click the file → **Properties** → tick **Unblock** → OK.
3. Start it. If SmartScreen shows "Windows protected your PC", click **More info** → **Run anyway** (the EXE is not code-signed). Confirm the UAC prompt.
4. Read and accept the disclaimer (language can be chosen there).

**Suggested first steps:** run the A/B test in the *Benchmark* tab, then add your games with **+ Add game …** and set DLSS per game.

## Safety

- Before the first change, a **full backup of all NVIDIA profiles** is created in `%LOCALAPPDATA%\GpuTuner\Backups\`. Each profile's original values are saved as well.
- Settings that your installed driver does not know are **skipped** (with a message) instead of aborting.
- The power limit can only be set **within the range allowed by your card's BIOS**. No overclocking, no voltage changes, no firmware flashing.
- GPU Tuner does **not** include the UEFI project *windows-gpu-unlock* (it requires Secure Boot off, a self-built EFI program and firmware dumps). The *Unlock* tab only explains it.

## FAQ

**A setting shows "skipped – unknown to your driver".**
Some IDs (e.g. low latency "Ultra", newer ReBAR variant) only exist in certain driver versions. Everything else is still saved.

**"Force Resizable BAR" is greyed out.**
Resizable BAR is not active in your system yet (BAR1 = 256 MiB). Enable *Above 4G Decoding* and *Re-Size BAR Support* and disable *CSM* in the motherboard BIOS (Windows must be installed on a GPT disk). Early RTX 30 cards may also need a VBIOS update from the card manufacturer.

**Where are my data?**
`%LOCALAPPDATA%\GpuTuner\` – settings, backups, benchmark results (`results.csv`), `error.log`.

**How do I undo everything?**
*Backup* tab → *Restore backup …* → choose the file `NVIDIA-Profile_ORIGINAL_….nvdrs`. Windows settings can be switched back in the *Windows* tab.

## Building from source

The project builds on Linux (or WSL) with Mono and MinGW-w64 into a single Windows EXE:

```sh
sudo apt-get install -y mono-complete g++-mingw-w64-x86-64 python3
./build.sh            # -> out/GpuTuner.exe
```

Test mode without an NVIDIA driver (simulated driver in memory):

```sh
GT_MOCK=1 GT_SELFTEST=1 mono out/GpuTuner.exe   # logic self-test
GT_MOCK=1 mono out/GpuTuner.exe                  # UI with simulated GPU
```

GitHub Actions builds every push; tags `v*` create a release with the EXE attached automatically.

### Project layout

| Path | Content |
|---|---|
| `src/` | C# / WinForms application (.NET Framework 4.8) |
| `bench/GTBench.cpp` | Direct3D 11 benchmark (C++), embedded into the EXE |
| `res/` | Icon, manifest (administrator rights), version info, `en.tsv` (generated) |
| `tools/translations_en.py` | English UI strings – generates `res/en.tsv` |

### Translations

The source texts are German. English strings live in `tools/translations_en.py`; the build fails if a UI text has no translation. Pull requests for more languages are welcome.

## Credits

- Driver setting IDs: [NVIDIA NVAPI](https://github.com/NVIDIA/nvapi) (MIT) and [NVIDIA Profile Inspector](https://github.com/Orbmu2k/nvidiaProfileInspector) (MIT)
- In-game measurement: [Intel PresentMon](https://github.com/GameTechDev/PresentMon) (MIT, not bundled – downloaded by the user)

See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

## Trademarks

GPU Tuner is an independent project and is not affiliated with, endorsed by or reviewed by NVIDIA Corporation, Microsoft or Intel. NVIDIA, GeForce, RTX, DLSS and G-SYNC are trademarks or registered trademarks of NVIDIA Corporation. All other trademarks belong to their respective owners.

## License

[MIT](LICENSE) – free to use, modify and distribute. Provided "as is", without warranty; see also the [disclaimer](DISCLAIMER.md).
