using System;
using System.Diagnostics;
using System.Windows.Threading;

namespace Kora
{
    internal sealed class TaskbarController
    {
        private enum Mode { Visible, Hidden, Restoring, Peeking, Stopped }

        private readonly Func<bool> _canHide;
        private readonly Func<bool> _hide;
        private readonly Action _keepHidden;
        private readonly Func<bool> _restore;
        private readonly DispatcherTimer _timer = new DispatcherTimer();
        private readonly Stopwatch _peek = new Stopwatch();
        private Mode _mode;
        private bool _needsRestore;
        public bool ModifiedTaskbar { get; private set; }
        public bool IsTaskbarHidden { get { return _mode == Mode.Hidden; } }
        public bool NeedsRestore { get { return _needsRestore; } }

        public TaskbarController(Func<bool> canHide, Func<bool> hide, Action keepHidden, Func<bool> restore)
        {
            _canHide = canHide;
            _hide = hide;
            _keepHidden = keepHidden;
            _restore = restore;
            _timer.Tick += delegate { Check(); };
        }

        private void SetMode(Mode mode)
        {
            if (_mode == mode) return;
            _mode = mode;
            if (mode == Mode.Visible || mode == Mode.Stopped)
            {
                _timer.Stop();
                return;
            }
            _timer.Interval = TimeSpan.FromMilliseconds(mode == Mode.Hidden ? 50 : 500);
            _timer.Start();
        }

        public void Hide()
        {
            if (_mode == Mode.Stopped || _mode == Mode.Restoring || _mode == Mode.Hidden) return;
            NativeMethods.CancelTrayActivation();
            if (!_canHide()) { SetMode(Mode.Visible); return; }
            _needsRestore = true;
            ModifiedTaskbar = true;
            if (_hide()) SetMode(Mode.Hidden);
            else Restore();
        }

        private bool Restore()
        {
            SetMode(Mode.Restoring);
            if (!_restore()) return false;
            _needsRestore = false;
            SetMode(Mode.Visible);
            return true;
        }

        public bool RestoreNow()
        {
            if (_mode == Mode.Stopped) return !_needsRestore;
            NativeMethods.CancelTrayActivation();
            if (!_needsRestore && _mode == Mode.Visible) return true;
            return Restore();
        }

        public void Toggle()
        {
            if (_mode == Mode.Hidden || _mode == Mode.Restoring || _mode == Mode.Peeking) Restore();
            else Hide();
        }

        public void PeekNativeTray()
        {
            if (_mode == Mode.Stopped) return;
            bool temporary = _mode == Mode.Hidden || _mode == Mode.Peeking;
            if ((_mode == Mode.Hidden || _mode == Mode.Restoring) && !Restore()) return;
            if (temporary)
            {
                _peek.Restart();
                SetMode(Mode.Peeking);
            }
            NativeMethods.OpenSystemTrayOverflow();
        }

        internal void Check()
        {
            if (_mode == Mode.Restoring) Restore();
            else if (_mode == Mode.Hidden)
            {
                if (_canHide()) _keepHidden();
                else Restore();
            }
            else if (_mode == Mode.Peeking && _peek.ElapsedMilliseconds >= 2200
                && !NativeMethods.IsCursorOrFocusOnTaskbarArea()) Hide();
        }

        public bool RestoreOnExit(Action startRecovery)
        {
            NativeMethods.CancelTrayActivation();
            SetMode(Mode.Stopped);
            if (!_needsRestore) return true;
            if (_restore())
            {
                _needsRestore = false;
                return true;
            }
            if (!_canHide() && startRecovery != null) startRecovery();
            return false;
        }
    }
}
