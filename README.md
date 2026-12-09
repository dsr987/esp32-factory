# ESP32 Factory

> **Windows Desktop Flasher (preview):** development continues in [`feature/windows-desktop-app`](https://github.com/dsr987/esp32-factory/tree/feature/windows-desktop-app). The Windows CI now creates a portable ZIP artifact named **ESP32Factory-DesktopBundle-win-x64**. Open the [latest Windows workflow run](https://github.com/dsr987/esp32-factory/actions/workflows/build-windows-app.yml?query=branch%3Afeature%2Fwindows-desktop-app), expand **Artifacts**, and download that ZIP. Extract the entire archive before launching `ESP32Factory.exe`; on first start, install the managed toolchain from inside the app. The ZIP includes matching Factory images and partition tables for ESP32, ESP32-C3, and ESP32-S3. This is a preview build, not yet a hardware-validated stable release.


Универсальная заводская прошивка для классических плат ESP32 с Flash 4 MiB.

## Скачать

**[ESP32 Firmware with ElegantOTA 1.0](https://github.com/dsr987/esp32-factory/releases/tag/Release)** — готовый архив Factory для ESP32 с Flash 4 MiB. Скачай ZIP из раздела **Assets** последнего опубликованного релиза и распакуй его целиком в одну папку.

Factory предназначена только для первичной установки и восстановления. Она не содержит логики Autoheater или LEGO Technic. После установки через ElegantOTA загружается прошивка конкретного проекта, и Factory заменяется ею.

## Поддерживаемые платы

- Классический ESP32 / ESP32-WROOM-32.
- Flash: 4 MiB.
- PSRAM не требуется.
- ESP32 DevKit V1/V3, включая платы с USB Type-C и 30 контактами.

Платы ESP32-S2, ESP32-S3, ESP32-C3 и платы с другой ёмкостью Flash этими образами не поддерживаются.

## Таблицы разделов

Оба варианта используют два OTA-слота. NVS и otadata находятся по одинаковым адресам, поэтому Preferences и OTA-механизм работают одинаково.

| Раздел | Basic | Extended |
|---|---:|---:|
| NVS | 20 KiB | 20 KiB |
| OTA metadata | 8 KiB | 8 KiB |
| OTA slot 0 | 0x140000 (1280 KiB) | 0x1E0000 (1920 KiB) |
| OTA slot 1 | 0x140000 (1280 KiB) | 0x1E0000 (1920 KiB) |
| SPIFFS | 1408 KiB | 128 KiB |
| coredump | 64 KiB | 64 KiB |

- **Basic** совпадает со стандартной таблицей Arduino ESP32 Core 2.0.9 (`default.csv`). Используется Autoheater ESP32.
- **Extended** совпадает с `min_spiffs.csv` Arduino ESP32 Core 2.0.9. Используется LEGO Technic ESP32.

Оба варианта помещаются во Flash 4 MiB. Extended оставляет SPIFFS только небольшой резерв, зато увеличивает каждый OTA-слот до 1.875 MiB. Это не оперативная память: отсутствие PSRAM на размер Flash-разделов не влияет.

## Установка и восстановление

1. Открой [последний релиз](https://github.com/dsr987/esp32-factory/releases/tag/Release).
2. В разделе **Assets** скачай ZIP-архив Factory и распакуй его целиком в одну папку.
3. Подключи ESP32 по USB.
4. Запусти `ESP32-Auto-Flasher.bat`.
5. Выбери **3. Factory Reset**, затем нужную разметку:
   - Autoheater: **Basic**.
   - LEGO Technic: **Extended**.
6. Подтверди стирание, введя `ERASE`.


Factory Reset полностью стирает Flash, включая прошивку, NVS и сохранённые через Preferences настройки. Затем записывается полный образ Factory с загрузчиком, таблицей разделов и приложением.

### Требования к Windows-компьютеру

Для BAT-скрипта нужны:

- Arduino CLI (если не найден рядом со скриптом или в portable-папке, BAT предложит скачать и установить его автоматически);
- Arduino ESP32 Core **2.0.9**;
- для компиляции `.ino`: `AsyncTCP 1.1.4`, `ESPAsyncWebServer 3.1.0`, `ElegantOTA 3.1.0`;
- драйвер USB-UART платы (если Windows не определила COM-порт).

Перед прошивкой скрипт проверяет наличие Arduino ESP32 Core 2.0.9. Перед компиляцией `.ino` дополнительно проверяются три указанные библиотеки. Если CLI, ядро или библиотека отсутствуют либо версия не совпадает, BAT предложит установить нужный компонент. Если установка отклонена или завершилась ошибкой, операция прошивки не начинается. Дополнительные библиотеки конкретного пользовательского проекта автоматически не определяются и устанавливаются отдельно.

Скрипт ищет `esptool.exe` в стандартной папке Arduino15 и в каталоге portable Arduino CLI LEGO Technic. Если COM-порт не найден автоматически, его можно ввести вручную.

Режим **Flash project (.ino)** также может требовать дополнительные библиотеки конкретного проекта, которые скрипт не определяет автоматически. Режим **Flash firmware (.bin)** принимает только app-only BIN, собранный под выбранную таблицу разделов. Полный Factory BIN в этом режиме использовать нельзя.

### Выбор активной таблицы и прошивка нескольких контроллеров

BAT хранит текущий выбор в файле `active_layout.txt` рядом со скриптом. После успешного Factory Reset файл создаётся автоматически. Если файл отсутствует или повреждён, скрипт предложит выбрать Basic или Extended перед прошивкой.

Пункт **5. Select/change active layout** позволяет вручную изменить выбор. Это настройка на компьютере, а не чтение таблицы из ESP32: перед прошивкой необходимо выбрать разметку, которая уже установлена на конкретном контроллере. Если контроллеры используют разные таблицы, меняй выбор перед прошивкой каждого соответствующего контроллера.

После завершения операции нажми **R**, чтобы вернуться в главное меню без закрытия BAT. Подключи следующий контроллер и повтори операцию. Нажатие **E** завершает работу скрипта. Возврат в меню не стирает Flash и не меняет разметку.

## После установки Factory

Factory поднимает точку доступа:

- SSID: `ESP32`
- Password: `12345678`

Открой `http://192.168.4.1/update`.

- ElegantOTA username: `admin`
- ElegantOTA password: `admin`

Загрузи app-only BIN нужного проекта. После успешного OTA Factory будет заменена проектной прошивкой.

## Обновление проектной прошивки

Для обычного обновления используй ElegantOTA на уже установленной проектной прошивке. Повторный Factory Reset не нужен.

Если прошиваешь app-only BIN по USB через BAT, скрипт записывает его в OTA slot 0 и инициализирует OTA metadata. BIN должен быть собран именно под установленный layout. Сам BIN не содержит таблицу разделов, поэтому определить совместимость только по файлу невозможно.

## Состав архива релиза

- `factory-basic.bin` — полный merged image для Basic.
- `factory-extended.bin` — полный merged image для Extended.
- `boot_app0.bin` — инициализатор OTA metadata для ручных операций.
- `partitions-basic.bin`, `partitions-extended.bin` — бинарные таблицы разделов.
- `partitions/*.csv` — исходные таблицы.
- `ESP32-Auto-Flasher.bat` — Windows flasher.
- `tools/README.md` — краткая инструкция по BAT.
- `SHA256SUMS.txt` — контрольные суммы файлов.

## Сборка

GitHub Actions проверяет обе таблицы, устанавливает Arduino ESP32 Core 2.0.9 и собирает два Factory-образа.

Готовый комплект для скачивания опубликован в [ESP32 Firmware with ElegantOTA 1.0](https://github.com/dsr987/esp32-factory/releases/tag/Release).

Версия Factory находится в заголовке `factory/factory.ino`. При выпуске новой версии обнови опубликованный Release.

## Важное

- Не прошивай Basic-образ на плату, уже настроенную под Extended, и наоборот, без Factory Reset.
- Factory Reset стирает NVS. Сохранённые Preferences после него восстановить нельзя.
- Перед Factory Reset убедись, что выбран правильный layout для проекта.
