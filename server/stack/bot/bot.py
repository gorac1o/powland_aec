#!/usr/bin/env python3
import json
import os
import time
import urllib.error
import urllib.parse
import urllib.request
from datetime import datetime, timedelta

API = os.environ.get("API_URL", "http://api:8787")
TOKEN = os.environ.get("API_TOKEN", "")
BOT = os.environ.get("BOT_TOKEN", "").strip()
ADMIN_ID = int(os.environ.get("ADMIN_ID", "0") or "0")

LANG_CHOICES = {"English": "en", "Русский": "ru", "Українська": "uk"}
STRINGS = {
    "en": {
        "choose": "Choose language",
        "language": "Language",
        "metrics": "Metrics",
        "events": "Events",
        "calendar": "Calendar",
        "users": "Users",
        "back": "Back",
        "refresh": "Refresh",
        "older": "Previous 7 days",
        "add": "Add",
        "noAccessBtn": "No access",
        "noAccess": "No access to the bot.",
        "main": "Main menu",
        "on": "Power on",
        "off": "Power off",
        "nodata": "No data",
        "battery": "Battery",
        "load": "Load",
        "charge": "Charge",
        "discharge": "Discharge",
        "grid": "Grid",
        "purchase": "Grid load",
        "powerToday": "Electricity was on today",
        "noEvents": "No events in the last 7 days.",
        "pickDay": "Outage calendar\nChoose a day.",
        "today": "Today",
        "dayPower": "Electricity on this day",
        "usersHint": "Users\nTap a user or Add.",
        "userAdded": "User %s added.\nBot link, tap to copy:\n<code>%s</code>\n\nTap a user or Add.",
        "askUser": "Send a username, with or without @, or a numeric user id.",
        "noUsers": "No users yet",
        "waiting": "@%s (waiting to sign in)",
        "onFlag": "on",
        "offFlag": "off",
        "deleteUser": "Delete user",
        "toList": "Back to list",
        "user": "User %s",
        "v": "V",
        "w": "W",
    },
    "ru": {
        "choose": "Выберите язык",
        "language": "Язык",
        "metrics": "Показатели",
        "events": "События",
        "calendar": "Календарь",
        "users": "Пользователи",
        "back": "Назад",
        "refresh": "Обновить",
        "older": "Предыдущие 7 дней",
        "add": "Добавить",
        "noAccessBtn": "Нет доступа",
        "noAccess": "Нет доступа к боту.",
        "main": "Главное меню",
        "on": "Есть свет",
        "off": "Нет света",
        "nodata": "Нет данных",
        "battery": "АКБ",
        "load": "Нагрузка",
        "charge": "Заряд",
        "discharge": "Разряд",
        "grid": "Сеть",
        "purchase": "Общ. нагрузка",
        "powerToday": "Электричество было сегодня",
        "noEvents": "За последние 7 дней событий нет.",
        "pickDay": "Календарь отключений\nВыберите день.",
        "today": "Сегодня",
        "dayPower": "Электричество в этот день",
        "usersHint": "Пользователи\nНажмите пользователя или Добавить.",
        "userAdded": "Пользователь %s добавлен.\nСсылка на бота, нажмите чтобы скопировать:\n<code>%s</code>\n\nНажмите пользователя или Добавить.",
        "askUser": "Пришлите username, можно с @ в начале, или числовой id пользователя.",
        "noUsers": "Пользователей пока нет",
        "waiting": "@%s (ждёт вход)",
        "onFlag": "вкл.",
        "offFlag": "выкл.",
        "deleteUser": "Удалить пользователя",
        "toList": "К списку",
        "user": "Пользователь %s",
        "v": "В",
        "w": "Вт",
    },
    "uk": {
        "choose": "Оберіть мову",
        "language": "Мова",
        "metrics": "Показники",
        "events": "Події",
        "calendar": "Календар",
        "users": "Користувачі",
        "back": "Назад",
        "refresh": "Оновити",
        "older": "Попередні 7 днів",
        "add": "Додати",
        "noAccessBtn": "Немає доступу",
        "noAccess": "Немає доступу до бота.",
        "main": "Головне меню",
        "on": "Є світло",
        "off": "Немає світла",
        "nodata": "Немає даних",
        "battery": "АКБ",
        "load": "Навантаження",
        "charge": "Заряд",
        "discharge": "Розряд",
        "grid": "Мережа",
        "purchase": "Заг. навантаження",
        "powerToday": "Електроенергія була сьогодні",
        "noEvents": "За останні 7 днів подій немає.",
        "pickDay": "Календар відключень\nОберіть день.",
        "today": "Сьогодні",
        "dayPower": "Електроенергія цього дня",
        "usersHint": "Користувачі\nНатисніть користувача або Додати.",
        "userAdded": "Користувача %s додано.\nПосилання на бота, натисніть щоб скопіювати:\n<code>%s</code>\n\nНатисніть користувача або Додати.",
        "askUser": "Надішліть username, можна з @ на початку, або числовий id користувача.",
        "noUsers": "Користувачів поки немає",
        "waiting": "@%s (чекає вхід)",
        "onFlag": "увімк.",
        "offFlag": "вимк.",
        "deleteUser": "Видалити користувача",
        "toList": "До списку",
        "user": "Користувач %s",
        "v": "В",
        "w": "Вт",
    },
}
MONTHS = {
    "en": ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"],
    "ru": ["Январь", "Февраль", "Март", "Апрель", "Май", "Июнь", "Июль", "Август", "Сентябрь", "Октябрь", "Ноябрь", "Декабрь"],
    "uk": ["Січень", "Лютий", "Березень", "Квітень", "Травень", "Червень", "Липень", "Серпень", "Вересень", "Жовтень", "Листопад", "Грудень"],
}
WEEKDAYS = {
    "en": ["Mo", "Tu", "We", "Th", "Fr", "Sa", "Su"],
    "ru": ["Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс"],
    "uk": ["Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Нд"],
}

