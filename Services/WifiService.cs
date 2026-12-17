using System;
using System.Runtime.InteropServices;

namespace ControlCenter.Services
{
    public sealed class WifiStatus
    {
        /// <summary>A Wi-Fi adapter exists.</summary>
        public bool Present;
        /// <summary>Software and hardware radio are both on.</summary>
        public bool RadioOn;
        /// <summary>Radio is off because of a hardware switch (cannot be turned on from software).</summary>
        public bool HardwareOff;
        /// <summary>Name of the connected network, or null when not connected.</summary>
        public string Ssid;
        /// <summary>Signal quality 0..100 of the connected network, or -1 when not connected.</summary>
        public int Quality = -1;
    }

    /// <summary>
    /// Wi-Fi radio state, switching and connection info through the Native Wifi API (wlanapi.dll),
    /// the same one the Windows 7 Mobility Center uses. Available since Vista, so it covers 7, 8.1 and 10.
    /// </summary>
    public static class WifiService
    {
        private const uint ClientVersion = 2;
        private const int OpcodeRadioState = 4;
        private const int OpcodeCurrentConnection = 7;
        private const int StateConnected = 1;
        private const int RadioUnknown = 0, RadioOn = 1, RadioOff = 2;

        // WLAN_INTERFACE_INFO_LIST: DWORD count, DWORD index, then WLAN_INTERFACE_INFO[] (GUID + WCHAR[256] + state = 532 bytes).
        private const int InterfaceInfoSize = 532;

        [DllImport("wlanapi.dll")]
        private static extern uint WlanOpenHandle(uint clientVersion, IntPtr reserved, out uint negotiatedVersion, out IntPtr handle);
        [DllImport("wlanapi.dll")]
        private static extern uint WlanCloseHandle(IntPtr handle, IntPtr reserved);
        [DllImport("wlanapi.dll")]
        private static extern uint WlanEnumInterfaces(IntPtr handle, IntPtr reserved, out IntPtr list);
        [DllImport("wlanapi.dll")]
        private static extern uint WlanQueryInterface(IntPtr handle, ref Guid iface, int opcode, IntPtr reserved,
            out uint dataSize, out IntPtr data, IntPtr opcodeValueType);
        [DllImport("wlanapi.dll")]
        private static extern uint WlanSetInterface(IntPtr handle, ref Guid iface, int opcode, uint dataSize, IntPtr data, IntPtr reserved);
        [DllImport("wlanapi.dll")]
        private static extern void WlanFreeMemory(IntPtr memory);

