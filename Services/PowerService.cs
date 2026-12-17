using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace ControlCenter.Services
{
    public class PowerPlan
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public bool IsActive { get; set; }
        public override string ToString() { return Name; }
    }

    public class BatteryInfo
    {
        public bool HasBattery;
        public int Percent;          // 0..100
        public bool PluggedIn;
        public bool Charging;
    }

    /// <summary>Battery status (Win32) and power plans (powercfg, no elevation needed).</summary>
    public static class PowerService
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus;
            public byte BatteryFlag;
            public byte BatteryLifePercent;
            public byte SystemStatusFlag;
            public int BatteryLifeTime;
            public int BatteryFullLifeTime;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);

        public static BatteryInfo GetBattery()
        {
            var info = new BatteryInfo();
            SYSTEM_POWER_STATUS s;
            if (!GetSystemPowerStatus(out s)) return info;

            info.HasBattery = (s.BatteryFlag & 128) == 0 && s.BatteryLifePercent != 255;
            info.Percent = s.BatteryLifePercent == 255 ? 0 : Math.Min(100, (int)s.BatteryLifePercent);
            info.PluggedIn = s.ACLineStatus == 1;
            info.Charging = (s.BatteryFlag & 8) != 0;
            return info;
        }

        private static readonly Regex PlanLine = new Regex(
            @"([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})\s+\((.+?)\)\s*(\*)?",
            RegexOptions.Compiled);

        public static List<PowerPlan> GetPlans()
        {
            var plans = new List<PowerPlan>();
            string output = RunPowercfg("/list");
            if (output == null) return plans;

            foreach (Match m in PlanLine.Matches(output))
            {
                plans.Add(new PowerPlan
                {
                    Id = new Guid(m.Groups[1].Value),
                    Name = m.Groups[2].Value,
                    IsActive = m.Groups[3].Success
                });
            }
            return plans;
        }

        public static void SetActivePlan(Guid id)
        {
            RunPowercfg("/setactive " + id.ToString());
        }

        /// <summary>Runs powercfg and returns stdout, or null if it could not be started or failed.</summary>
        public static string RunPowercfg(string arguments)
        {
            try
            {
                var psi = new ProcessStartInfo("powercfg.exe", arguments)
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    string output = p.StandardOutput.ReadToEnd();
                    p.StandardError.ReadToEnd();
                    if (!p.WaitForExit(8000)) { try { p.Kill(); } catch { } return null; }
                    return p.ExitCode == 0 ? output : null;
                }
            }
            catch (System.ComponentModel.Win32Exception) { return null; }
            catch (InvalidOperationException) { return null; }
        }
    }
}
