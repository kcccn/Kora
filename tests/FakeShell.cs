using System;
using System.Collections.Generic;

namespace Kora
{
    internal static partial class NativeMethods
    {
        internal static readonly IntPtr Tray = new IntPtr(10);
        internal static readonly IntPtr TrayChild = new IntPtr(11);
        internal static readonly IntPtr SecondaryTray = new IntPtr(12);
        internal static readonly IntPtr Other = new IntPtr(20);
        internal static IntPtr Foreground;
        internal static bool Offline, Disabled, Hidden;
        internal static bool HasSecondaryTray, SecondaryHidden, SecondaryDisabled;
        internal static bool SimulateWindowState;
        internal static uint State;
        internal struct PostedMessage
        {
            public IntPtr Target;
            public uint Message;
            public IntPtr WParam;
            public IntPtr LParam;
        }

        internal static readonly List<IntPtr> Messages = new List<IntPtr>();
        internal static readonly List<PostedMessage> PostedMessages = new List<PostedMessage>();
        internal static readonly List<uint> AppBarCalls = new List<uint>();
        internal static readonly List<int> AllowedForegroundPids = new List<int>();
        internal static IntPtr LastSetForegroundWindow;
        internal static IntPtr LastWindowPosAfter;
        internal static uint LastWindowPosFlags;

        internal static void ResetFakeShellState()
        {
            Foreground = IntPtr.Zero;
            Offline = false;
            Disabled = false;
            Hidden = false;
            HasSecondaryTray = false;
            SecondaryHidden = false;
            SecondaryDisabled = false;
            SimulateWindowState = false;
            State = 0u;
            Messages.Clear();
            PostedMessages.Clear();
            AppBarCalls.Clear();
            AllowedForegroundPids.Clear();
            LastSetForegroundWindow = IntPtr.Zero;
            LastWindowPosAfter = IntPtr.Zero;
            LastWindowPosFlags = 0u;
        }

        internal static bool IsWindow(IntPtr h) { return h != IntPtr.Zero; }
        internal static bool IsWindowVisible(IntPtr h)
        {
            if (h == SecondaryTray) return !SecondaryHidden;
            return !Hidden;
        }
        internal static bool IsWindowEnabled(IntPtr h)
        {
            if (h == SecondaryTray) return !SecondaryDisabled;
            return !Disabled;
        }
        internal static bool ShowWindow(IntPtr h, int cmd)
        {
            if (SimulateWindowState)
            {
                bool hide = (cmd == SW_HIDE);
                if (h == Tray) Hidden = hide;
                else if (h == SecondaryTray) SecondaryHidden = hide;
            }
            return true;
        }
        internal static bool EnableWindow(IntPtr h, bool enabled)
        {
            if (SimulateWindowState)
            {
                if (h == Tray) Disabled = !enabled;
                else if (h == SecondaryTray) SecondaryDisabled = !enabled;
            }
            return true;
        }
        internal static bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, uint flags)
        {
            LastWindowPosAfter = after;
            LastWindowPosFlags = flags;
            return true;
        }
        internal static bool AllowSetForegroundWindow(int pid)
        {
            AllowedForegroundPids.Add(pid);
            return true;
        }
        internal static bool SetForegroundWindow(IntPtr h)
        {
            LastSetForegroundWindow = h;
            return true;
        }
        internal static IntPtr GetShellWindow() { return Offline ? IntPtr.Zero : Tray; }
        internal static IntPtr GetForegroundWindow() { return Foreground; }
        internal static bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam) { return true; }

        internal static uint GetWindowThreadProcessId(IntPtr h, out uint pid)
        {
            pid = h == IntPtr.Zero ? 0u : ((h == Tray || h == TrayChild || h == SecondaryTray) ? 4000001u : 4000002u);
            return pid;
        }

        internal static IntPtr FindWindowEx(IntPtr parent, IntPtr after, string name, string title)
        {
            if (after == IntPtr.Zero && name == "Shell_TrayWnd") return GetShellWindow();
            if (after == IntPtr.Zero && name == "Shell_SecondaryTrayWnd") return (!Offline && HasSecondaryTray) ? SecondaryTray : IntPtr.Zero;
            return IntPtr.Zero;
        }

        internal static UIntPtr SHAppBarMessage(uint message, ref APPBARDATA data)
        {
            AppBarCalls.Add(message);
            if (SimulateWindowState && message == ABM_SETSTATE)
            {
                State = unchecked((uint)data.lParam.ToInt64());
            }
            return message == ABM_GETSTATE ? new UIntPtr(State) : new UIntPtr(1u);
        }

        internal static bool PostMessage(IntPtr target, uint message, IntPtr wParam, IntPtr lParam)
        {
            Messages.Add(target);
            PostedMessages.Add(new PostedMessage { Target = target, Message = message, WParam = wParam, LParam = lParam });
            return true;
        }
    }
}
