using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using DTG360.Lite.Helpers;
using DTG360.Lite.Models;
using DTG360.Lite.Services;

namespace DTG360.Lite
{
    public class MainForm : Form
    {
        private UserProfile _currentUser;
        private readonly ApiService _apiService;
        private readonly DatabaseService _databaseService;
        private readonly ScreenshotService _screenshotService;
        private readonly LoginForm _loginForm;

        private NotifyIcon _trayIcon = null!;
        private ContextMenuStrip _trayMenu = null!;

        private Label lblUserEmail = null!;
        private Label lblInTime = null!;
        private Label lblStatusBadge = null!;
        private Button btnStart = null!;
        private Button btnPauseResume = null!;
        private Button btnLogout = null!;

        private Label lblTrackedTime = null!;
        private Label lblIdleTime = null!;
        private Label lblUntrackedTime = null!;
        private Label lblServerStatus = null!;

        private bool _isLoggingOut = false;
        private System.Windows.Forms.Timer _idleTimer = null!;
        private System.Windows.Forms.Timer _uiUpdateTimer = null!;
        private string _currentStatus = "Offline";
        private int _saveCounter = 0;

        public MainForm(UserProfile user, ApiService apiService, DatabaseService databaseService, LoginForm loginForm)
        {
            _currentUser = user;
            _apiService = apiService;
            _databaseService = databaseService;
            _loginForm = loginForm;
            _screenshotService = new ScreenshotService();

            InitializeComponents();
            this.Icon = GetAppIcon();
            InitializeTrayIcon();

            if (_currentUser.InTime.HasValue)
            {
                lblInTime.Text = $"In-Time: {_currentUser.InTime.Value:hh:mm:ss tt}";
                StartTracking();
            }
        }

        private Icon GetAppIcon()
        {
            try
            {
                Icon? icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (icon != null) return icon;
            }
            catch { }

            try
            {
                var assembly = Assembly.GetExecutingAssembly();
                using var stream = assembly.GetManifestResourceStream("DTG360.Lite.APP_ICON.ico");
                if (stream != null) return new Icon(stream);
            }
            catch { }

            try
            {
                string iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "APP_ICON.ico");
                if (File.Exists(iconPath)) return new Icon(iconPath);
            }
            catch { }

            return SystemIcons.Application;
        }

        private void InitializeComponents()
        {
            this.Text = "DTG360 Lite";
            this.Size = new Size(680, 270);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.BackColor = Color.FromArgb(248, 250, 252);

            // Main Horizontal Bar Container
            var pnlContainer = new Panel
            {
                Size = new Size(640, 210),
                Location = new Point(12, 12),
                BackColor = Color.White
            };
            pnlContainer.Paint += (s, e) =>
            {
                ControlPaint.DrawBorder(e.Graphics, pnlContainer.ClientRectangle,
                    Color.FromArgb(226, 232, 240), ButtonBorderStyle.Solid);
            };

            // Top Row: App Title & User Email
            var lblTitle = new Label
            {
                Text = "DTG360 Lite",
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(20, 15),
                AutoSize = true
            };

            lblUserEmail = new Label
            {
                Text = $"User: {_currentUser.Email}",
                Font = new Font("Segoe UI", 9, FontStyle.Regular),
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(22, 42),
                AutoSize = true
            };

            lblServerStatus = new Label
            {
                Text = "🟢 Online",
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                ForeColor = Color.FromArgb(22, 163, 74),
                Location = new Point(450, 20),
                AutoSize = true
            };

            // Status Badge
            lblStatusBadge = new Label
            {
                Text = "Ready",
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139),
                BackColor = Color.FromArgb(241, 245, 249),
                Location = new Point(530, 17),
                Size = new Size(90, 24),
                TextAlign = ContentAlignment.MiddleCenter
            };

