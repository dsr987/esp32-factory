@echo off
setlocal EnableExtensions EnableDelayedExpansion
title ESP32 Auto-Flasher
set "RESULT=1"

:MENU
set "RESULT=1"
echo ====================================================
echo              ESP32 AUTO-FLASHER
echo ====================================================
call :LOAD_BOARD
echo Active board: !BOARD_NAME! / Flash !FLASH_SIZE!
echo.
echo  1. Flash project (.ino)
echo  2. Flash firmware (.bin)
echo  3. Factory Reset
echo  4. Exit
echo  5. Select/change active layout
echo  6. Select/change active board
echo  R. Restart menu
echo.
set "ACTION="
set /p ACTION="Select option: "

if "%ACTION%"=="1" goto FLASH_INO
if "%ACTION%"=="2" goto FLASH_BIN
if "%ACTION%"=="3" goto FACTORY_RESET
if "%ACTION%"=="4" exit /b 0
if /I "%ACTION%"=="5" goto CHANGE_LAYOUT
if "%ACTION%"=="6" goto CHANGE_BOARD
if /I "%ACTION%"=="R" goto MENU

echo.
echo [ERROR] Invalid menu option.
goto DONE


:CHECK_CLI
set "CLI=%~dp0arduino-cli.exe"
set "CLI_CONFIG_ARGS="

if not exist "%CLI%" if defined LOCALAPPDATA if exist "%LOCALAPPDATA%\LegoTechnicESP32\arduino-cli.exe" set "CLI=%LOCALAPPDATA%\LegoTechnicESP32\arduino-cli.exe"

if defined LOCALAPPDATA if exist "%LOCALAPPDATA%\LegoTechnicESP32\arduino-cli.yaml" set CLI_CONFIG_ARGS=--config-file "%LOCALAPPDATA%\LegoTechnicESP32\arduino-cli.yaml"

if not exist "%CLI%" (
    echo.
    echo [MISSING] Arduino CLI is not installed.
    choice /C YN /N /M "Download and install Arduino CLI now? [Y/N]: "
    if errorlevel 2 exit /b 1

    set "ESP32_CLI_HOME=%LOCALAPPDATA%\LegoTechnicESP32"
    if not exist "!ESP32_CLI_HOME!" mkdir "!ESP32_CLI_HOME!"

    echo Downloading Arduino CLI...

    powershell -NoProfile -ExecutionPolicy Bypass -Command "$ErrorActionPreference='Stop'; $zip=Join-Path $env:TEMP 'arduino-cli-windows.zip'; Invoke-WebRequest -UseBasicParsing 'https://downloads.arduino.cc/arduino-cli/arduino-cli_latest_Windows_64bit.zip' -OutFile $zip; Expand-Archive -LiteralPath $zip -DestinationPath $env:ESP32_CLI_HOME -Force; Remove-Item $zip -Force"

    if errorlevel 1 (
        echo [ERROR] Arduino CLI download or extraction failed.
        exit /b 1
    )

    set "CLI=!ESP32_CLI_HOME!\arduino-cli.exe"

    if not exist "!CLI!" (
        echo [ERROR] arduino-cli.exe was not found after extraction.
        exit /b 1
    )

    "!CLI!" config init --overwrite --dest-dir "!ESP32_CLI_HOME!" >nul

    if errorlevel 1 (
        echo [ERROR] Failed to create Arduino CLI configuration.
        exit /b 1
    )

    set CLI_CONFIG_ARGS=--config-file "!ESP32_CLI_HOME!\arduino-cli.yaml"
)

if not exist "%CLI%" (
    echo [ERROR] Arduino CLI executable was not found.
    exit /b 1
)

exit /b 0


:CHECK_DEPENDENCIES
set "NEED_CORE=0"
set "NEED_ASYNCTCP=0"
set "NEED_WEBSERVER=0"
set "NEED_ELEGANTOTA=0"
set "CHECK_TEMP=%temp%\esp32-cli-check"