_offset = 0
_pending_add = set()
_event_weeks = {}
_calendar_month = {}
_bot_username = ""
_inline_ids = {}
_langs = {}


def all_button_texts():
    texts = {"/start", "English", "Русский", "Українська"}
    for pack in STRINGS.values():
        for key in ("language", "metrics", "events", "calendar", "users", "back", "refresh", "older", "add", "noAccessBtn"):
            texts.add(pack[key])
    return texts


MENU_BUTTONS = all_button_texts()


def lang_of(chat_id):
    if chat_id in _langs and _langs[chat_id]:
        return _langs[chat_id]
    try:
        state = api("GET", "/bot-state?chat_id=%s" % chat_id)
    except Exception:
        state = {}
    code = state.get("language") or ""
    if code not in STRINGS:
        code = ""
    _langs[chat_id] = code
    return code


def set_lang(chat_id, code):
    if code not in STRINGS:
        code = "en"
    _langs[chat_id] = code
    api("POST", "/bot-language", {"chat_id": chat_id, "language": code})


def t(chat_id, key):
    code = lang_of(chat_id) or "en"
    return STRINGS[code][key]


def is_btn(text, key):
    for pack in STRINGS.values():
        if text == pack[key]:
            return True
    return False


def api(method, path, body=None):
    data = None if body is None else json.dumps(body).encode("utf-8")
    req = urllib.request.Request(
        API + path,
        data=data,
        headers={
            "Authorization": "Bearer " + TOKEN,
            "Content-Type": "application/json",
        },
        method=method,
    )
    with urllib.request.urlopen(req, timeout=20) as resp:
        return json.loads(resp.read().decode("utf-8"))


def tg(method, payload):
    data = json.dumps(payload).encode("utf-8")
    req = urllib.request.Request(
        "https://api.telegram.org/bot%s/%s" % (BOT, method),
        data=data,
        headers={"Content-Type": "application/json"},
        method="POST",
    )
    try:
        with urllib.request.urlopen(req, timeout=30) as resp:
            return json.loads(resp.read().decode("utf-8"))
    except urllib.error.HTTPError as exc:
        body = exc.read().decode("utf-8", "replace")
        raise RuntimeError(body) from exc


