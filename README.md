# Wujie 14X Battery Control

English · [简体中文](README.zh-CN.md)

A standalone Windows x64 charge-limit utility with a GUI and CLI for the Mechrevo Wujie 14X AMD (WUJIE14XA, Ryzen 7 8845HS). It reuses the existing Mechrevo OEM ACPI driver.

The Windows charge-limit fix is based on w568w’s original Wujie 14XA workaround. Minortex’s EC research and charge-limit documentation helped cross-check the firmware behavior. [Original fix](https://gist.github.com/w568w/957976b59906e0ce5d6c13ad342e1593) · [Credits and licenses](THIRD-PARTY-NOTICES.md)

**Required firmware:** EC **2.12** with BIOS **`N.1.14MRO50`** on the WUJIE14XA with the WUJIE14-GX4HRXL board and Ryzen 7 8845HS. The app checks the installed EC version through Windows SMBIOS and refuses all EC reads and writes when the profile differs or the version cannot be read. [EC compatibility](COMPATIBILITY.md)

## Download and run

Download the Windows x64 installer ZIP from [GitHub Releases](https://github.com/lronkitty/wujie14x-battery-control/releases/latest). Extract it, verify the package if desired, and run Setup. The app requires the [.NET 10 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0#runtime-desktop) and the driver installed by Mechrevo Control Center. [Installation guide](installer/INSTALL.md)

On first launch, the app checks your Windows display language preferences in order and picks the first supported language. It supports English and Simplified Chinese and defaults to English if neither matches. The app saves the result and uses your saved choice at later launches. Use **Language** in the GUI to change it.

The GUI shows the charge level, charging state, EC version, and current limit. Select 60%, 70%, 80%, 90%, or 100%, or enter a custom value from 1% to 100%. The app previews EC changes and saves a snapshot before accepting your confirmation. The 100% option and **Disable limit** allow ordinary full charging. **Restore factory settings** also verifies the observable factory gate and mode from the target machine's baseline.

Tray mode and one-shot sign-in auto-apply are off by default. When enabled, sign-in checks the EC once and skips a write if the setting is still in place. A closed gate requires the interactive fix. The hardware trial kept its 90% limit across a charger reconnect, Modern Standby, and Windows restart with auto-apply off.

## CLI

From the folder containing the executables, use PowerShell.

```powershell
.\wujie14x-battery-cli.exe status
.\wujie14x-battery-cli.exe status --json
.\wujie14x-battery-cli.exe language en
.\wujie14x-battery-cli.exe --lang zh-CN status
.\wujie14x-battery-cli.exe plan set 80
.\wujie14x-battery-cli.exe apply <snapshot-id>
.\wujie14x-battery-cli.exe plan disable
.\wujie14x-battery-cli.exe plan factory
.\wujie14x-battery-cli.exe plan recover
```

A `plan` command reads the EC and saves a snapshot without writing to the EC. The ID expires after 15 minutes or when you make another preview. Apply only after reviewing the preview. The CLI and GUI share the saved language, while `--lang` changes it for one invocation. The JSON property names stay the same in both languages.

## Companion fan-curve tool

Use **Wujie 14X Fan Curves** to view both fan speeds and edit the fan curves on supported hardware. That project documents its own firmware requirements and supplies the C# `OemEc` transport adapted here. [Wujie 14X Fan Curves](https://github.com/lronkitty/wujie14x-fan-curves) · [C# EC transport](https://github.com/lronkitty/wujie14x-fan-curves/blob/f532cc714af3e1987d181b90214eda73fce172f5/src/Mechrevo14x.CurveControl/Hardware.cs#L154)

## Compatibility and recovery

The GUI keeps showing Windows battery information when the EC is blocked. CLI `status` reports the detected and required firmware and returns exit code 1. The same firmware gate applies to setting, disabling, restoring, and applying a limit at sign-in. An OEM-driver fingerprint check also runs before EC access. Writes require stable AC power, at least 10% charge, and consistent Windows and EC battery readings.

The app keeps its write and recovery snapshots under `%LOCALAPPDATA%\wujie14x-battery-control`. For an interrupted transaction, reconnect AC and select **Recover interrupted change** or run `plan recover`. Review the snapshot before confirming. The recovery record is specific to the machine and firmware. Recovery stops if another program changed the EC beyond the recorded states.

The 90% hardware trial stopped charging from 24.04 W to 0 W at 96% battery. Charging below the threshold and factory restoration were not exercised during that trial. [Hardware test report](TEST-REPORT.md) · [Register map](REGISTER-MAP.md) · [EC compatibility](COMPATIBILITY.md)

## Build

Use the .NET 10 SDK on Windows. The installer additionally uses Inno Setup 6.5 or newer.

```powershell
.\build.ps1
.\build-installer.ps1 -InnoSetup 'C:\path\to\ISCC.exe'
```

The first script builds the GUI, CLI, and checksums under `dist`. The second produces a signed installer ZIP and ZIP checksum under `dist\release-v<version>`. Run `tests/firmware-gate.ps1` after building to check the firmware gate without accessing the EC. [License](LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.md)
