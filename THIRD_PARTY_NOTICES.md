# Third-party notices

GPU Tuner does not bundle third-party libraries. It uses publicly documented interfaces and identifiers from the following projects:

## NVIDIA NVAPI
- Source: https://github.com/NVIDIA/nvapi
- License: MIT
- Used for: function IDs of `nvapi64.dll` (`nvapi_interface.h`), driver setting IDs and values (`NvApiDriverSettings.h`), structure layouts of `NVDRS_SETTING`, `NVDRS_PROFILE`, `NVDRS_APPLICATION_V4`. No NVAPI code is included; `nvapi64.dll` is part of the NVIDIA driver installed on the user's system.

## NVIDIA Profile Inspector
- Source: https://github.com/Orbmu2k/nvidiaProfileInspector
- License: MIT
- Used for: identifiers of settings not documented in NVAPI (low latency "Ultra", Resizable BAR, Smooth Motion, DLSS preset profile) and the extended `DRS_SetSetting`/`DRS_GetSetting` function IDs.

## Intel PresentMon
- Source: https://github.com/GameTechDev/PresentMon
- License: MIT
- Used for: optional in-game frame time measurement. PresentMon is **not** included; users download the console version themselves and select it in the program.

## Toolchain (build only, not distributed)
- Mono C# compiler (mcs) – MIT/X11
- MinGW-w64 GCC – GPL with runtime library exception; the benchmark is linked statically against the MinGW-w64 runtime, which is permitted under the GCC Runtime Library Exception.
