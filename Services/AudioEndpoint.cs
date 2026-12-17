using System;
using System.Runtime.InteropServices;

namespace ControlCenter.Services
{
    /// <summary>Master volume / mute of the default playback device (Core Audio, Vista and later).</summary>
    public static class AudioEndpoint
    {
        #region COM interop

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class MMDeviceEnumeratorCom { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams,
                [MarshalAs(UnmanagedType.IUnknown)] out object endpoint);
        }

        // Only members up to GetMute are declared; vtable order must match the native interface.
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
            [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
            [PreserveSig] int GetChannelCount(out uint count);
            [PreserveSig] int SetMasterVolumeLevel(float levelDb, ref Guid context);
            [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid context);
            [PreserveSig] int GetMasterVolumeLevel(out float levelDb);
            [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
            [PreserveSig] int SetChannelVolumeLevel(uint channel, float levelDb, ref Guid context);
            [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context);
            [PreserveSig] int GetChannelVolumeLevel(uint channel, out float levelDb);
            [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
            [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        }

        #endregion

        private static IAudioEndpointVolume Open()
        {
            try
            {
                var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                IMMDevice device;
                // eRender = 0, eMultimedia = 1
                if (enumerator.GetDefaultAudioEndpoint(0, 1, out device) != 0 || device == null) return null;

                Guid iid = typeof(IAudioEndpointVolume).GUID;
                object o;
                // CLSCTX_ALL = 23
                if (device.Activate(ref iid, 23, IntPtr.Zero, out o) != 0) return null;
                return (IAudioEndpointVolume)o;
            }
            catch (COMException) { return null; }
            catch (InvalidCastException) { return null; }
        }

        /// <summary>Reads volume (0..1) and mute. Returns false if there is no playback device.</summary>
        public static bool TryGet(out float volume, out bool muted)
        {
            volume = 0; muted = false;
            var ep = Open();
            if (ep == null) return false;
            try
            {
                return ep.GetMasterVolumeLevelScalar(out volume) == 0 && ep.GetMute(out muted) == 0;
            }
            catch (COMException) { return false; }
        }

        public static void SetVolume(float volume)
        {
            var ep = Open();
            if (ep == null) return;
            Guid ctx = Guid.Empty;
            try { ep.SetMasterVolumeLevelScalar(Math.Max(0f, Math.Min(1f, volume)), ref ctx); }
            catch (COMException) { }
        }

        public static void SetMute(bool mute)
        {
            var ep = Open();
            if (ep == null) return;
            Guid ctx = Guid.Empty;
            try { ep.SetMute(mute, ref ctx); }
            catch (COMException) { }
        }
    }
}
