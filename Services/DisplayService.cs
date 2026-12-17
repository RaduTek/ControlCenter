using System;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32;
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

        private static bool? orientationSensorPresent;

        /// <summary>
        /// Auto-rotation is only offered when the device has an accelerometer-based orientation sensor
        /// (WinRT SimpleOrientationSensor, which is what Windows itself uses). Loaded by reflection.
        /// </summary>
        public static bool HasAutoRotation()
        {
            if (orientationSensorPresent.HasValue) return orientationSensorPresent.Value;
            try
            {
                Type t = Type.GetType("Windows.Devices.Sensors.SimpleOrientationSensor, Windows, ContentType=WindowsRuntime");
                if (t == null) { orientationSensorPresent = false; return false; }
                orientationSensorPresent = t.GetMethod("GetDefault", Type.EmptyTypes).Invoke(null, null) != null;
                return orientationSensorPresent.Value;
            }
            catch (Exception) { return false; }   // transient failure: retry next time
        }

        // ---- Orientation ----

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public ushort dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public uint dmFields;
            public int dmPositionX, dmPositionY;
            public uint dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public ushort dmLogPixels;
            public uint dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public uint dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplaySettings(string deviceName, int modeNum, ref DEVMODE devMode);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int ChangeDisplaySettingsEx(string deviceName, ref DEVMODE devMode, IntPtr hwnd, uint flags, IntPtr lParam);

        private const int ENUM_CURRENT_SETTINGS = -1;
        private const uint DM_DISPLAYORIENTATION = 0x80, DM_PELSWIDTH = 0x80000, DM_PELSHEIGHT = 0x100000;
        private const uint CDS_UPDATEREGISTRY = 1;

        private static bool TryGetMode(out DEVMODE dm)
        {
            dm = new DEVMODE();
            dm.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
            return EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref dm);
        }

        /// <summary>Primary display orientation: 0 landscape, 1 portrait, 2 landscape (flipped), 3 portrait (flipped); -1 if unknown.</summary>
        public static int GetOrientation()
        {
            DEVMODE dm;
            return TryGetMode(out dm) ? (int)dm.dmDisplayOrientation : -1;
        }

        public static bool SetOrientation(int orientation)
        {
            DEVMODE dm;
            if (!TryGetMode(out dm)) return false;

            // Switching between landscape and portrait swaps the resolution.
            if (((int)dm.dmDisplayOrientation & 1) != (orientation & 1))
            {
                uint w = dm.dmPelsWidth;
                dm.dmPelsWidth = dm.dmPelsHeight;
                dm.dmPelsHeight = w;
            }
            dm.dmDisplayOrientation = (uint)orientation;
            dm.dmFields = DM_DISPLAYORIENTATION | DM_PELSWIDTH | DM_PELSHEIGHT;
            return ChangeDisplaySettingsEx(null, ref dm, IntPtr.Zero, CDS_UPDATEREGISTRY, IntPtr.Zero) == 0;
        }

        [DllImport("user32.dll")]
        private static extern bool GetAutoRotationState(out int state);

        // Windows 10 has the win32u syscall stub. Windows 8.x exports the setter from user32 by ordinal only; ordinals
        // change between builds, so that one is used only where win32u does not exist.
        [DllImport("user32.dll", EntryPoint = "#2507")]
        private static extern bool SetAutoRotationOrdinal(bool enable);

        [DllImport("win32u.dll", EntryPoint = "NtUserSetAutoRotation")]
        private static extern bool SetAutoRotationWin32u(bool enable);

        private const int AR_DISABLED = 0x1;

        /// <summary>Whether auto-rotation is on (rotation lock off), as the system reports it: same source as the Settings flyout.</summary>
        public static bool GetAutoRotation()
        {
            int state;
            if (!GetAutoRotationState(out state)) return false;
            return (state & AR_DISABLED) == 0;
        }

        /// <summary>Returns false when no available method could change the setting.</summary>
        public static bool SetAutoRotationEnabled(bool on)
        {
            bool win32uMissing = false;
            try
            {
                SetAutoRotationWin32u(on);
                if (GetAutoRotation() == on) return true;
            }
            catch (DllNotFoundException) { win32uMissing = true; }
            catch (EntryPointNotFoundException) { }

            if (win32uMissing)
            {
                try
                {
                    SetAutoRotationOrdinal(on);
                    if (GetAutoRotation() == on) return true;
                }
                catch (EntryPointNotFoundException) { }
            }

            // Last resort: the machine-wide setting the system reads (needs administrator rights).
            try
            {
                using (var key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\AutoRotation"))
                    key.SetValue("Enable", on ? 1 : 0, RegistryValueKind.DWord);
            }
            catch (Exception) { return false; }

            return GetAutoRotation() == on;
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
