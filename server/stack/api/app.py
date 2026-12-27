#!/usr/bin/env python3
import hashlib
import json
import os
import sqlite3
import ssl
import threading
import time
import urllib.parse
import urllib.request
from datetime import datetime, timedelta
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, urlparse

import psycopg

AEC_BASE = "https://monitor.ai-ec.cloud:8443"
AEC_PATH = "/data/aec.json"
SQLITE_PATH = "/data/events.db"
POLL_SECONDS = 15
HOST = "0.0.0.0"
PORT = 8787

_aec_token = ""
_device_sn = ""
_metrics = {}
_lock = threading.Lock()


def env(name, default=""):
    return os.environ.get(name, default).strip()


def db():
    return psycopg.connect(
        host=env("POSTGRES_HOST", "db"),
        dbname=env("POSTGRES_DB", "invertor"),
        user=env("POSTGRES_USER", "invertor"),
        password=env("POSTGRES_PASSWORD"),
    )


def init_db():
    with db() as conn:
        conn.execute(
            """
            CREATE TABLE IF NOT EXISTS events (
                id BIGSERIAL PRIMARY KEY,
                at TIMESTAMP NOT NULL,
                state SMALLINT NOT NULL CHECK (state IN (0, 1))
            )
            """
        )
        conn.execute(
            """
            CREATE TABLE IF NOT EXISTS users (
                id BIGINT PRIMARY KEY,
                username TEXT,
                metrics BOOLEAN NOT NULL DEFAULT TRUE,
                events BOOLEAN NOT NULL DEFAULT TRUE,
                calendar BOOLEAN NOT NULL DEFAULT TRUE
            )
            """
        )
        conn.execute(
            """
            CREATE TABLE IF NOT EXISTS pending_users (
                username TEXT PRIMARY KEY,
                metrics BOOLEAN NOT NULL DEFAULT TRUE,
                events BOOLEAN NOT NULL DEFAULT TRUE,
                calendar BOOLEAN NOT NULL DEFAULT TRUE
            )
            """
        )
        conn.execute(
            """
            CREATE TABLE IF NOT EXISTS bot_state (
                chat_id BIGINT PRIMARY KEY,
                menu TEXT,
                message_id BIGINT,
                inline_message_id BIGINT
            )
            """
        )
        conn.execute(
            """
            CREATE TABLE IF NOT EXISTS meta (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            )
            """
        )
        conn.execute(
            """
            CREATE TABLE IF NOT EXISTS alert_messages (
                chat_id BIGINT NOT NULL,
                message_id BIGINT NOT NULL,
                PRIMARY KEY (chat_id, message_id)
            )
            """
        )
        conn.execute("ALTER TABLE bot_state ADD COLUMN IF NOT EXISTS inline_message_id BIGINT")
        conn.execute("ALTER TABLE bot_state ADD COLUMN IF NOT EXISTS language TEXT")
        conn.commit()
    migrate_sqlite()


def migrate_sqlite():
    if not os.path.exists(SQLITE_PATH):
        return
    with db() as conn:
        count = conn.execute("SELECT COUNT(*) FROM events").fetchone()[0]
        migrated = conn.execute("SELECT value FROM meta WHERE key = 'sqlite_migrated'").fetchone()
        if count or migrated:
            return
        src = sqlite3.connect(SQLITE_PATH)
        rows = src.execute("SELECT at, state FROM events ORDER BY id").fetchall()
        src.close()
        for at, state in rows:
            conn.execute("INSERT INTO events(at, state) VALUES (%s, %s)", (at, int(state)))
        conn.execute(
            "INSERT INTO meta(key, value) VALUES ('sqlite_migrated', %s)",
            (str(len(rows)),),
        )
        conn.commit()
        print("migrated", len(rows), "events", flush=True)


def latest_state():
    with db() as conn:
        row = conn.execute("SELECT state FROM events ORDER BY at DESC, id DESC LIMIT 1").fetchone()
    return None if row is None else int(row[0])


def record_state(state):
    if latest_state() == state:
        return False
    with db() as conn:
        conn.execute(
            "INSERT INTO events(at, state) VALUES (%s, %s)",
            (datetime.now().strftime("%Y-%m-%d %H:%M:%S"), int(state)),
        )
        conn.commit()
    return True