        /// <summary>Reads the state of the first Wi-Fi adapter. Never throws; Present is false if there is none.</summary>
        public static WifiStatus GetStatus()
        {
            var status = new WifiStatus();
            try
            {
                IntPtr handle;
                if (!Open(out handle)) return status;
                try
                {
                    Guid iface;
                    if (!FirstInterface(handle, out iface)) return status;
                    status.Present = true;

                    bool softOn = true, hardOn = true;
                    ReadRadio(handle, iface, ref softOn, ref hardOn);
                    status.RadioOn = softOn && hardOn;
                    status.HardwareOff = !hardOn;

                    if (status.RadioOn) ReadConnection(handle, iface, status);
                }
                finally { WlanCloseHandle(handle, IntPtr.Zero); }
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            return status;
        }

        /// <summary>Turns the software radio of the first adapter on or off. False if Windows refused.</summary>
        public static bool SetRadio(bool on)
        {
            try
            {
                IntPtr handle;
                if (!Open(out handle)) return false;
                try
                {
                    Guid iface;
                    if (!FirstInterface(handle, out iface)) return false;

                    // Switch every PHY of the adapter. WLAN_PHY_RADIO_STATE = { phyIndex, softwareState, hardwareState }.
                    bool ok = true;
                    int phys = ReadPhyCount(handle, iface);
                    for (int phy = 0; phy < phys; phy++)
                    {
                        IntPtr data = Marshal.AllocHGlobal(12);
                        try
                        {
                            Marshal.WriteInt32(data, 0, phy);
                            Marshal.WriteInt32(data, 4, on ? RadioOn : RadioOff);
                            Marshal.WriteInt32(data, 8, RadioUnknown);
                            ok &= WlanSetInterface(handle, ref iface, OpcodeRadioState, 12, data, IntPtr.Zero) == 0;
                        }
                        finally { Marshal.FreeHGlobal(data); }
                    }
                    return ok && phys > 0;
                }
                finally { WlanCloseHandle(handle, IntPtr.Zero); }
            }
            catch (DllNotFoundException) { return false; }
            catch (EntryPointNotFoundException) { return false; }
        }

        private static bool Open(out IntPtr handle)
        {
            uint version;
            return WlanOpenHandle(ClientVersion, IntPtr.Zero, out version, out handle) == 0;
        }

        private static bool FirstInterface(IntPtr handle, out Guid iface)
        {
            iface = Guid.Empty;
            IntPtr list;
            if (WlanEnumInterfaces(handle, IntPtr.Zero, out list) != 0) return false;
            try
            {
                if (Marshal.ReadInt32(list, 0) < 1) return false;
                byte[] guid = new byte[16];
                Marshal.Copy(IntPtr.Add(list, 8), guid, 0, 16);
                iface = new Guid(guid);
                return true;
            }
            finally { WlanFreeMemory(list); }
        }

        // WLAN_RADIO_STATE: DWORD phyCount, then WLAN_PHY_RADIO_STATE[phyCount].
        private static void ReadRadio(IntPtr handle, Guid iface, ref bool softOn, ref bool hardOn)
        {
            uint size; IntPtr data;
            if (WlanQueryInterface(handle, ref iface, OpcodeRadioState, IntPtr.Zero, out size, out data, IntPtr.Zero) != 0) return;
            try
            {
                int count = Marshal.ReadInt32(data, 0);
                if (count < 1) return;
                softOn = false; hardOn = false;
                for (int i = 0; i < count; i++)
                {
                    int offset = 4 + 12 * i;
                    if (Marshal.ReadInt32(data, offset + 4) == RadioOn) softOn = true;
                    if (Marshal.ReadInt32(data, offset + 8) == RadioOn) hardOn = true;
                }
            }
            finally { WlanFreeMemory(data); }
        }

        private static int ReadPhyCount(IntPtr handle, Guid iface)
        {
            uint size; IntPtr data;
            if (WlanQueryInterface(handle, ref iface, OpcodeRadioState, IntPtr.Zero, out size, out data, IntPtr.Zero) != 0) return 1;
            try { return Math.Max(1, Math.Min(64, Marshal.ReadInt32(data, 0))); }
            finally { WlanFreeMemory(data); }
        }

        // WLAN_CONNECTION_ATTRIBUTES: state@0, mode@4, profile name WCHAR[256]@8, then WLAN_ASSOCIATION_ATTRIBUTES@520:
        // DOT11_SSID { ULONG length@520, UCHAR ssid[32]@524 }, ..., ULONG signalQuality@576.
        private static void ReadConnection(IntPtr handle, Guid iface, WifiStatus status)
        {
            uint size; IntPtr data;
            if (WlanQueryInterface(handle, ref iface, OpcodeCurrentConnection, IntPtr.Zero, out size, out data, IntPtr.Zero) != 0) return;
            try
            {
                if (Marshal.ReadInt32(data, 0) != StateConnected) return;

                int len = Math.Min(32, Marshal.ReadInt32(data, 520));
                byte[] ssid = new byte[len];
                Marshal.Copy(IntPtr.Add(data, 524), ssid, 0, len);
                status.Ssid = System.Text.Encoding.UTF8.GetString(ssid);
                status.Quality = Math.Max(0, Math.Min(100, Marshal.ReadInt32(data, 576)));
            }
            finally { WlanFreeMemory(data); }
        }
    }
}
