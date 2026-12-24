using System;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace Kora
{
    internal static class SystemControls
    {
        // --- Network / Wi-Fi Status ---
        public static string GetNetworkStatus(out bool isConnected, out bool isWifi)
        {
            isConnected = false;
            isWifi = false;
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface nic = nics[i];
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback
                        || nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    if (nic.Description.IndexOf("Virtual", StringComparison.OrdinalIgnoreCase) >= 0
                        || nic.Name.IndexOf("vEthernet", StringComparison.OrdinalIgnoreCase) >= 0
                        || nic.Name.IndexOf("WSL", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                    isConnected = true;
                    isWifi = (nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211);
                    return nic.Name;
                }
            }
            catch { }
            return "未连接";
        }

        // --- CoreAudio Master Volume (zero-dependency COM) ---
        [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        [ComImport]
        private class MMDeviceEnumerator { }

        [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            int NotImpl1();
            [PreserveSig]
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppDevice);
        }

        [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            [PreserveSig]
            int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        }

        [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            int RegisterControlChangeNotify(IntPtr pNotify);
            int UnregisterControlChangeNotify(IntPtr pNotify);
            int GetChannelCount(out int pnChannelCount);
            int SetMasterVolumeLevel(float fLevelDB, Guid pguidEventContext);
            int SetMasterVolumeLevelScalar(float fLevel, Guid pguidEventContext);
            int GetMasterVolumeLevel(out float pfLevelDB);
            int GetMasterVolumeLevelScalar(out float pfLevel);
            int SetChannelVolumeLevel(uint nChannel, float fLevelDB, Guid pguidEventContext);
            int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, Guid pguidEventContext);
            int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
            int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
            int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, Guid pguidEventContext);
            int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
        }

        private static IAudioEndpointVolume _cachedVol;
        private static DateTime _cachedVolAtUtc = DateTime.MinValue;
        private static readonly TimeSpan VolumeCacheTtl = TimeSpan.FromSeconds(3);

        private static IAudioEndpointVolume GetVolumeInterface()
        {
            DateTime now = DateTime.UtcNow;
            if (_cachedVol != null && (now - _cachedVolAtUtc) < VolumeCacheTtl)
            {
                return _cachedVol;
            }

            InvalidateVolumeCache();

            IMMDeviceEnumerator enumerator = null;
            IMMDevice dev = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                if (enumerator.GetDefaultAudioEndpoint(0, 1, out dev) != 0 || dev == null) return null;
                Guid iid = typeof(IAudioEndpointVolume).GUID;
                object obj;
                if (dev.Activate(ref iid, 23, IntPtr.Zero, out obj) != 0 || obj == null) return null;
                _cachedVol = (IAudioEndpointVolume)obj;
                _cachedVolAtUtc = now;
                return _cachedVol;
            }
            catch
            {
                return null;
            }
            finally
            {
                if (dev != null) { try { Marshal.ReleaseComObject(dev); } catch { } }
                if (enumerator != null) { try { Marshal.ReleaseComObject(enumerator); } catch { } }
            }
        }

        private static void InvalidateVolumeCache()
        {
            if (_cachedVol != null)
            {
                try { Marshal.ReleaseComObject(_cachedVol); } catch { }
                _cachedVol = null;
            }
            _cachedVolAtUtc = DateTime.MinValue;
        }

        public static bool TryGetVolume(out int percent, out bool muted)
        {
            percent = 0;
            muted = false;
            try
            {
                IAudioEndpointVolume vol = GetVolumeInterface();
                if (vol == null) return false;
                float scalar;
                vol.GetMasterVolumeLevelScalar(out scalar);
                vol.GetMute(out muted);
                percent = (int)Math.Round(scalar * 100.0);
                if (percent < 0) percent = 0;
                if (percent > 100) percent = 100;
                return true;
            }
            catch
            {
                InvalidateVolumeCache();
                return false;
            }
        }

        public static void AdjustVolume(int deltaPercent)
        {
            try
            {
                IAudioEndpointVolume vol = GetVolumeInterface();
                if (vol == null) return;
                float scalar;
                vol.GetMasterVolumeLevelScalar(out scalar);
                float next = scalar + (deltaPercent / 100.0f);
                if (next < 0f) next = 0f;
                if (next > 1f) next = 1f;
                vol.SetMasterVolumeLevelScalar(next, Guid.Empty);
                if (deltaPercent > 0) vol.SetMute(false, Guid.Empty);
            }
            catch
            {
                InvalidateVolumeCache();
            }
        }

        public static void SetVolumePercent(int percent)
        {
            try
            {
                IAudioEndpointVolume vol = GetVolumeInterface();
                if (vol == null) return;
                if (percent < 0) percent = 0;
                if (percent > 100) percent = 100;
                vol.SetMasterVolumeLevelScalar(percent / 100.0f, Guid.Empty);
                if (percent > 0) vol.SetMute(false, Guid.Empty);
            }
            catch
            {
                InvalidateVolumeCache();
            }
        }

        public static void ToggleMute()
        {
            try
            {
                IAudioEndpointVolume vol = GetVolumeInterface();
                if (vol == null) return;
                bool muted;
                vol.GetMute(out muted);
                vol.SetMute(!muted, Guid.Empty);
            }
            catch
            {
                InvalidateVolumeCache();
            }
        }
    }
}