            // In-Time Display Box (Left-Center)
            var pnlInTime = new Panel
            {
                Location = new Point(20, 75),
                Size = new Size(200, 50),
                BackColor = Color.FromArgb(248, 250, 252)
            };
            pnlInTime.Paint += (s, e) =>
            {
                ControlPaint.DrawBorder(e.Graphics, pnlInTime.ClientRectangle,
                    Color.FromArgb(226, 232, 240), ButtonBorderStyle.Solid);
            };

            lblInTime = new Label
            {
                Text = "In-Time: Not Started",
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter
            };
            pnlInTime.Controls.Add(lblInTime);

            // Right Action Buttons (Horizontal Layout)
            btnStart = new Button
            {
                Text = "▶  Start",
                Location = new Point(240, 75),
                Size = new Size(115, 50),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.FromArgb(22, 163, 74), // Green
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnStart.FlatAppearance.BorderSize = 0;
            btnStart.Click += (s, e) => OnStartClick();

            btnPauseResume = new Button
            {
                Text = "⏸  Pause",
                Location = new Point(370, 75),
                Size = new Size(115, 50),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.FromArgb(217, 119, 6), // Orange
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Enabled = false
            };
            btnPauseResume.FlatAppearance.BorderSize = 0;
            btnPauseResume.Click += (s, e) => OnPauseResumeClick();

            btnLogout = new Button
            {
                Text = "🚪 Logout",
                Location = new Point(500, 75),
                Size = new Size(120, 50),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.FromArgb(220, 38, 38), // Red
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnLogout.FlatAppearance.BorderSize = 0;
            btnLogout.Click += async (s, e) => await PerformLogoutAsync();

            pnlContainer.Controls.Add(lblTitle);
            pnlContainer.Controls.Add(lblUserEmail);
            pnlContainer.Controls.Add(lblServerStatus);
            pnlContainer.Controls.Add(lblStatusBadge);
            pnlContainer.Controls.Add(pnlInTime);
            pnlContainer.Controls.Add(btnStart);
            pnlContainer.Controls.Add(btnPauseResume);
            pnlContainer.Controls.Add(btnLogout);

            // Stats Panel
            var pnlStats = new Panel
            {
                Location = new Point(20, 145),
                Size = new Size(600, 40),
                BackColor = Color.FromArgb(248, 250, 252)
            };
            pnlStats.Paint += (s, e) => { ControlPaint.DrawBorder(e.Graphics, pnlStats.ClientRectangle, Color.FromArgb(226, 232, 240), ButtonBorderStyle.Solid); };

            lblTrackedTime = new Label { Text = "Total Time: 00:00:00", Font = new Font("Segoe UI", 9, FontStyle.Bold), ForeColor = Color.FromArgb(22, 163, 74), Location = new Point(15, 12), AutoSize = true };
            lblIdleTime = new Label { Text = "Idle Time: 00:00:00", Font = new Font("Segoe UI", 9, FontStyle.Bold), ForeColor = Color.FromArgb(217, 119, 6), Location = new Point(220, 12), AutoSize = true };
            lblUntrackedTime = new Label { Text = "Untracked Time: 00:00:00", Font = new Font("Segoe UI", 9, FontStyle.Bold), ForeColor = Color.FromArgb(220, 38, 38), Location = new Point(410, 12), AutoSize = true };
            
            pnlStats.Controls.Add(lblTrackedTime);
            pnlStats.Controls.Add(lblIdleTime);
            pnlStats.Controls.Add(lblUntrackedTime);
            pnlContainer.Controls.Add(pnlStats);

            var lblVersion = new Label
            {
                Text = "v" + System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString(3),
                Font = new Font("Segoe UI", 8, FontStyle.Regular),
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(20, 190), // Inside pnlContainer below Stats Panel
                AutoSize = true
            };
            pnlContainer.Controls.Add(lblVersion);

            this.Controls.Add(pnlContainer);

            this.FormClosing += MainForm_FormClosing;

            _idleTimer = new System.Windows.Forms.Timer { Interval = 60000 }; // Check every minute
            _idleTimer.Tick += async (s, e) => await CheckIdleStatusAsync();

            _uiUpdateTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _uiUpdateTimer.Tick += OnUiUpdateTimerTick;
            
            UpdateStatsUI(); // Initial format
        }

        private void OnUiUpdateTimerTick(object? sender, EventArgs e)
        {
            if (_currentStatus == "Active" && !_screenshotService.IsPaused)
            {
                _currentUser.TrackedTimeSeconds++;
            }
            else if (_currentStatus == "Idle")
            {
                _currentUser.IdleTimeSeconds++;
            }
            else if (_currentStatus == "Paused")
            {
                _currentUser.UntrackedTimeSeconds++;
            }

            UpdateStatsUI();

            _saveCounter++;
            if (_saveCounter >= 10)
            {
                _saveCounter = 0;
                _databaseService.SaveSession(_currentUser);
                _ = UpdateServerStatusIndicatorAsync();
            }
        }

        private async Task UpdateServerStatusIndicatorAsync()
        {
            bool isOnline = await _apiService.CheckServerOnlineAsync();
            if (this.IsHandleCreated)
            {
                this.Invoke((Action)delegate
                {
                    if (isOnline)
                    {
                        lblServerStatus.Text = "🟢 Online";
                        lblServerStatus.ForeColor = Color.FromArgb(22, 163, 74);
                    }
                    else
                    {
                        lblServerStatus.Text = "🔴 Offline";
                        lblServerStatus.ForeColor = Color.FromArgb(220, 38, 38);
                    }
                });
            }
        }

        private void UpdateStatsUI()
        {
            var tracked = TimeSpan.FromSeconds(_currentUser.TrackedTimeSeconds);
            var idle = TimeSpan.FromSeconds(_currentUser.IdleTimeSeconds);
            var untracked = TimeSpan.FromSeconds(_currentUser.UntrackedTimeSeconds);

            lblTrackedTime.Text = $"Total Time: {tracked:hh\\:mm\\:ss}";
            lblIdleTime.Text = $"Idle Time: {idle:hh\\:mm\\:ss}";
            lblUntrackedTime.Text = $"Untracked Time: {untracked:hh\\:mm\\:ss}";
        }

        private void InitializeTrayIcon()
        {
            _trayMenu = new ContextMenuStrip();
            _trayMenu.Items.Add("Show App", null, (s, e) => RestoreFromTray());
            _trayMenu.Items.Add("Pause / Resume", null, (s, e) => OnPauseResumeClick());
            _trayMenu.Items.Add("-");
            _trayMenu.Items.Add("Logout", null, async (s, e) => await PerformLogoutAsync());
            _trayMenu.Items.Add("Exit", null, (s, e) => ExitApplication());

            _trayIcon = new NotifyIcon
            {
                Icon = GetAppIcon(),
                Text = "DTG360 Lite - Active",
                ContextMenuStrip = _trayMenu,
                Visible = true
            };

            _trayIcon.DoubleClick += (s, e) => RestoreFromTray();
        }

        private void OnStartClick()
        {
            if (!_currentUser.InTime.HasValue)
            {
                _currentUser.InTime = DateTime.Now;
                _databaseService.SaveSession(_currentUser);
            }

            lblInTime.Text = $"In-Time: {_currentUser.InTime.Value:hh:mm:ss tt}";
            StartTracking();
        }

        private void StartTracking()
        {
            _screenshotService.Start(_currentUser);
            
            btnStart.Enabled = false;
            btnStart.BackColor = Color.FromArgb(156, 163, 175); // Gray
            btnStart.Text = "Started";

            btnPauseResume.Enabled = true;
            btnPauseResume.Text = "⏸  Pause";
            btnPauseResume.BackColor = Color.FromArgb(217, 119, 6);

            lblStatusBadge.Text = "Active";
            lblStatusBadge.ForeColor = Color.FromArgb(22, 163, 74);
            lblStatusBadge.BackColor = Color.FromArgb(240, 253, 244);
            
            _idleTimer.Start();
            _uiUpdateTimer.Start();
            _ = UpdateStatusAsync("Active");
        }

        private void OnPauseResumeClick()
        {
            if (!_screenshotService.IsRunning && _screenshotService.IsPaused)
            {
                // Resume
                _screenshotService.Resume();
                btnPauseResume.Text = "⏸  Pause";
                btnPauseResume.BackColor = Color.FromArgb(217, 119, 6);

                lblStatusBadge.Text = "Active";
                lblStatusBadge.ForeColor = Color.FromArgb(22, 163, 74);
                lblStatusBadge.BackColor = Color.FromArgb(240, 253, 244);
                
                _idleTimer.Start();
                _ = UpdateStatusAsync("Active");
            }
            else
            {
                // Pause
                _screenshotService.Pause();
                btnPauseResume.Text = "▶  Resume";
                btnPauseResume.BackColor = Color.FromArgb(37, 99, 235);

                lblStatusBadge.Text = "Paused";
                lblStatusBadge.ForeColor = Color.FromArgb(217, 119, 6);
                lblStatusBadge.BackColor = Color.FromArgb(254, 243, 199);
                
                _idleTimer.Stop();
                _ = UpdateStatusAsync("Paused");
            }
        }

        private async Task PerformLogoutAsync()
        {
            _isLoggingOut = true;
            _screenshotService.Stop();
            _idleTimer.Stop();
            _uiUpdateTimer.Stop();
            
            _databaseService.SaveSession(_currentUser); // Final save
            await UpdateStatusAsync("Logged Out");

            try
            {
                await _apiService.UpdateSessionStatusAsync(_currentUser.UserId, _currentUser.Email, _currentUser.Email, _currentUser.Token, false);
            }
            catch { }

            _databaseService.ClearSession();

            _trayIcon.Visible = false;
            _trayIcon.Dispose();

            this.Close();
            _loginForm.Show();
        }

        private void RestoreFromTray()
        {
            this.Show();
            this.WindowState = FormWindowState.Normal;
            this.BringToFront();
            this.Activate();
        }

        private void ExitApplication()
        {
            _isLoggingOut = true;
            _screenshotService.Stop();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            Application.Exit();
        }

        private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
        {
            if (!_isLoggingOut && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                this.Hide();
                _trayIcon.ShowBalloonTip(2000, "DTG360 Lite", "Application is running in the background. Double-click tray icon to open.", ToolTipIcon.Info);
            }
            else
            {
                _ = UpdateStatusAsync("Offline");
            }
        }

        private async Task CheckIdleStatusAsync()
        {
            if (_screenshotService.IsPaused) return;

            uint idleTimeMs = NativeMethods.GetIdleTime();
            int idleTimeMinutes = (int)(idleTimeMs / 60000);

            if (idleTimeMinutes >= 10 && _currentStatus != "Idle")
            {
                if (_currentStatus == "Active")
                {
                    int secondsToReassign = (int)(idleTimeMs / 1000);
                    _currentUser.TrackedTimeSeconds = Math.Max(0, _currentUser.TrackedTimeSeconds - secondsToReassign);
                    _currentUser.IdleTimeSeconds += secondsToReassign;
                    
                    if (this.IsHandleCreated)
                    {
                        this.Invoke((Action)delegate { UpdateStatsUI(); });
                    }
                }

                await UpdateStatusAsync("Idle");
            }
            else if (idleTimeMinutes < 10 && _currentStatus != "Active")
            {
                await UpdateStatusAsync("Active");
            }
        }

        private async Task UpdateStatusAsync(string status)
        {
            _currentStatus = status;
            await _apiService.UpdateUserStatusAsync(_currentUser.UserId, status);
        }
    }
}