"%CLI%" !CLI_CONFIG_ARGS! core list > "!CHECK_TEMP!-core.txt" 2>nul

for /f "tokens=1,2" %%A in ('findstr /I /B /C:"esp32:esp32 " "!CHECK_TEMP!-core.txt"') do (
    if "%%B"=="2.0.9" set "NEED_CORE=0"
)

set "NEED_CORE=1"

for /f "tokens=1,2" %%A in ('findstr /I /B /C:"esp32:esp32 " "!CHECK_TEMP!-core.txt"') do (
    if "%%B"=="2.0.9" set "NEED_CORE=0"
)

if "!CHECK_LIBS!"=="1" (
    "%CLI%" !CLI_CONFIG_ARGS! lib list > "!CHECK_TEMP!-libs.txt" 2>nul

    set "NEED_ASYNCTCP=1"
    set "NEED_WEBSERVER=1"
    set "NEED_ELEGANTOTA=1"

    for /f "tokens=1,2" %%A in ('findstr /I /B /C:"AsyncTCP " "!CHECK_TEMP!-libs.txt"') do (
        if "%%B"=="1.1.4" set "NEED_ASYNCTCP=0"
    )

    for /f "tokens=1,2" %%A in ('findstr /I /B /C:"ESPAsyncWebServer " "!CHECK_TEMP!-libs.txt"') do (
        if "%%B"=="3.1.0" set "NEED_WEBSERVER=0"
    )

    for /f "tokens=1,2" %%A in ('findstr /I /B /C:"ElegantOTA " "!CHECK_TEMP!-libs.txt"') do (
        if "%%B"=="3.1.0" set "NEED_ELEGANTOTA=0"
    )
)

if "!NEED_CORE!"=="1" (
    echo.
    echo [MISSING] Arduino ESP32 Core 2.0.9 is not installed.
    choice /C YN /N /M "Install Arduino ESP32 Core 2.0.9 using Arduino CLI? [Y/N]: "
    if errorlevel 2 exit /b 1

    "%CLI%" !CLI_CONFIG_ARGS! config dump > "!CHECK_TEMP!-config.txt" 2>nul

    findstr /I /C:"https://raw.githubusercontent.com/espressif/arduino-esp32/gh-pages/package_esp32_index.json" "!CHECK_TEMP!-config.txt" >nul

    if errorlevel 1 (
        "%CLI%" !CLI_CONFIG_ARGS! config add board_manager.additional_urls https://raw.githubusercontent.com/espressif/arduino-esp32/gh-pages/package_esp32_index.json
        if errorlevel 1 goto DEPENDENCIES_FAILED
    )

    echo Installing Arduino ESP32 Core 2.0.9...

    "%CLI%" !CLI_CONFIG_ARGS! core update-index
    if errorlevel 1 goto DEPENDENCIES_FAILED

    "%CLI%" !CLI_CONFIG_ARGS! core install esp32:esp32@2.0.9
    if errorlevel 1 goto DEPENDENCIES_FAILED
)

if "!CHECK_LIBS!"=="1" (
    if "!NEED_ASYNCTCP!"=="1" (
        echo.
        echo [MISSING] AsyncTCP 1.1.4
        echo GitHub: https://github.com/ESP32Async/AsyncTCP
    )

    if "!NEED_WEBSERVER!"=="1" (
        echo.
        echo [MISSING] ESPAsyncWebServer 3.1.0
        echo GitHub: https://github.com/ESP32Async/ESPAsyncWebServer
    )

    if "!NEED_ELEGANTOTA!"=="1" (
        echo.
        echo [MISSING] ElegantOTA 3.1.0
        echo GitHub: https://github.com/ayushsharma82/ElegantOTA
    )

    if "!NEED_ASYNCTCP!"=="1" goto DEPENDENCIES_MISSING
    if "!NEED_WEBSERVER!"=="1" goto DEPENDENCIES_MISSING
    if "!NEED_ELEGANTOTA!"=="1" goto DEPENDENCIES_MISSING
)

