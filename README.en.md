# My Drivers: free driver updater for Windows

[Français](README.md) · [Website](https://ir0nik1.github.io/My-Drivers/en/)

**Every driver on your PC, updated in one click.** A single-file Windows app that finds the components of a PC, updates their drivers and everyday apps, and checks the PC's health.

**[Download MyDrivers.exe](https://github.com/Ir0niK1/My-Drivers/releases/latest/download/MyDrivers.exe)** (free, Windows 10 or 11, 64-bit)

<p align="center"><img src="docs/accueil-en.jpg" width="860" alt="The My Drivers home screen: 5 updates ready"></p>

- **Sources:** NVIDIA, Intel, AMD (its window opens and needs clicks), ASUS, the Microsoft catalog, Windows Update, and winget for apps. MSI and Gigabyte block apps, so their official tool or page is opened instead.
- **Safety:** HTTPS from official domains only, signatures checked before anything runs, checksums checked when the source publishes one. Firmware is never installed by default.
- **Going back:** the driver in place is copied before each update (if 8 GB are free) and can be restored offline.
- **Privacy:** no account, no statistics. The help summary is never sent by the app.

| **Choose** what gets installed | **PC health**, in plain sentences |
|---|---|
| <img src="docs/choisir-en.jpg" alt="The list of updates to tick"> | <img src="docs/sante-en.jpg" alt="The health check"> |
| **PC sheet**, ready to copy | **All set**, the sun comes up |
| <img src="docs/fiche-en.jpg" alt="The PC sheet"> | <img src="docs/fin-en.jpg" alt="The end of the updates"> |

The pictures come from the demo mode (`--demo`).

## Uninstall

Turn off the monthly check in "Options", then delete `MyDrivers.exe` and `C:\ProgramData\MyDrivers` (it also holds the older drivers). Settings are in the registry key `HKCU\Software\My Drivers`.

## Build

On Windows, run `compiler.bat` (uses the compiler included with Windows). On Linux, `sh build.sh`. Bundled fonts: Barlow (SIL Open Font License) and Yellowtail (Apache 2.0), see `polices/`.

## License

Copyright (C) 2026 Ir0niK1. My Drivers is free software under the GNU GPL, version 3 or later (see `LICENSE`), with no warranty. The fonts keep their own licenses.
