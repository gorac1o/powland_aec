using System;
using System.Collections.Generic;

namespace InvertorMonitor
{
    internal static class Lang
    {
        public static string Code = "en";

        private static readonly Dictionary<string, string[]> Map = Create();

        public static void Set(string code)
        {
            if (code == "ru" || code == "uk" || code == "en")
                Code = code;
            else
                Code = "en";
        }

        public static string T(string key)
        {
            string[] row;
            if (!Map.TryGetValue(key, out row))
                return key;
            if (Code == "ru")
                return row[1];
            if (Code == "uk")
                return row[2];
            return row[0];
        }

        public static string UnitV()
        {
            return Code == "en" ? "V" : "В";
        }

        public static string UnitW()
        {
            return Code == "en" ? "W" : "Вт";
        }

        public static string HourWord(int value)
        {
            int n = Math.Abs(value) % 100;
            int n1 = n % 10;
            if (Code == "en")
                return value == 1 ? "hour" : "hours";
            if (Code == "uk")
            {
                if (n > 10 && n < 20) return "годин";
                if (n1 == 1) return "година";
                if (n1 >= 2 && n1 <= 4) return "години";
                return "годин";
            }
            if (n > 10 && n < 20) return "часов";
            if (n1 == 1) return "час";
            if (n1 >= 2 && n1 <= 4) return "часа";
            return "часов";
        }

        public static string MinuteWord(int value)
        {
            int n = Math.Abs(value) % 100;
            int n1 = n % 10;
            if (Code == "en")
                return value == 1 ? "minute" : "minutes";
            if (Code == "uk")
            {
                if (n > 10 && n < 20) return "хвилин";
                if (n1 == 1) return "хвилина";
                if (n1 >= 2 && n1 <= 4) return "хвилини";
                return "хвилин";
            }
            if (n > 10 && n < 20) return "минут";
            if (n1 == 1) return "минута";
            if (n1 >= 2 && n1 <= 4) return "минуты";
            return "минут";
        }

        public static string[] Weekdays()
        {
            return new string[] { T("wd1"), T("wd2"), T("wd3"), T("wd4"), T("wd5"), T("wd6"), T("wd7") };
        }

        public static string[] MonthsShort()
        {
            return new string[] { T("m1"), T("m2"), T("m3"), T("m4"), T("m5"), T("m6"), T("m7"), T("m8"), T("m9"), T("m10"), T("m11"), T("m12") };
        }

        public static string MonthYear(DateTime month)
        {
            return T("month" + month.Month) + " " + month.Year;
        }

