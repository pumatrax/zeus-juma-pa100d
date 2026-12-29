# JUMA PA-100D Control

<p align="center">
  <img src="docs/panel-screenshot.png" alt="JUMA PA-100D control panel running inside ZeusSDR" width="800">
</p>

<h3 align="center">Remote control for the JUMA PA-100D 100 W HF linear amplifier, living right inside ZeusSDR</h3>

<p align="center">
  <img alt="Status" src="https://img.shields.io/badge/status-OPERATE-4caf50?style=for-the-badge">
  <img alt="Platform" src="https://img.shields.io/badge/platform-Windows-0078d6?style=for-the-badge">
  <img alt="ZeusSDR" src="https://img.shields.io/badge/ZeusSDR-plugin-ff9800?style=for-the-badge">
  <img alt="Serial" src="https://img.shields.io/badge/serial-115200%208N1-9c27b0?style=for-the-badge">
</p>

## Features

- 🔌 Live readout of power, SWR, voltage, current, temperature, fan, and gain
- 🎚️ OPER / STBY switching that mirrors the amp's own front panel
- 📻 One-click band buttons, 160m through 10m
- 🔊 Gain − / + control, levels 1 to 4
- 🧭 Follow ZeusSDR band: the amp changes bands when you change bands in ZeusSDR
- 🛠️ Selectable COM port, plus a one-click alarm clear

## Install

ZeusSDR loads plugins from folders under `%APPDATA%\Zeus\features\`. To install this one, unzip it into its own folder there.

1. Download `zeus.community.jumapa100d-<version>.zip` from the [Releases](https://github.com/pumatrax/zeus-juma-pa100d/releases/latest) page.
2. Close ZeusSDR. Also close JUMA_CTRL.exe, because only one program can use the amp's COM port at a time.
3. Unzip the file into this folder:

   ```
   %APPDATA%\Zeus\features\zeus.community.jumapa100d\
   ```

   You can paste that path into the File Explorer address bar. When you're done, `plugin.json` and `Zeus.Community.JumaPa100d.dll` should be directly inside `zeus.community.jumapa100d\`, not in another subfolder. Copying the .zip file into the folder does nothing: ZeusSDR only reads the extracted files.

   Or run this in PowerShell from your Downloads folder:

   ```powershell
   Expand-Archive .\zeus.community.jumapa100d-0.1.0.zip "$env:APPDATA\Zeus\features\zeus.community.jumapa100d" -Force
   ```

4. Start ZeusSDR and open **Add Panel → Amplifiers → JUMA PA-100D**.
5. In the panel, pick your amp's COM port from the **PORT** dropdown.
6. On the amp, set band control to **manual**. Otherwise it ignores band commands from the panel.

To update, close ZeusSDR and unzip the new release over the same folder. To uninstall, delete the folder.

Source and plugin details are in [src/Zeus.Community.JumaPa100d/](src/Zeus.Community.JumaPa100d/README.md).