def aec_config():
    with open(AEC_PATH, "r", encoding="utf-8") as handle:
        return json.load(handle)


def md5_hex(text):
    return hashlib.md5(text.encode("utf-8")).hexdigest()


def aec_request(method, path, token_value=None, query=None, body=None):
    url = AEC_BASE + path
    if query:
        url += "?" + urllib.parse.urlencode(query)
    data = None
    headers = {
        "Accept": "application/json",
        "Accept-Language": "ru-RU",
        "projectType": "1",
        "User-Agent": "InvertorApi/1.0",
    }
    if token_value:
        headers["token"] = token_value
    if method == "POST":
        data = json.dumps(body if body is not None else {}).encode("utf-8")
        headers["Content-Type"] = "application/json"
    req = urllib.request.Request(url, data=data, headers=headers, method=method)
    with urllib.request.urlopen(req, context=ssl.create_default_context(), timeout=20) as resp:
        return json.loads(resp.read().decode("utf-8"))


def aec_login():
    global _aec_token
    cfg = aec_config()
    last_error = "login failed"
    for candidate in (md5_hex(cfg.get("password") or ""), cfg.get("password") or ""):
        resp = aec_request(
            "POST",
            "/user/login",
            body={
                "email": cfg.get("email") or "",
                "password": candidate,
                "phoneOs": 1,
                "phoneModel": "Windows",
                "appVersion": "V1.1",
            },
        )
        if int(resp.get("result", -1)) == 0:
            token_value = ((resp.get("obj") or {}).get("token")) or ""
            if token_value:
                _aec_token = token_value
                return
        last_error = str(resp.get("msg") or last_error)
    raise RuntimeError(last_error)


def first_plant_id():
    resp = aec_request("GET", "/plant/getPlantVos", token_value=_aec_token)
    if int(resp.get("result", -1)) != 0:
        raise RuntimeError(str(resp.get("msg") or "plants failed"))
    obj = resp.get("obj")
    items = obj if isinstance(obj, list) else []
    if isinstance(obj, dict):
        items = obj.get("dataList") or obj.get("list") or []
    if not items:
        raise RuntimeError("no plants")
    plant = items[0] or {}
    plant_id = plant.get("id") or plant.get("plantId")
    if not plant_id:
        raise RuntimeError("no plant id")
    return str(plant_id)


def parse_number(value):
    if value is None:
        return None
    text = str(value).strip().lower().replace(",", ".")
    for suffix in ("kwh", "khz", "kva", "kw", "wh", "hz", "va", "°c", "℃", "w", "v", "a", "%"):
        if text.endswith(suffix):
            text = text[: -len(suffix)].strip()
            break
    if not text or text in ("--", "-"):
        return None
    try:
        return float(text)
    except ValueError:
        return None


def walk_strings(node, out):
    if isinstance(node, dict):
        for key, value in node.items():
            if isinstance(value, (dict, list)):
                walk_strings(value, out)
            elif value is not None and key not in out:
                out[str(key)] = str(value)
    elif isinstance(node, list):
        for item in node:
            walk_strings(item, out)


def find_field(fields, names):
    for name in names:
        if name in fields and fields[name] not in ("", None):
            return fields[name]
    lowered = {k.lower(): v for k, v in fields.items()}
    for name in names:
        value = lowered.get(name.lower())
        if value not in ("", None):
            return value
    return None


def split_power(bat_power, charge_state):
    if bat_power is None:
        return None, None
    abs_power = abs(bat_power)
    state = (charge_state or "").lower().replace(" ", "")
    charging = bat_power < 0 or (
        ("заряд" in state or "charge" in state)
        and "нетзаряд" not in state
        and "разряд" not in state
    )
    discharging = "разряд" in state or "discharge" in state
    if charging and not discharging:
        return abs_power, 0.0
    if discharging or bat_power > 0:
        return 0.0, abs_power
    return 0.0, 0.0


def detect_grid(purchase, discharge, previous, grid_voltage=None):
    if purchase is None or discharge is None:
        return previous
    purchase_w = round(abs(purchase))
    discharge_w = round(discharge)
    voltage_present = grid_voltage is not None and grid_voltage >= 90
    if purchase_w <= 0 and discharge_w > 0 and not voltage_present:
        return 0
    if (purchase_w > 0 and discharge_w <= 0) or (voltage_present and discharge_w <= 0):
        return 1
    if purchase_w > 0 or voltage_present:
        return 1
    if previous is None:
        return 0
    return previous


