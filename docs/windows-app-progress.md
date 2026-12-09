# Windows Desktop App — Progress

Development branch: `feature/windows-desktop-app`

## Implemented

- .NET 8 WPF desktop application with a compact dark UI.
- Board profiles for classic ESP32, ESP32-C3, and ESP32-S3; explicit Flash-size and partition CSV selection.
- COM-port enumeration and manual selection.
- Sketch and app-only BIN file pickers.
- Pre-build dependency preflight scans sketch source/header files for unresolved `#include` headers against the sketch, packaged libraries, and managed ESP32 Core/library directories; reports missing headers before compilation. This is a heuristic check, with the compiler remaining authoritative.
- Full sketch-directory staging, including headers, sources, and resources; the selected partition table is staged as `partitions.csv`.
- Partition validation for alignment, overlap, and Flash boundaries.
- App-only image validation for ESP image magic and OTA-slot size.
- Process runner with argument-safe invocation, output capture, and process-tree cancellation.
- Arduino CLI compile/upload and esptool flash command builders.
- Asynchronous workflows for Build & Flash, Flash BIN, and Factory Reset, with explicit destructive confirmation.
- Factory Reset availability is restricted to classic ESP32 4 MB because the current Factory CI only produces those merged images. C3/S3 reset is disabled until matching images are built.
- First-run toolchain setup UI and provisioning service:
  - Downloads Arduino CLI 1.6.0 from its official GitHub release; verifies the installed executable version and replaces mismatched/corrupt copies.
  - Verifies the archive against the published SHA-256 digest before extraction.
  - Creates an isolated Arduino CLI configuration under `%LOCALAPPDATA%\\ESP32Factory\\toolchain`.
  - Checks the managed core list before installing Arduino ESP32 Core 2.0.9, avoiding an unnecessary reinstall on subsequent runs; locates its esptool and `boot_app0.bin`.
- Build and upload commands use the managed Arduino CLI configuration when it exists.

## Not yet implemented / not yet verified

- Automatic installation of pinned Arduino libraries from GitHub. The current provisioning action installs Arduino CLI and ESP32 Core only; project-specific libraries are not downloaded yet. Existing Factory dependencies require source/version compatibility review before they can be safely moved from Arduino Library Registry archives to immutable GitHub source revisions.
- Automatic installation of pinned Arduino libraries from GitHub; dependency preflight currently reports unresolved headers but does not download or install them.
- Release packaging of the EXE, toolchain, partition CSVs, and matching Factory images.
- Settings/repair page and persistent board/layout selection.
- Detailed COM-port identification and classification of upload failures.
- Visible progress bar and cancellation control in the UI.
- Physical serial-flash validation on classic ESP32, ESP32-C3, and ESP32-S3 hardware.
- Factory images for C3 and S3.

## Safety constraints

- Existing BAT workflows and Factory images on `main` remain untouched.
- Desktop application work stays isolated on `feature/windows-desktop-app`.
- Factory Reset requires a matching image and explicit confirmation; it erases NVS and existing firmware.
- The application reports success only after the external process exits successfully.
- ElegantOTA is not injected into arbitrary user sketches. A sketch must include and initialize the OTA library itself.
