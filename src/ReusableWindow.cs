using System.ComponentModel;
using System.Windows;

namespace Kora
{
    internal abstract class ReusableWindow : Window
    {
        private bool _allowClose;

        public void ForceClose()
        {
            _allowClose = true;
            Close();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (_allowClose) return;
            e.Cancel = true;
            Hide();
        }
    }
}
