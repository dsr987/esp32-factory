# Windows multi-board flasher

The distribution folder contains the Windows BAT flasher, Arduino CLI (optional), boot_app0.bin, board-specific Factory images and partition tables.

## Supported profiles

| Board family | Flash profiles | Factory image names |
|---|---|---|
| Classic ESP32 / DevKit | 4 MB | factory-basic.bin, factory-extended.bin |
| ESP32-C3 | 4 MB | factory-esp32c3-basic.bin, factory-esp32c3-extended.bin |
| ESP32-S3 | 4 / 8 / 16 MB | factory-esp32s3-basic.bin, factory-esp32s3-extended.bin |

The S3 4/8/16 MB profiles use the same Basic/Extended partition geometry as the 4 MB table. The remaining physical flash space is currently unused; this preserves the OTA slot sizes expected by the existing flasher and keeps app-only BIN compatibility predictable. The Factory image is built for a 16 MB S3 profile and written with flash-size detection.

Classic ESP32 and ESP32-C3 currently have 4 MB profiles only. Do not select a larger flash size for those targets.

## Factory reset

1. Select the active board and physical Flash size in menu option 6.
2. Select 3. Factory Reset.
3. Choose Basic or Extended.
4. Confirm by typing ERASE.

Factory Reset erases the entire Flash and writes a merged image containing the target bootloader, partition table, OTA metadata initializer and ElegantOTA Factory application. It is intended for blank or recoverable devices, including devices with no valid application or partition table.

Basic provides two 1.25 MiB OTA slots. Extended provides two 1.875 MiB OTA slots. The selected layout must also be used when compiling project firmware.

## Factory Wi-Fi and OTA

After a successful reset:

- Wi-Fi SSID: ESP32
- Wi-Fi password: 12345678
- OTA URL: http://192.168.4.1/update
- OTA username: admin
- OTA password: admin

Connect to the access point and upload the app-only BIN for the selected chip and layout. The OTA upload replaces the temporary Factory application.

## Build dependencies

The BAT uses Arduino ESP32 Core 2.0.9 and checks the Factory dependencies when compiling .ino projects:

- AsyncTCP 1.1.4
- ESPAsyncWebServer 3.1.0
- ElegantOTA 3.1.0

The Factory firmware is compiled with async-webserver integration enabled. A user project may require additional libraries that are not installed automatically.

## Important

- A Factory image is chip-specific. Never flash an ESP32 image to a C3/S3 or vice versa.
- The active board and Flash size are PC-side selections, not values read from the chip.
- Basic and Extended partition maps are not interchangeable without a Factory Reset and recompilation.
- Factory Reset permanently erases NVS and Preferences.
- S3 images use a shared partition map with OTA slots sized for the current flasher. Larger physical flash capacity is not yet allocated to larger application slots.
