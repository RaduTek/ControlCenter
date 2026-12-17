using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace ControlCenter.Services
{
    /// <summary>One radio known to the Windows Radio Management service (Bluetooth, Wi-Fi, mobile broadband...).</summary>
    public sealed class RadioInfo
    {
        public string ManagerSignature;
        public string InstanceSignature;
        public string FriendlyName;
        public bool On;
    }

    /// <summary>
    /// Windows Radio Management (RadioMgr / RMapi.dll): the service behind the Windows 7 Mobility Center and the
    /// Windows 8 Airplane mode page. The interfaces are not in any SDK header available to managed code and are not
    /// formally documented, so they are declared by hand. Available on Windows 7 and later. Blocking: call off the UI thread.
    /// </summary>
    public static class RadioManager
    {
        private static readonly Guid ClsidRadioManagementApi = new Guid("581333F6-28DB-41BE-BC7A-FF201F12F3F6");

        [ComImport, Guid("DB3AFBFB-08E6-46C6-AA70-BF9A34C30AB7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IUIRadioManager
        {
            [PreserveSig] int IsRMSupported(out uint state);
            [PreserveSig] int GetUIRadioInstances(out IUIRadioInstanceCollection collection);
            [PreserveSig] int GetSystemRadioState(out int enabled, out int unknown1, out int unknown2);
            [PreserveSig] int SetSystemRadioState(int enabled);
            // Not used: Refresh() and OnHardwareSliderChange(int, int) follow.
        }

        [ComImport, Guid("A56B8DB0-D8A2-4F4B-A9CA-7F3DD4C26EFF"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IUIRadioInstanceCollection
        {
            [PreserveSig] int GetCount(out uint count);
            [PreserveSig] int GetAt(uint index, out IUIRadioInstance instance);
        }

        // Method order and signatures were worked out by calling the real service and checking the argument counts
        // against the interface proxy's marshaling data (the interface is undocumented). Getting a count wrong
        // corrupts the stack in a 32-bit process, so do not guess.
        // The three outputs of GetRadioState: the first is the on/off state, the others were 1 and 0 on a normal Wi-Fi radio.
        [ComImport, Guid("DAD2E05E-D00C-49F5-A904-2F83B01520D2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IUIRadioInstance
        {
            [PreserveSig] int GetRadioManagerSignature([MarshalAs(UnmanagedType.LPWStr)] out string signature);
            [PreserveSig] int GetInstanceSignature([MarshalAs(UnmanagedType.LPWStr)] out string signature);
            [PreserveSig] int GetFriendlyName([MarshalAs(UnmanagedType.LPWStr)] out string name);
            [PreserveSig] int GetRadioState(out int state, out int unknown1, out int unknown2);
            [PreserveSig] int SetRadioState(int state);
        }

        private const int StateOn = 1, StateOff = 0;

        [DllImport("ole32.dll")]
        private static extern int CoCreateInstance(ref Guid clsid, IntPtr outer, uint context, ref Guid iid, out IntPtr instance);

        private static readonly Guid IidManager = new Guid("DB3AFBFB-08E6-46C6-AA70-BF9A34C30AB7");
        private const uint ClsctxLocalServer = 0x4;

        /// <summary>
        /// Creates the Radio Management object. It must be the out-of-process one (CLSCTX_LOCAL_SERVER): the service on
        /// Windows 10, a DllSurrogate running as LocalService on Windows 8.1. The class is also registered as an in-process
        /// DLL, and activating that loads a private copy of RMapi.dll into this process which knows no radios at all,
        /// so in-process activation is never used. (.NET's Activator falls back to it, so it only runs as a last resort.)
        /// </summary>
        private static IUIRadioManager Create()
        {
            var errors = new List<string>();

            Guid clsid = ClsidRadioManagementApi, iid = IidManager;
            IntPtr unknown;
            int hr = CoCreateInstance(ref clsid, IntPtr.Zero, ClsctxLocalServer, ref iid, out unknown);
            if (hr == 0 && unknown != IntPtr.Zero)
            {
                try { return (IUIRadioManager)Marshal.GetObjectForIUnknown(unknown); }
                finally { Marshal.Release(unknown); }
            }
            errors.Add("CoCreateInstance(local server): 0x" + hr.ToString("X8"));

            try { return (IUIRadioManager)Activator.CreateInstance(Type.GetTypeFromCLSID(clsid)); }
            catch (Exception ex) { errors.Add("Activator: " + Root(ex)); }

            throw new COMException("Radio Management could not be created. " + string.Join("; ", errors));
        }

        private static string Root(Exception ex)
        {
            while (ex.InnerException != null) ex = ex.InnerException;
            return ex.Message;
        }

        // One manager is kept for the life of the process. On Windows 8.1 each new manager starts a fresh surrogate
        // process that discovers its radios asynchronously, so a manager queried right after creation can miss radios
        // (Bluetooth especially). Releasing it after every call let the surrogate exit and repeat that race on every poll.
        private static readonly object sync = new object();
        private static IUIRadioManager shared;
        private static DateTime sharedCreatedUtc;

        /// <summary>How long a new manager may still be discovering radios: an empty answer in this window is not final.</summary>
        private static readonly TimeSpan WarmUp = TimeSpan.FromSeconds(3);

        /// <summary>True while the shared manager is new enough that it may not have found every radio yet.</summary>
        public static bool IsWarmingUp
        {
            get { lock (sync) return shared == null || DateTime.UtcNow - sharedCreatedUtc < WarmUp; }
        }

        /// <summary>Runs an action on the shared manager, recreating it once if its server process has gone away.</summary>
        private static T Use<T>(Func<IUIRadioManager, T> action)
        {
            lock (sync)
            {
                for (int attempt = 0; ; attempt++)
                {
                    if (shared == null)
                    {
                        shared = Create();
                        sharedCreatedUtc = DateTime.UtcNow;
                    }
                    try { return action(shared); }
                    catch (COMException ex) when (attempt == 0 && IsDisconnected(ex.HResult))
                    {
                        Discard();
                    }
                    catch (InvalidComObjectException) when (attempt == 0)
                    {
                        Discard();
                    }
                }
            }
        }

        private static void Discard()
        {
            try { Marshal.ReleaseComObject(shared); } catch (Exception) { }
            shared = null;
        }

        private static bool IsDisconnected(int hr)
        {
            return hr == unchecked((int)0x800706BA)    // RPC_S_SERVER_UNAVAILABLE
                || hr == unchecked((int)0x800706BE)    // RPC_S_CALL_FAILED
                || hr == unchecked((int)0x80010108)    // RPC_E_DISCONNECTED
                || hr == unchecked((int)0x80010114);   // RPC_E_SERVER_DIED_DNE
        }

        /// <summary>Lists every radio. Throws if Radio Management is unavailable (check the exception message).</summary>
        public static List<RadioInfo> GetRadios()
        {
            return Use(manager =>
            {
                var result = new List<RadioInfo>();
                IUIRadioInstanceCollection collection;
                Check(manager.GetUIRadioInstances(out collection));
                try
                {
                    uint count;
                    Check(collection.GetCount(out count));
                    for (uint i = 0; i < count; i++)
                    {
                        IUIRadioInstance instance;
                        if (collection.GetAt(i, out instance) != 0 || instance == null) continue;
                        try { result.Add(Describe(instance)); }
                        finally { Marshal.ReleaseComObject(instance); }
                    }
                }
                finally { Marshal.ReleaseComObject(collection); }
                return result;
            });
        }

        /// <summary>Switches the given radio (matched by manager and instance signature). Returns false if Windows refused.</summary>
        public static bool SetRadio(RadioInfo radio, bool on)
        {
            return Use(manager =>
            {
                IUIRadioInstanceCollection collection;
                Check(manager.GetUIRadioInstances(out collection));
                try
                {
                    uint count;
                    Check(collection.GetCount(out count));
                    for (uint i = 0; i < count; i++)
                    {
                        IUIRadioInstance instance;
                        if (collection.GetAt(i, out instance) != 0 || instance == null) continue;
                        try
                        {
                            RadioInfo candidate = Describe(instance);
                            if (candidate.ManagerSignature != radio.ManagerSignature || candidate.InstanceSignature != radio.InstanceSignature) continue;
                            return instance.SetRadioState(on ? StateOn : StateOff) == 0;
                        }
                        finally { Marshal.ReleaseComObject(instance); }
                    }
                    return false;
                }
                finally { Marshal.ReleaseComObject(collection); }
            });
        }

        /// <summary>Airplane mode on (all radios off) or off. Null if Radio Management is unavailable.</summary>
        public static bool? GetAirplaneMode()
        {
            return Use<bool?>(manager =>
            {
                int enabled, u1, u2;
                if (manager.GetSystemRadioState(out enabled, out u1, out u2) != 0) return null;
                return enabled == 0;   // the system state is "radios enabled"
            });
        }

        /// <summary>Turns airplane mode on or off for every radio. False if Windows refused.</summary>
        public static bool SetAirplaneMode(bool airplane)
        {
            return Use(manager => manager.SetSystemRadioState(airplane ? 0 : 1) == 0);
        }

        private static RadioInfo Describe(IUIRadioInstance instance)
        {
            var info = new RadioInfo();
            instance.GetRadioManagerSignature(out info.ManagerSignature);
            instance.GetInstanceSignature(out info.InstanceSignature);
            instance.GetFriendlyName(out info.FriendlyName);
            int state, u1, u2;
            if (instance.GetRadioState(out state, out u1, out u2) == 0) info.On = state == StateOn;
            return info;
        }

        private static void Check(int hr)
        {
            if (hr != 0) Marshal.ThrowExceptionForHR(hr);
        }
    }
}
