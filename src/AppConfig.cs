using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using Microsoft.Win32;

namespace Kora
{
    [DataContract]
    internal class PinnedDockItem
    {
        [DataMember]
        public string Name { get; set; }

        [DataMember]
        public string Path { get; set; }

        [DataMember]
        public string Aumid { get; set; }

        [DataMember]
        public string ShellParsingName { get; set; }

        [DataMember]
        public string ProcessName { get; set; }

        [DataMember]
        public string Glyph { get; set; }

        [DataMember]
        public string AccentHex { get; set; }

        [DataMember]
        public bool IsSpecial { get; set; }

        public PinnedDockItem Clone()
        {
            return new PinnedDockItem
            {
                Name = this.Name,
                Path = this.Path,
                Aumid = this.Aumid,
                ShellParsingName = this.ShellParsingName,
                ProcessName = this.ProcessName,
                Glyph = this.Glyph,
                AccentHex = this.AccentHex,
                IsSpecial = this.IsSpecial
            };
        }
    }

    [DataContract]
    internal class AppConfig
    {
        public const int CurrentSchemaVersion = 1;
        public const string MethodUserAutoHideEphemeral = "userAutoHideEphemeral";
        public const string MethodKoraManagedAutoHide = "koraManagedAutoHide";
        public const string DockMonitorPrimary = "primary";
        public const string DockMonitorFollowCursor = "followCursor";
        public const uint DefaultSpotlightModifiers = 0x0001u; // MOD_ALT
        public const uint DefaultSpotlightKey = 0x20u;         // VK_SPACE
        public const double MinDockBaseIconSize = 36.0;
        public const double MaxDockBaseIconSize = 56.0;
        public const double DefaultDockBaseIconSize = 46.0;
        private const uint ValidHotkeyModifierMask = 0x000Fu;  // ALT | CTRL | SHIFT | WIN
        private const int MaxSpotlightMruEntries = 64;

        [DataMember]
        public int SchemaVersion { get; set; }

        [DataMember]
        public bool OnboardingCompleted { get; set; }

        [DataMember]
        public string Language { get; set; }

        [DataMember]
        public bool HidePrimaryTaskbar { get; set; }

        [DataMember]
        public string TaskbarHideMethod { get; set; }

        [DataMember]
        public bool HideSecondaryTaskbars { get; set; }

        [DataMember]
        public bool TrayProxyEnabled { get; set; }

        [DataMember]
        public bool MenuBarEnabled { get; set; }

        [DataMember]
        public bool MenuBarAllMonitors { get; set; }

        [DataMember]
        public bool ReserveTopWorkArea { get; set; }

        [DataMember]
        public bool AdaptiveColorSampling { get; set; }

        [DataMember]
        public bool DockEnabled { get; set; }

        [DataMember]
        public string DockMonitorMode { get; set; }

        [DataMember]
        public bool DockWindowPreviews { get; set; }

        [DataMember]
        public bool DockSmartAutoHide { get; set; }

        [DataMember]
        public bool DockMagnification { get; set; }

        [DataMember]
        public double DockBaseIconSize { get; set; }

        [DataMember]
        public List<PinnedDockItem> PinnedDockItems { get; set; }

        [DataMember]
        public bool SpotlightEnabled { get; set; }

        [DataMember]
        public bool SpotlightHotkeyEnabled { get; set; }

        [DataMember]
        public uint SpotlightHotkeyModifiers { get; set; }

        [DataMember]
        public uint SpotlightHotkeyKey { get; set; }

        [DataMember]
        public string SearchEngine { get; set; }

        [DataMember]
        public List<string> SpotlightMruKeys { get; set; }

        [DataMember]
        public bool PanicHotkeyEnabled { get; set; }

        [DataMember]
        public bool LaunchAtLogin { get; set; }

        [DataMember]
        public bool DebugLogging { get; set; }

        [DataMember]
        public bool RedactTrayTooltips { get; set; }

        [IgnoreDataMember]
        public bool IsReadOnlySchema { get; set; }

        public AppConfig()
        {
            ApplyDefaults();
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            ApplyDefaults();
        }

