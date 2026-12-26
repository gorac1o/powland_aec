using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace InvertorMonitor
{
    internal static class JsonUtil
    {
        private static readonly JavaScriptSerializer Serializer = CreateSerializer();

        private static JavaScriptSerializer CreateSerializer()
        {
            JavaScriptSerializer s = new JavaScriptSerializer();
            s.MaxJsonLength = 8 * 1024 * 1024;
            return s;
        }

        public static string Serialize(object value)
        {
            return Serializer.Serialize(value);
        }

        public static Dictionary<string, object> ParseObject(string json)
        {
            if (string.IsNullOrEmpty(json))
                return null;
            object parsed = Serializer.DeserializeObject(json);
            return parsed as Dictionary<string, object>;
        }

        public static Dictionary<string, object> AsDict(object value)
        {
            return value as Dictionary<string, object>;
        }

        public static object Get(Dictionary<string, object> dict, string key)
        {
            if (dict == null || key == null)
                return null;
            object value;
            if (dict.TryGetValue(key, out value))
                return value;
            foreach (KeyValuePair<string, object> pair in dict)
            {
                if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase))
                    return pair.Value;
            }
            return null;
        }

        public static string GetString(Dictionary<string, object> dict, string key)
        {
            object value = Get(dict, key);
            if (value == null)
                return null;
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        public static int GetInt(Dictionary<string, object> dict, string key, int fallback)
        {
            object value = Get(dict, key);
            if (value == null)
                return fallback;
            try
            {
                return Convert.ToInt32(value, CultureInfo.InvariantCulture);
            }
            catch
            {
                int parsed;
                if (int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out parsed))
                    return parsed;
                return fallback;
            }
        }

        public static IList AsList(object value)
        {
            if (value == null)
                return null;
            IList list = value as IList;
            if (list != null)
                return list;
            object[] arr = value as object[];
            if (arr != null)
                return arr;
            return null;
        }

        public static void Flatten(object node, string prefix, Dictionary<string, string> into)
        {
            if (node == null)
                return;

            Dictionary<string, object> dict = node as Dictionary<string, object>;
            if (dict != null)
            {
                foreach (KeyValuePair<string, object> pair in dict)
                {
                    if (string.Equals(pair.Key, "chartMap", StringComparison.OrdinalIgnoreCase))
                        continue;
                    string key = string.IsNullOrEmpty(prefix) ? pair.Key : prefix + "." + pair.Key;
                    Flatten(pair.Value, key, into);
                }
                return;
            }

            IList list = AsList(node);
            if (list != null && !(node is string))
            {
                for (int i = 0; i < list.Count; i++)
                    Flatten(list[i], prefix + "[" + i + "]", into);
                return;
            }

            if (!string.IsNullOrEmpty(prefix))
                into[prefix] = Convert.ToString(node, CultureInfo.InvariantCulture);
        }

        public static string FindValue(Dictionary<string, string> flat, params string[] needles)
        {
            if (flat == null || needles == null)
                return null;

            foreach (string needle in needles)
            {
                string display = FindPreferred(flat, needle, "displaymap");
                if (display != null)
                    return display;
                string popup = FindPreferred(flat, needle, "popupdata");
                if (popup != null)
                    return popup;
                string live = FindPreferred(flat, needle, null);
                if (live != null)
                    return live;
            }
            return null;
        }

        public static string FindExactSuffix(Dictionary<string, string> flat, params string[] suffixes)
        {
            if (flat == null || suffixes == null)
                return null;
            foreach (string suffix in suffixes)
            {
                string display = FindSuffixPreferred(flat, suffix, "displaymap");
                if (display != null)
                    return display;
                string any = FindSuffixPreferred(flat, suffix, null);
                if (any != null)
                    return any;
            }
            return null;
        }

        private static string FindPreferred(Dictionary<string, string> flat, string needle, string requiredPart)
        {
            foreach (KeyValuePair<string, string> pair in flat)
            {
                if (IsChartKey(pair.Key))
                    continue;
                if (requiredPart != null && Normalize(pair.Key).IndexOf(requiredPart, StringComparison.Ordinal) < 0)
                    continue;
                if (KeyMatches(pair.Key, needle) && !string.IsNullOrEmpty(pair.Value))
                    return pair.Value;
            }
            return null;
        }

        private static string FindSuffixPreferred(Dictionary<string, string> flat, string suffix, string requiredPart)
        {
            string want = Normalize(suffix);
            foreach (KeyValuePair<string, string> pair in flat)
            {
                if (IsChartKey(pair.Key))
                    continue;
                if (requiredPart != null && Normalize(pair.Key).IndexOf(requiredPart, StringComparison.Ordinal) < 0)
                    continue;
                if (Normalize(pair.Key).EndsWith(want) && !string.IsNullOrEmpty(pair.Value))
                    return pair.Value;
            }
            return null;
        }

        public static bool IsChartKey(string key)
        {
            return key != null && key.IndexOf("chartMap", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool KeyMatches(string key, string needle)
        {
            if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(needle))
                return false;
            string a = Normalize(key);
            string b = Normalize(needle);
            return a == b || a.EndsWith(b) || a.Contains(b);
        }

        public static string Normalize(string value)
        {
            if (value == null)
                return "";
            return Regex.Replace(value.ToLowerInvariant(), @"[^a-z0-9а-яё]+", "");
        }

        public static double? ParseNumber(string raw)
        {
            if (string.IsNullOrEmpty(raw))
                return null;
            Match m = Regex.Match(raw.Trim(), @"[-+]?\d+(?:[.,]\d+)?");
            if (!m.Success)
                return null;
            string n = m.Value.Replace(',', '.');
            double value;
            if (double.TryParse(n, NumberStyles.Any, CultureInfo.InvariantCulture, out value))
                return value;
            return null;
        }
    }
}
