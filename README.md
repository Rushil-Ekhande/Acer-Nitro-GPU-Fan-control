# Nitro Fan Control

Windows fan and thermal control utility built specifically for Acer Nitro AN515-45.

## Published executable

`publish\NitroFanControl\NitroFanControl.exe`

## Quick start

1. Launch `NitroFanControl.exe`.
2. Approve the UAC prompt. The app is configured to require administrator rights.
3. Confirm the header shows `Acer | Nitro AN515-45` and your BIOS version.
4. Pick one of the preset buttons:
   - `Quiet`: quiet Acer thermal profile with automatic fan behavior.
   - `Balanced`: balanced Acer thermal profile with automatic fan behavior.
   - `Performance`: performance Acer thermal profile with automatic fan behavior.
   - `Max Cooling`: balanced power profile with turbo fan mode for maximum supported cooling.
   - `Restore OEM Auto`: returns the laptop to Acer automatic fan behavior.
5. Watch the live telemetry cards for CPU temperature, GPU temperature, CPU fan RPM, and GPU fan RPM.

## Safety behavior

- Writes are hard-gated to the exact model `Acer Nitro AN515-45`.
- The app uses Acer's `AcerGamingFunction` WMI methods instead of raw embedded-controller writes.
- The app polls live telemetry every 2 seconds.
- If telemetry fails repeatedly, the app triggers an emergency rollback to Acer automatic fan behavior.
- Temperatures and RPM values are range-checked before being treated as healthy.

## Notes

- The executable is self-contained and does not require a separate .NET runtime install.
- If you run the app on a different laptop model, the UI will remain read-only.
- Session logs are written to `%LOCALAPPDATA%\NitroFanControl\session.log`.