        private void ApplyDefaults()
        {
            SchemaVersion = CurrentSchemaVersion;
            OnboardingCompleted = false;
            Language = "auto";

            HidePrimaryTaskbar = false;
            TaskbarHideMethod = MethodUserAutoHideEphemeral;
            HideSecondaryTaskbars = false;
            TrayProxyEnabled = false;

            MenuBarEnabled = true;
            MenuBarAllMonitors = true;
            ReserveTopWorkArea = true;
            AdaptiveColorSampling = false;

            DockEnabled = true;
            DockMonitorMode = DockMonitorPrimary;
            DockWindowPreviews = true;
            DockSmartAutoHide = true;
            DockMagnification = true;
            DockBaseIconSize = DefaultDockBaseIconSize;
            PinnedDockItems = new List<PinnedDockItem>();

            SpotlightEnabled = true;
            SpotlightHotkeyEnabled = true;
            SpotlightHotkeyModifiers = DefaultSpotlightModifiers;
            SpotlightHotkeyKey = DefaultSpotlightKey;
            SearchEngine = "bing";
            SpotlightMruKeys = new List<string>();

            PanicHotkeyEnabled = true;
            LaunchAtLogin = false;
            DebugLogging = false;
            RedactTrayTooltips = true;

            IsReadOnlySchema = false;
        }

        public void Normalize()
        {
            if (SchemaVersion < 1)
            {
                SchemaVersion = CurrentSchemaVersion;
            }
            if (SchemaVersion > CurrentSchemaVersion)
            {
                IsReadOnlySchema = true;
            }

            Language = Strings.NormalizeLanguage(Language);

            if (string.Equals(TaskbarHideMethod, MethodKoraManagedAutoHide, StringComparison.OrdinalIgnoreCase))
            {
                TaskbarHideMethod = MethodKoraManagedAutoHide;
            }
            else
            {
                TaskbarHideMethod = MethodUserAutoHideEphemeral;
            }

            if (string.Equals(DockMonitorMode != null ? DockMonitorMode.Trim() : null, DockMonitorFollowCursor, StringComparison.OrdinalIgnoreCase))
            {
                DockMonitorMode = DockMonitorFollowCursor;
            }
            else
            {
                DockMonitorMode = DockMonitorPrimary;
            }

            if (double.IsNaN(DockBaseIconSize) || double.IsInfinity(DockBaseIconSize))
            {
                DockBaseIconSize = DefaultDockBaseIconSize;
            }
            else if (DockBaseIconSize < MinDockBaseIconSize)
            {
                DockBaseIconSize = MinDockBaseIconSize;
            }
            else if (DockBaseIconSize > MaxDockBaseIconSize)
            {
                DockBaseIconSize = MaxDockBaseIconSize;
            }

            List<PinnedDockItem> cleanPinned = new List<PinnedDockItem>();
            if (PinnedDockItems != null)
            {
                for (int i = 0; i < PinnedDockItems.Count; i++)
                {
                    PinnedDockItem item = PinnedDockItems[i];
                    if (item != null)
                    {
                        cleanPinned.Add(item);
                    }
                }
            }
            PinnedDockItems = cleanPinned;

            SpotlightHotkeyModifiers = SpotlightHotkeyModifiers & ValidHotkeyModifierMask;
            if (SpotlightHotkeyModifiers == 0u || SpotlightHotkeyKey == 0u || SpotlightHotkeyKey > 0xFEu)
            {
                SpotlightHotkeyModifiers = DefaultSpotlightModifiers;
                SpotlightHotkeyKey = DefaultSpotlightKey;
            }

            SearchEngine = NormalizeSearchEngine(SearchEngine);

            List<string> cleanMru = new List<string>();
            if (SpotlightMruKeys != null)
            {
                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < SpotlightMruKeys.Count && cleanMru.Count < MaxSpotlightMruEntries; i++)
                {
                    string key = SpotlightMruKeys[i];
                    if (!string.IsNullOrWhiteSpace(key))
                    {
                        string trimmed = key.Trim();
                        if (seen.Add(trimmed))
                        {
                            cleanMru.Add(trimmed);
                        }
                    }
                }
            }
            SpotlightMruKeys = cleanMru;
        }

