using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using Shell = Kora.NativeMethods;

namespace Kora
{
    internal static class Regression
    {
        private static int _checks;

        private static void Check(bool condition, string name)
        {
            if (!condition) throw new Exception(name);
            _checks++;
        }

        [STAThread]
        public static int Main()
        {
            try
            {
                Snapshots();
                Recovery();
                Focus();
                TrayIcons();
                Windows();
                DockBounds();
                Console.WriteLine("PASS: {0} checks", _checks);
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
        }

        private static void Snapshots()
        {
            string dir = Path.Combine(Path.GetTempPath(), "Kora-test-" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(dir, "snapshot.txt");
            try
            {
                Check(Shell.LoadOrCaptureOriginalTaskbarState(path, () => -1) == -1 && !File.Exists(path), "No Explorer");
                Check(Shell.LoadOrCaptureOriginalTaskbarState(path, () => 1) == 1, "Capture");
                using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    Check(Shell.LoadOrCaptureOriginalTaskbarState(path, () => 0) == -1, "Locked snapshot");
                }
                Check(Shell.LoadOrCaptureOriginalTaskbarState(path, () => 0) == 1, "Keep original");
                File.WriteAllText(path, "invalid");
                Check(Shell.LoadOrCaptureOriginalTaskbarState(path, () => 0) == -1
                    && File.ReadAllText(path) == "invalid", "Invalid snapshot");
                Check(Shell.LoadOrCaptureOriginalTaskbarState(Path.Combine(path, "child"), () => 0) == -1, "Unwritable path");
            }
            finally
            {
                File.Delete(path);
                if (Directory.Exists(dir)) Directory.Delete(dir);
            }
        }

        private static void Pump(int milliseconds)
        {
            var frame = new DispatcherFrame();
            var stop = new DispatcherTimer(DispatcherPriority.Background);
            stop.Interval = TimeSpan.FromMilliseconds(milliseconds);
            stop.Tick += delegate { stop.Stop(); frame.Continue = false; };
            stop.Start();
            Dispatcher.PushFrame(frame);
        }

        private static void Recovery()
        {
            int hides = 0, attempts = 0;
            bool alive = false;
            var controller = new TaskbarController(() => alive, () => { hides++; return true; },
                () => { throw new Exception("Unexpected re-hide"); },
                () => { attempts++; return Shell.ForceRestoreTaskbarState(0); });
            controller.Toggle();
            Check(hides == 0, "No watchdog");
            alive = true;
            controller.Hide();
            Check(hides == 1, "Guarded hide");
            alive = false;
            Shell.Offline = true;
            controller.Check();
            Check(attempts == 1, "Single attempt per tick");
            controller.PeekNativeTray();
            Check(Shell.Keys.Count == 0, "No keys during recovery");
            for (int i = 0; i < 8; i++) controller.Check();
            Check(attempts == 10, "Retry beyond old limit");
            Shell.Offline = false;
            Shell.State = 1;
            controller.Check();
            Shell.State = 0;
            Shell.Disabled = true;
            controller.Check();
            Shell.Disabled = false;
            Shell.Hidden = true;
            controller.Check();
            Shell.Hidden = false;
            Pump(650);
            Check(attempts == 14, "Automatic recovery after Explorer returns");
            controller.Check();
            Check(attempts == 14 && hides == 1, "Stop after verified restore");
            int restarts = 0;
            Action restart = () => restarts++;
            Check(controller.RestoreOnExit(restart) && restarts == 0, "Clean shutdown");
            Shell.Offline = true;
            alive = true;
            controller = new TaskbarController(() => alive, () => true, delegate { }, () => false);
            controller.Hide();
            Check(!controller.RestoreOnExit(restart) && restarts == 0, "Keep current watchdog");
            controller = new TaskbarController(() => alive, () => true, delegate { }, () => false);
            controller.Hide();
            alive = false;
            controller.Check();
            Check(!controller.RestoreOnExit(restart) && restarts == 1, "Restart watchdog on failed exit");
            Shell.Offline = false;
            controller.PeekNativeTray();
            Check(Shell.Keys.Count == 0, "No activation after shutdown");
        }

        private static void Focus()
        {
            Shell.Offline = true;
            Shell.OpenSystemTrayOverflow();
            Check(Shell.Keys.Count == 0, "No shell");
            Shell.Offline = false;
            Shell.Foreground = Shell.Tray;
            Shell.Focus = Shell.Other;
            Shell.OpenSystemTrayOverflow();
            Pump(180);
            Check(Shell.Messages.Count == 0, "Unrelated focus");
            Shell.Focus = Shell.TrayChild;
            Shell.OpenSystemTrayOverflow();
            Shell.Foreground = Shell.Other;
            Pump(180);
            Check(Shell.Messages.Count == 0, "Foreground changed");
            Shell.Foreground = Shell.Tray;
            Shell.OpenSystemTrayOverflow();
            Shell.CancelTrayActivation();
            Pump(180);
            Check(Shell.Messages.Count == 0, "Cancel pending request");
            Shell.OpenSystemTrayOverflow();
            Shell.OpenSystemTrayOverflow();
            Pump(180);
            Check(Shell.Messages.Count == 2 && Shell.Messages.TrueForAll(h => h == Shell.TrayChild), "Only one targeted Enter for two pending requests");
            Check(!Shell.Keys.Contains(13), "No global Enter");
            Shell.Foreground = IntPtr.Zero;
            Shell.Messages.Clear();
        }

        private static void TrayIcons()
        {
            var tray = new TrayInterceptor(false);
            byte[] data = new byte[8 + 0x3BC];
            Action<int, int> put = (offset, value) => BitConverter.GetBytes(value).CopyTo(data, offset);
            put(0, 0x34753423);
            put(8, data.Length - 8);
            put(12, Shell.TrayChild.ToInt32());
            put(16, 100);
            put(20, 0x21);
            put(24, 0x401);
            Guid.NewGuid().ToByteArray().CopyTo(data, 8 + 0x3A8);
            GCHandle pin = GCHandle.Alloc(data, GCHandleType.Pinned);
            try
            {
                Action<int> send = message =>
                {
                    put(4, message);
                    tray.HandleShellTrayData(pin.AddrOfPinnedObject(), data.Length);
                };
                send(0);
                var old = tray.GetSnapshot()[0];
                put(12, Shell.Other.ToInt32());
                put(16, 101);
                send(0);
                var current = tray.GetSnapshot()[0];
                Check(tray.GetSnapshot().Count == 1 && current.UId == 101 && current.HWnd == Shell.Other
                    && current.ProcessId != old.ProcessId, "GUID registration");
                tray.SendTrayClick(old, false);
                Check(Shell.Messages.Count == 0, "Stale click");
                put(20, 0x28);
                put(8 + 0x118, 1);
                put(8 + 0x11C, 1);
                send(1);
                Check(tray.GetSnapshot().Count == 0, "Hidden icon");
                tray.RefreshIfEmpty();
                Check(Shell.Messages.Count == 0, "Hidden icons do not require re-registration");
                tray.SendTrayClick(current, false);
                Check(Shell.Messages.Count == 0, "Hidden click");
                put(8 + 0x118, 0);
                put(8 + 0x11C, 2);
                send(1);
                Check(tray.GetSnapshot().Count == 0, "Ignore unrelated mask");
                put(8 + 0x11C, 1);
                send(1);
                Check(tray.GetSnapshot()[0] == current, "Restore same icon");
                send(2);
                Check(tray.GetSnapshot().Count == 0, "Remove");
                tray.RefreshIfEmpty();
                tray.RefreshIfEmpty();
                Check(Shell.Messages.Count == 1, "Empty tray refresh cooldown");
            }
            finally { pin.Free(); tray.Dispose(); }
        }

        private static void Windows()
        {
            var monitor = new SystemMonitor();
            var taskbar = new TaskbarController(() => false, () => false, delegate { }, () => true);
            Action noop = delegate { };
            var windows = new ReusableWindow[] {
                new DockWindow(noop, noop, noop),
                new MenuBarWindow(monitor, null, noop, noop, taskbar, noop),
                new SpotlightWindow(AppIndexer.BuildBuiltinApps()),
                new ControlCenterWindow(monitor, noop, noop, noop, noop),
                new TrayPopupWindow(null, noop)
            };
            foreach (var window in windows)
            {
                bool closed = false;
                window.Closed += delegate { closed = true; };
                window.ShowActivated = false;
                window.Topmost = false;
                window.Opacity = 0;
                window.Left = window.Top = -10000;
                window.Show();
                window.Close();
                Check(!closed && !window.IsVisible, "Hide " + window.GetType().Name);
                window.Show();
                Check(window.IsVisible, "Reopen " + window.GetType().Name);
                window.ForceClose();
                Check(closed, "Release " + window.GetType().Name);
            }
        }

        private static void DockBounds()
        {
            var dock = new Shell.RECT { left = 600, top = 990, right = 1320, bottom = 1066 };
            Func<int, int, int, int, bool> overlaps = (x, y, r, b) => Shell.OverlapsDock(
                new Shell.RECT { left = x, top = y, right = r, bottom = b }, dock);
            Check(overlaps(0, 0, 1920, 1080), "Primary monitor");
            Check(!overlaps(1912, -8, 3848, 1088) && !overlaps(-1928, -8, 8, 1088), "Secondary monitor");
            Check(!overlaps(0, 0, 600, 1070) && !overlaps(900, 0, 1400, 990), "Touching edges");
            Check(overlaps(900, 0, 1400, 991), "One pixel overlap");
        }
    }
}