def reply_keyboard(rows):
    return {
        "keyboard": [[{"text": item} for item in row] for row in rows],
        "resize_keyboard": True,
    }


def language_keyboard():
    return reply_keyboard([["English"], ["Русский"], ["Українська"]])


def main_keyboard(chat_id, access):
    row1 = []
    row2 = []
    if access.get("metrics"):
        row1.append(t(chat_id, "metrics"))
    if access.get("events"):
        row1.append(t(chat_id, "events"))
    if access.get("calendar"):
        row2.append(t(chat_id, "calendar"))
    if access.get("admin"):
        row2.append(t(chat_id, "users"))
    rows = []
    if row1:
        rows.append(row1)
    if row2:
        rows.append(row2)
    rows.append([t(chat_id, "language")])
    if not row1 and not row2:
        rows = [[t(chat_id, "noAccessBtn")], [t(chat_id, "language")]]
    return reply_keyboard(rows)


def section_keyboard(chat_id, extra=None):
    rows = []
    if extra:
        rows.append(extra)
    rows.append([t(chat_id, "back")])
    return reply_keyboard(rows)


def access_for(user):
    user_id = int(user.get("id"))
    username = user.get("username") or ""
    return api("GET", "/access?id=%s&username=%s" % (user_id, urllib.parse.quote(username)))


def fmt_num(value, unit):
    if value is None:
        return "—"
    number = float(value)
    text = str(int(round(number))) if abs(number) >= 100 else ("%g" % round(number, 2))
    return text + " " + unit


def hour_word(chat_id, value):
    code = lang_of(chat_id) or "en"
    n = abs(int(value)) % 100
    n1 = n % 10
    if code == "en":
        return "hour" if int(value) == 1 else "hours"
    if code == "uk":
        if 10 < n < 20:
            return "годин"
        if n1 == 1:
            return "година"
        if 2 <= n1 <= 4:
            return "години"
        return "годин"
    if 10 < n < 20:
        return "часов"
    if n1 == 1:
        return "час"
    if 2 <= n1 <= 4:
        return "часа"
    return "часов"


def minute_word(chat_id, value):
    code = lang_of(chat_id) or "en"
    n = abs(int(value)) % 100
    n1 = n % 10
    if code == "en":
        return "minute" if int(value) == 1 else "minutes"
    if code == "uk":
        if 10 < n < 20:
            return "хвилин"
        if n1 == 1:
            return "хвилина"
        if 2 <= n1 <= 4:
            return "хвилини"
        return "хвилин"
    if 10 < n < 20:
        return "минут"
    if n1 == 1:
        return "минута"
    if 2 <= n1 <= 4:
        return "минуты"
    return "минут"


def today_light_text(chat_id):
    try:
        info = api("GET", "/calendar?day=" + datetime.now().strftime("%Y-%m-%d"))
        minutes = info.get("minutes")
        if minutes is None:
            return "—"
        minutes = int(minutes)
        hours = minutes // 60
        mins = minutes % 60
        return "%d %s %d %s" % (hours, hour_word(chat_id, hours), mins, minute_word(chat_id, mins))
    except Exception:
        return "—"


def metrics_text(chat_id):
    data = api("GET", "/metrics")
    grid = data.get("grid")
    title = t(chat_id, "on") if grid == "on" else t(chat_id, "off") if grid == "off" else t(chat_id, "nodata")
    volt = t(chat_id, "v")
    watt = t(chat_id, "w")
    bat = t(chat_id, "battery")
    lines = [
        title,
        "",
        "%s: %s" % (bat, fmt_num(data.get("soc"), "%")),
        "%s: %s" % (bat, fmt_num(data.get("batteryVoltage"), volt)),
        "%s: %s" % (bat, fmt_num(data.get("batteryTemp"), "°C")),
        "%s: %s" % (t(chat_id, "load"), fmt_num(data.get("load"), watt)),
        "%s: %s" % (t(chat_id, "charge"), fmt_num(data.get("charge"), watt)),
        "%s: %s" % (t(chat_id, "discharge"), fmt_num(data.get("discharge"), watt)),
        "%s: %s" % (t(chat_id, "grid"), fmt_num(data.get("gridVoltage"), volt)),
        "%s: %s" % (t(chat_id, "purchase"), fmt_num(data.get("purchase"), watt)),
        "",
        "%s %s" % (t(chat_id, "powerToday"), today_light_text(chat_id)),
    ]
    return "\n".join(lines)


