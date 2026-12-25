using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;

namespace Kora
{
    /// <summary>
    /// Base window that hides instead of closing when dismissed by the user (e.g. Alt+F4),
    /// keeps shell windows out of Alt+Tab via WS_EX_TOOLWINDOW, and tracks recent deactivation
    /// so clicking a toggle button closes an open popover instead of immediately reopening it.
    /// </summary>
    internal abstract class ReusableWindow : Window
    {
        private bool _allowClose;
        private bool _isClosed;
        private DateTime _lastDeactivatedUtc = DateTime.MinValue;

        protected bool HideFromAltTab { get; set; }

        protected ReusableWindow()
        {
            HideFromAltTab = true;
            Deactivated += delegate
            {
                _lastDeactivatedUtc = DateTime.UtcNow;
            };
        }

        public bool WasJustDeactivated(int windowMs)
        {
            double elapsedMs = (DateTime.UtcNow - _lastDeactivatedUtc).TotalMilliseconds;
            return elapsedMs >= 0 && elapsedMs < windowMs;
        }

        internal void MarkDeactivatedForTest(DateTime utc)
        {
            _lastDeactivatedUtc = utc;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            if (HideFromAltTab)
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
                    int newStyle = (exStyle | NativeMethods.WS_EX_TOOLWINDOW) & ~NativeMethods.WS_EX_APPWINDOW;
                    if (newStyle != exStyle)
                    {
                        NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE, newStyle);
                    }
                }
            }
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (!_allowClose)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            base.OnClosing(e);
        }

        protected override void OnClosed(EventArgs e)
        {
            _isClosed = true;
            base.OnClosed(e);
        }

        public void ForceClose()
        {
            if (_isClosed) return;
            _allowClose = true;
            Close();
        }
    }
}