echo.
echo [OK] All required dependencies are installed.

del "!CHECK_TEMP!-*.txt" >nul 2>&1
exit /b 0


:DEPENDENCIES_MISSING
echo.
echo [ERROR] Required libraries are missing or have incorrect versions.
echo.
echo Download the required libraries from GitHub.
echo Extract them into:
echo Documents\Arduino\libraries\
echo.
echo Do not install them through Arduino Library Manager.
del "!CHECK_TEMP!-*.txt" >nul 2>&1
exit /b 1


:DEPENDENCIES_FAILED
echo [ERROR] Arduino ESP32 Core installation failed.
del "!CHECK_TEMP!-*.txt" >nul 2>&1
exit /b 1


:CHECK_PORT
echo.
echo [1/3] Searching for connected ESP32 COM port...

"%CLI%" !CLI_CONFIG_ARGS! board list > "%temp%\esp32-boards.txt" 2>nul

set "COM_PORT="

for /f "tokens=1" %%A in ('type "%temp%\esp32-boards.txt" ^| findstr /I "COM"') do (
    if not defined COM_PORT set "COM_PORT=%%A"
)

del "%temp%\esp32-boards.txt" >nul 2>&1

if not defined COM_PORT (
    echo [WARNING] Port was not detected automatically.
    set /p COM_PORT="Enter COM port manually (e.g. COM3): "
) else (
    echo [OK] Found port: !COM_PORT!
)

if not defined COM_PORT exit /b 1

exit /b 0


:CHECK_ESPTOOL
set "ESPTOOL="

if defined LOCALAPPDATA (
    for /d %%D in ("%LOCALAPPDATA%\Arduino15\packages\esp32\tools\esptool_py\*") do (
        if exist "%%~fD\esptool.exe" set "ESPTOOL=%%~fD\esptool.exe"
    )

    for /d %%D in ("%LOCALAPPDATA%\LegoTechnicESP32\data\packages\esp32\tools\esptool_py\*") do (
        if exist "%%~fD\esptool.exe" set "ESPTOOL=%%~fD\esptool.exe"
    )
)

if not defined ESPTOOL if exist "%~dp0esptool-windows-amd64\esptool.exe" set "ESPTOOL=%~dp0esptool-windows-amd64\esptool.exe"

if not defined ESPTOOL if exist "%~dp0esptool.exe" set "ESPTOOL=%~dp0esptool.exe"

if not defined ESPTOOL (
    echo [ERROR] esptool.exe not found in the Arduino ESP32 core installation.
    echo Install ESP32 Arduino Core 2.0.9 using Arduino CLI first.
    exit /b 1
)

exit /b 0


:SELECT_BOARD
echo.
echo Select ESP32 board:
echo  1. ESP32 DevKit (classic ESP32)
echo  2. ESP32-C3
echo  3. ESP32-S3
echo  0. Cancel
echo.

set "BOARD_CHOICE="
set /p BOARD_CHOICE="Select board: "

if "!BOARD_CHOICE!"=="1" (
    set "BOARD=esp32"
) else if "!BOARD_CHOICE!"=="2" (
    set "BOARD=esp32c3"
) else if "!BOARD_CHOICE!"=="3" (
    set "BOARD=esp32s3"
) else (
    echo [INFO] Board selection cancelled.
    exit /b 1
)

echo.
echo Select physical Flash size:
echo  1. 4 MB
echo  2. 8 MB
echo  3. 16 MB
echo.

set "FLASH_CHOICE="
set /p FLASH_CHOICE="Select Flash size: "

if "!FLASH_CHOICE!"=="1" (
    set "FLASH_SIZE=4M"
) else if "!FLASH_CHOICE!"=="2" (
    set "FLASH_SIZE=8M"
) else if "!FLASH_CHOICE!"=="3" (
    set "FLASH_SIZE=16M"
) else (
    echo [ERROR] Invalid Flash size.
    exit /b 1
)

