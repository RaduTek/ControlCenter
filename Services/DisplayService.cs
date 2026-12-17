using System;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;

namespace ControlCenter.Services
{
    /// <summary>
    /// Internal-panel brightness through WMI (laptops / tablets; external monitors are not exposed)
    /// and adaptive ("Auto") brightness through the power scheme.
    /// </summary>
    public static class DisplayService
    {
        private const string Scope = @"root\WMI";

        /// <summary>Current brightness 0..100, or -1 when the display has no software brightness control.</summary>
        public static int GetBrightness()
        {
            try
            {
                using (var s = new ManagementObjectSearcher(Scope, "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                {
                    foreach (ManagementObject mo in s.Get())
                        return Convert.ToInt32(mo["CurrentBrightness"]);
                }
            }
            catch (ManagementException) { }
            catch (System.Runtime.InteropServices.COMException) { }
            return -1;
        }

        public static void SetBrightness(int percent)
        {
            percent = Math.Max(0, Math.Min(100, percent));
            try
            {
                using (var s = new ManagementObjectSearcher(Scope, "SELECT * FROM WmiMonitorBrightnessMethods"))
                {
                    foreach (ManagementObject mo in s.Get())
                        mo.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)percent });
                }
            }
            catch (ManagementException) { }
            catch (System.Runtime.InteropServices.COMException) { }
        }

        private static readonly Regex HexValue = new Regex(@"0x[0-9a-fA-F]{8}", RegexOptions.Compiled);

        /// <summary>Adaptive brightness on/off for the active power plan; null if the setting does not exist.</summary>
        public static bool? GetAutoBrightness()
        {
            // The power setting exists on every laptop, so it only counts if an ambient light sensor is present.
            if (!HasAmbientLightSensor()) return null;

            string output = PowerService.RunPowercfg("/query SCHEME_CURRENT SUB_VIDEO ADAPTBRIGHT");
            if (output == null) return null;

            // The last two hex values are the current AC and DC setting indexes (independent of UI language).
            var values = HexValue.Matches(output).Cast<Match>().Select(m => Convert.ToInt32(m.Value, 16)).ToList();
            if (values.Count < 2) return null;
            return values[values.Count - 2] != 0 || values[values.Count - 1] != 0;
        }

        private static bool? sensorPresent;

        /// <summary>
        /// Ambient light sensor present, via WinRT LightSensor (what PC Settings uses). The Win32 Sensor API
        /// does not list every WinRT-visible sensor, so it is not used. Loaded by reflection: no SDK reference needed.
        /// </summary>
        private static bool HasAmbientLightSensor()
        {
            if (sensorPresent.HasValue) return sensorPresent.Value;
            try
            {
                Type t = Type.GetType("Windows.Devices.Sensors.LightSensor, Windows, ContentType=WindowsRuntime");
                if (t == null) { sensorPresent = false; return false; }   // not Windows 8+
                sensorPresent = t.GetMethod("GetDefault", Type.EmptyTypes).Invoke(null, null) != null;
                return sensorPresent.Value;
            }
            catch (Exception) { return false; }   // transient failure: retry on the next refresh
        }

        public static void SetAutoBrightness(bool on)
        {
            string v = on ? "1" : "0";
            PowerService.RunPowercfg("/setacvalueindex SCHEME_CURRENT SUB_VIDEO ADAPTBRIGHT " + v);
            PowerService.RunPowercfg("/setdcvalueindex SCHEME_CURRENT SUB_VIDEO ADAPTBRIGHT " + v);
            PowerService.RunPowercfg("/setactive SCHEME_CURRENT");
        }
    }
}
