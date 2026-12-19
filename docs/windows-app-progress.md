# Windows Desktop App — Progress

Development branch: `feature/windows-desktop-app`

## Implemented

- .NET 8 WPF desktop application with a compact dark UI.
- Board profiles for classic ESP32, ESP32-C3, and ESP32-S3; explicit Flash-size and partition CSV selection.
- COM-port enumeration and manual selection.
- One-click device connection: esptool identifies ESP32 / ESP32-C3 / ESP32-S3 and reads Flash capacity; supported board and Flash profiles are selected automatically.
- Device identification optionally invokes Espressif `espefuse summary --format json` when `espefuse.exe` is present beside the managed esptool; this is read-only and its output is shown in the connection status/log. Missing or unsupported espefuse does not block identification. No eFuse write/burn command is exposed.
- Detection output parsing is covered by unit tests. PSRAM is deliberately not reported as detected yet; it requires a separate reliable diagnostic path.
- Built-in Serial Monitor using .NET System.IO.Ports: selectable baud rate, receive/send, LF/CRLF/no line ending, timestamps, clear and TXT log export. It runs without Arduino IDE.
- Shared board settings expose Flash capacity and Basic/Extended partition layout; the selected layout is visible to Build & Flash, Flash BIN, and Factory Reset.
- The selected profile reports the calculated OTA application-slot capacity.
- Sketch and app-only BIN file pickers.
- Pre-build dependency preflight scans sketch source/header files for unresolved `#include` headers against the sketch, packaged libraries, and managed ESP32 Core/library directories; reports missing headers before compilation. This is a heuristic check, with the compiler remaining authoritative.
- Full sketch-directory staging, including headers, sources, and resources; the selected partition table is staged as `partitions.csv`.
- Partition validation for alignment, overlap, and Flash boundaries.
- ESP32-S3 8 MiB and 16 MiB partition tables now allocate the additional Flash capacity to SPIFFS while preserving the existing Basic/Extended OTA slot sizes and reserving the final 64 KiB for coredump.
- App-only image validation for ESP image magic and OTA-slot size.
- Process runner with argument-safe invocation, output capture, and process-tree cancellation.
- Arduino CLI compile/upload and esptool flash command builders.
- Asynchronous workflows for Build & Flash, Flash BIN, and Factory Reset, with explicit destructive confirmation.
- Factory Reset uses a chip- and Flash-capacity-specific merged image. The Factory CI successfully built classic ESP32 4 MB, ESP32-C3 4 MB, and ESP32-S3 4/8/16 MB Basic/Extended images (10 matching combinations).
- First-run toolchain setup/repair UI displays the current provisioning step and detailed failure diagnostics.
- Managed toolchain discovery is isolated: when the managed Arduino CLI config is active, system-wide Arduino IDE packages are not incorrectly treated as installed in the managed data directory.
- First-run toolchain setup UI and provisioning service:
  - Downloads Arduino CLI 1.6.0 from its official GitHub release; verifies the installed executable version and replaces mismatched/corrupt copies.
  - Verifies the archive against the published SHA-256 digest before extraction.
  - Creates an isolated Arduino CLI configuration under `%LOCALAPPDATA%\\ESP32Factory\\toolchain`.
  - Checks the managed core list before installing Arduino ESP32 Core 2.0.9, avoiding an unnecessary reinstall on subsequent runs; locates its esptool and `boot_app0.bin`.
- Build and upload commands use the managed Arduino CLI configuration when it exists.
- The first-run provisioner installs the Factory's three pinned libraries directly from immutable GitHub commits into the managed Arduino CLI `libraries` directory: AsyncTCP 1.1.4 (`dvarrel/AsyncTCP`), ESPAsyncWebServer 3.1.0 (`lacamera/ESPAsyncWebServer`), and ElegantOTA 3.1.0 (`ayushsharma82/ElegantOTA`). It validates the pinned Git tree SHA, verifies every extracted file against the Git blob SHA from that tree, then checks each `library.properties` name/version and required public header before replacing the managed copy.
- The Windows workflow now calls the Factory build workflow as a reusable job, then assembles a portable ZIP containing the self-contained EXE, all matching Factory images, binary and CSV partition tables, boot_app0, checksums, and a README. The archive is uploaded as a 30-day GitHub Actions artifact.
- The portable bundle now generates a SHA-256 manifest covering every file in the bundle, including the executable and Factory assets.
- Desktop settings are persisted to `%LOCALAPPDATA%\\ESP32Factory\\settings.json`: board, Flash capacity, partition layout, last available COM port, selected sketch directory, and selected BIN path. Missing files and unsupported saved values fall back safely to defaults.
- Long-running operations are mutually exclusive and expose a Cancel control with an indeterminate activity indicator. Cancellation is propagated to esptool/Arduino CLI processes and to toolchain network downloads; Factory Reset warns in the log/status that cancellation after erase may leave Flash blank and require recovery.

## Not yet implemented / not yet verified

- The library archive itself does not have a separately published SHA-256 checksum. Integrity is instead verified file-by-file against the immutable GitHub commit tree and its Git blob object hashes before installation.
- Toolchain installation has not yet been validated on the user's Windows machine; CI only verifies compilation of the application, not the live download/install workflow.
- First end-to-end execution of the new portable ZIP on the user's Windows machine, including the first-run toolchain download/install.
- Dedicated settings/repair page; persistent core board/layout/file/port selection is implemented, but settings editing/export/import is not.
- More detailed USB-UART bridge identification and classification of upload failures.
- Automatic PSRAM detection and ESP32-S3 N16R8 build configuration.
- Determinate per-stage percentage progress for compile and flashing; the current UI shows activity state and supports cancellation.
- Physical serial-flash validation on classic ESP32, ESP32-C3, and ESP32-S3 hardware.

- Physical validation of the expanded ESP32-S3 8/16 MiB SPIFFS layouts on hardware.

## Safety constraints

- Existing BAT workflows and Factory images on `main` remain untouched.
- Desktop application work stays isolated on `feature/windows-desktop-app`.
- Factory Reset requires a matching image and explicit confirmation; it erases NVS and existing firmware.
- The application reports success only after the external process exits successfully.
- ElegantOTA is not injected into arbitrary user sketches. A sketch must include and initialize the OTA library itself.