def events_text(chat_id):
    weeks = _event_weeks.get(chat_id, 1)
    anchor = datetime.now()
    lines = []
    has_older = False
    for week in range(weeks):
        end = anchor - timedelta(days=7 * week)
        start = anchor - timedelta(days=7 * (week + 1))
        if week == 0:
            end = anchor + timedelta(minutes=1)
        page = api(
            "GET",
            "/events?from=%s&to=%s"
            % (
                urllib.parse.quote(start.strftime("%Y-%m-%d %H:%M:%S")),
                urllib.parse.quote(end.strftime("%Y-%m-%d %H:%M:%S")),
            ),
        )
        if week > 0:
            lines.append("%s – %s" % (start.strftime("%d.%m"), end.strftime("%d.%m")))
        events = page.get("events") or []
        if not events and week == 0:
            lines.append(t(chat_id, "noEvents"))
        for item in events:
            at = datetime.strptime(item["at"], "%Y-%m-%d %H:%M:%S")
            on = int(item["state"]) == 1
            title = t(chat_id, "on") if on else t(chat_id, "off")
            mark = "🟢" if on else "🔴"
            lines.append("%s %s - %s  %s" % (mark, at.strftime("%d.%m"), at.strftime("%H:%M"), title))
        if week == weeks - 1:
            has_older = bool(page.get("hasOlder"))
    return "\n".join(lines), has_older


def calendar_markup(chat_id, year, month, selected=None):
    first = datetime(year, month, 1)
    start = (first.weekday()) % 7
    if month == 12:
        days = 31
    else:
        days = (datetime(year, month + 1, 1) - timedelta(days=1)).day
    rows = [[
        {"text": "‹", "callback_data": "cal:%04d-%02d:prev" % (year, month)},
        {"text": "%s %s" % (MONTHS[lang_of(chat_id) or "en"][month - 1], year), "callback_data": "cal:%04d-%02d:stay" % (year, month)},
        {"text": "›", "callback_data": "cal:%04d-%02d:next" % (year, month)},
    ]]
    rows.append([{"text": name, "callback_data": "noop"} for name in WEEKDAYS[lang_of(chat_id) or "en"]])
    row = []
    for _ in range(start):
        row.append({"text": " ", "callback_data": "noop"})
    for day in range(1, days + 1):
        label = str(day)
        if selected == day:
            label = "·%s·" % day
        row.append({"text": label, "callback_data": "day:%04d-%02d-%02d" % (year, month, day)})
        if len(row) == 7:
            rows.append(row)
            row = []
    if row:
        while len(row) < 7:
            row.append({"text": " ", "callback_data": "noop"})
        rows.append(row)
    rows.append([{"text": t(chat_id, "today"), "callback_data": "day:%s" % datetime.now().strftime("%Y-%m-%d")}])
    return {"inline_keyboard": rows}


def users_markup(chat_id):
    data = api("GET", "/users")
    rows = []
    for user in data.get("users") or []:
        label = user.get("username") or str(user.get("id"))
        rows.append([{"text": label, "callback_data": "user:%s" % user["id"]}])
    for pending in data.get("pending") or []:
        rows.append([{"text": t(chat_id, "waiting") % pending["username"], "callback_data": "noop"}])
    if not rows:
        rows.append([{"text": t(chat_id, "noUsers"), "callback_data": "noop"}])
    return {"inline_keyboard": rows}