        public AppConfig Clone()
        {
            AppConfig copy = new AppConfig
            {
                SchemaVersion = this.SchemaVersion,
                OnboardingCompleted = this.OnboardingCompleted,
                Language = this.Language,
                HidePrimaryTaskbar = this.HidePrimaryTaskbar,
                TaskbarHideMethod = this.TaskbarHideMethod,
                HideSecondaryTaskbars = this.HideSecondaryTaskbars,
                TrayProxyEnabled = this.TrayProxyEnabled,
                MenuBarEnabled = this.MenuBarEnabled,
                MenuBarAllMonitors = this.MenuBarAllMonitors,
                ReserveTopWorkArea = this.ReserveTopWorkArea,
                AdaptiveColorSampling = this.AdaptiveColorSampling,
                DockEnabled = this.DockEnabled,
                DockMonitorMode = this.DockMonitorMode,
                DockWindowPreviews = this.DockWindowPreviews,
                DockSmartAutoHide = this.DockSmartAutoHide,
                DockMagnification = this.DockMagnification,
                DockBaseIconSize = this.DockBaseIconSize,
                PinnedDockItems = new List<PinnedDockItem>(),
                SpotlightEnabled = this.SpotlightEnabled,
                SpotlightHotkeyEnabled = this.SpotlightHotkeyEnabled,
                SpotlightHotkeyModifiers = this.SpotlightHotkeyModifiers,
                SpotlightHotkeyKey = this.SpotlightHotkeyKey,
                SearchEngine = this.SearchEngine,
                SpotlightMruKeys = new List<string>(),
                PanicHotkeyEnabled = this.PanicHotkeyEnabled,
                LaunchAtLogin = this.LaunchAtLogin,
                DebugLogging = this.DebugLogging,
                RedactTrayTooltips = this.RedactTrayTooltips,
                IsReadOnlySchema = this.IsReadOnlySchema
            };

            if (this.PinnedDockItems != null)
            {
                for (int i = 0; i < this.PinnedDockItems.Count; i++)
                {
                    PinnedDockItem item = this.PinnedDockItems[i];
                    if (item != null)
                    {
                        copy.PinnedDockItems.Add(item.Clone());
                    }
                }
            }

            if (this.SpotlightMruKeys != null)
            {
                for (int i = 0; i < this.SpotlightMruKeys.Count; i++)
                {
                    string key = this.SpotlightMruKeys[i];
                    if (key != null)
                    {
                        copy.SpotlightMruKeys.Add(key);
                    }
                }
            }

            return copy;
        }