if /I "!BOARD!"=="esp32" if not "!FLASH_SIZE!"=="4M" (
    echo [ERROR] Classic ESP32 tables are currently provided only for 4 MB.
    exit /b 1
)

if /I "!BOARD!"=="esp32c3" if not "!FLASH_SIZE!"=="4M" (
    echo [ERROR] ESP32-C3 tables are currently provided only for 4 MB.
    exit /b 1
)

>"%~dp0active_board.txt" echo !BOARD!
>"%~dp0active_flash_size.txt" echo !FLASH_SIZE!

call :APPLY_BOARD_PROFILE

echo [OK] Active board saved: !BOARD_NAME!, Flash !FLASH_SIZE!.

exit /b 0


:LOAD_BOARD
set "BOARD=esp32"
set "FLASH_SIZE=4M"

if exist "%~dp0active_board.txt" set /p BOARD=<"%~dp0active_board.txt"
if exist "%~dp0active_flash_size.txt" set /p FLASH_SIZE=<"%~dp0active_flash_size.txt"

if /I not "!BOARD!"=="esp32" if /I not "!BOARD!"=="esp32c3" if /I not "!BOARD!"=="esp32s3" set "BOARD=esp32"

if /I not "!FLASH_SIZE!"=="4M" if /I not "!FLASH_SIZE!"=="8M" if /I not "!FLASH_SIZE!"=="16M" set "FLASH_SIZE=4M"

if /I "!BOARD!"=="esp32" if not "!FLASH_SIZE!"=="4M" set "FLASH_SIZE=4M"
if /I "!BOARD!"=="esp32c3" if not "!FLASH_SIZE!"=="4M" set "FLASH_SIZE=4M"

call :APPLY_BOARD_PROFILE

exit /b 0


:APPLY_BOARD_PROFILE
if /I "!BOARD!"=="esp32c3" (
    set "BOARD_NAME=ESP32-C3"
    set "CHIP=esp32c3"
    set "FQBN=esp32:esp32:esp32c3"
) else if /I "!BOARD!"=="esp32s3" (
    set "BOARD_NAME=ESP32-S3"
    set "CHIP=esp32s3"
    set "FQBN=esp32:esp32:esp32s3"
) else (
    set "BOARD=esp32"
    set "BOARD_NAME=ESP32 DevKit"
    set "CHIP=esp32"
    set "FQBN=esp32:esp32:esp32"
)

exit /b 0


:CHANGE_BOARD
call :SELECT_BOARD
if errorlevel 1 goto DONE

set "RESULT=0"
goto DONE


:SELECT_LAYOUT
echo.
echo Select installed partition layout:
echo.
echo  1. Basic    (2 x 1.25 MiB OTA)
echo  2. Extended (2 x 1.875 MiB OTA)
echo  0. Cancel
echo.

set "LAYOUT_CHOICE="
set /p LAYOUT_CHOICE="Select layout: "

if "!LAYOUT_CHOICE!"=="1" (
    set "LAYOUT=basic"
) else if "!LAYOUT_CHOICE!"=="2" (
    set "LAYOUT=extended"
) else (
    echo [INFO] Layout selection cancelled.
    exit /b 1
)

>"%~dp0active_layout.txt" echo !LAYOUT!

echo [OK] Active layout saved as !LAYOUT!.

exit /b 0


:LOAD_LAYOUT
set "LAYOUT="

if exist "%~dp0active_layout.txt" set /p LAYOUT=<"%~dp0active_layout.txt"

if /I not "!LAYOUT!"=="basic" if /I not "!LAYOUT!"=="extended" set "LAYOUT="

if not defined LAYOUT (
    echo [INFO] No valid active_layout.txt was found.
    call :SELECT_LAYOUT
    if errorlevel 1 exit /b 1
)

if /I "!LAYOUT!"=="basic" (
    set "SLOT_SIZE=1310720"
    set "PARTITION_FILE=basic"
) else (
    set "SLOT_SIZE=1966080"
    set "PARTITION_FILE=extended"
)