def user_markup(chat_id, user_id):
    data = api("GET", "/users")
    current = None
    for user in data.get("users") or []:
        if int(user["id"]) == int(user_id):
            current = user
            break
    if not current:
        return users_markup(chat_id)
    def flag(name, enabled):
        return "%s %s" % (t(chat_id, "onFlag") if enabled else t(chat_id, "offFlag"), name)
    return {
        "inline_keyboard": [
            [{"text": flag(t(chat_id, "metrics"), current["metrics"]), "callback_data": "tog:%s:metrics" % user_id}],
            [{"text": flag(t(chat_id, "events"), current["events"]), "callback_data": "tog:%s:events" % user_id}],
            [{"text": flag(t(chat_id, "calendar"), current["calendar"]), "callback_data": "tog:%s:calendar" % user_id}],
            [{"text": t(chat_id, "deleteUser"), "callback_data": "del:%s" % user_id}],
            [{"text": t(chat_id, "toList"), "callback_data": "users"}],
        ]
    }


def remember(chat_id, menu, message_id):
    api(
        "POST",
        "/bot-state",
        {
            "chat_id": chat_id,
            "menu": menu,
            "message_id": message_id,
            "inline_message_id": _inline_ids.get(chat_id),
        },
    )


def last_state(chat_id):
    state = api("GET", "/bot-state?chat_id=%s" % chat_id)
    if chat_id not in _inline_ids and state.get("inline_message_id"):
        _inline_ids[chat_id] = state.get("inline_message_id")
    return state


def delete_message(chat_id, message_id):
    if not message_id:
        return
    try:
        alert = api("GET", "/alert?chat_id=%s&message_id=%s" % (chat_id, message_id))
        if alert.get("alert"):
            return
        tg("deleteMessage", {"chat_id": chat_id, "message_id": message_id})
    except Exception:
        pass


def delete_user_message(message):
    chat_id = (message.get("chat") or {}).get("id")
    message_id = message.get("message_id")
    if chat_id is None or not message_id:
        return
    try:
        tg("deleteMessage", {"chat_id": chat_id, "message_id": message_id})
    except Exception:
        pass


def delete_inline(chat_id):
    if chat_id not in _inline_ids:
        last_state(chat_id)
    message_id = _inline_ids.pop(chat_id, None)
    delete_message(chat_id, message_id)


def bot_link():
    global _bot_username
    if not _bot_username:
        me = tg("getMe", {})
        _bot_username = ((me or {}).get("result") or {}).get("username") or ""
    if not _bot_username:
        return ""
    return "https://t.me/" + _bot_username


def show_menu(chat_id, menu, text, keyboard, inline=None, edit=False, parse_mode=None):
    if inline is not None:
        show_split_menu(chat_id, menu, text, keyboard, inline, edit=edit, parse_mode=parse_mode)
        return
    delete_inline(chat_id)
    state = last_state(chat_id)
    same = state.get("menu") == menu and state.get("message_id")
    if edit and same:
        edit_payload = {
            "chat_id": chat_id,
            "message_id": state["message_id"],
            "text": text,
        }
        if parse_mode:
            edit_payload["parse_mode"] = parse_mode
        try:
            tg("editMessageText", edit_payload)
            remember(chat_id, menu, state["message_id"])
            return
        except Exception as exc:
            if "message is not modified" in str(exc).lower():
                remember(chat_id, menu, state["message_id"])
                return
            # Сообщение с reply-клавиатурой Telegram править не даёт.
            replacement = {"chat_id": chat_id, "text": text}
            if parse_mode:
                replacement["parse_mode"] = parse_mode
            if keyboard is not None:
                replacement["reply_markup"] = keyboard
            sent = tg("sendMessage", replacement)
            message_id = ((sent or {}).get("result") or {}).get("message_id")
            delete_message(chat_id, state["message_id"])
            remember(chat_id, menu, message_id)
            return
    if state.get("message_id"):
        delete_message(chat_id, state["message_id"])
    send_payload = {"chat_id": chat_id, "text": text}
    if parse_mode:
        send_payload["parse_mode"] = parse_mode
    if keyboard is not None:
        send_payload["reply_markup"] = keyboard
    sent = tg("sendMessage", send_payload)
    message_id = ((sent or {}).get("result") or {}).get("message_id")
    remember(chat_id, menu, message_id)


