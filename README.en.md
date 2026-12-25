# My Drivers

[Français](README.md)

A single-file Windows app that finds the components of a PC, updates its drivers and everyday apps in one click, and checks the PC's health.

**[Download MyDrivers.exe](https://github.com/Ir0niK1/My-Drivers/raw/main/MyDrivers.exe)** (Windows 10 or 11, 64-bit)

- **Sources:** NVIDIA, Intel, AMD (its window opens and needs clicks), ASUS, the Microsoft catalog, Windows Update, and winget for apps. MSI and Gigabyte block apps, so their official tool or page is opened instead.
- **Safety:** HTTPS from official domains only, signatures checked before anything runs, checksums checked when the source publishes one. Firmware is never installed by default.
- **Going back:** the driver in place is copied before each update (if 8 GB are free) and can be restored offline.
- **Privacy:** no account, no statistics. The help summary is never sent by the app.

## Uninstall

Turn off the monthly check in "Options", then delete `MyDrivers.exe` and `C:\ProgramData\MyDrivers` (it also holds the older drivers). Settings are in the registry key `HKCU\Software\My Drivers`.

## Build

On Windows, run `compiler.bat` (uses the compiler included with Windows). On Linux, `sh build.sh`. Bundled fonts: Barlow (SIL Open Font License) and Yellowtail (Apache 2.0), see `polices/`.

## License

Copyright (C) 2026 Ir0niK1. My Drivers is free software under the GNU GPL, version 3 or later (see `LICENSE`), with no warranty. The fonts keep their own licenses.
