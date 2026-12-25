using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;

namespace Kora
{
    internal class AudioOutputDevice
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public bool IsDefault { get; set; }
    }

    internal class ActiveMediaInfo
    {
        public bool HasSource { get; set; }
        public string Title { get; set; }
        public string SourceApp { get; set; }
    }

    internal static class SystemControls
    {
        private const uint ERROR_SUCCESS = 0;
        private const int WLAN_INTF_OPCODE_CURRENT_CONNECTION = 7;
        private const int WLAN_INTERFACE_STATE_CONNECTED = 1;
        private const int WLAN_CONNECTION_SSID_OFFSET = 520; // isState(4) + mode(4) + profileName[256](512)
        private const int WLAN_CONNECTION_MIN_SIZE = 556;    // 520 + uSSIDLength(4) + ucSSID[32](32)

        private static readonly string[] VirtualAdapterTokens = new string[]
        {
            "Virtual",
            "vEthernet",
            "WSL",
            "Hyper-V",
            "VMware",
            "VirtualBox",
            "TAP-Windows",
            "Wintun",
            "Tailscale",
            "ZeroTier",
            "WireGuard",
            "OpenVPN",
            "Npcap",
            "Bluetooth",
            "Pseudo",
            "Loopback",
            "Radmin",
            "Hamachi",
            "Tunnel"
        };

        private static int ClampPercent(int value)
        {
            if (value < 0) return 0;
            if (value > 100) return 100;
            return value;
        }

        // --- Network / Wi-Fi Status ---
        internal static bool IsVirtualOrNonPrimaryAdapter(NetworkInterfaceType type, string name, string description)
        {
            if (type == NetworkInterfaceType.Loopback || type == NetworkInterfaceType.Tunnel)
                return true;

            string n = name ?? string.Empty;
            string d = description ?? string.Empty;
            for (int i = 0; i < VirtualAdapterTokens.Length; i++)
            {
                string token = VirtualAdapterTokens[i];
                if (d.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool HasValidDefaultGateway(NetworkInterface nic)
        {
            try
            {
                IPInterfaceProperties props = nic.GetIPProperties();
                if (props == null || props.GatewayAddresses == null) return false;
                for (int i = 0; i < props.GatewayAddresses.Count; i++)
                {
                    GatewayIPAddressInformation gw = props.GatewayAddresses[i];
                    if (gw == null || gw.Address == null) continue;
                    IPAddress addr = gw.Address;
                    if (IPAddress.Any.Equals(addr) || IPAddress.IPv6Any.Equals(addr) || IPAddress.None.Equals(addr))
                        continue;
                    return true;
                }
            }
            catch { }
            return false;
        }

        public static string GetNetworkStatus(out bool isConnected, out bool isWifi)
        {
            isConnected = false;
            isWifi = false;
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                NetworkInterface bestNic = null;
                int bestScore = -1;

                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface nic = nics[i];
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback
                        || nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;

                    bool isVirtual = IsVirtualOrNonPrimaryAdapter(nic.NetworkInterfaceType, nic.Name, nic.Description);
                    bool hasGateway = HasValidDefaultGateway(nic);
                    bool nicIsWifi = (nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211);
                    bool nicIsEth = (nic.NetworkInterfaceType == NetworkInterfaceType.Ethernet
                        || nic.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet
                        || nic.NetworkInterfaceType == NetworkInterfaceType.FastEthernetT
                        || nic.NetworkInterfaceType == NetworkInterfaceType.FastEthernetFx);

                    int score;
                    if (!isVirtual && hasGateway)
                    {
                        score = nicIsEth ? 42 : (nicIsWifi ? 40 : 35);
                    }
                    else if (!isVirtual)
                    {
                        score = nicIsEth ? 22 : (nicIsWifi ? 20 : 15);
                    }
                    else if (hasGateway)
                    {
                        score = 10;
                    }
                    else
                    {
                        continue;
                    }

                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestNic = nic;
                    }
                }

                if (bestNic != null)
                {
                    isConnected = true;
                    isWifi = (bestNic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211);
                    if (isWifi)
                    {
                        string ssid = TryGetConnectedWifiSsid();
                        if (!string.IsNullOrWhiteSpace(ssid)) return ssid;
                    }
                    return string.IsNullOrWhiteSpace(bestNic.Name)
                        ? (isWifi ? "Wi-Fi" : "以太网")
                        : bestNic.Name;
                }
            }
            catch { }
            return "未连接";
        }

        // --- Native Wi-Fi SSID Query (wlanapi.dll, zero external dependencies) ---
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WLAN_INTERFACE_INFO
        {
            public Guid InterfaceGuid;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string strInterfaceDescription;
            public int isState;
        }

        [DllImport("wlanapi.dll")]
        private static extern uint WlanOpenHandle(
            uint dwClientVersion,
            IntPtr pReserved,
            out uint pdwNegotiatedVersion,
            out IntPtr phClientHandle);

        [DllImport("wlanapi.dll")]
        private static extern uint WlanCloseHandle(IntPtr hClientHandle, IntPtr pReserved);

        [DllImport("wlanapi.dll")]
        private static extern uint WlanEnumInterfaces(
            IntPtr hClientHandle,
            IntPtr pReserved,
            out IntPtr ppInterfaceList);

        [DllImport("wlanapi.dll")]
        private static extern uint WlanQueryInterface(
            IntPtr hClientHandle,
            ref Guid pInterfaceGuid,
            int OpCode,
            IntPtr pReserved,
            out uint pdwDataSize,
            out IntPtr ppData,
            IntPtr pWlanOpcodeValueType);

        [DllImport("wlanapi.dll")]
        private static extern void WlanFreeMemory(IntPtr pMemory);

        private static string TryGetConnectedWifiSsid()
        {
            IntPtr hClient = IntPtr.Zero;
            IntPtr pIfList = IntPtr.Zero;
            try
            {
                uint negotiated;
                if (WlanOpenHandle(2, IntPtr.Zero, out negotiated, out hClient) != ERROR_SUCCESS || hClient == IntPtr.Zero)
                    return null;

                if (WlanEnumInterfaces(hClient, IntPtr.Zero, out pIfList) != ERROR_SUCCESS || pIfList == IntPtr.Zero)
                    return null;

                int count = Marshal.ReadInt32(pIfList, 0);
                if (count <= 0 || count > 64) return null;

                int infoSize = Marshal.SizeOf(typeof(WLAN_INTERFACE_INFO));
                IntPtr cur = IntPtr.Add(pIfList, 8); // dwNumberOfItems(4) + dwIndex(4)
                for (int i = 0; i < count; i++)
                {
                    WLAN_INTERFACE_INFO info = (WLAN_INTERFACE_INFO)Marshal.PtrToStructure(
                        IntPtr.Add(cur, i * infoSize),
                        typeof(WLAN_INTERFACE_INFO));
                    if (info.isState != WLAN_INTERFACE_STATE_CONNECTED) continue;

                    uint dataSize;
                    IntPtr pData = IntPtr.Zero;
                    try
                    {
                        Guid guid = info.InterfaceGuid;
                        if (WlanQueryInterface(
                            hClient,
                            ref guid,
                            WLAN_INTF_OPCODE_CURRENT_CONNECTION,
                            IntPtr.Zero,
                            out dataSize,
                            out pData,
                            IntPtr.Zero) == ERROR_SUCCESS
                            && pData != IntPtr.Zero
                            && dataSize >= WLAN_CONNECTION_MIN_SIZE)
                        {
                            int ssidLen = Marshal.ReadInt32(pData, WLAN_CONNECTION_SSID_OFFSET);
                            if (ssidLen > 0 && ssidLen <= 32)
                            {
                                byte[] ssidBytes = new byte[ssidLen];
                                Marshal.Copy(IntPtr.Add(pData, WLAN_CONNECTION_SSID_OFFSET + 4), ssidBytes, 0, ssidLen);
                                string ssid = Encoding.UTF8.GetString(ssidBytes).Trim('\0').Trim();
                                if (!string.IsNullOrEmpty(ssid)) return ssid;
                            }
                        }
                    }
                    finally
                    {
                        if (pData != IntPtr.Zero) WlanFreeMemory(pData);
                    }
                }
            }
            catch { }
            finally
            {
                if (pIfList != IntPtr.Zero) { try { WlanFreeMemory(pIfList); } catch { } }
                if (hClient != IntPtr.Zero) { try { WlanCloseHandle(hClient, IntPtr.Zero); } catch { } }
            }
            return null;
        }

        // --- Bluetooth Radio Status (BluetoothAPIs.dll) ---
        [StructLayout(LayoutKind.Sequential)]
        private struct BLUETOOTH_FIND_RADIO_PARAMS
        {
            public uint dwSize;
        }

        [DllImport("BluetoothAPIs.dll", SetLastError = true)]
        private static extern IntPtr BluetoothFindFirstRadio(
            ref BLUETOOTH_FIND_RADIO_PARAMS pbtfrp,
            out IntPtr phRadio);

        [DllImport("BluetoothAPIs.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool BluetoothFindRadioClose(IntPtr hFind);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr hObject);

        public static bool IsBluetoothEnabled()
        {
            IntPtr hFind = IntPtr.Zero;
            IntPtr hRadio = IntPtr.Zero;
            try
            {
                BLUETOOTH_FIND_RADIO_PARAMS p = new BLUETOOTH_FIND_RADIO_PARAMS();
                p.dwSize = (uint)Marshal.SizeOf(typeof(BLUETOOTH_FIND_RADIO_PARAMS));
                hFind = BluetoothFindFirstRadio(ref p, out hRadio);
                return hFind != IntPtr.Zero && hRadio != IntPtr.Zero;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (hRadio != IntPtr.Zero) { try { CloseHandle(hRadio); } catch { } }
                if (hFind != IntPtr.Zero) { try { BluetoothFindRadioClose(hFind); } catch { } }
            }
        }

        // --- System Power & Settings Actions ---
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool LockWorkStation();

        [DllImport("powrprof.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetSuspendState(
            [MarshalAs(UnmanagedType.Bool)] bool hibernate,
            [MarshalAs(UnmanagedType.Bool)] bool forceCritical,
            [MarshalAs(UnmanagedType.Bool)] bool disableWakeEvent);

        public static bool LockScreen()
        {
            try { return LockWorkStation(); }
            catch { return false; }
        }

        public static bool SleepSystem()
        {
            try { return SetSuspendState(false, false, false); }
            catch { return false; }
        }

        public static void OpenSettingsUri(string uri)
        {
            if (string.IsNullOrWhiteSpace(uri)) return;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = uri;
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch { }
        }

        // --- Screen Brightness Control (Laptop WMI + External Monitor DDC/CI) ---
        private const int PHYSICAL_MONITOR_DESCRIPTION_SIZE = 128;
        private const uint MONITOR_DEFAULTTOPRIMARY = 1;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct PHYSICAL_MONITOR
        {
            public IntPtr hPhysicalMonitor;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = PHYSICAL_MONITOR_DESCRIPTION_SIZE)]
            public string szPhysicalMonitorDescription;
        }

        private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, IntPtr lprcMonitor, IntPtr dwData);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumDisplayMonitors(
            IntPtr hdc,
            IntPtr lprcClip,
            MonitorEnumProc lpfnEnum,
            IntPtr dwData);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(NativeMethods.POINT pt, uint dwFlags);

        [DllImport("dxva2.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(
            IntPtr hMonitor,
            out uint pdwNumberOfPhysicalMonitors);

        [DllImport("dxva2.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetPhysicalMonitorsFromHMONITOR(
            IntPtr hMonitor,
            uint dwPhysicalMonitorArraySize,
            [Out] PHYSICAL_MONITOR[] pPhysicalMonitorArray);

        [DllImport("dxva2.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyPhysicalMonitors(
            uint dwPhysicalMonitorArraySize,
            [In] PHYSICAL_MONITOR[] pPhysicalMonitorArray);

        [DllImport("dxva2.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorBrightness(
            IntPtr hMonitor,
            out uint pdwMinimumBrightness,
            out uint pdwCurrentBrightness,
            out uint pdwMaximumBrightness);

        [DllImport("dxva2.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetMonitorBrightness(
            IntPtr hMonitor,
            uint dwNewBrightness);

        private enum BrightnessBackend
        {
            Unknown = 0,
            Wmi = 1,
            DdcCi = 2,
            Unsupported = 3
        }

        private struct DdcRange
        {
            public uint Min;
            public uint Max;
        }

        private static readonly object _brightnessLock = new object();
        private static BrightnessBackend _brightnessBackend = BrightnessBackend.Unknown;
        private static DateTime _brightnessUnsupportedAtUtc = DateTime.MinValue;
        private static readonly TimeSpan BrightnessRetryInterval = TimeSpan.FromSeconds(30);
        private static readonly Dictionary<string, DdcRange> _ddcRanges = new Dictionary<string, DdcRange>(StringComparer.Ordinal);

        private static string BuildDdcRangeKey(IntPtr hMon, int physicalIndex, string description)
        {
            return hMon.ToInt64().ToString("X") + ":" + physicalIndex + ":" + (description ?? string.Empty);
        }

        public static void InvalidateBrightnessCache()
        {
            lock (_brightnessLock)
            {
                _brightnessBackend = BrightnessBackend.Unknown;
                _brightnessUnsupportedAtUtc = DateTime.MinValue;
                _ddcRanges.Clear();
            }
        }

        public static bool TryGetBrightness(out int percent)
        {
            percent = 0;
            lock (_brightnessLock)
            {
                if (_brightnessBackend == BrightnessBackend.Unsupported)
                {
                    if ((DateTime.UtcNow - _brightnessUnsupportedAtUtc) < BrightnessRetryInterval)
                        return false;
                    _brightnessBackend = BrightnessBackend.Unknown;
                }

                if (_brightnessBackend == BrightnessBackend.Wmi)
                {
                    if (TryGetWmiBrightness(out percent)) return true;
                    _brightnessBackend = BrightnessBackend.Unknown;
                }
                else if (_brightnessBackend == BrightnessBackend.DdcCi)
                {
                    if (TryGetDdcBrightness(out percent)) return true;
                    _brightnessBackend = BrightnessBackend.Unknown;
                }

                if (TryGetWmiBrightness(out percent))
                {
                    _brightnessBackend = BrightnessBackend.Wmi;
                    return true;
                }

                if (TryGetDdcBrightness(out percent))
                {
                    _brightnessBackend = BrightnessBackend.DdcCi;
                    return true;
                }

                _brightnessBackend = BrightnessBackend.Unsupported;
                _brightnessUnsupportedAtUtc = DateTime.UtcNow;
                return false;
            }
        }

        public static bool SetBrightness(int percent)
        {
            int clamped = ClampPercent(percent);
            lock (_brightnessLock)
            {
                if (_brightnessBackend == BrightnessBackend.Unsupported)
                {
                    if ((DateTime.UtcNow - _brightnessUnsupportedAtUtc) < BrightnessRetryInterval)
                        return false;
                    _brightnessBackend = BrightnessBackend.Unknown;
                }

                if (_brightnessBackend == BrightnessBackend.Wmi)
                {
                    if (SetWmiBrightness(clamped)) return true;
                    _brightnessBackend = BrightnessBackend.Unknown;
                }
                else if (_brightnessBackend == BrightnessBackend.DdcCi)
                {
                    if (SetDdcBrightness(clamped)) return true;
                    _brightnessBackend = BrightnessBackend.Unknown;
                }

                if (SetWmiBrightness(clamped))
                {
                    _brightnessBackend = BrightnessBackend.Wmi;
                    return true;
                }

                if (SetDdcBrightness(clamped))
                {
                    _brightnessBackend = BrightnessBackend.DdcCi;
                    return true;
                }

                _brightnessBackend = BrightnessBackend.Unsupported;
                _brightnessUnsupportedAtUtc = DateTime.UtcNow;
                return false;
            }
        }

        private static bool TryGetWmiBrightness(out int percent)
        {
            percent = 0;
            try
            {
                ManagementScope scope = new ManagementScope(@"\\.\root\WMI");
                ObjectQuery query = new ObjectQuery("SELECT Active, CurrentBrightness FROM WmiMonitorBrightness");
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(scope, query))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    int fallbackPct = -1;
                    foreach (ManagementBaseObject mbo in results)
                    {
                        using (mbo)
                        {
                            try
                            {
                                object val = mbo["CurrentBrightness"];
                                if (val == null) continue;
                                int pct = ClampPercent(Convert.ToInt32(val));
                                bool isActive = true;
                                try
                                {
                                    object activeObj = mbo["Active"];
                                    if (activeObj != null) isActive = Convert.ToBoolean(activeObj);
                                }
                                catch { }
                                if (isActive)
                                {
                                    percent = pct;
                                    return true;
                                }
                                if (fallbackPct < 0) fallbackPct = pct;
                            }
                            catch { }
                        }
                    }
                    if (fallbackPct >= 0)
                    {
                        percent = fallbackPct;
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private static bool SetWmiBrightness(int percent)
        {
            try
            {
                ManagementScope scope = new ManagementScope(@"\\.\root\WMI");
                ObjectQuery query = new ObjectQuery("SELECT * FROM WmiMonitorBrightnessMethods");
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(scope, query))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    bool applied = false;
                    foreach (ManagementObject mo in results)
                    {
                        using (mo)
                        {
                            try
                            {
                                object ret = mo.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)percent });
                                IDisposable disp = ret as IDisposable;
                                if (disp != null) disp.Dispose();
                                applied = true;
                            }
                            catch { }
                        }
                    }
                    return applied;
                }
            }
            catch { }
            return false;
        }

        private static List<IntPtr> EnumerateMonitorsPrimaryFirst()
        {
            List<IntPtr> list = new List<IntPtr>();
            try
            {
                NativeMethods.POINT origin = new NativeMethods.POINT { X = 0, Y = 0 };
                IntPtr primary = MonitorFromPoint(origin, MONITOR_DEFAULTTOPRIMARY);
                if (primary != IntPtr.Zero) list.Add(primary);

                MonitorEnumProc callback = delegate(IntPtr hMon, IntPtr hdc, IntPtr rect, IntPtr data)
                {
                    if (hMon != IntPtr.Zero && !list.Contains(hMon))
                        list.Add(hMon);
                    return true;
                };
                EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);
                GC.KeepAlive(callback);
            }
            catch { }
            return list;
        }

        private static bool TryGetDdcBrightness(out int percent)
        {
            percent = 0;
            try
            {
                List<IntPtr> monitors = EnumerateMonitorsPrimaryFirst();
                for (int i = 0; i < monitors.Count; i++)
                {
                    IntPtr hMon = monitors[i];
                    uint count;
                    if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out count) || count == 0 || count > 16)
                        continue;

                    PHYSICAL_MONITOR[] phys = new PHYSICAL_MONITOR[count];
                    if (!GetPhysicalMonitorsFromHMONITOR(hMon, count, phys))
                        continue;

                    try
                    {
                        for (int p = 0; p < phys.Length; p++)
                        {
                            IntPtr hPhys = phys[p].hPhysicalMonitor;
                            if (hPhys == IntPtr.Zero) continue;
                            uint minB, curB, maxB;
                            if (GetMonitorBrightness(hPhys, out minB, out curB, out maxB) && maxB > minB)
                            {
                                string rangeKey = BuildDdcRangeKey(hMon, p, phys[p].szPhysicalMonitorDescription);
                                _ddcRanges[rangeKey] = new DdcRange { Min = minB, Max = maxB };
                                double norm = (((double)curB - (double)minB) / ((double)maxB - (double)minB)) * 100.0;
                                percent = ClampPercent((int)Math.Round(norm));
                                return true;
                            }
                        }
                    }
                    finally
                    {
                        try { DestroyPhysicalMonitors(count, phys); } catch { }
                    }
                }
            }
            catch { }
            return false;
        }

        private static bool SetDdcBrightness(int percent)
        {
            bool anySet = false;
            try
            {
                List<IntPtr> monitors = EnumerateMonitorsPrimaryFirst();
                for (int i = 0; i < monitors.Count; i++)
                {
                    IntPtr hMon = monitors[i];
                    uint count;
                    if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out count) || count == 0 || count > 16)
                        continue;

                    PHYSICAL_MONITOR[] phys = new PHYSICAL_MONITOR[count];
                    if (!GetPhysicalMonitorsFromHMONITOR(hMon, count, phys))
                        continue;

                    try
                    {
                        for (int p = 0; p < phys.Length; p++)
                        {
                            IntPtr hPhys = phys[p].hPhysicalMonitor;
                            if (hPhys == IntPtr.Zero) continue;

                            string rangeKey = BuildDdcRangeKey(hMon, p, phys[p].szPhysicalMonitorDescription);
                            DdcRange range;
                            if (!_ddcRanges.TryGetValue(rangeKey, out range) || range.Max <= range.Min)
                            {
                                uint minB, curB, maxB;
                                if (!GetMonitorBrightness(hPhys, out minB, out curB, out maxB) || maxB <= minB)
                                    continue;
                                range = new DdcRange { Min = minB, Max = maxB };
                                _ddcRanges[rangeKey] = range;
                            }

                            uint span = range.Max - range.Min;
                            uint targetVal = range.Min + (uint)Math.Round(span * (percent / 100.0));
                            if (targetVal < range.Min) targetVal = range.Min;
                            if (targetVal > range.Max) targetVal = range.Max;
                            if (SetMonitorBrightness(hPhys, targetVal))
                            {
                                anySet = true;
                            }
                        }
                    }
                    finally
                    {
                        try { DestroyPhysicalMonitors(count, phys); } catch { }
                    }
                }
            }
            catch { }
            return anySet;
        }

        // --- CoreAudio Master Volume & Output Device Switcher (zero-dependency COM) ---
        private const int E_DATA_FLOW_RENDER = 0;
        private const int DEVICE_STATE_ACTIVE = 1;
        private const int STGM_READ = 0;
        private const ushort VT_LPWSTR = 31;

        private static readonly Guid PkeyDeviceFriendlyNameFmtId =
            new Guid(0xa45c254e, 0xdf1c, 0x4efd, 0x80, 0x20, 0x67, 0xd1, 0x46, 0xa8, 0x50, 0xe0);

        [StructLayout(LayoutKind.Sequential)]
        private struct PROPERTYKEY
        {
            public Guid fmtid;
            public uint pid;
        }

        [StructLayout(LayoutKind.Explicit, Size = 24)]
        private struct PROPVARIANT
        {
            [FieldOffset(0)]
            public ushort vt;
            [FieldOffset(8)]
            public IntPtr ptrVal;
        }

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PROPVARIANT pvar);

        [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        [ComImport]
        private class MMDeviceEnumerator { }

        [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            [PreserveSig]
            int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection ppDevices);
            [PreserveSig]
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppDevice);
        }

        [Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceCollection
        {
            [PreserveSig]
            int GetCount(out uint pcDevices);
            [PreserveSig]
            int Item(uint nDevice, out IMMDevice ppDevice);
        }

        [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPropertyStore
        {
            [PreserveSig]
            int GetCount(out uint cProps);
            [PreserveSig]
            int GetAt(uint iProp, out PROPERTYKEY pkey);
            [PreserveSig]
            int GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
            [PreserveSig]
            int SetValue(ref PROPERTYKEY key, ref PROPVARIANT propvar);
            [PreserveSig]
            int Commit();
        }

        [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            [PreserveSig]
            int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
            [PreserveSig]
            int OpenPropertyStore(int stgmAccess, out IPropertyStore ppProperties);
            [PreserveSig]
            int GetId(out IntPtr ppstrId);
            [PreserveSig]
            int GetState(out int pdwState);
        }

        [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            [PreserveSig]
            int RegisterControlChangeNotify(IntPtr pNotify);
            [PreserveSig]
            int UnregisterControlChangeNotify(IntPtr pNotify);
            [PreserveSig]
            int GetChannelCount(out int pnChannelCount);
            [PreserveSig]
            int SetMasterVolumeLevel(float fLevelDB, [In] ref Guid pguidEventContext);
            [PreserveSig]
            int SetMasterVolumeLevelScalar(float fLevel, [In] ref Guid pguidEventContext);
            [PreserveSig]
            int GetMasterVolumeLevel(out float pfLevelDB);
            [PreserveSig]
            int GetMasterVolumeLevelScalar(out float pfLevel);
            [PreserveSig]
            int SetChannelVolumeLevel(uint nChannel, float fLevelDB, [In] ref Guid pguidEventContext);
            [PreserveSig]
            int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, [In] ref Guid pguidEventContext);
            [PreserveSig]
            int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
            [PreserveSig]
            int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
            [PreserveSig]
            int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, [In] ref Guid pguidEventContext);
            [PreserveSig]
            int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
        }

        [Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
        [ComImport]
        private class PolicyConfigClient { }

        [Guid("F8679F50-850A-41CF-9C72-430F290290C8")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPolicyConfig
        {
            [PreserveSig]
            int GetMixFormat(IntPtr pszDeviceName, out IntPtr ppFormat);
            [PreserveSig]
            int GetDeviceFormat(IntPtr pszDeviceName, int bDefault, out IntPtr ppFormat);
            [PreserveSig]
            int ResetDeviceFormat(IntPtr pszDeviceName);
            [PreserveSig]
            int SetDeviceFormat(IntPtr pszDeviceName, IntPtr endpointFormat, IntPtr mixFormat);
            [PreserveSig]
            int GetProcessingPeriod(IntPtr pszDeviceName, int bDefault, out IntPtr pmftDefaultPeriod, out IntPtr pmftMinimumPeriod);
            [PreserveSig]
            int SetProcessingPeriod(IntPtr pszDeviceName, IntPtr pmftPeriod);
            [PreserveSig]
            int GetShareMode(IntPtr pszDeviceName, out IntPtr pMode);
            [PreserveSig]
            int SetShareMode(IntPtr pszDeviceName, IntPtr mode);
            [PreserveSig]
            int GetPropertyValue(IntPtr pszDeviceName, int bFxStore, IntPtr pKey, out IntPtr pv);
            [PreserveSig]
            int SetPropertyValue(IntPtr pszDeviceName, int bFxStore, IntPtr pKey, IntPtr pv);
            [PreserveSig]
            int SetDefaultEndpoint([In, MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int role);
            [PreserveSig]
            int SetEndpointVisibility(IntPtr pszDeviceName, [MarshalAs(UnmanagedType.Bool)] bool bVisible);
        }

        private static string ReadDeviceId(IMMDevice device)
        {
            if (device == null) return null;
            IntPtr pId = IntPtr.Zero;
            try
            {
                if (device.GetId(out pId) == 0 && pId != IntPtr.Zero)
                    return Marshal.PtrToStringUni(pId);
            }
            catch { }
            finally
            {
                if (pId != IntPtr.Zero) Marshal.FreeCoTaskMem(pId);
            }
            return null;
        }

        private static string ReadDeviceFriendlyName(IMMDevice device)
        {
            if (device == null) return null;
            IPropertyStore store = null;
            try
            {
                if (device.OpenPropertyStore(STGM_READ, out store) != 0 || store == null)
                    return null;

                PROPERTYKEY key = new PROPERTYKEY { fmtid = PkeyDeviceFriendlyNameFmtId, pid = 14 };
                PROPVARIANT pv = new PROPVARIANT();
                try
                {
                    if (store.GetValue(ref key, out pv) == 0 && pv.vt == VT_LPWSTR && pv.ptrVal != IntPtr.Zero)
                    {
                        return Marshal.PtrToStringUni(pv.ptrVal);
                    }
                }
                finally
                {
                    try { PropVariantClear(ref pv); } catch { }
                }
            }
            catch { }
            finally
            {
                if (store != null) { try { Marshal.ReleaseComObject(store); } catch { } }
            }
            return null;
        }

        public static List<AudioOutputDevice> GetAudioOutputDevices()
        {
            List<AudioOutputDevice> devices = new List<AudioOutputDevice>();
            IMMDeviceEnumerator enumerator = null;
            IMMDevice defaultDev = null;
            IMMDeviceCollection collection = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();

                string defaultId = null;
                if (enumerator.GetDefaultAudioEndpoint(E_DATA_FLOW_RENDER, 1, out defaultDev) != 0 || defaultDev == null)
                {
                    if (defaultDev != null) { try { Marshal.ReleaseComObject(defaultDev); } catch { } defaultDev = null; }
                    if (enumerator.GetDefaultAudioEndpoint(E_DATA_FLOW_RENDER, 0, out defaultDev) != 0)
                    {
                        if (defaultDev != null) { try { Marshal.ReleaseComObject(defaultDev); } catch { } defaultDev = null; }
                    }
                }
                if (defaultDev != null)
                {
                    defaultId = ReadDeviceId(defaultDev);
                }

                if (enumerator.EnumAudioEndpoints(E_DATA_FLOW_RENDER, DEVICE_STATE_ACTIVE, out collection) != 0 || collection == null)
                    return devices;

                uint count;
                if (collection.GetCount(out count) != 0 || count == 0)
                    return devices;

                uint limit = count > 64 ? 64u : count;
                for (uint i = 0; i < limit; i++)
                {
                    IMMDevice dev = null;
                    try
                    {
                        if (collection.Item(i, out dev) != 0 || dev == null) continue;
                        string id = ReadDeviceId(dev);
                        if (string.IsNullOrEmpty(id)) continue;

                        string name = ReadDeviceFriendlyName(dev);
                        if (string.IsNullOrWhiteSpace(name))
                            name = Strings.T("音频输出设备", "Audio Output Device");

                        devices.Add(new AudioOutputDevice
                        {
                            Id = id,
                            Name = name.Trim(),
                            IsDefault = !string.IsNullOrEmpty(defaultId)
                                && string.Equals(id, defaultId, StringComparison.OrdinalIgnoreCase)
                        });
                    }
                    finally
                    {
                        if (dev != null) { try { Marshal.ReleaseComObject(dev); } catch { } }
                    }
                }
            }
            catch { }
            finally
            {
                if (collection != null) { try { Marshal.ReleaseComObject(collection); } catch { } }
                if (defaultDev != null) { try { Marshal.ReleaseComObject(defaultDev); } catch { } }
                if (enumerator != null) { try { Marshal.ReleaseComObject(enumerator); } catch { } }
            }
            return devices;
        }

        public static bool SetDefaultAudioOutputDevice(string deviceId)
        {
            if (string.IsNullOrWhiteSpace(deviceId)) return false;
            IPolicyConfig policyConfig = null;
            try
            {
                policyConfig = (IPolicyConfig)new PolicyConfigClient();
                int hrConsole = policyConfig.SetDefaultEndpoint(deviceId, 0);
                int hrMedia = policyConfig.SetDefaultEndpoint(deviceId, 1);
                int hrComm = policyConfig.SetDefaultEndpoint(deviceId, 2);
                bool ok = (hrConsole == 0 || hrMedia == 0 || hrComm == 0);
                if (ok)
                {
                    ReleaseAudioCache();
                }
                return ok;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (policyConfig != null) { try { Marshal.ReleaseComObject(policyConfig); } catch { } }
            }
        }

        private static readonly object _volLock = new object();
        private static IAudioEndpointVolume _cachedVol;
        private static DateTime _cachedVolAtUtc = DateTime.MinValue;
        private static readonly TimeSpan VolumeCacheTtl = TimeSpan.FromSeconds(3);

        private static IAudioEndpointVolume GetVolumeInterfaceLocked()
        {
            DateTime now = DateTime.UtcNow;
            if (_cachedVol != null && (now - _cachedVolAtUtc) < VolumeCacheTtl)
            {
                return _cachedVol;
            }

            InvalidateVolumeCacheLocked();

            IMMDeviceEnumerator enumerator = null;
            IMMDevice dev = null;
            object activated = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                // Prefer eRender(0) + eMultimedia(1); fall back to eConsole(0) if multimedia endpoint is unavailable
                if ((enumerator.GetDefaultAudioEndpoint(0, 1, out dev) != 0 || dev == null)
                    && (enumerator.GetDefaultAudioEndpoint(0, 0, out dev) != 0 || dev == null))
                {
                    return null;
                }
                Guid iid = typeof(IAudioEndpointVolume).GUID;
                if (dev.Activate(ref iid, 23, IntPtr.Zero, out activated) != 0 || activated == null)
                    return null;

                IAudioEndpointVolume endpoint = activated as IAudioEndpointVolume;
                if (endpoint == null) return null;

                _cachedVol = endpoint;
                _cachedVolAtUtc = now;
                activated = null; // Ownership transferred to _cachedVol
                return _cachedVol;
            }
            catch
            {
                return null;
            }
            finally
            {
                if (activated != null) { try { Marshal.ReleaseComObject(activated); } catch { } }
                if (dev != null) { try { Marshal.ReleaseComObject(dev); } catch { } }
                if (enumerator != null) { try { Marshal.ReleaseComObject(enumerator); } catch { } }
            }
        }

        private static void InvalidateVolumeCacheLocked()
        {
            if (_cachedVol != null)
            {
                try { Marshal.ReleaseComObject(_cachedVol); } catch { }
                _cachedVol = null;
            }
            _cachedVolAtUtc = DateTime.MinValue;
        }

        public static void ReleaseAudioCache()
        {
            lock (_volLock)
            {
                InvalidateVolumeCacheLocked();
            }
        }

        public static bool TryGetVolume(out int percent, out bool muted)
        {
            percent = 0;
            muted = false;
            lock (_volLock)
            {
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    try
                    {
                        IAudioEndpointVolume vol = GetVolumeInterfaceLocked();
                        if (vol == null) return false;
                        float scalar;
                        if (vol.GetMasterVolumeLevelScalar(out scalar) == 0 && vol.GetMute(out muted) == 0)
                        {
                            percent = ClampPercent((int)Math.Round(scalar * 100.0));
                            return true;
                        }
                        InvalidateVolumeCacheLocked();
                    }
                    catch
                    {
                        InvalidateVolumeCacheLocked();
                    }
                }
                return false;
            }
        }

        public static void AdjustVolume(int deltaPercent)
        {
            lock (_volLock)
            {
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    try
                    {
                        IAudioEndpointVolume vol = GetVolumeInterfaceLocked();
                        if (vol == null) return;
                        float scalar;
                        if (vol.GetMasterVolumeLevelScalar(out scalar) != 0)
                        {
                            InvalidateVolumeCacheLocked();
                            continue;
                        }
                        float next = scalar + (deltaPercent / 100.0f);
                        if (next < 0f) next = 0f;
                        if (next > 1f) next = 1f;
                        Guid ctx = Guid.Empty;
                        if (vol.SetMasterVolumeLevelScalar(next, ref ctx) != 0)
                        {
                            InvalidateVolumeCacheLocked();
                            continue;
                        }
                        if (deltaPercent > 0 && next > 0f)
                        {
                            vol.SetMute(false, ref ctx);
                        }
                        return;
                    }
                    catch
                    {
                        InvalidateVolumeCacheLocked();
                    }
                }
            }
        }

        public static void SetVolumePercent(int percent)
        {
            int clamped = ClampPercent(percent);
            lock (_volLock)
            {
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    try
                    {
                        IAudioEndpointVolume vol = GetVolumeInterfaceLocked();
                        if (vol == null) return;
                        Guid ctx = Guid.Empty;
                        if (vol.SetMasterVolumeLevelScalar(clamped / 100.0f, ref ctx) != 0)
                        {
                            InvalidateVolumeCacheLocked();
                            continue;
                        }
                        if (clamped > 0)
                        {
                            vol.SetMute(false, ref ctx);
                        }
                        return;
                    }
                    catch
                    {
                        InvalidateVolumeCacheLocked();
                    }
                }
            }
        }

        public static void ToggleMute()
        {
            lock (_volLock)
            {
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    try
                    {
                        IAudioEndpointVolume vol = GetVolumeInterfaceLocked();
                        if (vol == null) return;
                        bool muted;
                        float scalar;
                        if (vol.GetMute(out muted) != 0 || vol.GetMasterVolumeLevelScalar(out scalar) != 0)
                        {
                            InvalidateVolumeCacheLocked();
                            continue;
                        }
                        Guid ctx = Guid.Empty;
                        if (muted)
                        {
                            if (vol.SetMute(false, ref ctx) != 0)
                            {
                                InvalidateVolumeCacheLocked();
                                continue;
                            }
                            if (scalar < 0.005f)
                            {
                                vol.SetMasterVolumeLevelScalar(0.20f, ref ctx);
                            }
                        }
                        else if (scalar < 0.005f)
                        {
                            // User sees "静音" because volume is 0%; clicking mute restores an audible level
                            if (vol.SetMasterVolumeLevelScalar(0.20f, ref ctx) != 0)
                            {
                                InvalidateVolumeCacheLocked();
                                continue;
                            }
                            vol.SetMute(false, ref ctx);
                        }
                        else
                        {
                            if (vol.SetMute(true, ref ctx) != 0)
                            {
                                InvalidateVolumeCacheLocked();
                                continue;
                            }
                        }
                        return;
                    }
                    catch
                    {
                        InvalidateVolumeCacheLocked();
                    }
                }
            }
        }

        // --- Media Playback Controls & Active Media Detection (via WM_APPCOMMAND, zero virtual-key synthesis) ---
        private static readonly string[] BrowserProcessNames = new string[]
        {
            "msedge",
            "chrome",
            "firefox",
            "brave",
            "arc",
            "vivaldi",
            "opera",
            "zen",
            "browser",
            "360chrome",
            "qqbrowser"
        };

        private static readonly string[] BrowserTitleSuffixes = new string[]
        {
            " - Microsoft Edge",
            " - Google Chrome",
            " - Mozilla Firefox",
            " — Mozilla Firefox",
            " - Brave",
            " - Arc",
            " - Vivaldi",
            " - Opera",
            " - Zen Browser",
            " - Zen"
        };

        private static readonly string[] IgnoredMediaWindowTitles = new string[]
        {
            "Default IME",
            "MSCTFIME UI",
            "GDI+ Window",
            "AngleHiddenWindow",
            "桌面歌词",
            "DesktopLyrics",
            "MiniPlayer"
        };

        private static bool IsBrowserProcess(string procName)
        {
            if (string.IsNullOrEmpty(procName)) return false;
            for (int i = 0; i < BrowserProcessNames.Length; i++)
            {
                if (string.Equals(procName, BrowserProcessNames[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static bool IsIgnoredMediaTitle(string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return true;
            for (int i = 0; i < IgnoredMediaWindowTitles.Length; i++)
            {
                if (title.IndexOf(IgnoredMediaWindowTitles[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static string StripTrailingSuffix(string text, string suffix)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(suffix)) return text;
            if (text.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                return text.Substring(0, text.Length - suffix.Length).Trim();
            }
            return text;
        }

        private static string StripLeadingNotificationCount(string text)
        {
            if (string.IsNullOrEmpty(text) || text[0] != '(') return text;
            int close = text.IndexOf(')');
            if (close <= 1 || close > 6) return text;
            for (int i = 1; i < close; i++)
            {
                char c = text[i];
                if (!char.IsDigit(c) && c != '+') return text;
            }
            return text.Substring(close + 1).Trim();
        }

        private static string StripBrowserChromeFromTitle(string title)
        {
            string clean = title.Replace("\u200B", "").Trim();
            for (int i = 0; i < BrowserTitleSuffixes.Length; i++)
            {
                string next = StripTrailingSuffix(clean, BrowserTitleSuffixes[i]);
                if (next.Length != clean.Length)
                {
                    clean = next;
                    break;
                }
            }

            // Strip Microsoft Edge profile & multi-tab suffixes:
            // e.g. "... - YouTube 和另外 3 个页面 - 个人" / "... - YouTube and 3 more pages - Personal"
            int zhMore = clean.IndexOf(" 和另外 ", StringComparison.Ordinal);
            if (zhMore > 0)
            {
                clean = clean.Substring(0, zhMore).Trim();
            }
            else
            {
                int enMore = clean.IndexOf(" and ", StringComparison.OrdinalIgnoreCase);
                if (enMore > 0 && clean.IndexOf(" more page", enMore, StringComparison.OrdinalIgnoreCase) > enMore)
                {
                    clean = clean.Substring(0, enMore).Trim();
                }
            }

            // Strip standalone Edge profile suffixes if no "more pages" phrase preceded them
            string[] edgeProfiles = new string[] { " - 个人", " - 工作", " - Personal", " - Work", " - InPrivate" };
            for (int i = 0; i < edgeProfiles.Length; i++)
            {
                clean = StripTrailingSuffix(clean, edgeProfiles[i]);
            }

            return clean.Trim();
        }

        private static ActiveMediaInfo MakeEmptyMedia()
        {
            return new ActiveMediaInfo { HasSource = false, Title = string.Empty, SourceApp = string.Empty };
        }

        internal static ActiveMediaInfo ParseMediaWindowTitle(string procName, string rawTitle)
        {
            if (string.IsNullOrWhiteSpace(rawTitle))
                return MakeEmptyMedia();

            string proc = (procName ?? string.Empty).Trim();
            string clean = rawTitle.Replace("\u200B", "").Trim();
            if (IsIgnoredMediaTitle(clean))
                return MakeEmptyMedia();

            // 1. Dedicated desktop media players
            if (string.Equals(proc, "Spotify", StringComparison.OrdinalIgnoreCase))
            {
                bool idle = string.Equals(clean, "Spotify", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(clean, "Spotify Free", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(clean, "Spotify Premium", StringComparison.OrdinalIgnoreCase);
                return new ActiveMediaInfo
                {
                    HasSource = true,
                    SourceApp = "Spotify",
                    Title = idle ? "Spotify" : clean
                };
            }

            if (string.Equals(proc, "cloudmusic", StringComparison.OrdinalIgnoreCase))
            {
                string appName = Strings.T("网易云音乐", "NetEase Music");
                string track = StripTrailingSuffix(clean, " - 网易云音乐");
                track = StripTrailingSuffix(track, " - NetEase Cloud Music");
                if (string.IsNullOrWhiteSpace(track)
                    || string.Equals(track, "网易云音乐", StringComparison.OrdinalIgnoreCase))
                {
                    track = appName;
                }
                return new ActiveMediaInfo { HasSource = true, SourceApp = appName, Title = track };
            }

            if (string.Equals(proc, "QQMusic", StringComparison.OrdinalIgnoreCase))
            {
                string appName = Strings.T("QQ音乐", "QQ Music");
                string track = StripTrailingSuffix(clean, " - QQ音乐");
                track = StripTrailingSuffix(track, " - QQMusic");
                if (string.IsNullOrWhiteSpace(track)
                    || string.Equals(track, "QQ音乐", StringComparison.OrdinalIgnoreCase))
                {
                    track = appName;
                }
                return new ActiveMediaInfo { HasSource = true, SourceApp = appName, Title = track };
            }

            if (string.Equals(proc, "AppleMusic", StringComparison.OrdinalIgnoreCase)
                || string.Equals(proc, "AppleMusicApp", StringComparison.OrdinalIgnoreCase)
                || string.Equals(proc, "iTunes", StringComparison.OrdinalIgnoreCase))
            {
                string track = StripTrailingSuffix(clean, " - Apple Music");
                track = StripTrailingSuffix(track, " - iTunes");
                if (string.IsNullOrWhiteSpace(track)) track = "Apple Music";
                return new ActiveMediaInfo { HasSource = true, SourceApp = "Apple Music", Title = track };
            }

            if (string.Equals(proc, "foobar2000", StringComparison.OrdinalIgnoreCase))
            {
                string track = clean;
                int bracketIdx = track.LastIndexOf("[foobar2000", StringComparison.OrdinalIgnoreCase);
                if (bracketIdx > 0) track = track.Substring(0, bracketIdx).Trim();
                track = StripTrailingSuffix(track, " - foobar2000");
                if (string.IsNullOrWhiteSpace(track)
                    || track.StartsWith("foobar2000", StringComparison.OrdinalIgnoreCase))
                {
                    track = "foobar2000";
                }
                return new ActiveMediaInfo { HasSource = true, SourceApp = "foobar2000", Title = track };
            }

            if (string.Equals(proc, "vlc", StringComparison.OrdinalIgnoreCase))
            {
                string track = StripTrailingSuffix(clean, " - VLC media player");
                track = StripTrailingSuffix(track, " - VLC");
                if (string.IsNullOrWhiteSpace(track)
                    || string.Equals(track, "VLC media player", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(track, "VLC", StringComparison.OrdinalIgnoreCase))
                {
                    track = "VLC";
                }
                return new ActiveMediaInfo { HasSource = true, SourceApp = "VLC", Title = track };
            }

            if (string.Equals(proc, "PotPlayerMini64", StringComparison.OrdinalIgnoreCase)
                || string.Equals(proc, "PotPlayerMini", StringComparison.OrdinalIgnoreCase)
                || string.Equals(proc, "PotPlayer", StringComparison.OrdinalIgnoreCase))
            {
                string track = StripTrailingSuffix(clean, " - PotPlayer");
                if (string.IsNullOrWhiteSpace(track)
                    || string.Equals(track, "PotPlayer", StringComparison.OrdinalIgnoreCase))
                {
                    track = "PotPlayer";
                }
                return new ActiveMediaInfo { HasSource = true, SourceApp = "PotPlayer", Title = track };
            }

            if (string.Equals(proc, "MusicBee", StringComparison.OrdinalIgnoreCase))
            {
                string track = StripTrailingSuffix(clean, " - MusicBee");
                if (string.IsNullOrWhiteSpace(track)
                    || string.Equals(track, "MusicBee", StringComparison.OrdinalIgnoreCase))
                {
                    track = "MusicBee";
                }
                return new ActiveMediaInfo { HasSource = true, SourceApp = "MusicBee", Title = track };
            }

            // UWP / Microsoft Store media apps hosted by ApplicationFrameHost
            if (string.Equals(proc, "ApplicationFrameHost", StringComparison.OrdinalIgnoreCase))
            {
                if (clean.EndsWith(" - Apple Music", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(clean, "Apple Music", StringComparison.OrdinalIgnoreCase))
                {
                    string track = StripTrailingSuffix(clean, " - Apple Music");
                    return new ActiveMediaInfo
                    {
                        HasSource = true,
                        SourceApp = "Apple Music",
                        Title = string.IsNullOrWhiteSpace(track) ? "Apple Music" : track
                    };
                }
                if (clean.EndsWith(" - Spotify", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(clean, "Spotify", StringComparison.OrdinalIgnoreCase))
                {
                    string track = StripTrailingSuffix(clean, " - Spotify");
                    return new ActiveMediaInfo
                    {
                        HasSource = true,
                        SourceApp = "Spotify",
                        Title = string.IsNullOrWhiteSpace(track) ? "Spotify" : track
                    };
                }
                return MakeEmptyMedia();
            }

            // 2. Browser media tabs (YouTube, Bilibili, Spotify, Apple Music, 网易云音乐, QQ音乐)
            if (!IsBrowserProcess(proc))
                return MakeEmptyMedia();

            string tab = StripLeadingNotificationCount(StripBrowserChromeFromTitle(clean));
            if (string.IsNullOrWhiteSpace(tab))
                return MakeEmptyMedia();

            if (tab.EndsWith(" - YouTube Music", StringComparison.OrdinalIgnoreCase))
            {
                string title = StripTrailingSuffix(tab, " - YouTube Music");
                if (!string.IsNullOrWhiteSpace(title))
                    return new ActiveMediaInfo { HasSource = true, SourceApp = "YouTube Music", Title = title };
                return MakeEmptyMedia();
            }

            if (tab.EndsWith(" - YouTube", StringComparison.OrdinalIgnoreCase))
            {
                string title = StripTrailingSuffix(tab, " - YouTube");
                if (!string.IsNullOrWhiteSpace(title))
                    return new ActiveMediaInfo { HasSource = true, SourceApp = "YouTube", Title = title };
                return MakeEmptyMedia();
            }

            int biliIdx = tab.IndexOf("_哔哩哔哩_bilibili", StringComparison.OrdinalIgnoreCase);
            if (biliIdx < 0) biliIdx = tab.IndexOf(" - 哔哩哔哩", StringComparison.OrdinalIgnoreCase);
            if (biliIdx < 0) biliIdx = tab.IndexOf(" - Bilibili", StringComparison.OrdinalIgnoreCase);
            if (biliIdx < 0) biliIdx = tab.IndexOf("_bilibili", StringComparison.OrdinalIgnoreCase);
            if (biliIdx > 0)
            {
                string title = tab.Substring(0, biliIdx).Trim();
                if (!string.IsNullOrWhiteSpace(title))
                    return new ActiveMediaInfo { HasSource = true, SourceApp = "Bilibili", Title = title };
                return MakeEmptyMedia();
            }

            if (tab.EndsWith(" - Spotify", StringComparison.OrdinalIgnoreCase)
                || tab.EndsWith(" | Spotify", StringComparison.OrdinalIgnoreCase)
                || tab.IndexOf("Spotify – Web Player", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string title = StripTrailingSuffix(tab, " - Spotify");
                title = StripTrailingSuffix(title, " | Spotify");
                if (title.IndexOf("Spotify", StringComparison.OrdinalIgnoreCase) >= 0 && title.IndexOf("Web Player", StringComparison.OrdinalIgnoreCase) >= 0)
                    title = "Spotify";
                if (!string.IsNullOrWhiteSpace(title))
                    return new ActiveMediaInfo { HasSource = true, SourceApp = "Spotify", Title = title };
                return MakeEmptyMedia();
            }

            if (tab.EndsWith(" - Apple Music", StringComparison.OrdinalIgnoreCase)
                || tab.EndsWith(" on Apple Music", StringComparison.OrdinalIgnoreCase))
            {
                string title = StripTrailingSuffix(tab, " - Apple Music");
                title = StripTrailingSuffix(title, " on Apple Music");
                if (!string.IsNullOrWhiteSpace(title))
                    return new ActiveMediaInfo { HasSource = true, SourceApp = "Apple Music", Title = title };
                return MakeEmptyMedia();
            }

            int neteaseIdx = tab.IndexOf("网易云音乐", StringComparison.OrdinalIgnoreCase);
            if (neteaseIdx > 0)
            {
                string title = tab.Substring(0, neteaseIdx).Trim();
                title = title.TrimEnd('-', '_', '|', ' ');
                title = StripTrailingSuffix(title, " - 单曲");
                title = StripTrailingSuffix(title, " - 歌单");
                if (!string.IsNullOrWhiteSpace(title))
                    return new ActiveMediaInfo { HasSource = true, SourceApp = Strings.T("网易云音乐", "NetEase Music"), Title = title };
                return MakeEmptyMedia();
            }

            int qqMusicIdx = tab.IndexOf("QQ音乐", StringComparison.OrdinalIgnoreCase);
            if (qqMusicIdx > 0)
            {
                string title = tab.Substring(0, qqMusicIdx).Trim().TrimEnd('-', '_', '|', ' ');
                if (!string.IsNullOrWhiteSpace(title))
                    return new ActiveMediaInfo { HasSource = true, SourceApp = Strings.T("QQ音乐", "QQ Music"), Title = title };
                return MakeEmptyMedia();
            }

            return MakeEmptyMedia();
        }

        private static bool IsDedicatedMusicTrayProcess(string procName)
        {
            if (string.IsNullOrEmpty(procName)) return false;
            return string.Equals(procName, "Spotify", StringComparison.OrdinalIgnoreCase)
                || string.Equals(procName, "cloudmusic", StringComparison.OrdinalIgnoreCase)
                || string.Equals(procName, "QQMusic", StringComparison.OrdinalIgnoreCase)
                || string.Equals(procName, "foobar2000", StringComparison.OrdinalIgnoreCase)
                || string.Equals(procName, "MusicBee", StringComparison.OrdinalIgnoreCase)
                || string.Equals(procName, "AppleMusic", StringComparison.OrdinalIgnoreCase);
        }

        public static ActiveMediaInfo DetectActiveMedia()
        {
            ActiveMediaInfo best = MakeEmptyMedia();
            int bestPriority = 0;

            try
            {
                uint selfPid = 0;
                using (Process self = Process.GetCurrentProcess())
                {
                    selfPid = (uint)self.Id;
                }
                Dictionary<uint, string> pidProcCache = new Dictionary<uint, string>();

                NativeMethods.EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
                {
                    try
                    {
                        bool visible = NativeMethods.IsWindowVisible(hWnd);
                        int titleLen = NativeMethods.GetWindowTextLength(hWnd);
                        if (titleLen <= 0 || titleLen > 512) return true;

                        uint pid;
                        NativeMethods.GetWindowThreadProcessId(hWnd, out pid);
                        if (pid == 0 || pid == selfPid) return true;

                        string procName;
                        if (!pidProcCache.TryGetValue(pid, out procName))
                        {
                            string exePath, aumid;
                            if (NativeMethods.TryGetProcessImageAndAumid(pid, out exePath, out aumid)
                                && !string.IsNullOrEmpty(exePath))
                            {
                                try { procName = Path.GetFileNameWithoutExtension(exePath); }
                                catch { procName = string.Empty; }
                            }
                            else
                            {
                                procName = string.Empty;
                            }
                            pidProcCache[pid] = procName;
                        }

                        if (string.IsNullOrEmpty(procName)) return true;

                        // Hidden windows are only inspected for dedicated music players that minimize to tray
                        if (!visible && !IsDedicatedMusicTrayProcess(procName))
                            return true;

                        StringBuilder titleSb = new StringBuilder(titleLen + 1);
                        NativeMethods.GetWindowText(hWnd, titleSb, titleSb.Capacity);
                        string rawTitle = titleSb.ToString();

                        ActiveMediaInfo info = ParseMediaWindowTitle(procName, rawTitle);
                        if (!info.HasSource) return true;

                        bool hasSpecificTrack = !string.IsNullOrWhiteSpace(info.Title)
                            && !string.Equals(info.Title, info.SourceApp, StringComparison.OrdinalIgnoreCase);
                        bool isBrowser = IsBrowserProcess(procName);

                        int priority;
                        if (visible && !isBrowser && hasSpecificTrack) priority = 4;
                        else if (!visible && hasSpecificTrack) priority = 3;
                        else if (visible && isBrowser && hasSpecificTrack) priority = 2;
                        else if (visible) priority = 1;
                        else return true;

                        if (priority > bestPriority)
                        {
                            bestPriority = priority;
                            best = info;
                            if (bestPriority >= 4) return false;
                        }
                    }
                    catch { }
                    return true;
                }, IntPtr.Zero);
            }
            catch { }

            return best;
        }

        public static void SendMediaPlayPause()
        {
            NativeMethods.SendAppCommand(NativeMethods.APPCOMMAND_MEDIA_PLAY_PAUSE);
        }

        public static void SendMediaPrevious()
        {
            NativeMethods.SendAppCommand(NativeMethods.APPCOMMAND_MEDIA_PREVIOUSTRACK);
        }

        public static void SendMediaNext()
        {
            NativeMethods.SendAppCommand(NativeMethods.APPCOMMAND_MEDIA_NEXTTRACK);
        }
    }
}
