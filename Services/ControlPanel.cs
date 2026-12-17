using System.Diagnostics;

namespace ControlCenter.Services
{
    /// <summary>Opens Control Panel items. Tile icon buttons use this to jump to the related settings.</summary>
    public static class ControlPanel
    {
        public const string Display = "desk.cpl";
        public const string Sound = "mmsys.cpl";
        public const string PowerOptions = "powercfg.cpl";
        public const string Network = "ncpa.cpl";
        public const string Bluetooth = "bthprops.cpl";

        /// <summary>Opens a .cpl applet (or any shell target) and ignores failure when it isn't installed.</summary>
        public static void Open(string target)
        {
            try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
            catch { }
        }
    }
}
