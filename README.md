# powland_aec

Программа для Windows: показывает заряд батареи, нагрузку и есть ли свет.  
Сервер не обязателен.

## Русский

### Что подготовить

1. Компьютер с Windows.
2. Email и пароль от приложения AEC Cloud. Это тот же вход, что в телефоне.

### Установка на компьютер

1. Откройте https://github.com/gorac1o/powland_aec
2. Нажмите зелёную кнопку **Code**, затем **Download ZIP**.
3. Распакуйте архив в любую папку, например на Рабочий стол.
4. Откройте эту папку и дважды нажмите `build.bat`.
5. Если появится ошибка, установите [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48) и снова запустите `build.bat`.
6. В папке появится `InvertorMonitor.exe`, а на рабочем столе ярлык **Инвертор**. Запустите виджет ярлыком или файлом.
7. Введите email и пароль AEC и нажмите вход.

Готово. При первом запуске виджет сам добавится в автозагрузку Windows и предложит выбрать язык: English, Русский или Українська. По умолчанию используется английский, позже язык можно сменить в настройках. После перезагрузки компьютера виджет появится в том же месте и в том же виде: полном или уменьшенном. Нажатие на «Есть свет» или «Нет света» сворачивает виджет до маленькой кнопки, размер которой можно изменить, потянув за края. Окно можно свернуть в трей возле часов.

Без сервера история света хранится только на этом компьютере и только пока он включён.

### Если нужен сервер и Telegram-бот

Это необязательно. Нужны сервер с Ubuntu, Docker, логин AEC, Telegram-бот и ваш Telegram id.

