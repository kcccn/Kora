using System;
using System.Collections.Generic;

namespace Kora
{
    internal static partial class NativeMethods
    {
        internal static readonly IntPtr Tray = new IntPtr(10);
        internal static readonly IntPtr TrayChild = new IntPtr(11);
        internal static readonly IntPtr Other = new IntPtr(20);
        internal static IntPtr Foreground, Focus;
        internal static bool Offline, Disabled, Hidden;
        internal static uint State;
        internal static readonly List<byte> Keys = new List<byte>();
        internal static readonly List<IntPtr> Messages = new List<IntPtr>();

        internal static bool IsWindow(IntPtr h) { return h != IntPtr.Zero; }
        internal static bool IsWindowVisible(IntPtr h) { return !Hidden; }
        internal static bool IsWindowEnabled(IntPtr h) { return !Disabled; }
        internal static bool ShowWindow(IntPtr h, int cmd) { return true; }
        internal static bool EnableWindow(IntPtr h, bool enabled) { return true; }
        internal static bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, uint flags) { return true; }
        internal static bool AllowSetForegroundWindow(int pid) { return true; }
        internal static bool SetForegroundWindow(IntPtr h) { return true; }
        internal static IntPtr GetShellWindow() { return Offline ? IntPtr.Zero : Tray; }
        internal static IntPtr GetForegroundWindow() { return Foreground; }
        internal static bool IsChild(IntPtr parent, IntPtr child) { return parent == Tray && child == TrayChild; }

        private static bool GetGUIThreadInfo(uint thread, ref GUITHREADINFO info)
        {
            info.active = Foreground;
            info.focus = Focus;
            return true;
        }

        internal static uint GetWindowThreadProcessId(IntPtr h, out uint pid)
        {
            pid = h == IntPtr.Zero ? 0u : (h == Tray || h == TrayChild ? 4000001u : 4000002u);
            return pid;
        }

        internal static IntPtr FindWindowEx(IntPtr parent, IntPtr after, string name, string title)
        {
            return after == IntPtr.Zero && name == "Shell_TrayWnd" ? GetShellWindow() : IntPtr.Zero;
        }

        internal static uint SHAppBarMessage(uint message, ref APPBARDATA data)
        {
            return message == ABM_GETSTATE ? State : 1u;
        }

        private static void keybd_event(byte key, byte scan, uint flags, UIntPtr extra)
        {
            if (flags == 0) Keys.Add(key);
        }

        internal static bool PostMessage(IntPtr target, uint message, IntPtr wParam, IntPtr lParam)
        {
            Messages.Add(target);
            return true;
        }
    }
}