        private static Dictionary<string, string[]> Create()
        {
            Dictionary<string, string[]> map = new Dictionary<string, string[]>();
            Add(map, "chooseLanguage", "Choose language", "Выберите язык", "Оберіть мову");
            Add(map, "language", "Language", "Язык", "Мова");
            Add(map, "loginTitle", "Sign in to AEC Cloud", "Вход в AEC Cloud", "Вхід в AEC Cloud");
            Add(map, "loginHint", "The same account as in the app.", "Тот же аккаунт, что в приложении.", "Той самий акаунт, що й у додатку.");
            Add(map, "email", "Email or account", "Email или аккаунт", "Email або акаунт");
            Add(map, "password", "Password", "Пароль", "Пароль");
            Add(map, "remember", "Remember password", "Запомнить пароль", "Запам'ятати пароль");
            Add(map, "signIn", "Sign in", "Войти", "Увійти");
            Add(map, "needCredentials", "Enter email and password.", "Введите email и пароль.", "Введіть email і пароль.");
            Add(map, "signingIn", "Signing in...", "Вход...", "Вхід...");
            Add(map, "loginFailed", "Could not sign in.", "Не удалось войти.", "Не вдалося увійти.");
            Add(map, "appTitle", "Inverter", "Инвертор", "Інвертор");
            Add(map, "connecting", "Connecting...", "Подключение...", "Підключення...");
            Add(map, "soc", "Battery, %", "АКБ, %", "АКБ, %");
            Add(map, "batV", "Battery, V", "АКБ, В", "АКБ, В");
            Add(map, "batC", "Battery, °C", "АКБ, °C", "АКБ, °C");
            Add(map, "load", "Load", "Нагрузка", "Навантаження");
            Add(map, "charge", "Charge", "Заряд", "Заряд");
            Add(map, "discharge", "Discharge", "Разряд", "Розряд");
            Add(map, "gridV", "Grid, V", "Сеть, В", "Мережа, В");
            Add(map, "purchase", "Grid load", "Общ. нагрузка", "Заг. навантаження");
            Add(map, "events", "Events", "События", "Події");
            Add(map, "history", "History", "История", "Історія");
            Add(map, "data", "Data", "Данные", "Дані");
            Add(map, "debug", "Debug", "Отладка", "Налагодження");
            Add(map, "settings", "Settings", "Настройки", "Налаштування");
            Add(map, "moreEvents", "Show previous week", "Показать за предыдущую неделю", "Показати попередній тиждень");
            Add(map, "today", "Today", "Сегодня", "Сьогодні");
            Add(map, "calendar", "Calendar", "Календарь", "Календар");
            Add(map, "notify", "Windows light notifications", "Уведомления Windows о свете", "Сповіщення Windows про світло");
            Add(map, "autostart", "Start with Windows", "Запускать вместе с Windows", "Запускати разом із Windows");
            Add(map, "startTray", "Start minimized to tray", "Запускать свёрнутым в трей", "Запускати згорнутим у трей");
            Add(map, "serviceTabs", "Show Data and Debug", "Показывать Данные и Отладку", "Показувати Дані та Налагодження");
            Add(map, "settingsNote", "Readings refresh every 3 seconds.\r\nClosing the window keeps the widget in the tray so notifications continue.", "Показатели обновляются каждые 3 секунды.\r\nЗакрытие окна сворачивает программу в трей, чтобы уведомления продолжали приходить.", "Показники оновлюються кожні 3 секунди.\r\nЗакриття вікна згортає програму в трей, щоб сповіщення продовжували надходити.");
            Add(map, "trayWait", "Inverter: waiting for data", "Инвертор: ожидание данных", "Інвертор: очікування даних");
            Add(map, "open", "Open", "Открыть", "Відкрити");
            Add(map, "testNotify", "Test notification", "Проверить уведомление", "Перевірити сповіщення");
            Add(map, "testNotifyTitle", "Notification check", "Проверка уведомлений", "Перевірка сповіщень");
            Add(map, "testNotifyText", "This is how a light message will look.", "Так будет выглядеть сообщение о свете.", "Так виглядатиме повідомлення про світло.");
            Add(map, "exit", "Exit", "Выход", "Вихід");
            Add(map, "lightOn", "Power on", "Есть свет", "Є світло");
            Add(map, "lightOff", "Power off", "Нет света", "Немає світла");
            Add(map, "noData", "No data", "Нет данных", "Немає даних");
            Add(map, "noPlant", "No plant", "Нет станции", "Немає станції");
            Add(map, "lightOnMsg", "Power on. Grid power is back.", "Есть свет. Городская сеть появилась.", "Є світло. Міська мережа з'явилася.");
            Add(map, "lightOffMsg", "Power off. The house is on battery. Battery: ", "Нет света. Дом питается от аккумулятора. Заряд АКБ: ", "Немає світла. Будинок живиться від акумулятора. Заряд АКБ: ");
            Add(map, "trayStatus", "Inverter: ", "Инвертор: ", "Інвертор: ");
            Add(map, "batteryShort", "battery ", "АКБ ", "АКБ ");
            Add(map, "powerToday", "Electricity was on today", "Электричество было сегодня", "Електроенергія була сьогодні");
            Add(map, "powerOnDay", "Electricity was on ", "Электричество было ", "Електроенергія була ");
            Add(map, "wd1", "Mo", "Пн", "Пн");
            Add(map, "wd2", "Tu", "Вт", "Вт");
            Add(map, "wd3", "We", "Ср", "Ср");
            Add(map, "wd4", "Th", "Чт", "Чт");
            Add(map, "wd5", "Fr", "Пт", "Пт");
            Add(map, "wd6", "Sa", "Сб", "Сб");
            Add(map, "wd7", "Su", "Вс", "Нд");
            Add(map, "m1", "Jan", "Янв", "Січ");
            Add(map, "m2", "Feb", "Фев", "Лют");
            Add(map, "m3", "Mar", "Мар", "Бер");
            Add(map, "m4", "Apr", "Апр", "Кві");
            Add(map, "m5", "May", "Май", "Тра");
            Add(map, "m6", "Jun", "Июн", "Чер");
            Add(map, "m7", "Jul", "Июл", "Лип");
            Add(map, "m8", "Aug", "Авг", "Сер");
            Add(map, "m9", "Sep", "Сен", "Вер");
            Add(map, "m10", "Oct", "Окт", "Жов");
            Add(map, "m11", "Nov", "Ноя", "Лис");
            Add(map, "m12", "Dec", "Дек", "Гру");
            Add(map, "month1", "January", "Январь", "Січень");
            Add(map, "month2", "February", "Февраль", "Лютий");
            Add(map, "month3", "March", "Март", "Березень");
            Add(map, "month4", "April", "Апрель", "Квітень");
            Add(map, "month5", "May", "Май", "Травень");
            Add(map, "month6", "June", "Июнь", "Червень");
            Add(map, "month7", "July", "Июль", "Липень");
            Add(map, "month8", "August", "Август", "Серпень");
            Add(map, "month9", "September", "Сентябрь", "Вересень");
            Add(map, "month10", "October", "Октябрь", "Жовтень");
            Add(map, "month11", "November", "Ноябрь", "Листопад");
            Add(map, "month12", "December", "Декабрь", "Грудень");
            return map;
        }

        private static void Add(Dictionary<string, string[]> map, string key, string en, string ru, string uk)
        {
            map[key] = new string[] { en, ru, uk };
        }
    }
}