        private static string NormalizeSearchEngine(string engine)
        {
            if (string.IsNullOrWhiteSpace(engine))
            {
                return "bing";
            }

            string trimmed = engine.Trim();
            if (string.Equals(trimmed, "google", StringComparison.OrdinalIgnoreCase))
            {
                return "google";
            }
            if (string.Equals(trimmed, "duckduckgo", StringComparison.OrdinalIgnoreCase))
            {
                return "duckduckgo";
            }
            if (string.Equals(trimmed, "baidu", StringComparison.OrdinalIgnoreCase))
            {
                return "baidu";
            }
            return "bing";
        }
    }

    [DataContract]
    internal class SessionJournal
    {
        public const int CurrentSchemaVersion = 1;

        [DataMember]
        public int SchemaVersion { get; set; }

        [DataMember]
        public int OwnerPid { get; set; }

        [DataMember]
        public long OwnerStartTicksUtc { get; set; }

        [DataMember]
        public string StartedAtUtc { get; set; }

        [DataMember]
        public bool MutatedAutoHide { get; set; }

        [DataMember]
        public int OriginalTaskbarState { get; set; }

        [DataMember]
        public bool HidPrimaryTaskbar { get; set; }

        [DataMember]
        public bool HidSecondaryTaskbars { get; set; }

        public SessionJournal()
        {
            ApplyDefaults();
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            ApplyDefaults();
        }

        private void ApplyDefaults()
        {
            SchemaVersion = CurrentSchemaVersion;
            OriginalTaskbarState = -1;
        }
    }

    internal class TrustStatusSnapshot
    {
        public string PrimaryTaskbarStatus { get; set; }
        public string SecondaryTaskbarStatus { get; set; }
        public string AppBarStatus { get; set; }
        public string TrayProxyStatus { get; set; }
        public string SpotlightHotkeyStatus { get; set; }
        public string PanicHotkeyStatus { get; set; }
        public string WatchdogStatus { get; set; }
        public string DataDirectory { get; set; }
        public string LocalFilesSummary { get; set; }
        public bool HasLeftoverCrashJournal { get; set; }
        public string CrashJournalSummary { get; set; }
        public bool IsTaskbarModifiedByKora { get; set; }
        public bool IsWindowsAutoHideEnabled { get; set; }
        public string AppVersion { get; set; }
    }

    internal class KoraRuntimeActions
    {
        public Func<AppConfig> GetConfig { get; set; }
        public Func<TrustStatusSnapshot> GetTrustStatus { get; set; }
        public Action<AppConfig> ApplyConfig { get; set; }
        public Func<bool> RestoreWindowsDefaultsNow { get; set; }
        public Action ExitAndRestore { get; set; }
        public Action ResetSettingsAndRestore { get; set; }
        public Action PurgeUserDataAndReset { get; set; }
        public Func<string> ExportDiagnosticsReport { get; set; }
        public Func<uint, uint, bool> TestHotkeyAvailable { get; set; }
        public Action<int> OpenSettingsTab { get; set; }
        public Action OpenWindowsTaskbarSettings { get; set; }
    }

    internal static class ConfigStore
    {
        public const string AutostartRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string AutostartValueName = "Kora";

        private static readonly object _ioLock = new object();

        public static bool RecoveredFromCorruption { get; private set; }
        public static bool IsReadOnlySchema { get; private set; }

        public static string GetDataDirectory()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Kora");
        }

        public static string GetSettingsPath()
        {
            return Path.Combine(GetDataDirectory(), "settings.json");
        }

        public static string GetJournalPath()
        {
            return Path.Combine(GetDataDirectory(), "session-journal.json");
        }

        public static AppConfig Load()
        {
            bool recovered;
            AppConfig cfg = LoadFromPath(GetSettingsPath(), out recovered);
            RecoveredFromCorruption = recovered;
            IsReadOnlySchema = cfg.IsReadOnlySchema;
            return cfg;
        }

        internal static AppConfig LoadFromPath(string path, out bool recovered)
        {
            recovered = false;
            if (string.IsNullOrWhiteSpace(path))
            {
                return new AppConfig();
            }

            lock (_ioLock)
            {
                string bakPath = path + ".bak";

                if (File.Exists(path))
                {
                    AppConfig primary;
                    if (TryDeserializeJsonObject<AppConfig>(path, out primary))
                    {
                        if (primary.SchemaVersion > AppConfig.CurrentSchemaVersion)
                        {
                            primary.IsReadOnlySchema = true;
                        }
                        primary.Normalize();
                        return primary;
                    }

                    // Primary settings file is corrupted: quarantine it and attempt .bak recovery.
                    QuarantineCorruptFile(path);
                    recovered = true;

                    AppConfig backup;
                    if (File.Exists(bakPath) && TryDeserializeJsonObject<AppConfig>(bakPath, out backup))
                    {
                        if (backup.SchemaVersion > AppConfig.CurrentSchemaVersion)
                        {
                            backup.IsReadOnlySchema = true;
                        }
                        backup.Normalize();
                        TryRestoreBackupToPrimary(bakPath, path);
                        return backup;
                    }

                    return new AppConfig();
                }

                if (File.Exists(bakPath))
                {
                    AppConfig backup;
                    if (TryDeserializeJsonObject<AppConfig>(bakPath, out backup))
                    {
                        recovered = true;
                        if (backup.SchemaVersion > AppConfig.CurrentSchemaVersion)
                        {
                            backup.IsReadOnlySchema = true;
                        }
                        backup.Normalize();
                        TryRestoreBackupToPrimary(bakPath, path);
                        return backup;
                    }
                }

                return new AppConfig();
            }
        }

        public static bool Save(AppConfig cfg)
        {
            return SaveToPath(GetSettingsPath(), cfg);
        }

        internal static bool SaveToPath(string path, AppConfig cfg)
        {
            if (string.IsNullOrWhiteSpace(path) || cfg == null)
            {
                return false;
            }
            if (cfg.IsReadOnlySchema || cfg.SchemaVersion > AppConfig.CurrentSchemaVersion)
            {
                return false;
            }

            AppConfig toSave = cfg.Clone();
            toSave.Normalize();
            if (toSave.IsReadOnlySchema || toSave.SchemaVersion > AppConfig.CurrentSchemaVersion)
            {
                return false;
            }

            byte[] payload;
            try
            {
                payload = SerializeJsonObject<AppConfig>(toSave);
            }
            catch
            {
                return false;
            }

            return WriteBytesAtomically(path, payload, true);
        }

        public static SessionJournal LoadSessionJournal()
        {
            return LoadSessionJournalFromPath(GetJournalPath());
        }

        internal static SessionJournal LoadSessionJournalFromPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return null;
            }

            lock (_ioLock)
            {
                if (!File.Exists(path))
                {
                    return null;
                }

                SessionJournal journal;
                if (TryDeserializeJsonObject<SessionJournal>(path, out journal))
                {
                    return journal;
                }
                return null;
            }
        }

        public static bool SaveSessionJournal(SessionJournal journal)
        {
            return SaveSessionJournalToPath(GetJournalPath(), journal);
        }

        internal static bool SaveSessionJournalToPath(string path, SessionJournal journal)
        {
            if (string.IsNullOrWhiteSpace(path) || journal == null)
            {
                return false;
            }

            byte[] payload;
            try
            {
                payload = SerializeJsonObject<SessionJournal>(journal);
            }
            catch
            {
                return false;
            }

            return WriteBytesAtomically(path, payload, false);
        }

        public static bool ClearSessionJournal()
        {
            return ClearSessionJournalAtPath(GetJournalPath());
        }

        internal static bool ClearSessionJournalAtPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            lock (_ioLock)
            {
                bool ok = true;
                ok &= TryDeleteFile(path);
                ok &= TryDeleteFile(path + ".tmp");
                return ok;
            }
        }

        public static bool IsAutostartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(AutostartRegistryPath, false))
                {
                    if (key == null)
                    {
                        return false;
                    }
                    object val = key.GetValue(AutostartValueName);
                    string str = val as string;
                    return !string.IsNullOrWhiteSpace(str);
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool SetAutostart(bool enabled, string exePath)
        {
            try
            {
                if (enabled)
                {
                    if (string.IsNullOrWhiteSpace(exePath))
                    {
                        return false;
                    }
                    string clean = exePath.Trim().Trim('"');
                    if (string.IsNullOrWhiteSpace(clean))
                    {
                        return false;
                    }
                    string quoted = "\"" + clean + "\"";
                    using (RegistryKey key = Registry.CurrentUser.CreateSubKey(AutostartRegistryPath))
                    {
                        if (key == null)
                        {
                            return false;
                        }
                        key.SetValue(AutostartValueName, quoted, RegistryValueKind.String);
                    }
                    return true;
                }
                else
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(AutostartRegistryPath, true))
                    {
                        if (key != null)
                        {
                            key.DeleteValue(AutostartValueName, false);
                        }
                    }
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool PurgeUserData()
        {
            SetAutostart(false, null);
            bool ok = PurgeUserDataAtDirectory(GetDataDirectory());
            RecoveredFromCorruption = false;
            IsReadOnlySchema = false;
            return ok;
        }

        internal static bool PurgeUserDataAtDirectory(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir))
            {
                return false;
            }

            lock (_ioLock)
            {
                if (!Directory.Exists(dir))
                {
                    return true;
                }

                bool allOk = true;
                string[] exactFiles = new string[]
                {
                    "settings.json",
                    "settings.json.bak",
                    "settings.json.tmp",
                    "session-journal.json",
                    "session-journal.json.tmp",
                    "original-taskbar-state.txt",
                    "kora-debug.log",
                    "kora-debug.log.1",
                    "tray-debug.log",
                    "tray-debug.log.1"
                };

                for (int i = 0; i < exactFiles.Length; i++)
                {
                    allOk &= TryDeleteFile(Path.Combine(dir, exactFiles[i]));
                }

                string[] patterns = new string[]
                {
                    "settings.json.*",
                    "settings.corrupt.*.json",
                    "kora-diagnostics-*.txt"
                };

                for (int i = 0; i < patterns.Length; i++)
                {
                    try
                    {
                        string[] matches = Directory.GetFiles(dir, patterns[i]);
                        for (int j = 0; j < matches.Length; j++)
                        {
                            allOk &= TryDeleteFile(matches[j]);
                        }
                    }
                    catch
                    {
                        allOk = false;
                    }
                }

                try
                {
                    if (Directory.Exists(dir) && Directory.GetFileSystemEntries(dir).Length == 0)
                    {
                        Directory.Delete(dir, false);
                    }
                }
                catch
                {
                    allOk = false;
                }

                return allOk;
            }
        }

        private static byte[] SerializeJsonObject<T>(T value)
        {
            DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(T));
            using (MemoryStream ms = new MemoryStream())
            {
                serializer.WriteObject(ms, value);
                return ms.ToArray();
            }
        }

        private static bool TryDeserializeJsonObject<T>(string path, out T result) where T : class
        {
            result = null;
            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                if (!StartsWithJsonObject(bytes))
                {
                    return false;
                }

                DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(T));
                using (MemoryStream ms = new MemoryStream(bytes, false))
                {
                    object obj = serializer.ReadObject(ms);
                    result = obj as T;
                    return result != null;
                }
            }
            catch
            {
                result = null;
                return false;
            }
        }

        private static bool StartsWithJsonObject(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 2)
            {
                return false;
            }

            int idx = 0;
            // Skip UTF-8 BOM if present
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                idx = 3;
            }

            while (idx < bytes.Length)
            {
                byte b = bytes[idx];
                if (b == (byte)' ' || b == (byte)'\t' || b == (byte)'\r' || b == (byte)'\n')
                {
                    idx++;
                    continue;
                }
                return b == (byte)'{';
            }
            return false;
        }

        private static bool WriteBytesAtomically(string path, byte[] payload, bool keepBackup)
        {
            lock (_ioLock)
            {
                string tmpPath = path + ".tmp";
                string bakPath = keepBackup ? (path + ".bak") : null;
                try
                {
                    string dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }

                    using (FileStream fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        fs.Write(payload, 0, payload.Length);
                        fs.Flush(true);
                    }

                    if (File.Exists(path))
                    {
                        File.Replace(tmpPath, path, bakPath, true);
                    }
                    else
                    {
                        File.Move(tmpPath, path);
                    }
                    return true;
                }
                catch
                {
                    TryDeleteFile(tmpPath);
                    return false;
                }
            }
        }

        private static void QuarantineCorruptFile(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    return;
                }
                string dir = Path.GetDirectoryName(path);
                string stem = Path.GetFileNameWithoutExtension(path);
                string ts = DateTime.UtcNow.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture);
                string target = Path.Combine(
                    string.IsNullOrEmpty(dir) ? "." : dir,
                    stem + ".corrupt." + ts + ".json");

                int suffix = 1;
                while (File.Exists(target) && suffix < 100)
                {
                    target = Path.Combine(
                        string.IsNullOrEmpty(dir) ? "." : dir,
                        stem + ".corrupt." + ts + "." + suffix.ToString(CultureInfo.InvariantCulture) + ".json");
                    suffix++;
                }

                File.Move(path, target);
            }
            catch
            {
            }
        }

        private static void TryRestoreBackupToPrimary(string bakPath, string primaryPath)
        {
            try
            {
                if (File.Exists(bakPath) && !File.Exists(primaryPath))
                {
                    File.Copy(bakPath, primaryPath, false);
                }
            }
            catch
            {
            }
        }

        private static bool TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