def device_sn(plant_id):
    global _device_sn
    if _device_sn:
        return _device_sn
    resp = aec_request("GET", "/energy/getHomeControlSn/" + plant_id, token_value=_aec_token)
    items = resp.get("obj") or []
    if items:
        _device_sn = str(items[0].get("deviceSn") or items[0].get("datalogSn") or "")
    return _device_sn


def fetch_snapshot():
    plant_id = first_plant_id()
    home_resp = aec_request(
        "POST",
        "/energy/getHomeCountData",
        token_value=_aec_token,
        query={"plantId": plant_id, "deviceSn": ""},
        body={},
    )
    if int(home_resp.get("result", -1)) != 0:
        msg = str(home_resp.get("msg") or "")
        if "логин" in msg.lower() or "login" in msg.lower():
            raise PermissionError(msg)
        raise RuntimeError(msg or "home data failed")
    home = home_resp.get("obj") or {}
    sn = device_sn(plant_id) or str(home.get("systemSn") or home.get("solarSn") or "")
    fields = {}
    walk_strings(home, fields)
    if sn:
        device_resp = aec_request(
            "POST",
            "/device/getDeviceBySn",
            token_value=_aec_token,
            query={
                "deviceType": "55",
                "sn": sn,
                "time": datetime.now().strftime("%Y-%m-%d"),
            },
            body={},
        )
        if int(device_resp.get("result", -1)) == 0:
            walk_strings(device_resp.get("obj") or {}, fields)

    purchase = parse_number(home.get("gridPower"))
    if purchase is not None:
        purchase = abs(purchase)
    bat_power = parse_number(
        find_field(fields, ["Мощность заряда/разряда батареи", "batPower"])
    )
    charge_state = find_field(fields, ["Состояние зарядки", "devicePowerWorkModeText"]) or ""
    charge, discharge = split_power(bat_power, charge_state)
    grid_voltage = parse_number(find_field(fields, ["Напряжение сети фазы А", "Напряжение сети фазы A"]))
    previous = latest_state()
    grid = detect_grid(purchase, discharge, previous, grid_voltage)
    metrics = {
        "grid": "on" if grid == 1 else "off" if grid == 0 else "unknown",
        "soc": parse_number(find_field(fields, ["Емкость батареи в процентах", "batSoc"])),
        "batteryVoltage": parse_number(find_field(fields, ["Положительное напряжение батареи"])),
        "batteryTemp": parse_number(find_field(fields, ["Температура батареи", "Температура CHG"])),
        "load": parse_number(find_field(fields, ["A-фазная активная мощность нагрузки", "loadPower"])),
        "charge": charge,
        "discharge": discharge,
        "gridVoltage": parse_number(find_field(fields, ["Напряжение сети фазы А", "Напряжение сети фазы A"])),
        "purchase": purchase,
        "updatedAt": datetime.now().strftime("%Y-%m-%d %H:%M:%S"),
    }
    return metrics, grid


def calendar_minutes(day):
    plant_id = first_plant_id()
    sn = device_sn(plant_id)
    if not sn:
        return None
    resp = aec_request(
        "POST",
        "/device/getDeviceBySn",
        token_value=_aec_token,
        query={"deviceType": "55", "sn": sn, "time": day.strftime("%Y-%m-%d")},
        body={},
    )
    if int(resp.get("result", -1)) != 0:
        return None
    chart = (resp.get("obj") or {}).get("chartMap") or {}
    series = None
    for key, value in chart.items():
        if key and "Напряжение сети" in str(key):
            series = value
            break
    if not isinstance(series, dict):
        return None
    now = datetime.now()
    on_slots = 0
    known = 0
    for key, value in series.items():
        if str(key).lower() == "unit":
            continue
        try:
            hour, minute = [int(part) for part in str(key).split(":")[:2]]
            stamp = day.replace(hour=hour, minute=minute, second=0, microsecond=0)
        except Exception:
            continue
        if stamp.date() != day.date():
            continue
        if day.date() == now.date() and stamp > now:
            continue
        raw = "" if value is None else str(value).strip()
        if not raw:
            continue
        known += 1
        volts = parse_number(raw)
        if volts is not None and volts >= 90:
            on_slots += 1
    if known == 0:
        return None
    return on_slots * 5


