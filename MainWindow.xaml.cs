using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Input;
using WinRT.Interop;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using H.NotifyIcon;
using DTG360.Views;
using DTG360.Services;
using DTG360.Models;

namespace DTG360
{
    public sealed partial class MainWindow : Window
    {
        private readonly ApiService _apiService;
        private readonly ScreenshotService _screenshotService;
        private readonly ScreenShareService _screenShareService;
        private UserProfile? _currentUser;
        private TaskbarIcon? _notifyIcon;
        private DateTime? _sessionStartTime;
        private TimeTrackWindow? _timeTrackWindow;
        private LogoutWindow? _logoutWindow;

        public MainWindow()
        {
            this.InitializeComponent();
            
            // Set window as non-resizable
            var hWnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hWnd);
            var appWindow = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(windowId);
            
            appWindow.Resize(new Windows.Graphics.SizeInt32(900, 600));

            if (appWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
            {
                presenter.IsResizable = false;
                presenter.IsMaximizable = false;
            }

            _apiService = new ApiService();
            _screenshotService = new ScreenshotService();
            _screenShareService = new ScreenShareService();

            SetAppIcon();
            InitializeTrayIcon();
            NavigateToLogin();
            this.Closed += MainWindow_Closed;
        }

        private void SetAppIcon()
        {
            try
            {
                var hWnd = WindowNative.GetWindowHandle(this);
                var iconPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "APP_ICON.ico");
                if (System.IO.File.Exists(iconPath))
                {
                    var hIcon = LoadImage(IntPtr.Zero, iconPath, 1, 0, 0, 0x00000010);
                    SendMessage(hWnd, 0x0080, (IntPtr)1, hIcon); // WM_SETICON, ICON_BIG
                }
            }
            catch { }
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr LoadImage(IntPtr hInst, string name, int type, int cx, int cy, int fuLoad);

        public void HideWindow()
        {
            this.AppWindow.Hide();
        }

        public void ShowWindow()
        {
            this.AppWindow.Show();
            this.AppWindow.MoveInZOrderAtTop();
        }

        private void InitializeTrayIcon()
        {
            try
            {
                _notifyIcon = new TaskbarIcon
                {
                    IconSource = new BitmapImage(new Uri("ms-appx:///Assets/APP_ICON.ico")),
                    ToolTipText = "DTG360",
                    ContextMenuMode = ContextMenuMode.SecondWindow
                };

                _notifyIcon.DoubleClickCommand = new RelayCommand(() => ShowTimeTrackWindow());

                if (this.Content is Grid rootGrid)
                {
                    rootGrid.Children.Add(_notifyIcon);
                }

                var menu = new MenuFlyout();
                var timeTrackItem = new MenuFlyoutItem { Text = "Time Track" };
                timeTrackItem.Click += MenuTimeTrack_Click;
                var exitItem = new MenuFlyoutItem { Text = "Exit" };
                exitItem.Click += MenuExit_Click;

                menu.Items.Add(timeTrackItem);
                menu.Items.Add(new MenuFlyoutSeparator());
                menu.Items.Add(exitItem);

                _notifyIcon.ContextFlyout = menu;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Tray Icon Init Failed: {ex.Message}");
            }
        }

        private void NavigateToLogin()
        {
            var loginPage = new LoginPage();
            loginPage.OnLoginSuccess += (profile) =>
            {
                _currentUser = profile;
                _sessionStartTime = DateTime.Now;
                StartAppServices();
            };
            var frame = RootFrame;
            if (frame == null)
            {
                if (this.Content is Grid rootGrid)
                {
                    foreach (var child in rootGrid.Children)
                    {
                        if (child is Frame f)
                        {
                            frame = f;
                            RootFrame = f;
                            break;
                        }
                    }
                }
            }

            if (frame != null)
            {
                frame.Content = loginPage;
            }
            else
            {
                System.Diagnostics.Debug.WriteLine("CRITICAL ERROR: Could not find RootFrame in visual tree.");
            }
        }

        private void StartAppServices()
        {
            _screenshotService.Start(_currentUser);
            if (_currentUser != null)
            {
                _ = _screenShareService.StartAsync(_currentUser);
            }
            // Hide main window and show in tray
            this.AppWindow.Hide();
        }

        private void MenuTimeTrack_Click(object sender, RoutedEventArgs e)
        {
            string tempLog = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "TimeTrack_Click.log");
            System.IO.File.WriteAllText(tempLog, "Clicked! " + DateTime.Now);
            ShowTimeTrackWindow();
        }

        private void ShowTimeTrackWindow()
        {
            try
            {
                if (_timeTrackWindow != null)
                {
                    _timeTrackWindow.AppWindow.Show();
                    _timeTrackWindow.Activate();
                    return;
                }

                _timeTrackWindow = new TimeTrackWindow(_currentUser, _sessionStartTime ?? DateTime.Now, _screenshotService);
                _timeTrackWindow.Closed += (s, e) => { _timeTrackWindow = null; };
                _timeTrackWindow.OnRequestLogout += () =>
                {
                    ShowLogoutWindow();
                };
                _timeTrackWindow.Activate();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"ShowTimeTrackWindow Error: {ex}");
                string tempLog = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "TimeTrack_Error.log");
                System.IO.File.WriteAllText(tempLog, ex.ToString());
            }
        }

        private void MenuLogout_Click(object sender, RoutedEventArgs e)
        {
            ShowLogoutWindow();
        }

        private void ShowLogoutWindow()
        {
            if (_currentUser == null) return;

            if (_logoutWindow != null)
            {
                _logoutWindow.Activate();
                return;
            }

            _logoutWindow = new LogoutWindow(_currentUser, _apiService);
            _logoutWindow.Closed += (s, e) => { _logoutWindow = null; };
            _logoutWindow.OnLogout += () =>
            {
                _screenshotService.Stop();
                _ = _screenShareService.StopAsync();
                _currentUser = null;
                _timeTrackWindow?.Close();
                _timeTrackWindow = null;
                this.AppWindow.Show();
                NavigateToLogin();
            };
            _logoutWindow.Activate();
        }



        private async void MenuExit_Click(object sender, RoutedEventArgs e)
        {
            await CleanupAndExitAsync();
        }

        private void MainWindow_Closed(object sender, WindowEventArgs args)
        {
            if (_currentUser == null)
            {
                args.Handled = false;
                _ = CleanupAndExitAsync();
            }
            else
            {
                // Minimize to tray instead of exiting — this is a background monitoring app.
                // Full exit is only available via the tray icon's "Exit" menu.
                args.Handled = true;
                this.AppWindow.Hide();
            }
        }

        private async Task CleanupAndExitAsync()
        {
            try { _timeTrackWindow?.SaveCurrentState(); } catch { }
            _screenshotService.Stop();
            try { await _screenShareService.StopAsync(); } catch { }
            _notifyIcon?.Dispose();
            _notifyIcon = null;
            Application.Current.Exit();
            Environment.Exit(0);
        }
    }

    /// <summary>
    /// Simple ICommand implementation for tray icon click handling
    /// </summary>
    public class RelayCommand : ICommand
    {
        private readonly Action _execute;
        public event EventHandler? CanExecuteChanged;

        public RelayCommand(Action execute)
        {
            _execute = execute;
        }

        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => _execute();

        public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}

