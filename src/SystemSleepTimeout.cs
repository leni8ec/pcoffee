using System;
using System.Runtime.InteropServices;

namespace Pcoffee
{
    internal static class SystemSleepTimeout
    {
        public const int FallbackSeconds = 30 * 60;

        private static readonly Guid SleepSubgroup =
            new Guid("238c9fa8-0aad-41ed-83f4-97be242c8f20");
        private static readonly Guid SleepAfterSetting =
            new Guid("29f6c1db-86da-48c5-9fdb-f2b67b1f44da");

        [StructLayout(LayoutKind.Sequential)]
        private struct SystemPowerStatus
        {
            public byte ACLineStatus;
            public byte BatteryFlag;
            public byte BatteryLifePercent;
            public byte SystemStatusFlag;
            public uint BatteryLifeTime;
            public uint BatteryFullLifeTime;
        }

        [DllImport("PowrProf.dll")]
        private static extern uint PowerGetActiveScheme(IntPtr userRootPowerKey, out IntPtr activePolicyGuid);

        [DllImport("PowrProf.dll")]
        private static extern uint PowerReadACValueIndex(IntPtr rootPowerKey, ref Guid schemeGuid,
            ref Guid subGroupGuid, ref Guid settingGuid, out uint valueIndex);

        [DllImport("PowrProf.dll")]
        private static extern uint PowerReadDCValueIndex(IntPtr rootPowerKey, ref Guid schemeGuid,
            ref Guid subGroupGuid, ref Guid settingGuid, out uint valueIndex);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr hMem);

        [DllImport("kernel32.dll")]
        private static extern bool GetSystemPowerStatus(out SystemPowerStatus status);

        public static int ReadSeconds()
        {
            try
            {
                IntPtr schemePtr;
                if (PowerGetActiveScheme(IntPtr.Zero, out schemePtr) != 0 || schemePtr == IntPtr.Zero)
                    return FallbackSeconds;
                Guid scheme;
                try { scheme = (Guid)Marshal.PtrToStructure(schemePtr, typeof(Guid)); }
                finally { LocalFree(schemePtr); }

                Guid subgroup = SleepSubgroup;
                Guid setting = SleepAfterSetting;
                uint ac = 0;
                uint dc = 0;
                bool acOk = PowerReadACValueIndex(IntPtr.Zero, ref scheme, ref subgroup, ref setting, out ac) == 0;
                bool dcOk = PowerReadDCValueIndex(IntPtr.Zero, ref scheme, ref subgroup, ref setting, out dc) == 0;

                bool onAc = true;
                SystemPowerStatus status;
                if (GetSystemPowerStatus(out status) && status.ACLineStatus == 0) onAc = false;

                long chosen = onAc ? (acOk ? (long)ac : 0) : (dcOk ? (long)dc : 0);
                if (chosen <= 0)
                    chosen = onAc ? (dcOk ? (long)dc : 0) : (acOk ? (long)ac : 0);
                if (chosen <= 0) return FallbackSeconds;
                if (chosen > int.MaxValue) chosen = int.MaxValue;
                return (int)chosen;
            }
            catch (DllNotFoundException) { return FallbackSeconds; }
            catch (EntryPointNotFoundException) { return FallbackSeconds; }
        }

        public static string FormatSeconds(int seconds)
        {
            if (seconds <= 0) seconds = FallbackSeconds;
            if (seconds < 60) return Loc.T("durSec", seconds);
            int minutes = (seconds + 59) / 60;
            int hours = minutes / 60;
            int rest = minutes % 60;
            if (hours == 0) return Loc.T("durMin", rest);
            if (rest == 0) return Loc.T("durHour", hours);
            return Loc.T("durHM", hours, rest);
        }
    }
}