def format_duration(minutes):
    if minutes is None or minutes < 0:
        return "—"
    return "%02d:%02d" % (minutes // 60, minutes % 60)


def telegram(method, payload):
    token = env("BOT_TOKEN")
    if not token:
        return None
    data = json.dumps(payload).encode("utf-8")
    req = urllib.request.Request(
        "https://api.telegram.org/bot%s/%s" % (token, method),
        data=data,
        headers={"Content-Type": "application/json"},
        method="POST",
    )
    try:
        with urllib.request.urlopen(req, timeout=20) as resp:
            return json.loads(resp.read().decode("utf-8"))
    except Exception as exc:
        print("telegram error", exc, flush=True)
        return None


def alert_text(state, language):
    code = language if language in ("en", "ru", "uk") else "en"
    if state == 1:
        label = {"en": "Power on", "ru": "Есть свет", "uk": "Є світло"}[code]
        return "🟢 <b>%s</b>" % label
    label = {"en": "Power off", "ru": "Нет света", "uk": "Немає світла"}[code]
    return "🔴 <b>%s</b>" % label


def chat_language(chat_id):
    with db() as conn:
        row = conn.execute("SELECT language FROM bot_state WHERE chat_id = %s", (chat_id,)).fetchone()
    if row and row[0] in ("en", "ru", "uk"):
        return row[0]
    return "en"


def notify_users(state):
    admin_id = env("ADMIN_ID")
    chat_ids = []
    if admin_id:
        chat_ids.append(int(admin_id))
    with db() as conn:
        rows = conn.execute("SELECT id FROM users WHERE events = TRUE").fetchall()
    for row in rows:
        if int(row[0]) not in chat_ids:
            chat_ids.append(int(row[0]))
    for chat_id in chat_ids:
        text = alert_text(state, chat_language(chat_id))
        sent = telegram("sendMessage", {"chat_id": chat_id, "text": text, "parse_mode": "HTML"})
        message_id = ((sent or {}).get("result") or {}).get("message_id")
        if message_id:
            with db() as conn:
                conn.execute(
                    "INSERT INTO alert_messages(chat_id, message_id) VALUES (%s, %s) ON CONFLICT DO NOTHING",
                    (chat_id, int(message_id)),
                )
                conn.commit()


def poll_loop():
    global _metrics, _aec_token
    stable = None
    pending = None
    pending_count = 0
    while True:
        try:
            if not _aec_token:
                aec_login()
            metrics, current = fetch_snapshot()
            with _lock:
                _metrics = metrics
            if current is None:
                time.sleep(POLL_SECONDS)
                continue
            if stable is None:
                stable = current
                if record_state(current):
                    notify_users(current)
            elif current == stable:
                pending = None
                pending_count = 0
            elif current != pending:
                pending = current
                pending_count = 1
            else:
                pending_count += 1
                if pending_count >= 2:
                    stable = current
                    pending = None
                    pending_count = 0
                    if record_state(current):
                        notify_users(current)
        except PermissionError:
            _aec_token = ""
        except Exception as exc:
            print("poll error", exc, flush=True)
            _aec_token = ""
        time.sleep(POLL_SECONDS)


def authorized(header):
    return header == "Bearer " + env("API_TOKEN")


class Handler(BaseHTTPRequestHandler):
    def log_message(self, fmt, *args):
        return

    def send_json(self, code, payload):
        data = json.dumps(payload, ensure_ascii=False).encode("utf-8")
        self.send_response(code)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def read_json(self):
        length = int(self.headers.get("Content-Length", "0") or "0")
        if length <= 0:
            return {}
        return json.loads(self.rfile.read(length).decode("utf-8"))

    def do_GET(self):
        if not authorized(self.headers.get("Authorization", "")):
            self.send_json(401, {"error": "unauthorized"})
            return
        parsed = urlparse(self.path)
        query = parse_qs(parsed.query)
        if parsed.path == "/events":
            self.handle_events(query)
            return
        if parsed.path == "/metrics":
            with _lock:
                payload = dict(_metrics)
            self.send_json(200, payload)
            return
        if parsed.path == "/calendar":
            day_text = (query.get("day") or [datetime.now().strftime("%Y-%m-%d")])[0]
            try:
                day = datetime.strptime(day_text, "%Y-%m-%d")
            except ValueError:
                self.send_json(400, {"error": "bad day"})
                return
            try:
                if not _aec_token:
                    aec_login()
                minutes = calendar_minutes(day)
            except Exception as exc:
                self.send_json(502, {"error": str(exc)})
                return
            self.send_json(200, {"day": day_text, "minutes": minutes, "text": format_duration(minutes)})
            return
        if parsed.path == "/users":
            with db() as conn:
                rows = conn.execute(
                    "SELECT id, username, metrics, events, calendar FROM users ORDER BY id"
                ).fetchall()
                pending = conn.execute(
                    "SELECT username, metrics, events, calendar FROM pending_users ORDER BY username"
                ).fetchall()
            self.send_json(
                200,
                {
                    "users": [
                        {
                            "id": row[0],
                            "username": row[1],
                            "metrics": row[2],
                            "events": row[3],
                            "calendar": row[4],
                        }
                        for row in rows
                    ],
                    "pending": [
                        {
                            "username": row[0],
                            "metrics": row[1],
                            "events": row[2],
                            "calendar": row[3],
                        }
                        for row in pending
                    ],
                },
            )
            return
        if parsed.path == "/access":
            user_id = int((query.get("id") or ["0"])[0])
            username = ((query.get("username") or [""])[0] or "").lstrip("@").lower()
            admin_id = int(env("ADMIN_ID") or "0")
            if user_id == admin_id:
                self.send_json(200, {"allowed": True, "admin": True, "metrics": True, "events": True, "calendar": True})
                return
            with db() as conn:
                row = conn.execute(
                    "SELECT id, username, metrics, events, calendar FROM users WHERE id = %s",
                    (user_id,),
                ).fetchone()
                if row is None and username:
                    pending = conn.execute(
                        "SELECT username, metrics, events, calendar FROM pending_users WHERE lower(username) = %s",
                        (username,),
                    ).fetchone()
                    if pending:
                        conn.execute(
                            "INSERT INTO users(id, username, metrics, events, calendar) VALUES (%s, %s, %s, %s, %s) ON CONFLICT (id) DO NOTHING",
                            (user_id, pending[0], pending[1], pending[2], pending[3]),
                        )
                        conn.execute("DELETE FROM pending_users WHERE lower(username) = %s", (username,))
                        conn.commit()
                        row = (user_id, pending[0], pending[1], pending[2], pending[3])
            if row is None:
                self.send_json(200, {"allowed": False, "admin": False})
                return
            self.send_json(
                200,
                {
                    "allowed": True,
                    "admin": False,
                    "metrics": row[2],
                    "events": row[3],
                    "calendar": row[4],
                },
            )
            return
        if parsed.path == "/alert":
            chat_id = int((query.get("chat_id") or ["0"])[0])
            message_id = int((query.get("message_id") or ["0"])[0])
            with db() as conn:
                row = conn.execute(
                    "SELECT 1 FROM alert_messages WHERE chat_id = %s AND message_id = %s",
                    (chat_id, message_id),
                ).fetchone()
            self.send_json(200, {"alert": bool(row)})
            return
        if parsed.path == "/bot-state":
            chat_id = int((query.get("chat_id") or ["0"])[0])
            with db() as conn:
                row = conn.execute(
                    "SELECT menu, message_id, inline_message_id, language FROM bot_state WHERE chat_id = %s",
                    (chat_id,),
                ).fetchone()
            if not row:
                self.send_json(200, {})
                return
            self.send_json(200, {"menu": row[0], "message_id": row[1], "inline_message_id": row[2], "language": row[3] or ""})
            return
        self.send_json(404, {"error": "not found"})

    def handle_events(self, query):
        start = (query.get("from") or [""])[0].strip()
        end = (query.get("to") or [""])[0].strip()
        with db() as conn:
            if start and end:
                rows = conn.execute(
                    "SELECT at, state FROM events WHERE at >= %s AND at < %s ORDER BY at DESC, id DESC",
                    (start, end),
                ).fetchall()
                older = conn.execute("SELECT 1 FROM events WHERE at < %s LIMIT 1", (start,)).fetchone()
            else:
                rows = conn.execute(
                    "SELECT at, state FROM events ORDER BY id DESC LIMIT 300"
                ).fetchall()
                older = None
            latest = conn.execute(
                "SELECT at, state FROM events ORDER BY at DESC, id DESC LIMIT 1"
            ).fetchone()
        payload = {
            "events": [
                {"at": row[0].strftime("%Y-%m-%d %H:%M:%S"), "state": int(row[1])}
                for row in rows
            ],
            "hasOlder": bool(older),
        }
        if latest:
            payload["latest"] = {
                "at": latest[0].strftime("%Y-%m-%d %H:%M:%S"),
                "state": int(latest[1]),
            }
        self.send_json(200, payload)

    def do_POST(self):
        if not authorized(self.headers.get("Authorization", "")):
            self.send_json(401, {"error": "unauthorized"})
            return
        parsed = urlparse(self.path)
        body = self.read_json()
        if parsed.path == "/users":
            raw = str(body.get("user") or "").strip()
            if not raw:
                self.send_json(400, {"error": "empty"})
                return
            raw = raw.lstrip("@").strip()
            if raw.isdigit():
                with db() as conn:
                    conn.execute(
                        "INSERT INTO users(id, username) VALUES (%s, %s) ON CONFLICT (id) DO NOTHING",
                        (int(raw), None),
                    )
                    conn.commit()
                self.send_json(200, {"ok": True, "id": int(raw)})
                return
            username = raw.lstrip("@").strip()
            if not username:
                self.send_json(400, {"error": "empty"})
                return
            with db() as conn:
                conn.execute(
                    "INSERT INTO pending_users(username) VALUES (%s) ON CONFLICT (username) DO NOTHING",
                    (username,),
                )
                conn.commit()
            self.send_json(200, {"ok": True, "username": username})
            return
        if parsed.path == "/users/toggle":
            user_id = int(body.get("id"))
            field = str(body.get("field") or "")
            if field not in ("metrics", "events", "calendar"):
                self.send_json(400, {"error": "bad field"})
                return
            with db() as conn:
                conn.execute(
                    "UPDATE users SET %s = NOT %s WHERE id = %%s" % (field, field),
                    (user_id,),
                )
                conn.commit()
            self.send_json(200, {"ok": True})
            return
        if parsed.path == "/users/delete":
            user_id = int(body.get("id"))
            with db() as conn:
                conn.execute("DELETE FROM users WHERE id = %s", (user_id,))
                conn.commit()
            self.send_json(200, {"ok": True})
            return
        if parsed.path == "/bot-state":
            with db() as conn:
                conn.execute(
                    """
                    INSERT INTO bot_state(chat_id, menu, message_id, inline_message_id)
                    VALUES (%s, %s, %s, %s)
                    ON CONFLICT (chat_id) DO UPDATE SET
                        menu = EXCLUDED.menu,
                        message_id = EXCLUDED.message_id,
                        inline_message_id = EXCLUDED.inline_message_id
                    """,
                    (
                        int(body.get("chat_id")),
                        body.get("menu"),
                        body.get("message_id"),
                        body.get("inline_message_id"),
                    ),
                )
                conn.commit()
            self.send_json(200, {"ok": True})
            return
        if parsed.path == "/bot-language":
            chat_id = int(body.get("chat_id"))
            language = body.get("language") or "en"
            if language not in ("en", "ru", "uk"):
                language = "en"
            with db() as conn:
                conn.execute(
                    """
                    INSERT INTO bot_state(chat_id, language)
                    VALUES (%s, %s)
                    ON CONFLICT (chat_id) DO UPDATE SET language = EXCLUDED.language
                    """,
                    (chat_id, language),
                )
                conn.commit()
            self.send_json(200, {"ok": True})
            return
        self.send_json(404, {"error": "not found"})


if __name__ == "__main__":
    init_db()
    threading.Thread(target=poll_loop, daemon=True).start()
    ThreadingHTTPServer((HOST, PORT), Handler).serve_forever()
