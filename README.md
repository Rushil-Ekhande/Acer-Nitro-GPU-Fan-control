# Nitro Fan Control

Windows fan and thermal control utility for Acer Nitro AN515-45 laptops.

This repository contains the WPF source for a Windows desktop utility that reads Acer gaming telemetry and applies safe preset-based fan behavior through Acer's exposed WMI control path.

## Status

- Target hardware: Acer Nitro AN515-45
- Target OS: Windows 10/11
- Runtime: .NET 8, WPF, x64
- Privilege requirement: administrator elevation for any write operation

## What it does

- Reads CPU and GPU temperatures, fan RPM, fan targets, power state, and Acer platform profile state.
- Applies preset-based cooling modes: Quiet, Balanced, Performance, Max Cooling, and OEM Auto.
- Falls back to fan-only control when BIOS firmware rejects Acer thermal profile writes.
- Rolls back to Acer automatic behavior after repeated telemetry failures.

## Safety model

- Write access is hard-gated to the exact fingerprint `Acer | Nitro AN515-45`.
- The app uses Acer `AcerGamingFunction` WMI methods rather than raw EC register writes.
- Telemetry is refreshed every 2 seconds and sanity-checked before it is treated as healthy.
- Three consecutive telemetry failures trigger an emergency rollback to OEM automatic fan behavior.
- Unsupported hardware remains read-only even if the application launches successfully.

## Requirements

- Windows 10 or Windows 11
- Administrator rights for preset application
- Acer firmware exposing the `AcerGamingFunction` WMI path
- .NET 8 SDK if you want to build from source

## Quick start

### Run a local build

1. Build or publish the application.
2. Launch the produced `NitroFanControl.exe` as administrator.
3. Confirm the header shows `Acer | Nitro AN515-45` and your BIOS version.
4. Select a preset and monitor the live telemetry cards.

### Build from source

```powershell
dotnet restore .\NitroFanControl.sln
dotnet build .\NitroFanControl.sln -c Release
```

### Publish a self-contained executable

```powershell
dotnet publish .\NitroFanControl.App\NitroFanControl.App.csproj -c Release -r win-x64
```

The publish output is generated locally and is intentionally not committed to the repository.

## Preset behavior

- Quiet: requests Acer quiet profile and automatic fan behavior when platform profiles are available.
- Balanced: requests Acer balanced profile and automatic fan behavior.
- Performance: requests Acer performance profile, or turbo fan fallback on BIOSes that reject profile changes.
- Max Cooling: requests balanced platform profile with turbo fan mode.
- OEM Auto: restores Acer automatic fan behavior.

## Logs

Session logs are written to `%LOCALAPPDATA%\NitroFanControl\session.log`.

## Repository layout

- `NitroFanControl.App/`: WPF application source
- `NitroFanControl.App/Services/`: Acer WMI access layer and activity logging
- `NitroFanControl.App/Models/`: fan preset and telemetry models
- `.github/workflows/`: GitHub Actions CI workflow

## Development notes

- This project is intentionally conservative about hardware writes.
- Changes that broaden supported models should start with detection, telemetry validation, and rollback behavior before enabling new write paths.
- Generated `bin`, `obj`, and `publish` outputs are excluded from version control.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) for contribution and testing expectations.

## Security

See [SECURITY.md](SECURITY.md) before disclosing hardware-control or firmware-interaction issues.