def show_split_menu(chat_id, menu, text, keyboard, inline, edit=False, parse_mode=None):
    state = last_state(chat_id)
    same = (
        state.get("menu") == menu
        and state.get("message_id")
        and _inline_ids.get(chat_id)
    )
    if edit and same:
        edit_payload = {
            "chat_id": chat_id,
            "message_id": _inline_ids[chat_id],
            "text": text,
            "reply_markup": inline,
        }
        if parse_mode:
            edit_payload["parse_mode"] = parse_mode
        try:
            tg("editMessageText", edit_payload)
            remember(chat_id, menu, state["message_id"])
            return
        except Exception as exc:
            if "message is not modified" in str(exc).lower():
                remember(chat_id, menu, state["message_id"])
                return
    if state.get("message_id"):
        delete_message(chat_id, state["message_id"])
    delete_inline(chat_id)
    keyboard_payload = {
        "chat_id": chat_id,
        "text": t(chat_id, "calendar") if menu == "calendar" else t(chat_id, "users"),
        "reply_markup": keyboard,
    }
    sent = tg("sendMessage", keyboard_payload)
    message_id = ((sent or {}).get("result") or {}).get("message_id")
    inline_payload = {"chat_id": chat_id, "text": text, "reply_markup": inline}
    if parse_mode:
        inline_payload["parse_mode"] = parse_mode
    inline_sent = tg("sendMessage", inline_payload)
    _inline_ids[chat_id] = ((inline_sent or {}).get("result") or {}).get("message_id")
    remember(chat_id, menu, message_id)


def open_language(chat_id):
    title = t(chat_id, "choose") if lang_of(chat_id) else STRINGS["en"]["choose"]
    show_menu(chat_id, "language", title, language_keyboard())


def open_main(chat_id, access):
    show_menu(chat_id, "main", t(chat_id, "main"), main_keyboard(chat_id, access))


def open_metrics(chat_id, access, refresh=False):
    show_menu(
        chat_id,
        "metrics",
        metrics_text(chat_id),
        section_keyboard(chat_id, [t(chat_id, "refresh")]),
        edit=refresh,
    )


def open_events(chat_id, access, more=False):
    if more:
        _event_weeks[chat_id] = _event_weeks.get(chat_id, 1) + 1
    else:
        _event_weeks[chat_id] = 1
    text, has_older = events_text(chat_id)
    extra = [t(chat_id, "older")] if has_older else None
    show_menu(chat_id, "events", text, section_keyboard(chat_id, extra), edit=more)


def open_calendar(chat_id, year=None, month=None, selected=None, summary=None):
    now = datetime.now()
    year = year or now.year
    month = month or now.month
    _calendar_month[chat_id] = (year, month)
    text = t(chat_id, "pickDay")
    if summary:
        text = summary
    state = last_state(chat_id)
    show_menu(
        chat_id,
        "calendar",
        text,
        section_keyboard(chat_id),
        inline=calendar_markup(chat_id, year, month, selected),
        edit=state.get("menu") == "calendar",
    )