if /I "!BOARD!"=="esp32" (
    set "PARTITION_CSV=%~dp0partitions\!PARTITION_FILE!.csv"
) else if /I "!BOARD!"=="esp32c3" (
    set "PARTITION_CSV=%~dp0partitions\!PARTITION_FILE!-esp32c3-4mb.csv"
) else if /I "!BOARD!"=="esp32s3" (
    if "!FLASH_SIZE!"=="4M" set "PARTITION_CSV=%~dp0partitions\!PARTITION_FILE!-esp32s3-4mb.csv"
    if "!FLASH_SIZE!"=="8M" set "PARTITION_CSV=%~dp0partitions\!PARTITION_FILE!-esp32s3-8mb.csv"
    if "!FLASH_SIZE!"=="16M" set "PARTITION_CSV=%~dp0partitions\!PARTITION_FILE!-esp32s3-16mb.csv"
) else (
    echo [ERROR] Unknown board profile: !BOARD!
    exit /b 1
)

if not exist "!PARTITION_CSV!" (
    echo.
    echo [ERROR] Partition CSV not found.
    echo Board: !BOARD_NAME!
    echo Flash: !FLASH_SIZE!
    echo Layout: !LAYOUT!
    echo Expected file:
    echo !PARTITION_CSV!
    exit /b 1
)

echo.
echo [OK] Selected partition table:
echo !PARTITION_CSV!

exit /b 0


:CHANGE_LAYOUT
call :SELECT_LAYOUT
if errorlevel 1 goto DONE

set "RESULT=0"
goto DONE


:FLASH_INO
call :CHECK_CLI
if errorlevel 1 goto FAILED

set "CHECK_LIBS=1"
call :CHECK_DEPENDENCIES
if errorlevel 1 goto FAILED

call :LOAD_BOARD
call :LOAD_LAYOUT
if errorlevel 1 goto FAILED

echo.
set "SKETCH_DIR="
set /p SKETCH_DIR="Drag and drop sketch folder here: "
set "SKETCH_DIR=!SKETCH_DIR:"=!"

if not defined SKETCH_DIR goto FAILED

if not exist "!SKETCH_DIR!\." (
    echo [ERROR] Sketch folder does not exist.
    goto FAILED
)

call :CHECK_PORT
if errorlevel 1 goto FAILED

for %%I in ("!SKETCH_DIR!") do set "SKETCH_NAME=%%~nxI"

set "TEMP_SKETCH=%temp%\esp32-factory-sketch\!SKETCH_NAME!"
set "BUILD_DIR=%temp%\esp32-factory-build"

if exist "%TEMP_SKETCH%" rmdir /s /q "%TEMP_SKETCH%"
if exist "%BUILD_DIR%" rmdir /s /q "%BUILD_DIR%"

mkdir "%TEMP_SKETCH%" >nul 2>&1

if not exist "%TEMP_SKETCH%" (
    echo [ERROR] Cannot create temporary sketch folder.
    goto FAILED
)

echo.
echo [INFO] Copying complete sketch folder...

xcopy "!SKETCH_DIR!\*" "%TEMP_SKETCH%\" /E /I /H /Y

if errorlevel 2 (
    echo [ERROR] Failed to copy sketch folder.
    goto FAILED
)

echo [OK] Sketch files copied.

if not exist "!PARTITION_CSV!" (
    echo [ERROR] Selected partition CSV does not exist.
    goto FAILED
)

echo.
echo [INFO] Installing selected partition table into sketch...

copy /Y "!PARTITION_CSV!" "%TEMP_SKETCH%\partitions.csv" >nul

if errorlevel 1 (
    echo [ERROR] Failed to copy partition CSV.
    goto FAILED
)

fc /B "!PARTITION_CSV!" "%TEMP_SKETCH%\partitions.csv" >nul

