# powland_aec

Widget and optional server for a Powland / AEC Cloud inverter.

## English

Need: Windows, .NET Framework 4.8, AEC account.

Without a server: run `build.bat`, then `InvertorMonitor.exe`, log in with the AEC email and password. History is stored on this PC and only while it is on.

With a server: Ubuntu, Docker, AEC login, Telegram bot token, admin Telegram id. Copy `server/stack/.env.example` to `.env` and `aec.example.json` to `aec.json`. Run `sh deploy.sh`. In `%AppData%\InvertorMonitor\settings.json` set `serverUrl` and `serverToken`.

## Українська

Потрібно: Windows, .NET Framework 4.8, акаунт AEC.

Без сервера: `build.bat`, потім `InvertorMonitor.exe`, увійти email і паролем AEC. Історія зберігається на цьому ПК і лише поки він увімкнений.

З сервером: Ubuntu, Docker, логін AEC, токен Telegram-бота, id адміна. Скопіюйте `server/stack/.env.example` в `.env` і `aec.example.json` в `aec.json`. Запустіть `sh deploy.sh`. У `%AppData%\InvertorMonitor\settings.json` вкажіть `serverUrl` і `serverToken`.

## Русский

Нужно: Windows, .NET Framework 4.8, аккаунт AEC.

Без сервера: `build.bat`, затем `InvertorMonitor.exe`, войти email и паролем AEC. История хранится на этом ПК и только пока он включён.

С сервером: Ubuntu, Docker, логин AEC, токен Telegram-бота, id админа. Скопируйте `server/stack/.env.example` в `.env` и `aec.example.json` в `aec.json`. Запустите `sh deploy.sh`. В `%AppData%\InvertorMonitor\settings.json` укажите `serverUrl` и `serverToken`.
