using System;
using System.Linq;

namespace ControlCenter.Services
{
    public enum BluetoothState { Unsupported, NoAdapter, Off, On }

    /// <summary>
    /// Bluetooth radio on/off through Windows Radio Management (see <see cref="RadioManager"/>), the service behind the
    /// Windows 7 Mobility Center and the Windows 8 Airplane mode page. Unlike Windows.Devices.Radios it exists on
    /// Windows 7 and 8.1, and it works from 32-bit processes. All calls block: run them off the UI thread.
    /// </summary>
    public static class BluetoothService
    {
        /// <summary>Why the last call failed (for diagnostics), or null.</summary>
        public static string LastError { get; private set; }

        public static BluetoothState GetState()
        {
            LastError = null;
            try
            {
                RadioInfo radio = Find();
                if (radio == null) return BluetoothState.NoAdapter;
                return radio.On ? BluetoothState.On : BluetoothState.Off;
            }
            catch (Exception ex) when (IsComError(ex)) { LastError = Describe(ex); return BluetoothState.Unsupported; }
        }

        public static bool SetEnabled(bool on)
        {
            LastError = null;
            try
            {
                RadioInfo radio = Find();
                return radio != null && RadioManager.SetRadio(radio, on);
            }
            catch (Exception ex) when (IsComError(ex)) { LastError = Describe(ex); return false; }
        }

        private static RadioInfo Find()
        {
            // A Radio Management instance that was just started (Windows 8.1) may not have found the Bluetooth radio
            // yet, so keep asking for a moment before concluding there is no adapter.
            while (true)
            {
                bool warmingUp = RadioManager.IsWarmingUp;   // read before the query: the query may create the manager
                RadioInfo radio = FindOnce();
                if (radio != null || !warmingUp) return radio;
                System.Threading.Thread.Sleep(250);
            }
        }

        private static RadioInfo FindOnce()
        {
            // The manager signature is not localized ("Bluetooth_<id>"); the friendly name is the fallback.
            return RadioManager.GetRadios().FirstOrDefault(r =>
                (r.ManagerSignature ?? string.Empty).StartsWith("Bluetooth", StringComparison.OrdinalIgnoreCase) ||
                (r.FriendlyName ?? string.Empty).IndexOf("Bluetooth", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static string Describe(Exception ex)
        {
            return ex.GetType().Name + ": " + ex.Message;
        }

        private static bool IsComError(Exception ex)
        {
            return ex is System.Runtime.InteropServices.COMException || ex is InvalidCastException
                || ex is System.Runtime.InteropServices.InvalidComObjectException || ex is NullReferenceException;
        }
    }
}
