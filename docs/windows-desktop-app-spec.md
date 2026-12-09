# Windows Desktop Flasher — Technical Specification

## Goal

Replace the interactive BAT flasher with a native Windows desktop application in this repository. The application must retain the existing flashing workflows while providing a compact, polished UI and a reproducible, bundled toolchain.

## Target platform and stack

- Windows 10/11 x64.
- C# / .NET 8 WPF, published self-contained (the user must not install .NET).
- MVVM separation: UI, device/toolchain services, board profiles, and operation workflows.
- No Arduino IDE dependency.
- Arduino CLI is invoked programmatically/headlessly for Arduino sketch builds. esptool is invoked as a bundled tool.
- Dependencies are pinned and obtained from official upstream/GitHub release sources, not through Arduino IDE's Library Manager.

## Supported boards

1. Classic ESP32 DevKit (existing profile).
2. ESP32-C3.
3. ESP32-S3.

Board profiles own the FQBN, esptool chip identifier, upload baud, flash mode/frequency defaults, supported flash capacities, and partition table selection. Flash sizes must be explicit and validated; never silently assume a capacity.

Initial target capacities:
- Classic ESP32: preserve the existing 4 MiB profile.
- ESP32-C3: 4 MiB profile.
- ESP32-S3: 4, 8, and 16 MiB profiles.

## Operations

### 1. Build and flash an Arduino sketch (.ino)

- Select or drag-and-drop a sketch directory.
- Copy/build the complete sketch tree, including headers, source files, and assets; do not copy only the .ino file.
- Validate that the primary .ino filename matches the sketch directory name as required by Arduino CLI.
- Select board, Flash capacity, and Basic/Extended partition layout in the shared profile strip.
- Show the calculated OTA application-slot capacity for the selected Flash/layout combination.
- Use the selected board profile's FQBN and exact partition CSV.
- Display build output and progress; preserve complete logs for diagnosis.
- Upload the resulting application through the selected COM port.
- Check pinned build dependencies before starting. The Factory/OTA toolchain includes Arduino ESP32 Core 2.0.9, AsyncTCP 1.1.4, ESPAsyncWebServer 3.1.0, and ElegantOTA 3.1.0 unless a deliberate toolchain migration is approved.
- ElegantOTA must remain part of the firmware toolchain. The application must not claim it has injected OTA functionality into arbitrary sketches: project source must actually initialize ElegantOTA.

### 2. Flash an app-only firmware (.bin)

- Accept only an ESP application image (ESP image magic 0xE9); reject merged Factory images.
- Check file size against the selected OTA slot.
- Require explicit board, Flash size, and installed layout selection.
- Use the board-specific esptool chip identifier and write offsets.
- Preserve classic ESP32 bootloader offset 0x1000 and boot_app0/otadata initialization. For ESP32-C3 and ESP32-S3, use the core's board-specific bootloader offset 0x0 and validate merged images before enabling Factory Reset.

### 3. Factory Reset

- Require an explicit board and Flash size selection.
- Show a destructive-operation warning and require the user to confirm.
- Erase the full Flash and install the matching full Factory image (bootloader, partition table, boot_app0, application).
- Save the active board/layout profile locally only after a successful operation.
- Never reuse an image built for another chip family or Flash capacity.
- Factory firmware exposes ElegantOTA for uploading a project image.

## Partition layouts

- Keep the existing classic ESP32 Basic and Extended CSVs unchanged unless validation proves a required correction.
- Add board-specific CSVs for C3 and S3; each table must be checked for alignment, overlap, required NVS/otadata/OTA slots, and Flash-boundary violations.
- The UI must show the exact selected CSV and its OTA slot capacity.
- Never silently fall back to the classic ESP32 CSV.
- Factory binaries must be built from the same CSV selected by the profile.

## Device and connection handling

- Enumerate COM ports and refresh automatically.
- Show USB device description when available, selected port, and connection state.
- Allow manual COM-port selection.
- Explain BOOT/RESET recovery steps when upload fails; do not repeatedly reset a device without user consent.
- Distinguish no-port, port-busy, bootloader-timeout, and transfer errors in the UI.

## Bundled toolchain and distribution

- Publish a self-contained x64 Windows application; no Python, Arduino IDE, or separately installed .NET runtime.
- Bundle the application runtime and a version manifest.
- Bundle or provision the pinned Arduino CLI, ESP32 core, esptool, and required libraries in an application-managed toolchain directory.
- First launch may download missing toolchain components from official sources with progress and SHA-256 verification; after provisioning, builds should work without Arduino IDE.
- Keep the application binary and toolchain cache separate so app updates do not unnecessarily redownload the ESP32 core.
- Provide a single downloadable release archive containing the EXE, required runtime files, and a clear README. Avoid promising a literally single-file EXE if the ESP32 toolchain is distributed alongside it.

## UI

- One main window with three clear operation cards/actions: Build & Flash, Flash BIN, Factory Reset.
- A compact device/profile strip: board, Flash capacity (MB), partition layout, COM port, and calculated OTA slot capacity.
- Progress indicator, live log panel, and clear success/failure state.
- Settings/Toolchain page showing installed versions and a repair/update action.
- No console window for normal use; detailed logs remain accessible.

## Safety and correctness

- Validate all inputs before erase/write.
- Destructive operations require confirmation.
- Keep exact command lines and tool output in logs.
- Do not report success until the subprocess exits successfully and the expected output/transfer result is verified.
- Never auto-select a partition layout based on a PC-side setting without showing it to the user; the application cannot infer the installed partition table from a generic serial connection.

## Acceptance criteria

1. The application starts on a clean Windows 10/11 x64 machine without an installed .NET runtime or Arduino IDE.
2. It can provision the pinned toolchain and verify checksums.
3. It detects and lets the user select COM ports, with manual override.
4. It builds and flashes a complete sketch directory (including local .h/.cpp files) for each enabled board profile.
5. It rejects missing/invalid partition tables before compilation.
6. It flashes valid app-only BIN files only when board/layout/slot constraints pass.
7. It performs Factory Reset only with a matching Factory image and explicit destructive confirmation.
8. ElegantOTA remains included in the Factory firmware and the pinned project build dependencies.
9. Automated tests validate partition CSVs, board profile mappings, image magic/size checks, and command construction.
10. A Windows CI workflow produces a downloadable release artifact.
