# Windows Desktop App — Progress

Development branch: `feature/windows-desktop-app`

## Milestone 1 — application foundation

Implemented:
- .NET 8 WPF desktop application project.
- Dark, compact main window with board, Flash capacity, COM port, operation cards, and log panel.
- Board catalog entries for classic ESP32, ESP32-C3, and ESP32-S3.
- Classic ESP32 4 MiB profile marked as the first supported target.
- C3 and S3 selection profiles, with flashing deliberately blocked until their partition tables and matching Factory images exist.
- COM-port enumeration and manual port selection.
- Sketch (`.ino`) and BIN file pickers.
- Core validation services for partition CSV alignment, overlap, Flash boundaries, and app-only BIN magic/slot size.
- Initial unit tests and Windows CI workflow for test/build/publish.

Not enabled yet:
- Arduino CLI / esptool provisioning and version verification.
- Actual sketch compilation and serial upload.
- App-only BIN flashing and OTA metadata handling.
- Factory Reset, full Flash erase, and board-specific Factory image matrix.
- Full bundled toolchain and release ZIP.

Safety:
- Flashing controls remain disabled until the matching operation engines and images are implemented and tested. The UI does not pretend that selecting a board profile means its flashing workflow is ready.
- Existing BAT workflows and Factory images are preserved.