1. Создайте бота у [@BotFather](https://t.me/BotFather) командой `/newbot` и сохраните токен.
2. Узнайте свой Telegram id у [@userinfobot](https://t.me/userinfobot).
3. На сервере установите Docker.
4. Скачайте этот проект на сервер и откройте папку `server/stack`.
5. Скопируйте `.env.example` в файл `.env`.
6. В `.env` впишите:
   - `ADMIN_ID` — ваш Telegram id
   - `BOT_TOKEN` — токен бота
   - `POSTGRES_PASSWORD` — любой свой пароль для базы
   - `API_TOKEN` — любая длинная строка, её же потом укажете в виджете
7. Скопируйте `aec.example.json` в файл `aec.json` и впишите email и пароль AEC.
8. В папке проекта выполните `sh deploy.sh`.
9. На компьютере откройте файл `%AppData%\InvertorMonitor\settings.json` и допишите:
   - `serverUrl` — `http://IP-сервера:8787`
   - `serverToken` — тот же `API_TOKEN`
10. Перезапустите `InvertorMonitor.exe`.
11. Откройте своего бота в Telegram и нажмите Start. Первым меню бот предложит выбрать язык: English, Русский или Українська. Потом язык можно сменить кнопкой Language.

## Українська

### Що підготувати

1. Комп'ютер з Windows.
2. Email і пароль від додатка AEC Cloud. Це той самий вхід, що й у телефоні.

### Встановлення на комп'ютер

1. Відкрийте https://github.com/gorac1o/powland_aec
2. Натисніть зелену кнопку **Code**, потім **Download ZIP**.
3. Розпакуйте архів у будь-яку папку, наприклад на Робочий стіл.
4. Відкрийте цю папку і двічі натисніть `build.bat`.
5. Якщо з'явиться помилка, встановіть [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48) і знову запустіть `build.bat`.
6. У папці з'явиться `InvertorMonitor.exe`, а на робочому столі ярлик **Інвертор**. Запустіть віджет ярликом або файлом.
7. Введіть email і пароль AEC і натисніть вхід.

Готово. Під час першого запуску віджет сам додасться в автозавантаження Windows і запропонує обрати мову: English, Русский або Українська. За замовчуванням використовується англійська, пізніше мову можна змінити в налаштуваннях. Після перезавантаження комп'ютера віджет з'явиться на тому самому місці і в тому самому вигляді: повному або зменшеному. Натискання на «Є світло» або «Немає світла» згортає віджет до маленької кнопки, розмір якої можна змінити, потягнувши за краї. Вікно можна згорнути в трей біля годинника.

Без сервера історія світла зберігається лише на цьому комп'ютері і лише поки він увімкнений.

### Якщо потрібен сервер і Telegram-бот

Це необов'язково. Потрібні сервер з Ubuntu, Docker, логін AEC, Telegram-бот і ваш Telegram id.

1. Створіть бота в [@BotFather](https://t.me/BotFather) командою `/newbot` і збережіть токен.
2. Дізнайтеся свій Telegram id у [@userinfobot](https://t.me/userinfobot).
3. На сервері встановіть Docker.
4. Завантажте цей проект на сервер і відкрийте папку `server/stack`.
5. Скопіюйте `.env.example` у файл `.env`.
6. У `.env` впишіть:
   - `ADMIN_ID` — ваш Telegram id
   - `BOT_TOKEN` — токен бота
   - `POSTGRES_PASSWORD` — будь-який свій пароль для бази
   - `API_TOKEN` — будь-який довгий рядок, його ж потім вкажете у віджеті
7. Скопіюйте `aec.example.json` у файл `aec.json` і впишіть email і пароль AEC.
8. У папці проекту виконайте `sh deploy.sh`.
9. На комп'ютері відкрийте файл `%AppData%\InvertorMonitor\settings.json` і допишіть:
   - `serverUrl` — `http://IP-сервера:8787`
   - `serverToken` — той самий `API_TOKEN`
10. Перезапустіть `InvertorMonitor.exe`.
11. Відкрийте свого бота в Telegram і натисніть Start. Першим меню бот запропонує обрати мову: English, Русский або Українська. Потім мову можна змінити кнопкою Language.

## English

### What you need

1. A Windows computer.
2. The email and password from the AEC Cloud app. This is the same login as on the phone.

### Install on the computer

1. Open https://github.com/gorac1o/powland_aec
2. Click the green **Code** button, then **Download ZIP**.
3. Unzip the archive into any folder, for example the Desktop.
4. Open that folder and double-click `build.bat`.
5. If you see an error, install [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48) and run `build.bat` again.
6. The folder will contain `InvertorMonitor.exe`, and the Desktop will get an **Инвертор** shortcut. Start the widget from the shortcut or the file.
7. Enter the AEC email and password and sign in.

Done. On the first launch the widget adds itself to Windows startup and asks for a language: English, Русский, or Українська. English is the default, and the language can be changed later in Settings. After a reboot it returns to the same place and the same full or compact size. Clicking Power on or Power off collapses the widget to a small button. Drag the edges of that button to resize it. You can minimize the window to the tray near the clock.

Without a server, light history is stored only on this computer and only while it is on.

### If you also want a server and a Telegram bot

This is optional. You need an Ubuntu server, Docker, the AEC login, a Telegram bot, and your Telegram id.

1. Create a bot with [@BotFather](https://t.me/BotFather) using `/newbot` and save the token.
2. Get your Telegram id from [@userinfobot](https://t.me/userinfobot).
3. Install Docker on the server.
4. Download this project to the server and open the `server/stack` folder.
5. Copy `.env.example` to a file named `.env`.
6. In `.env` fill in:
   - `ADMIN_ID` — your Telegram id
   - `BOT_TOKEN` — the bot token
   - `POSTGRES_PASSWORD` — any password for the database
   - `API_TOKEN` — any long string; you will also put it in the widget
7. Copy `aec.example.json` to `aec.json` and enter the AEC email and password.
8. In the project folder run `sh deploy.sh`.
9. On the computer open `%AppData%\InvertorMonitor\settings.json` and add:
   - `serverUrl` — `http://SERVER-IP:8787`
   - `serverToken` — the same `API_TOKEN`
10. Restart `InvertorMonitor.exe`.
11. Open your bot in Telegram and press Start. The first menu asks for a language: English, Русский, or Українська. Later the language can be changed with the Language button.