def open_users(chat_id, added=None):
    text = t(chat_id, "usersHint")
    parse_mode = None
    if added:
        link = bot_link()
        text = t(chat_id, "userAdded") % (added.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;"), link)
        parse_mode = "HTML"
    show_menu(
        chat_id,
        "users",
        text,
        section_keyboard(chat_id, [t(chat_id, "add")]),
        inline=users_markup(chat_id),
        parse_mode=parse_mode,
    )


def handle_text(message):
    chat_id = message["chat"]["id"]
    user = message.get("from") or {}
    text = (message.get("text") or "").strip()
    if text in MENU_BUTTONS or text.startswith("/start"):
        delete_user_message(message)
    access = access_for(user)
    if not access.get("allowed"):
        tg("sendMessage", {"chat_id": chat_id, "text": t(chat_id, "noAccess")})
        return

    if text in LANG_CHOICES:
        set_lang(chat_id, LANG_CHOICES[text])
        open_main(chat_id, access)
        return

    if not lang_of(chat_id) or text == "/start" and not lang_of(chat_id):
        open_language(chat_id)
        return

    if is_btn(text, "language"):
        open_language(chat_id)
        return

    if chat_id in _pending_add and access.get("admin") and not (is_btn(text, "back") or is_btn(text, "add") or is_btn(text, "users")):
        _pending_add.discard(chat_id)
        delete_user_message(message)
        added = text.lstrip("@").strip()
        api("POST", "/users", {"user": added})
        open_users(chat_id, added)
        return

    if text == "/start" or is_btn(text, "back"):
        _pending_add.discard(chat_id)
        open_main(chat_id, access)
        return
    if is_btn(text, "metrics") and access.get("metrics"):
        open_metrics(chat_id, access)
        return
    if is_btn(text, "refresh") and access.get("metrics"):
        open_metrics(chat_id, access, refresh=True)
        return
    if is_btn(text, "events") and access.get("events"):
        open_events(chat_id, access)
        return
    if is_btn(text, "older") and access.get("events"):
        open_events(chat_id, access, more=True)
        return
    if is_btn(text, "calendar") and access.get("calendar"):
        open_calendar(chat_id)
        return
    if is_btn(text, "users") and access.get("admin"):
        open_users(chat_id)
        return
    if is_btn(text, "add") and access.get("admin"):
        _pending_add.add(chat_id)
        show_menu(chat_id, "users", t(chat_id, "askUser"), section_keyboard(chat_id, [t(chat_id, "add")]))
        return
    open_main(chat_id, access)


def handle_callback(callback):
    message = callback.get("message") or {}
    chat_id = message.get("chat", {}).get("id")
    user = callback.get("from") or {}
    data = callback.get("data") or ""
    access = access_for(user)
    tg("answerCallbackQuery", {"callback_query_id": callback.get("id")})
    if not access.get("allowed") or chat_id is None:
        return
    if not lang_of(chat_id):
        open_language(chat_id)
        return
    if data == "noop":
        return
    if data.startswith("cal:") and access.get("calendar"):
        _, stamp, action = data.split(":")
        year, month = [int(part) for part in stamp.split("-")]
        if action == "prev":
            month -= 1
            if month == 0:
                month = 12
                year -= 1
        elif action == "next":
            month += 1
            if month == 13:
                month = 1
                year += 1
        open_calendar(chat_id, year, month)
        return
    if data.startswith("day:") and access.get("calendar"):
        day = data.split(":", 1)[1]
        info = api("GET", "/calendar?day=" + day)
        pretty = datetime.strptime(day, "%Y-%m-%d")
        summary = "%s\n%s: %s" % (pretty.strftime("%d.%m.%Y"), t(chat_id, "dayPower"), info.get("text") or "—")
        open_calendar(chat_id, pretty.year, pretty.month, pretty.day, summary)
        return
    if not access.get("admin"):
        return
    if data == "users":
        open_users(chat_id)
        return
    if data.startswith("user:"):
        user_id = data.split(":", 1)[1]
        show_menu(
            chat_id,
            "users",
            t(chat_id, "user") % user_id,
            section_keyboard(chat_id, [t(chat_id, "add")]),
            inline=user_markup(chat_id, user_id),
            edit=True,
        )
        return
    if data.startswith("tog:"):
        _, user_id, field = data.split(":")
        api("POST", "/users/toggle", {"id": int(user_id), "field": field})
        show_menu(
            chat_id,
            "users",
            t(chat_id, "user") % user_id,
            section_keyboard(chat_id, [t(chat_id, "add")]),
            inline=user_markup(chat_id, user_id),
            edit=True,
        )
        return
    if data.startswith("del:"):
        user_id = int(data.split(":", 1)[1])
        api("POST", "/users/delete", {"id": user_id})
        open_users(chat_id)


def loop():
    global _offset
    while True:
        try:
            updates = tg("getUpdates", {"timeout": 25, "offset": _offset})
            for item in updates.get("result") or []:
                _offset = int(item["update_id"]) + 1
                if "message" in item:
                    handle_text(item["message"])
                elif "callback_query" in item:
                    handle_callback(item["callback_query"])
        except Exception as exc:
            print("bot error", exc, flush=True)
            time.sleep(3)


if __name__ == "__main__":
    if not BOT:
        print("BOT_TOKEN is empty", flush=True)
        while True:
            time.sleep(60)
    loop()
