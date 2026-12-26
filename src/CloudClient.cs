using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace InvertorMonitor
{
    internal sealed class PlantInfo
    {
        public string Id;
        public string Name;
    }

    internal sealed class DeviceRef
    {
        public string Sn;
        public string Name;
        public object Type;
        public string DatalogSn;
    }

    internal sealed class CloudClient
    {
        public const string BaseUrl = "https://monitor.ai-ec.cloud:8443";

        private readonly CookieContainer _cookies = new CookieContainer();
        public string Token = "";
        public string LastError = "";

        public CloudClient()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            ServicePointManager.Expect100Continue = false;
        }

        public bool Login(string email, string password)
        {
            LastError = "";
            if (TryLogin(email, Md5(password)))
                return true;
            string firstError = LastError;
            if (TryLogin(email, password))
                return true;
            if (string.IsNullOrEmpty(LastError))
                LastError = firstError;
            return false;
        }

        private bool TryLogin(string email, string password)
        {
            Dictionary<string, object> body = new Dictionary<string, object>();
            body["email"] = email;
            body["password"] = password;
            body["phoneOs"] = 1;
            body["phoneModel"] = "Windows";
            body["appVersion"] = "V1.1";

            Dictionary<string, object> resp = Post("/user/login", null, body);
            if (resp == null)
                return false;
            int result = JsonUtil.GetInt(resp, "result", -1);
            if (result != 0)
            {
                LastError = JsonUtil.GetString(resp, "msg") ?? ("Ошибка входа, код " + result);
                return false;
            }
            Dictionary<string, object> obj = JsonUtil.AsDict(JsonUtil.Get(resp, "obj"));
            Token = obj != null ? (JsonUtil.GetString(obj, "token") ?? "") : "";
            if (string.IsNullOrEmpty(Token))
            {
                LastError = "Сервер не вернул токен.";
                return false;
            }
            return true;
        }

        public List<PlantInfo> GetPlants()
        {
            List<PlantInfo> plants = new List<PlantInfo>();
            Dictionary<string, object> resp = Get("/plant/getPlantVos", null);
            EnsureOk(resp);
            IList list = JsonUtil.AsList(JsonUtil.Get(resp, "obj"));
            if (list == null)
            {
                Dictionary<string, object> obj = JsonUtil.AsDict(JsonUtil.Get(resp, "obj"));
                if (obj != null)
                    list = JsonUtil.AsList(JsonUtil.Get(obj, "dataList") ?? JsonUtil.Get(obj, "list"));
            }
            if (list == null)
                return plants;
            foreach (object item in list)
            {
                Dictionary<string, object> dict = JsonUtil.AsDict(item);
                if (dict == null)
                    continue;
                PlantInfo p = new PlantInfo();
                p.Id = FirstString(dict, "id", "plantId", "senceId", "sceneId");
                p.Name = FirstString(dict, "plantName", "name", "sceneName") ?? p.Id;
                if (!string.IsNullOrEmpty(p.Id))
                    plants.Add(p);
            }
            return plants;
        }

        public string GetHomeControlSn(string plantId)
        {
            Dictionary<string, object> resp = Get("/energy/getHomeControlSn/" + plantId, null);
            if (resp == null)
                return "";
            IList list = JsonUtil.AsList(JsonUtil.Get(resp, "obj"));
            if (list == null || list.Count == 0)
                return "";
            Dictionary<string, object> first = JsonUtil.AsDict(list[0]);
            if (first == null)
                return "";
            return FirstString(first, "deviceSn", "datalogSn", "sn") ?? "";
        }

        public Dictionary<string, object> GetHomeCountData(string plantId, string deviceSn)
        {
            Dictionary<string, string> query = new Dictionary<string, string>();
            query["plantId"] = plantId;
            query["deviceSn"] = deviceSn ?? "";
            Dictionary<string, object> resp = Post("/energy/getHomeCountData", query, null);
            if (resp == null)
                return null;
            if (IsAuthExpired(resp))
                throw new InvalidOperationException("Сессия истекла");
            return JsonUtil.AsDict(JsonUtil.Get(resp, "obj"));
        }

        public List<DeviceRef> GetDevices(string plantId)
        {
            List<DeviceRef> devices = new List<DeviceRef>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int[] types = new int[] { 1, 0, 2, 3, 4, 5 };
            foreach (int type in types)
            {
                Dictionary<string, object> body = new Dictionary<string, object>();
                body["pageNow"] = 1;
                body["pageSize"] = 100;
                Dictionary<string, object> map = new Dictionary<string, object>();
                map["plantId"] = ParsePlantId(plantId);
                map["type"] = type;
                body["map"] = map;
                Dictionary<string, object> resp = Post("/device/getDevicePage", null, body);
                if (resp == null)
                    continue;
                Dictionary<string, object> obj = JsonUtil.AsDict(JsonUtil.Get(resp, "obj"));
                IList list = null;
                if (obj != null)
                    list = JsonUtil.AsList(JsonUtil.Get(obj, "dataList") ?? JsonUtil.Get(obj, "list"));
                if (list == null)
                    list = JsonUtil.AsList(JsonUtil.Get(resp, "obj"));
                if (list == null)
                    continue;
                foreach (object item in list)
                {
                    Dictionary<string, object> dict = JsonUtil.AsDict(item);
                    if (dict == null)
                        continue;
                    DeviceRef d = new DeviceRef();
                    d.Sn = FirstString(dict, "deviceSn", "sn", "datalogSn");
                    d.Name = FirstString(dict, "deviceName", "name") ?? d.Sn;
                    d.Type = JsonUtil.Get(dict, "deviceType") ?? JsonUtil.Get(dict, "type");
                    d.DatalogSn = FirstString(dict, "datalogSn");
                    if (string.IsNullOrEmpty(d.Sn) || seen.Contains(d.Sn))
                        continue;
                    seen.Add(d.Sn);
                    devices.Add(d);
                }
                if (devices.Count > 0 && type == 1)
                    break;
            }
            return devices;
        }

        public Dictionary<string, object> GetDeviceBySn(object deviceType, string sn)
        {
            return GetDeviceBySn(deviceType, sn, DateTime.Now);
        }

        public Dictionary<string, object> GetDeviceBySn(object deviceType, string sn, DateTime day)
        {
            Dictionary<string, string> query = new Dictionary<string, string>();
            query["deviceType"] = deviceType == null ? "" : Convert.ToString(deviceType);
            query["sn"] = sn;
            query["time"] = day.ToString("yyyy-MM-dd");
            Dictionary<string, object> resp = Post("/device/getDeviceBySn", query, null);
            if (resp == null)
                return null;
            if (IsAuthExpired(resp))
                throw new InvalidOperationException("Сессия истекла");
            return JsonUtil.AsDict(JsonUtil.Get(resp, "obj"));
        }

        public Dictionary<string, object> GetMasterDevices(string plantId)
        {
            Dictionary<string, string> query = new Dictionary<string, string>();
            query["plantId"] = plantId;
            Dictionary<string, object> resp = Get("/device/getMasterDeviceList", query);
            if (resp == null)
                return null;
            return resp;
        }

        private void EnsureOk(Dictionary<string, object> resp)
        {
            if (resp == null)
                throw new InvalidOperationException(string.IsNullOrEmpty(LastError) ? "Нет ответа сервера" : LastError);
            if (IsAuthExpired(resp))
                throw new InvalidOperationException("Сессия истекла");
            int result = JsonUtil.GetInt(resp, "result", 0);
            if (result != 0)
                throw new InvalidOperationException(JsonUtil.GetString(resp, "msg") ?? ("Ошибка API, код " + result));
        }

        private static bool IsAuthExpired(Dictionary<string, object> resp)
        {
            if (resp == null)
                return false;
            int result = JsonUtil.GetInt(resp, "result", 0);
            if (result == 10000)
                return true;
            string msg = JsonUtil.GetString(resp, "msg") ?? "";
            return msg.IndexOf("Please login", StringComparison.OrdinalIgnoreCase) >= 0
                || msg.IndexOf("请登录", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private Dictionary<string, object> Get(string path, Dictionary<string, string> query)
        {
            return Request("GET", path, query, null);
        }

        private Dictionary<string, object> Post(string path, Dictionary<string, string> query, object body)
        {
            return Request("POST", path, query, body);
        }

        private Dictionary<string, object> Request(string method, string path, Dictionary<string, string> query, object body)
        {
            LastError = "";
            string url = BaseUrl + path;
            if (query != null && query.Count > 0)
            {
                List<string> parts = new List<string>();
                foreach (KeyValuePair<string, string> kv in query)
                    parts.Add(Uri.EscapeDataString(kv.Key) + "=" + Uri.EscapeDataString(kv.Value ?? ""));
                url += "?" + string.Join("&", parts.ToArray());
            }

            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = method;
                req.Timeout = 8000;
                req.ReadWriteTimeout = 8000;
                req.CookieContainer = _cookies;
                req.Accept = "application/json";
                req.UserAgent = "InvertorMonitor/1.0";
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                req.Headers.Add("Accept-Language", "ru-RU");
                req.Headers.Add("projectType", "1");
                if (!string.IsNullOrEmpty(Token))
                    req.Headers.Add("token", Token);

                if (method == "POST")
                {
                    req.ContentType = "application/json";
                    string json = body == null ? "{}" : JsonUtil.Serialize(body);
                    byte[] bytes = Encoding.UTF8.GetBytes(json);
                    req.ContentLength = bytes.Length;
                    using (Stream stream = req.GetRequestStream())
                        stream.Write(bytes, 0, bytes.Length);
                }

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream stream = resp.GetResponseStream())
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                {
                    string text = reader.ReadToEnd();
                    Dictionary<string, object> parsed = JsonUtil.ParseObject(text);
                    string logBody = RedactSecrets(text ?? "");
                    if (logBody.Length > 2500)
                        logBody = logBody.Substring(0, 2500) + "...";
                    DebugLog.Write(method + " " + path + " -> " + (parsed == null ? "non-json" : ("result=" + JsonUtil.GetInt(parsed, "result", -1) + " msg=" + JsonUtil.GetString(parsed, "msg"))) + " body=" + logBody);
                    if (parsed == null)
                    {
                        LastError = "Сервер вернул не JSON.";
                        return null;
                    }
                    return parsed;
                }
            }
            catch (WebException ex)
            {
                LastError = ReadWebError(ex);
                DebugLog.Write(method + " " + path + " ERROR " + LastError);
                return null;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                DebugLog.Write(method + " " + path + " ERROR " + LastError);
                return null;
            }
        }

        private static string ReadWebError(WebException ex)
        {
            try
            {
                if (ex.Response != null)
                {
                    using (Stream stream = ex.Response.GetResponseStream())
                    using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                    {
                        string text = reader.ReadToEnd();
                        Dictionary<string, object> parsed = JsonUtil.ParseObject(text);
                        if (parsed != null)
                            return JsonUtil.GetString(parsed, "msg") ?? text;
                        if (!string.IsNullOrEmpty(text))
                            return text;
                    }
                }
            }
            catch
            {
            }
            return ex.Message;
        }

        private static string FirstString(Dictionary<string, object> dict, params string[] keys)
        {
            foreach (string key in keys)
            {
                string value = JsonUtil.GetString(dict, key);
                if (!string.IsNullOrEmpty(value))
                    return value;
            }
            return null;
        }

        private static object ParsePlantId(string plantId)
        {
            long n;
            if (long.TryParse(plantId, out n))
                return n;
            return plantId;
        }

        private static string RedactSecrets(string text)
        {
            if (string.IsNullOrEmpty(text))
                return "";
            return System.Text.RegularExpressions.Regex.Replace(
                text,
                "\"token\"\\s*:\\s*\"[^\"]*\"",
                "\"token\":\"***\"");
        }

        private static string Md5(string value)
        {
            using (MD5 md5 = MD5.Create())
            {
                byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes(value ?? ""));
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < hash.Length; i++)
                    sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }
    }
}