if errorlevel 1 (
    echo [ERROR] Partition CSV verification failed.
    goto FAILED
)

echo [OK] Partition CSV copied and verified.
echo [INFO] The compiler will use the partitions.csv from the sketch folder.

echo.
echo [2/3] Compiling !BOARD_NAME! with !LAYOUT! layout...

echo.
echo [INFO] FQBN: !FQBN!
echo [INFO] Flash: !FLASH_SIZE!
echo [INFO] Partition: !PARTITION_CSV!

"%CLI%" !CLI_CONFIG_ARGS! compile --fqbn "!FQBN!:FlashSize=!FLASH_SIZE!" --build-property compiler.cpp.extra_flags="-DELEGANTOTA_USE_ASYNC_WEBSERVER=1" --build-path "%BUILD_DIR%" "%TEMP_SKETCH%"

if errorlevel 1 (
    echo.
    echo [ERROR] Compilation failed.

    if exist "%BUILD_DIR%\partitions.csv" (
        echo.
        echo [DIAGNOSTIC] Partition CSV used in build directory:
        type "%BUILD_DIR%\partitions.csv"
    ) else (
        echo [DIAGNOSTIC] No partitions.csv was created in build directory.
    )

    goto FAILED
)

echo.
echo [3/3] Uploading firmware to !COM_PORT!...

"%CLI%" !CLI_CONFIG_ARGS! upload --input-dir "%BUILD_DIR%" -p !COM_PORT! --fqbn "!FQBN!:FlashSize=!FLASH_SIZE!" "%TEMP_SKETCH%"

if errorlevel 1 (
    echo [ERROR] Upload failed. Try holding the BOOT button.
    goto FAILED
)

echo.
echo [SUCCESS] Firmware uploaded to !BOARD_NAME! using !LAYOUT! layout.
echo [INFO] Sketch was compiled with ElegantOTA async-webserver integration enabled.

set "RESULT=0"
goto DONE


:FLASH_BIN
call :CHECK_CLI
if errorlevel 1 goto FAILED

set "CHECK_LIBS=0"
call :CHECK_DEPENDENCIES
if errorlevel 1 goto FAILED

call :LOAD_BOARD
call :LOAD_LAYOUT
if errorlevel 1 goto FAILED

call :CHECK_ESPTOOL
if errorlevel 1 goto FAILED

if not exist "%~dp0boot_app0.bin" (
    echo [ERROR] boot_app0.bin is missing next to this BAT file.
    goto FAILED
)

echo.
set "BIN_FILE="
set "BIN_MAGIC="

set /p BIN_FILE="Drag and drop app-only .bin file here: "
set "BIN_FILE=!BIN_FILE:"=!"

if not exist "!BIN_FILE!" (
    echo [ERROR] BIN file does not exist.
    goto FAILED
)

for %%I in ("!BIN_FILE!") do set "BIN_SIZE=%%~zI"

for /f "usebackq delims=" %%A in (`powershell -NoProfile -Command "$b = Get-Content -LiteralPath '!BIN_FILE!' -Encoding Byte -TotalCount 1; if ($b.Length -gt 0) { '{0:X2}' -f $b[0] }"`) do set "BIN_MAGIC=%%A"

if /I not "!BIN_MAGIC!"=="E9" (
    echo [ERROR] This does not look like an app-only ESP32 firmware BIN.
    echo Do not select a merged Factory image here.
    goto FAILED
)

if !BIN_SIZE! GTR !SLOT_SIZE! (
    echo [ERROR] BIN is !BIN_SIZE! bytes, larger than !LAYOUT! OTA slot !SLOT_SIZE! bytes.
    goto FAILED
)

call :CHECK_PORT
if errorlevel 1 goto FAILED

echo.
echo [WARNING] This writes the app to OTA slot 0 and resets OTA selection.
echo Target: !BOARD_NAME!, Flash !FLASH_SIZE!, layout !LAYOUT!.
echo The BIN must target !CHIP!, match the selected partition layout,
echo and include ElegantOTA 3.1.0 with async-webserver integration.

