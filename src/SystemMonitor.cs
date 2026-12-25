using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Kora
{
    internal class SystemMonitor
    {
        private const long MinCpuSampleIntervalMs = 400;

        private ulong _prevIdle;
        private ulong _prevKernel;
        private ulong _prevUser;
        private bool _hasPrev;
        private readonly Stopwatch _cpuSampleClock = new Stopwatch();

        public double CpuPercent { get; private set; }
        public uint MemoryPercent { get; private set; }
        public double UsedMemoryGB { get; private set; }
        public double TotalMemoryGB { get; private set; }
        public int BatteryPercent { get; private set; }
        public bool IsCharging { get; private set; }
        public bool IsActivelyCharging { get; private set; }
        public bool IsBatterySaver { get; private set; }
        public int BatteryLifeSeconds { get; private set; }
        public bool HasBattery { get; private set; }

        public SystemMonitor()
        {
            BatteryLifeSeconds = -1;
        }

        internal static string FormatBatteryRemaining(int seconds)
        {
            // Reject unknown/bogus ACPI estimates (> 100 hours) and use long math to prevent int overflow
            if (seconds <= 0 || seconds > 100 * 3600) return null;
            long totalMinutes = ((long)seconds + 30L) / 60L;
            if (totalMinutes < 1L) return "< 1 分钟";
            long hours = totalMinutes / 60L;
            long mins = totalMinutes % 60L;
            if (hours <= 0L) return mins + " 分钟";
            if (mins == 0L) return hours + " 小时";
            return hours + " 小时 " + mins + " 分钟";
        }

        internal static string FormatBatteryRemainingLocalized(int seconds)
        {
            if (!Strings.IsEnglish) return FormatBatteryRemaining(seconds);
            if (seconds <= 0 || seconds > 100 * 3600) return null;
            long totalMinutes = ((long)seconds + 30L) / 60L;
            if (totalMinutes < 1L) return "< 1 min";
            long hours = totalMinutes / 60L;
            long mins = totalMinutes % 60L;
            if (hours <= 0L) return mins + " min";
            if (mins == 0L) return hours + " hr";
            return hours + " hr " + mins + " min";
        }

        internal bool UpdateCpuSample(ulong idle, ulong kernel, ulong user, long elapsedMs)
        {
            if (!_hasPrev)
            {
                _prevIdle = idle;
                _prevKernel = kernel;
                _prevUser = user;
                _hasPrev = true;
                return false;
            }
            if (elapsedMs < MinCpuSampleIntervalMs) return false;

            ulong idleDiff = idle >= _prevIdle ? (idle - _prevIdle) : 0UL;
            ulong kernelDiff = kernel >= _prevKernel ? (kernel - _prevKernel) : 0UL;
            ulong userDiff = user >= _prevUser ? (user - _prevUser) : 0UL;
            ulong sysDiff = kernelDiff + userDiff;
            if (sysDiff > 0)
            {
                double pct = (1.0 - (double)idleDiff / sysDiff) * 100.0;
                if (pct < 0) pct = 0;
                if (pct > 100) pct = 100;
                CpuPercent = pct;
            }
            _prevIdle = idle;
            _prevKernel = kernel;
            _prevUser = user;
            return true;
        }

        public void Update()
        {
            // CPU (gated to >=400ms slices so rapid callers like MenuBar + ControlCenter cannot cause 0/100% spikes)
            if (!_hasPrev || _cpuSampleClock.ElapsedMilliseconds >= MinCpuSampleIntervalMs)
            {
                NativeMethods.FILETIME idleFt, kernelFt, userFt;
                if (NativeMethods.GetSystemTimes(out idleFt, out kernelFt, out userFt))
                {
                    long elapsed = _cpuSampleClock.IsRunning ? _cpuSampleClock.ElapsedMilliseconds : MinCpuSampleIntervalMs;
                    bool updated = UpdateCpuSample(idleFt.ToUInt64(), kernelFt.ToUInt64(), userFt.ToUInt64(), elapsed);
                    if (updated || !_cpuSampleClock.IsRunning)
                    {
                        _cpuSampleClock.Restart();
                    }
                }
            }

            // Memory
            NativeMethods.MEMORYSTATUSEX mem = new NativeMethods.MEMORYSTATUSEX();
            mem.dwLength = (uint)Marshal.SizeOf(typeof(NativeMethods.MEMORYSTATUSEX));
            if (NativeMethods.GlobalMemoryStatusEx(ref mem))
            {
                MemoryPercent = mem.dwMemoryLoad;
                TotalMemoryGB = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
                ulong usedBytes = mem.ullTotalPhys >= mem.ullAvailPhys ? (mem.ullTotalPhys - mem.ullAvailPhys) : 0UL;
                UsedMemoryGB = usedBytes / (1024.0 * 1024.0 * 1024.0);
            }

            // Battery
            NativeMethods.SYSTEM_POWER_STATUS pwr;
            if (NativeMethods.GetSystemPowerStatus(out pwr))
            {
                HasBattery = (pwr.BatteryFlag & 128) == 0 && pwr.BatteryLifePercent <= 100;
                BatteryPercent = pwr.BatteryLifePercent <= 100 ? pwr.BatteryLifePercent : 100;
                IsCharging = pwr.ACLineStatus == 1;
                IsActivelyCharging = (pwr.BatteryFlag & 8) != 0;
                IsBatterySaver = pwr.SystemStatusFlag == 1;
                BatteryLifeSeconds = (!IsCharging && pwr.BatteryLifeTime > 0) ? pwr.BatteryLifeTime : -1;
            }
        }
    }
}
