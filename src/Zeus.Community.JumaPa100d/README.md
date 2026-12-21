# JUMA PA-100D Control (ZeusSDR plugin)

Controls a JUMA PA-100D 100 W HF linear amplifier over its USB serial link.

![JUMA PA-100D panel in ZeusSDR](../../docs/panel-screenshot.png)

## Endpoints

Base path: `/api/plugins/zeus.community.jumapa100d/`

| Method | Path | Action |
| --- | --- | --- |
| GET | `status` | Decoded `=R` status (band, SWR, volts, amps, forward power, PA temp, alarms) |
| POST | `band/{1-9}` | Select band: 1=160m … 9=10m |
| POST | `gain/{1-4}` | Set gain level 1–4 |
| POST | `operate` | Operate mode (`=O`) |
| POST | `standby` | Standby (`=S`) |
| POST | `clear-alarm` | Clear alarm (`=C`) |

## Settings

- `port` (default `COM7`): serial port the amplifier is on. Pick it from the **PORT** dropdown in the panel; the choice is saved in the plugin's settings. Use **Refresh** after plugging in a USB adapter.
- **Follow ZeusSDR band** (off by default): when checked, the amp's band is set to match ZeusSDR's frequency whenever ZeusSDR changes band. Uses the `ReadRadioState` capability. Frequencies outside the amateur bands are ignored. Turn it off if the amp's own band control (FT817 or manual) should be the only source.

## Requirements

- The amplifier's band-control setting must be **manual**. It ignores band commands otherwise.
- Only one program can hold the serial port at a time. Close JUMA_CTRL.exe before using the plugin.

## Build

```powershell
dotnet build src\Zeus.Community.JumaPa100d -c Release
```

Package with `src\Zeus.Community.JumaPa100d\build-package.ps1`. Pass `-LicensePath sdk\LICENSE`, since the repository root has no LICENSE file.
