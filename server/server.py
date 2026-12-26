#!/usr/bin/env python3
import hashlib
import json
import os
import sqlite3
import ssl
import threading
import time
import urllib.error
import urllib.parse
import urllib.request
from datetime import datetime
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, urlparse

ROOT = "/opt/light-history"
DB_PATH = os.path.join(ROOT, "events.db")
TOKEN_PATH = os.path.join(ROOT, "token")
AEC_PATH = os.path.join(ROOT, "aec.json")
HOST = "0.0.0.0"
PORT = 8787
AEC_BASE = "https://monitor.ai-ec.cloud:8443"
POLL_SECONDS = 15

_aec_token = ""
_lock = threading.Lock()


def token():
    with open(TOKEN_PATH, "r", encoding="utf-8") as handle:
        return handle.read().strip()


def connect():
    conn = sqlite3.connect(DB_PATH, check_same_thread=False)
    conn.execute(
        "CREATE TABLE IF NOT EXISTS events ("
        "id INTEGER PRIMARY KEY AUTOINCREMENT, "
        "at TEXT NOT NULL, "
        "state INTEGER NOT NULL CHECK(state IN (0, 1))"
        ")"
    )
    conn.commit()
    return conn


def latest_state():
    conn = connect()
    row = conn.execute(
        "SELECT state FROM events ORDER BY at DESC, id DESC LIMIT 1"
    ).fetchone()
    conn.close()
    return None if row is None else int(row[0])


def record_state(state):
    if latest_state() == state:
        return
    conn = connect()
    conn.execute(
        "INSERT INTO events(at, state) VALUES(?, ?)",
        (datetime.now().strftime("%Y-%m-%d %H:%M:%S"), int(state)),
    )
    conn.commit()
    conn.close()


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
        "User-Agent": "LightHistory/1.0",
    }
    if token_value:
        headers["token"] = token_value
    if method == "POST":
        payload = body if body is not None else {}
        data = json.dumps(payload).encode("utf-8")
        headers["Content-Type"] = "application/json"
    req = urllib.request.Request(url, data=data, headers=headers, method=method)
    context = ssl.create_default_context()
    with urllib.request.urlopen(req, context=context, timeout=20) as resp:
        return json.loads(resp.read().decode("utf-8"))


def aec_login():
    global _aec_token
    cfg = aec_config()
    email = cfg.get("email") or ""
    password = cfg.get("password") or ""
    last_error = "login failed"
    for candidate in (md5_hex(password), password):
        resp = aec_request(
            "POST",
            "/user/login",
            body={
                "email": email,
                "password": candidate,
                "phoneOs": 1,
                "phoneModel": "Windows",
                "appVersion": "V1.1",
            },
        )
        if int(resp.get("result", -1)) == 0:
            obj = resp.get("obj") or {}
            token_value = obj.get("token") or ""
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


def parse_power(value):
    if value is None:
        return None
    text = str(value).strip().lower().replace("w", "").replace(",", ".")
    if not text:
        return None
    try:
        return abs(float(text))
    except ValueError:
        return None


def read_purchase():
    plant_id = first_plant_id()
    resp = aec_request(
        "POST",
        "/energy/getHomeCountData",
        token_value=_aec_token,
        query={"plantId": plant_id, "deviceSn": ""},
        body={},
    )
    result = int(resp.get("result", -1))
    msg = str(resp.get("msg") or "")
    if result != 0:
        if "логин" in msg.lower() or "login" in msg.lower() or result in (401, 1001):
            raise PermissionError(msg)
        raise RuntimeError(msg or "home data failed")
    obj = resp.get("obj") or {}
    power = parse_power(obj.get("gridPower"))
    if power is None:
        raise RuntimeError("no purchase")
    return 1 if round(power) > 0 else 0


def poll_loop():
    stable = None
    pending = None
    pending_count = 0
    while True:
        try:
            if not _aec_token:
                aec_login()
            current = read_purchase()
            if stable is None:
                stable = current
                with _lock:
                    record_state(current)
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
                    with _lock:
                        record_state(current)
        except PermissionError:
            _aec_token = ""
        except Exception:
            _aec_token = ""
        time.sleep(POLL_SECONDS)


class Handler(BaseHTTPRequestHandler):
    def log_message(self, fmt, *args):
        return

    def authorized(self):
        header = self.headers.get("Authorization", "")
        return header == "Bearer " + token()

    def send_json(self, code, payload):
        data = json.dumps(payload, ensure_ascii=True).encode("utf-8")
        self.send_response(code)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def do_GET(self):
        if not self.authorized():
            self.send_json(401, {"error": "unauthorized"})
            return
        parsed = urlparse(self.path)
        if parsed.path != "/events":
            self.send_json(404, {"error": "not found"})
            return
        query = parse_qs(parsed.query)
        start = (query.get("from") or [""])[0].strip()
        end = (query.get("to") or [""])[0].strip()
        with _lock:
            conn = connect()
            if start and end:
                rows = conn.execute(
                    "SELECT at, state FROM events WHERE at >= ? AND at < ? ORDER BY at DESC, id DESC",
                    (start, end),
                ).fetchall()
                older = conn.execute(
                    "SELECT 1 FROM events WHERE at < ? LIMIT 1",
                    (start,),
                ).fetchone()
            else:
                rows = conn.execute(
                    "SELECT at, state FROM events ORDER BY id DESC LIMIT 300"
                ).fetchall()
                older = None
            latest = conn.execute(
                "SELECT at, state FROM events ORDER BY at DESC, id DESC LIMIT 1"
            ).fetchone()
            conn.close()
        payload = {
            "events": [{"at": at, "state": state} for at, state in rows],
            "hasOlder": bool(older),
        }
        if latest:
            payload["latest"] = {"at": latest[0], "state": latest[1]}
        self.send_json(200, payload)


if __name__ == "__main__":
    connect().close()
    threading.Thread(target=poll_loop, daemon=True).start()
    ThreadingHTTPServer((HOST, PORT), Handler).serve_forever()
