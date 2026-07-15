using System;
using Microsoft.UI.Xaml;
using H.NotifyIcon;
using H.NotifyIcon.EfficiencyMode;

namespace DTG360.Helpers
{
    public class TrayIconHelper
    {
        private readonly Window _mainWindow;
        private readonly Action _onDoubleClick;

        public TrayIconHelper(Window mainWindow, Action onDoubleClick)
        {
            _mainWindow = mainWindow;
            _onDoubleClick = onDoubleClick;
            InitializeTray();
        }

        private void InitializeTray()
        {
            // Note: H.NotifyIcon usage in code
            // In WinUI 3, it's often easier to define in App.xaml or MainWindow.xaml
            // but we can do it programmatically too if needed.
        }
    }
}

