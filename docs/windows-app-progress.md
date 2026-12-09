# Windows Desktop App — Progress

Development branch: `feature/windows-desktop-app`

## Milestone 1 — application foundation

Implemented:
- .NET 8 WPF desktop application project.
- Dark main window with board, Flash capacity, COM port, operation cards, and log panel.
- Board catalog entries for classic ESP32, ESP32-C3, and ESP32-S3.
- COM-port enumeration and manual port selection.
- Sketch (`.ino`) and BIN file pickers.
- Core validation services for partition CSV alignment, overlap, Flash boundaries, and app-only BIN magic/slot size.
- Initial unit tests and Windows CI workflow for test/build/publish.
- Full sketch staging with validation and selected sketch-local `partitions.csv`.
- Safe process execution using argument lists, output capture, and process-tree cancellation.
- Arduino CLI compile/upload command builders.

## Milestone 2 — operation engine foundation

Implemented on `feature/windows-desktop-app`:
- Imported the current C3 and S3 partition CSV profiles from the repository's main branch.
- Expanded board profile resolution for ESP32, ESP32-C3, and ESP32-S3 with explicit Flash-size validation.
- Added deterministic mapping from board / Flash / layout to the exact partition CSV.
- Added esptool command builders for app-only BIN writes, full Flash erase, and merged Factory image writes.
- Added tests for board-profile mapping and esptool command construction.
- Added toolchain discovery for app-local files, a managed toolchain directory, and the system Arduino15 installation.
- Added support for passing an app-managed Arduino CLI configuration file to compile and upload commands.
- Connected the WPF operation cards to asynchronous workflows:
  - Build & Flash stages the complete sketch, validates the selected partition table, compiles with Arduino CLI, then uploads over the selected COM port.
  - Flash BIN validates ESP image magic and OTA slot size, then writes `boot_app0.bin` and the app image to the same offsets used by the BAT flasher.
  - Factory Reset requires a matching image, asks for destructive confirmation, erases Flash, then writes the merged image.
- Corrected Factory Reset availability: the current Factory CI only produces merged images for classic ESP32 4 MB. C3 and S3 reset actions remain disabled until matching chip-specific images are built and packaged.
- Operation buttons are enabled only when the required files, profile, and COM port are available. Missing toolchain/image files keep the relevant operation disabled.
- The UI displays the detected toolchain state.

## Remaining work

- Add first-run toolchain provisioning: download/verify Arduino CLI and install the pinned ESP32 Core 2.0.9 plus required libraries from verified upstream sources.
- Package app-local Arduino CLI, esptool, boot_app0, partition tables, and board-specific Factory images into a release bundle.
- Add settings / toolchain repair page and persistent board/layout selection.
- Improve COM-port identification and error classification.
- Add cancellation/progress UI and structured operation logs.
- Verify real serial flashing on classic ESP32, ESP32-C3, and ESP32-S3 hardware before marking each profile fully tested.

## Safety constraints

- Existing BAT workflows and Factory images remain untouched on `main`.
- Desktop application work stays isolated on this branch until reviewed.
- A board/Flash/layout combination must resolve to an exact CSV and matching Factory image before Factory Reset can run.
- Factory Reset erases NVS and all existing firmware; the app asks for explicit confirmation.
- The app never reports success unless the external process exits with code 0.
- Physical hardware validation is not yet complete.
