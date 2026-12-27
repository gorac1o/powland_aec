using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace InvertorMonitor
{
    internal enum GridState
    {
        Unknown = 0,
        On = 1,
        Off = 2
    }

    internal sealed class InverterSnapshot
    {
        public DateTime PolledAt = DateTime.Now;
        public string PlantName = "";
        public string DeviceName = "";
        public string DeviceSn = "";
        public string SourceNote = "";
        public GridState Grid = GridState.Unknown;
        public string GridReason = "";
        public string WorkMode = "";
        public string ChargeState = "";
        public double? BatterySoc;
        public double? BatteryVoltage;
        public double? BatteryCurrent;
        public double? BatteryTemp;
        public string BatteryTempSource = "";
        public double? LoadPower;
        public double? BatteryPower;
        public double? ChargePower;
        public double? DischargePower;
        public double? GridPurchasePower;
        public double? GridVoltage;
        public double? GridFrequency;
        public double? GridCurrent;
        public double? InverterVoltage;
        public string Fault = "";
        public string DeviceTime = "";
        public Dictionary<string, string> AllFields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public string RawJson = "";

        public string GridTitle
        {
            get
            {
                if (Grid == GridState.On)
                    return Lang.T("lightOn");
                if (Grid == GridState.Off)
                    return Lang.T("lightOff");
                return Lang.T("noData");
            }
        }

        public string GridSubtitle
        {
            get
            {
                if (Grid == GridState.On)
                    return "Сеть на месте";
                if (Grid == GridState.Off)
                    return "Питание от аккумулятора";
                return "Нет данных о сети";
            }
        }
    }

    internal static class SnapshotBuilder
    {
        public static InverterSnapshot Build(
            string plantName,
            Dictionary<string, object> home,
            List<Dictionary<string, object>> devices)
        {
            InverterSnapshot snap = new InverterSnapshot();
            snap.PlantName = plantName ?? "";
            Dictionary<string, string> flat = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            if (home != null)
                JsonUtil.Flatten(home, "home", flat);

            if (devices != null)
            {
                for (int i = 0; i < devices.Count; i++)
                {
                    Dictionary<string, object> device = devices[i];
                    if (device == null)
                        continue;
                    JsonUtil.Flatten(device, "device" + i, flat);
                    if (string.IsNullOrEmpty(snap.DeviceSn))
                        snap.DeviceSn = JsonUtil.GetString(device, "deviceSn") ?? JsonUtil.GetString(device, "sn") ?? "";
                    if (string.IsNullOrEmpty(snap.DeviceName))
                        snap.DeviceName = JsonUtil.GetString(device, "deviceName") ?? snap.DeviceSn;
                }
            }

            snap.AllFields = flat;
            FillMetrics(snap, flat);
            FillGridPurchase(snap, flat);
            DetectGridFromPurchaseAndDischarge(snap, flat);
            snap.RawJson = JsonUtil.Serialize(flat);
            DebugLog.Write(
                "SNAPSHOT grid=" + snap.Grid +
                " reason=" + snap.GridReason +
                " mode=" + snap.WorkMode +
                " gridV=" + SnapshotBuilder.Format(snap.GridVoltage, "V") +
                " gridHz=" + SnapshotBuilder.Format(snap.GridFrequency, "Hz") +
                " soc=" + SnapshotBuilder.Format(snap.BatterySoc, "%") +
                " batV=" + SnapshotBuilder.Format(snap.BatteryVoltage, "V") +
                " batTemp=" + SnapshotBuilder.Format(snap.BatteryTemp, "C") +
                " tempSrc=" + snap.BatteryTempSource +
                " load=" + SnapshotBuilder.Format(snap.LoadPower, "W") +
                " batW=" + SnapshotBuilder.Format(snap.BatteryPower, "W") +
                " charge=" + snap.ChargeState);
            return snap;
        }

        private static void FillMetrics(InverterSnapshot snap, Dictionary<string, string> flat)
        {
            snap.BatterySoc = FirstNum(flat,
                "Емкость батареи в процентах",
                "home.batSoc",
                "home.popupData.batInfo.batSOC");
            snap.BatteryVoltage = FirstNum(flat,
                "Положительное напряжение батареи",
                "home.popupData.batInfo.batVoltage",
                "home.energyFlowMetrics.battery[0]");
            snap.BatteryCurrent = FirstNum(flat,
                "Ток заряда/разряда батареи",
                "home.energyFlowMetrics.battery[1]");
            snap.LoadPower = FirstNum(flat,
                "A-фазная активная мощность нагрузки",
                "home.loadPower",
                "home.popupData.loadInfo.homeLoad");
            snap.BatteryPower = FirstNum(flat,
                "Мощность заряда/разряда батареи",
                "home.batPower");
            snap.GridVoltage = FirstNum(flat,
                "Напряжение сети фазы А",
                "home.popupData.gridInfo.gridAVoltage",
                "home.energyFlowMetrics.grid[0]");
            snap.GridFrequency = FirstNum(flat,
                "Частота сети фазы А",
                "home.popupData.gridInfo.gridFrequency",
                "home.energyFlowMetrics.grid[2]");
            snap.GridCurrent = FirstNum(flat,
                "home.popupData.gridInfo.gridACurrent",
                "home.energyFlowMetrics.grid[1]");
            snap.InverterVoltage = FirstNum(flat,
                "Напряжение основной нагрузки",
                "home.popupData.loadInfo.outputVoltage");
            snap.WorkMode = FirstText(flat,
                "Статус государственной машины",
                "Энергетический терминал-Статус батареи");
            snap.ChargeState = FirstText(flat,
                "devicePowerWorkModeText",
                "Состояние зарядки",
                "Энергетический терминал-Статус зарядки",
                "Энергетический терминал-Статус батареи");
            SplitBatteryPower(snap);
            snap.Fault = FirstText(flat, "faultCodeStr", "faultCode");
            snap.DeviceTime = FirstText(flat, "nowTimeStr", "updateTime", "deviceTime");

            string batTemp = FirstText(flat,
                "Температура батареи",
                "Температура аккумулятора",
                "Температура АКБ",
                "batTemp",
                "batteryTemp",
                "batteryTemperature");
            if (!string.IsNullOrEmpty(batTemp))
            {
                snap.BatteryTemp = JsonUtil.ParseNumber(batTemp);
                snap.BatteryTempSource = "battery";
            }
            else
            {
                string chg = FirstText(flat, "Температура CHG");
                snap.BatteryTemp = JsonUtil.ParseNumber(chg);
                snap.BatteryTempSource = string.IsNullOrEmpty(chg) ? "" : "CHG";
            }

            string model = FirstText(flat, "Модель устройства");
            if (!string.IsNullOrEmpty(model))
                snap.DeviceName = model;
            else if (string.IsNullOrEmpty(snap.DeviceName))
                snap.DeviceName = snap.DeviceSn;
        }

        private static void SplitBatteryPower(InverterSnapshot snap)
        {
            snap.ChargePower = 0;
            snap.DischargePower = 0;
            if (!snap.BatteryPower.HasValue)
            {
                snap.ChargePower = null;
                snap.DischargePower = null;
                return;
            }

            double abs = Math.Abs(snap.BatteryPower.Value);
            string state = JsonUtil.Normalize(snap.ChargeState ?? "");
            bool charging = snap.BatteryPower.Value < 0
                || ((state.Contains("заряд") || state.Contains("charge"))
                    && !state.Contains("нетзаряд")
                    && !state.Contains("незаряж")
                    && !state.Contains("nocharge"));
            bool discharging = state.Contains("разряд") || state.Contains("discharge");

            if (charging && !discharging)
                snap.ChargePower = abs;
            else if (discharging || snap.BatteryPower.Value > 0)
                snap.DischargePower = abs;
        }

        private static void FillGridPurchase(InverterSnapshot snap, Dictionary<string, string> flat)
        {
            double? aecPurchase = FirstNum(flat,
                "home.gridPower",
                "Мощность сети",
                "home.popupData.gridInfo.gridAPower",
                "Мощность сети фазы A",
                "Мощность сети фазы А");
            if (aecPurchase.HasValue)
            {
                snap.GridPurchasePower = Math.Abs(aecPurchase.Value);
                DebugLog.Write("PURCHASE aec=" + snap.GridPurchasePower + " load=" + snap.LoadPower + " charge=" + snap.ChargePower);
                return;
            }

            double load = snap.LoadPower.HasValue ? snap.LoadPower.Value : 0;
            double charge = snap.ChargePower.HasValue ? snap.ChargePower.Value : 0;
            if (snap.Grid == GridState.Off)
                snap.GridPurchasePower = 0;
            else if (charge > 0)
                snap.GridPurchasePower = load + charge;
            else
                snap.GridPurchasePower = load;
            DebugLog.Write("PURCHASE fallback=" + snap.GridPurchasePower + " load=" + load + " charge=" + charge);
        }

        private static void DetectGridFromPurchaseAndDischarge(InverterSnapshot snap, Dictionary<string, string> flat)
        {
            double? purchase = FirstNum(flat,
                "home.gridPower",
                "Мощность сети",
                "home.popupData.gridInfo.gridAPower",
                "Мощность сети фазы A",
                "Мощность сети фазы А");
            if (!purchase.HasValue || !snap.DischargePower.HasValue)
            {
                SetGrid(snap, GridState.Unknown, "Нет данных покупки или разряда");
                DebugLog.Write("DETECT purchase/discharge unknown");
                return;
            }

            double purchaseW = Math.Round(Math.Abs(purchase.Value));
            double dischargeW = Math.Round(snap.DischargePower.Value);
            bool gridVoltagePresent = snap.GridVoltage.HasValue && snap.GridVoltage.Value >= 90;
            if (purchaseW <= 0 && dischargeW > 0 && !gridVoltagePresent)
                SetGrid(snap, GridState.Off, "Нет покупки, разряд " + Format(snap.DischargePower, "Вт"));
            else if ((purchaseW > 0 && dischargeW <= 0) || (gridVoltagePresent && dischargeW <= 0))
                SetGrid(snap, GridState.On, "Покупка " + Format(purchaseW, "Вт") + ", разряд 0");
            else if (purchaseW > 0 || gridVoltagePresent)
                SetGrid(snap, GridState.On, "Покупка " + Format(purchaseW, "Вт"));
            else
                SetGrid(snap, GridState.Unknown, "Покупка 0, разряд 0");
            DebugLog.Write("DETECT purchase=" + Format(purchaseW, "W") + " discharge=" + Format(dischargeW, "W") + " grid=" + snap.Grid);
        }

        private static void DetectGrid(InverterSnapshot snap, Dictionary<string, string> flat)
        {
            string gridStatus = FirstText(flat, "Энергетический терминал-Статус сети", "Статус сети");
            string machine = FirstText(flat, "Статус государственной машины");
            string gridNorm = JsonUtil.Normalize(gridStatus);
            string machineNorm = JsonUtil.Normalize(machine);

            DebugLog.Write("DETECT gridStatus=" + gridStatus + " machine=" + machine
                + " liveGridV=" + SnapshotBuilder.Format(snap.GridVoltage, "V")
                + " onGridStatus=" + FirstText(flat, "home.onGridStatus"));

            if (!string.IsNullOrEmpty(gridNorm))
            {
                if (gridNorm.Contains("неподключена") || gridNorm.Contains("отключена")
                    || gridNorm.Contains("нетсети") || gridNorm.Contains("disconnected")
                    || gridNorm.Contains("notconnected"))
                {
                    SetGrid(snap, GridState.Off, "Статус сети: " + gridStatus);
                    return;
                }
                if (gridNorm.Contains("подключена") || gridNorm.Contains("connected")
                    || gridNorm.Contains("норма"))
                {
                    SetGrid(snap, GridState.On, "Статус сети: " + gridStatus);
                    return;
                }
            }

            if (!string.IsNullOrEmpty(machineNorm))
            {
                if (machineNorm.Contains("батаре") || machineNorm.Contains("аккумулятор")
                    || machineNorm.Contains("battery") || machineNorm.Contains("offgrid"))
                {
                    SetGrid(snap, GridState.Off, "Режим: " + machine);
                    return;
                }
                if (machineNorm.Contains("режимсети") || machineNorm.Contains("город")
                    || machineNorm.Contains("mains") || machineNorm.Contains("line")
                    || machineNorm.Contains("grid"))
                {
                    SetGrid(snap, GridState.On, "Режим: " + machine);
                    return;
                }
            }

            if (snap.GridVoltage.HasValue)
            {
                if (snap.GridVoltage.Value >= 90)
                {
                    SetGrid(snap, GridState.On, "Напряжение сети " + Format(snap.GridVoltage, "В"));
                    return;
                }
                if (snap.GridVoltage.Value < 50)
                {
                    SetGrid(snap, GridState.Off, "Напряжение сети " + Format(snap.GridVoltage, "В"));
                    return;
                }
            }

            string onGrid = FirstText(flat, "home.onGridStatus");
            if (onGrid == "1")
            {
                SetGrid(snap, GridState.On, "onGridStatus=1");
                return;
            }
            if (onGrid == "0" && snap.GridVoltage.HasValue && snap.GridVoltage.Value < 50)
            {
                SetGrid(snap, GridState.Off, "onGridStatus=0");
                return;
            }

            SetGrid(snap, GridState.Unknown, "Недостаточно живых данных сети");
        }

        private static void SetGrid(InverterSnapshot snap, GridState state, string reason)
        {
            snap.Grid = state;
            snap.GridReason = reason;
        }

        private static double? FirstNum(Dictionary<string, string> flat, params string[] keys)
        {
            return JsonUtil.ParseNumber(FirstText(flat, keys));
        }

        private static string FirstText(Dictionary<string, string> flat, params string[] keys)
        {
            string exact = JsonUtil.FindExactSuffix(flat, keys);
            if (!string.IsNullOrEmpty(exact))
                return exact;
            return JsonUtil.FindValue(flat, keys);
        }

        public static string Format(double? value, string unit)
        {
            if (!value.HasValue)
                return "—";
            string n = Math.Abs(value.Value) >= 100
                ? value.Value.ToString("0", CultureInfo.InvariantCulture)
                : value.Value.ToString("0.##", CultureInfo.InvariantCulture);
            return string.IsNullOrEmpty(unit) ? n : n + " " + unit;
        }

        public static string DescribeFields(Dictionary<string, string> fields)
        {
            StringBuilder sb = new StringBuilder();
            List<string> keys = new List<string>(fields.Keys);
            keys.Sort(StringComparer.OrdinalIgnoreCase);
            foreach (string key in keys)
                sb.Append(key).Append(" = ").Append(fields[key]).AppendLine();
            return sb.ToString();
        }
    }
}
