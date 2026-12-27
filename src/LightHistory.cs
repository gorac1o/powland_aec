using System;
using System.Collections.Generic;

namespace InvertorMonitor
{
    internal static class LightHistory
    {
        public static string FormatDuration(int minutes)
        {
            if (minutes < 0)
                minutes = 0;
            int hours = minutes / 60;
            int mins = minutes % 60;
            return hours.ToString("00") + ":" + mins.ToString("00");
        }

        public static string FormatTodayPhrase(int minutes, DateTime day)
        {
            if (minutes < 0)
                minutes = 0;
            int hours = minutes / 60;
            int mins = minutes % 60;
            string when = day.Date == DateTime.Today
                ? Lang.T("powerToday")
                : Lang.T("powerOnDay") + day.ToString("dd.MM");
            return when + "\r\n" + hours + " " + Lang.HourWord(hours) + " " + mins + " " + Lang.MinuteWord(mins);
        }

        public static int CountLightMinutes(Dictionary<string, object> device, DateTime day)
        {
            if (device == null)
                return -1;
            Dictionary<string, object> chart = JsonUtil.AsDict(JsonUtil.Get(device, "chartMap"));
            if (chart == null)
                return -1;

            object seriesObj = null;
            foreach (KeyValuePair<string, object> pair in chart)
            {
                if (pair.Key != null && pair.Key.IndexOf("Напряжение сети", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    seriesObj = pair.Value;
                    break;
                }
            }
            Dictionary<string, object> series = JsonUtil.AsDict(seriesObj);
            if (series == null)
                return -1;

            DateTime now = DateTime.Now;
            DateTime dayStart = day.Date;
            DateTime dayEnd = dayStart.AddDays(1);
            bool today = dayStart == now.Date;
            int onSlots = 0;
            int knownSlots = 0;

            foreach (KeyValuePair<string, object> pair in series)
            {
                if (string.Equals(pair.Key, "unit", StringComparison.OrdinalIgnoreCase))
                    continue;
                DateTime stamp;
                if (!TryParseSlot(dayStart, pair.Key, out stamp))
                    continue;
                if (stamp < dayStart || stamp >= dayEnd)
                    continue;
                if (today && stamp > now)
                    continue;

                string raw = pair.Value == null ? "" : Convert.ToString(pair.Value);
                if (string.IsNullOrEmpty(raw))
                    continue;

                knownSlots++;
                double? volts = JsonUtil.ParseNumber(raw);
                if (volts.HasValue && volts.Value >= 90)
                    onSlots++;
            }

            if (knownSlots == 0)
                return -1;
            return onSlots * 5;
        }

        private static bool TryParseSlot(DateTime day, string key, out DateTime stamp)
        {
            stamp = day.Date;
            if (string.IsNullOrEmpty(key) || key.Length < 4)
                return false;
            string[] parts = key.Split(':');
            if (parts.Length < 2)
                return false;
            int hour;
            int minute;
            if (!int.TryParse(parts[0], out hour) || !int.TryParse(parts[1], out minute))
                return false;
            if (hour < 0 || hour > 23 || minute < 0 || minute > 59)
                return false;
            stamp = day.Date.AddHours(hour).AddMinutes(minute);
            return true;
        }
    }
}