"%ESPTOOL%" --chip !CHIP! --port !COM_PORT! --baud 460800 --after hard_reset write_flash --flash_mode dio --flash_freq 40m --flash_size detect 0xE000 "%~dp0boot_app0.bin" 0x10000 "!BIN_FILE!"

if errorlevel 1 (
    echo [ERROR] BIN upload failed.
    goto FAILED
)

echo.
echo [SUCCESS] BIN uploaded to !BOARD_NAME!.

set "RESULT=0"
goto DONE


:FACTORY_RESET
call :CHECK_CLI
if errorlevel 1 goto FAILED

set "CHECK_LIBS=0"
call :CHECK_DEPENDENCIES
if errorlevel 1 goto FAILED

call :LOAD_BOARD
call :CHECK_ESPTOOL
if errorlevel 1 goto FAILED

echo.
echo Select partition layout:
echo  1. Basic    (2 x 1.25 MiB OTA)
echo  2. Extended (2 x 1.875 MiB OTA)
echo.

set "LAYOUT_CHOICE="
set /p LAYOUT_CHOICE="Select layout: "

if "!LAYOUT_CHOICE!"=="1" (
    set "LAYOUT=basic"
    if /I "!BOARD!"=="esp32" (
        set "FACTORY_IMAGE=%~dp0factory-basic.bin"
    ) else (
        set "FACTORY_IMAGE=%~dp0factory-!BOARD!-basic.bin"
    )
) else if "!LAYOUT_CHOICE!"=="2" (
    set "LAYOUT=extended"
    if /I "!BOARD!"=="esp32" (
        set "FACTORY_IMAGE=%~dp0factory-extended.bin"
    ) else (
        set "FACTORY_IMAGE=%~dp0factory-!BOARD!-extended.bin"
    )
) else (
    echo [ERROR] Invalid layout option.
    goto FAILED
)

if not exist "!FACTORY_IMAGE!" (
    echo [ERROR] Factory image not found:
    echo !FACTORY_IMAGE!
    goto FAILED
)

call :CHECK_PORT
if errorlevel 1 goto FAILED

echo.
echo [WARNING] FACTORY RESET WILL ERASE ALL FLASH DATA.
echo Target: !BOARD_NAME!, Flash !FLASH_SIZE!.
echo Preferences, NVS settings and existing firmware will be deleted.
echo The selected layout will be installed: !LAYOUT!.
echo Factory image must target !CHIP! and contain firmware with ElegantOTA.

set "CONFIRM="
set /p CONFIRM="Type ERASE to continue: "

if not "!CONFIRM!"=="ERASE" (
    echo Cancelled.
    goto DONE
)

echo.
echo [2/3] Erasing flash...

"%ESPTOOL%" --chip !CHIP! --port !COM_PORT! --baud 460800 erase_flash

if errorlevel 1 (
    echo [ERROR] Flash erase failed.
    goto FAILED
)

echo.
echo [3/3] Writing full Factory image...

"%ESPTOOL%" --chip !CHIP! --port !COM_PORT! --baud 460800 --after hard_reset write_flash --flash_mode dio --flash_freq 40m --flash_size detect 0x0 "!FACTORY_IMAGE!"

if errorlevel 1 (
    echo [ERROR] Factory image upload failed.
    goto FAILED
)

>"%~dp0active_layout.txt" echo !LAYOUT!

echo.
echo [SUCCESS] Factory installed on !BOARD_NAME!.
echo Active layout saved as !LAYOUT!.
echo Connect to Wi-Fi ESP32 and open http://192.168.4.1/update

set "RESULT=0"
goto DONE


:FAILED
echo.
echo [FAILED] Operation did not complete.


:DONE
echo.
choice /C RE /N /M "Press R to return to the menu, or E to exit: "

if errorlevel 2 exit /b !RESULT!
if errorlevel 1 goto MENU

exit /b !RESULT!