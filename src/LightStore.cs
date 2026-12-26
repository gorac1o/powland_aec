using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;

namespace InvertorMonitor
{
    internal sealed class LightEvent
    {
        public DateTime At;
        public bool On;
    }

    internal sealed class LightHistoryPage
    {
        public List<LightEvent> Events = new List<LightEvent>();
        public bool HasOlder;
        public LightEvent Latest;
    }

    internal static class LightStore
    {
        private static string _baseUrl = "";
        private static string _token = "";

        public static bool UseServer
        {
            get { return !string.IsNullOrEmpty(_baseUrl) && !string.IsNullOrEmpty(_token); }
        }

        public static void Configure(string baseUrl, string token)
        {
            _baseUrl = (baseUrl ?? "").Trim().TrimEnd('/');
            _token = (token ?? "").Trim();
        }

        public static LightHistoryPage Fetch(DateTime from, DateTime to)
        {
            if (!UseServer)
                return FetchLocal(from, to);

            string path = "/events?from=" + Uri.EscapeDataString(from.ToString("yyyy-MM-dd HH:mm:ss"))
                + "&to=" + Uri.EscapeDataString(to.ToString("yyyy-MM-dd HH:mm:ss"));
            string json = Request("GET", path, null);
            LightHistoryPage page = new LightHistoryPage();
            if (string.IsNullOrEmpty(json))
                return page;
            Dictionary<string, object> root = JsonUtil.ParseObject(json);
            page.HasOlder = JsonUtil.GetInt(root, "hasOlder", 0) == 1
                || string.Equals(JsonUtil.GetString(root, "hasOlder"), "true", StringComparison.OrdinalIgnoreCase)
                || (JsonUtil.Get(root, "hasOlder") is bool && (bool)JsonUtil.Get(root, "hasOlder"));
            page.Latest = ReadEvent(JsonUtil.AsDict(JsonUtil.Get(root, "latest")));
            object raw = JsonUtil.Get(root, "events");
            IList items = JsonUtil.AsList(raw);
            if (items == null)
                return page;
            foreach (object item in items)
            {
                LightEvent ev = ReadEvent(JsonUtil.AsDict(item));
                if (ev != null)
                    page.Events.Add(ev);
            }
            return page;
        }

        public static void Post(bool on, DateTime at)
        {
            if (!UseServer)
            {
                SaveLocal(on, at);
                return;
            }
            Dictionary<string, object> body = new Dictionary<string, object>();
            body["at"] = at.ToString("yyyy-MM-dd HH:mm:ss");
            body["state"] = on ? 1 : 0;
            Request("POST", "/events", JsonUtil.Serialize(body));
        }

        private static string LocalPath
        {
            get { return Path.Combine(SettingsStore.Dir, "events-local.json"); }
        }

        private static List<LightEvent> LoadLocal()
        {
            List<LightEvent> list = new List<LightEvent>();
            try
            {
                if (!File.Exists(LocalPath))
                    return list;
                Dictionary<string, object> root = JsonUtil.ParseObject(File.ReadAllText(LocalPath, Encoding.UTF8));
                IList items = JsonUtil.AsList(JsonUtil.Get(root, "events"));
                if (items == null)
                    return list;
                foreach (object item in items)
                {
                    LightEvent ev = ReadEvent(JsonUtil.AsDict(item));
                    if (ev != null)
                        list.Add(ev);
                }
            }
            catch
            {
            }
            list.Sort(delegate(LightEvent a, LightEvent b) { return b.At.CompareTo(a.At); });
            return list;
        }

        private static void SaveLocal(bool on, DateTime at)
        {
            List<LightEvent> list = LoadLocal();
            if (list.Count > 0 && list[0].On == on)
                return;
            LightEvent ev = new LightEvent();
            ev.At = at;
            ev.On = on;
            list.Insert(0, ev);
            List<Dictionary<string, object>> rows = new List<Dictionary<string, object>>();
            foreach (LightEvent item in list)
            {
                Dictionary<string, object> row = new Dictionary<string, object>();
                row["at"] = item.At.ToString("yyyy-MM-dd HH:mm:ss");
                row["state"] = item.On ? 1 : 0;
                rows.Add(row);
            }
            Dictionary<string, object> root = new Dictionary<string, object>();
            root["events"] = rows;
            Directory.CreateDirectory(SettingsStore.Dir);
            File.WriteAllText(LocalPath, JsonUtil.Serialize(root), Encoding.UTF8);
        }

        private static LightHistoryPage FetchLocal(DateTime from, DateTime to)
        {
            LightHistoryPage page = new LightHistoryPage();
            List<LightEvent> all = LoadLocal();
            if (all.Count > 0)
                page.Latest = all[0];
            foreach (LightEvent ev in all)
            {
                if (ev.At < from)
                    page.HasOlder = true;
                if (ev.At >= from && ev.At < to)
                    page.Events.Add(ev);
            }
            return page;
        }

        private static LightEvent ReadEvent(Dictionary<string, object> row)
        {
            if (row == null)
                return null;
            DateTime at;
            if (!DateTime.TryParse(JsonUtil.GetString(row, "at"), out at))
                return null;
            LightEvent ev = new LightEvent();
            ev.At = at;
            ev.On = JsonUtil.GetInt(row, "state", 0) == 1;
            return ev;
        }

        private static string Request(string method, string path, string body)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(_baseUrl + path);
                req.Method = method;
                req.Timeout = 6000;
                req.ReadWriteTimeout = 6000;
                req.Accept = "application/json";
                req.Headers.Add("Authorization", "Bearer " + _token);
                if (method == "POST")
                {
                    byte[] bytes = Encoding.UTF8.GetBytes(body ?? "{}");
                    req.ContentType = "application/json";
                    req.ContentLength = bytes.Length;
                    using (Stream stream = req.GetRequestStream())
                        stream.Write(bytes, 0, bytes.Length);
                }
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream stream = resp.GetResponseStream())
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                    return reader.ReadToEnd();
            }
            catch (Exception ex)
            {
                DebugLog.Write("LIGHTSTORE " + method + " " + path + " ERROR " + ex.Message);
                return null;
            }
        }
    }
}
