#!/usr/bin/env bash
# Baut GPU Tuner unter Linux (Mono + MinGW-w64) zu einer einzelnen Windows-EXE.
# Benötigt: mono-complete (mcs), g++-mingw-w64-x86-64, python3
set -euo pipefail
cd "$(dirname "$0")"
mkdir -p out

# 1. Übersetzungen erzeugen (bricht ab, wenn ein Text keine englische Übersetzung hat)
python3 tools/translations_en.py

# 2. Benchmark (C++/Direct3D 11)
x86_64-w64-mingw32-g++ -O2 -std=c++17 -municode -mwindows -static -static-libgcc -static-libstdc++ \
  bench/GTBench.cpp -o out/GTBench.exe -ld3d11 -ldxgi -luuid -lshell32
x86_64-w64-mingw32-strip out/GTBench.exe

# 3. Windows-Ressourcen (Manifest mit Adminrechten, Icon, Versionsinfo)
x86_64-w64-mingw32-windres res/app.rc -O res -o out/app.res

# 4. Hauptprogramm (C# / WinForms, .NET Framework 4.8, x64)
mcs -target:winexe -platform:x64 -optimize+ -langversion:7 -nowarn:1591 \
  -sdk:4.5 -lib:/usr/lib/mono/4.8-api \
  -r:System.dll -r:System.Core.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll -r:Microsoft.CSharp.dll \
  -win32res:out/app.res \
  -resource:out/GTBench.exe,GTBench.exe -resource:res/en.tsv,en.tsv \
  -out:out/GpuTuner.exe src/*.cs
ls -la out/GpuTuner.exe
