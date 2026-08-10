using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using DTG360.Lite.Models;
using DTG360.Lite.Services;

namespace DTG360.Lite
{
    public class LoginForm : Form
    {
        private readonly ApiService _apiService;
        private readonly DatabaseService _databaseService;

        private TextBox txtEmail = null!;
        private TextBox txtPassword = null!;
        private Button btnLogin = null!;
        private Label lblStatus = null!;
        private CheckBox chkRememberEmail = null!;
        private Button btnTogglePassword = null!;
        private Label lblServerStatus = null!;
        private System.Windows.Forms.Timer _statusTimer = null!;

        public LoginForm(ApiService apiService, DatabaseService databaseService)
        {
            _apiService = apiService;
            _databaseService = databaseService;

            InitializeComponents();
            this.Icon = GetAppIcon();

            _statusTimer = new System.Windows.Forms.Timer { Interval = 10000 };
            _statusTimer.Tick += (s, e) => _ = CheckServerStatusAsync();
            _statusTimer.Start();
            _ = CheckServerStatusAsync();
        }

        private async Task CheckServerStatusAsync()
        {
            bool isOnline = await _apiService.CheckServerOnlineAsync();
            if (this.IsHandleCreated)
            {
                this.Invoke((Action)delegate
                {
                    if (isOnline)
                    {
                        lblServerStatus.Text = "Online";
                        lblServerStatus.ForeColor = Color.FromArgb(22, 163, 74);
                        lblServerStatus.BackColor = Color.FromArgb(240, 253, 244);
                    }
                    else
                    {
                        lblServerStatus.Text = "Offline";
                        lblServerStatus.ForeColor = Color.FromArgb(220, 38, 38);
                        lblServerStatus.BackColor = Color.FromArgb(254, 242, 242);
                    }
                });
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
            this.Size = new Size(540, 320);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.BackColor = Color.FromArgb(248, 250, 252);

            // Container Panel with subtle border
            var pnlContainer = new Panel
            {
                Size = new Size(500, 260),
                Location = new Point(12, 12),
                BackColor = Color.White
            };
            pnlContainer.Paint += (s, e) =>
            {
                ControlPaint.DrawBorder(e.Graphics, pnlContainer.ClientRectangle,
                    Color.FromArgb(226, 232, 240), ButtonBorderStyle.Solid);
            };

            // Title & Subtitle
            var lblTitle = new Label
            {
                Text = "DTG360 Lite",
                Font = new Font("Segoe UI", 18, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(20, 15),
                AutoSize = true
            };

            var lblSubtitle = new Label
            {
                Text = "Sign in to your work tracking account",
                Font = new Font("Segoe UI", 9, FontStyle.Regular),
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(22, 52),
                AutoSize = true
            };

            lblServerStatus = new Label
            {
                Text = "Checking...",
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139),
                BackColor = Color.FromArgb(241, 245, 249),
                Location = new Point(360, 22),
                Size = new Size(115, 24),
                TextAlign = ContentAlignment.MiddleCenter
            };

            // Inputs side-by-side layout
            var lblEmail = new Label
            {
                Text = "Email Address",
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Location = new Point(22, 85),
                AutoSize = true
            };

            txtEmail = new TextBox
            {
                Location = new Point(22, 107),
                Size = new Size(220, 27),
                Font = new Font("Segoe UI", 10),
                BorderStyle = BorderStyle.FixedSingle
            };

            var lblPassword = new Label
            {
                Text = "Password",
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Location = new Point(255, 85),
                AutoSize = true
            };

            txtPassword = new TextBox
            {
                Location = new Point(255, 107),
                Size = new Size(165, 27),
                Font = new Font("Segoe UI", 10),
                PasswordChar = '●',
                BorderStyle = BorderStyle.FixedSingle
            };

            btnTogglePassword = new Button
            {
                Text = "Show",
                Location = new Point(419, 107),
                Size = new Size(55, 27),
                Font = new Font("Segoe UI", 8, FontStyle.Regular),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                BackColor = Color.FromArgb(241, 245, 249)
            };
            btnTogglePassword.FlatAppearance.BorderColor = Color.FromArgb(171, 173, 179);
            btnTogglePassword.Click += (s, e) =>
            {
                if (txtPassword.PasswordChar == '●')
                {
                    txtPassword.PasswordChar = '\0';
                    btnTogglePassword.Text = "Hide";
                }
                else
                {
                    txtPassword.PasswordChar = '●';
                    btnTogglePassword.Text = "Show";
                }
            };

            chkRememberEmail = new CheckBox
            {
                Text = "Remember Email",
                Font = new Font("Segoe UI", 9),
                ForeColor = Color.FromArgb(51, 65, 85),
                Location = new Point(22, 137),
                AutoSize = true
            };

            // Sign In Button
            btnLogin = new Button
            {
                Text = "Sign In",
                Location = new Point(22, 167),
                Size = new Size(453, 38),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.FromArgb(37, 99, 235),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnLogin.FlatAppearance.BorderSize = 0;
            btnLogin.Click += async (s, e) => await PerformLoginAsync();

            // Status Label
            lblStatus = new Label
            {
                Text = "",
                Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
                ForeColor = Color.FromArgb(220, 38, 38),
                Location = new Point(22, 215),
                Size = new Size(453, 22),
                TextAlign = ContentAlignment.MiddleCenter
            };

            pnlContainer.Controls.Add(lblTitle);
            pnlContainer.Controls.Add(lblSubtitle);
            pnlContainer.Controls.Add(lblServerStatus);
            pnlContainer.Controls.Add(lblEmail);
            pnlContainer.Controls.Add(txtEmail);
            pnlContainer.Controls.Add(lblPassword);
            pnlContainer.Controls.Add(txtPassword);
            pnlContainer.Controls.Add(btnTogglePassword);
            pnlContainer.Controls.Add(chkRememberEmail);
            pnlContainer.Controls.Add(btnLogin);
            pnlContainer.Controls.Add(lblStatus);

            var lblVersion = new Label
            {
                Text = "v" + System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString(3),
                Font = new Font("Segoe UI", 8, FontStyle.Regular),
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(22, 238),
                AutoSize = true
            };
            pnlContainer.Controls.Add(lblVersion);

            this.Controls.Add(pnlContainer);

            this.AcceptButton = btnLogin;

            this.VisibleChanged += (s, e) =>
            {
                if (this.Visible && lblStatus != null)
                {
                    lblStatus.Text = "";
                    txtPassword.Text = "";
                }
            };

            LoadRememberedEmail();
        }

        private string GetRememberedEmailPath()
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DTG360");
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
            return Path.Combine(folder, "remembered_email.txt");
        }

        private void LoadRememberedEmail()
        {
            try
            {
                var path = GetRememberedEmailPath();
                if (File.Exists(path))
                {
                    txtEmail.Text = File.ReadAllText(path).Trim();
                    if (!string.IsNullOrEmpty(txtEmail.Text))
                    {
                        chkRememberEmail.Checked = true;
                        this.ActiveControl = txtPassword; // Focus password if email is loaded
                    }
                }
            }
            catch { }
        }

        private async Task PerformLoginAsync()
        {
            string email = txtEmail.Text.Trim();
            string password = txtPassword.Text.Trim();

            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
            {
                lblStatus.ForeColor = Color.FromArgb(220, 38, 38);
                lblStatus.Text = "Please enter both email and password.";
                return;
            }

            btnLogin.Enabled = false;
            btnLogin.Text = "Signing in...";
            lblStatus.ForeColor = Color.FromArgb(37, 99, 235);
            lblStatus.Text = "Authenticating...";

            try
            {
                try
                {
                    if (chkRememberEmail.Checked)
                    {
                        File.WriteAllText(GetRememberedEmailPath(), email);
                    }
                    else
                    {
                        var path = GetRememberedEmailPath();
                        if (File.Exists(path)) File.Delete(path);
                    }
                }
                catch { }

                var apiResult = await _apiService.LoginAsync(email, password);
                if (apiResult != null && apiResult.Data != null && !string.IsNullOrEmpty(apiResult.Data.UserId))
                {
                    var user = new UserProfile
                    {
                        UserId = apiResult.Data.UserId,
                        Email = apiResult.Data.Email,
                        Token = apiResult.Data.Token,
                        IsLoggedIn = true
                    };

                    // Check for existing history to restore times for the same day
                    var history = _databaseService.GetUserSessionHistory(user.UserId);
                    if (history != null && history.InTime.HasValue && history.InTime.Value.Date == DateTime.Now.Date)
                    {
                        user.InTime = history.InTime;
                        user.TrackedTimeSeconds = history.TrackedTimeSeconds;
                        user.IdleTimeSeconds = history.IdleTimeSeconds;
                        user.UntrackedTimeSeconds = history.UntrackedTimeSeconds;
                    }
                    else
                    {
                        // New day or no history, reset times (handled by default 0s, but we clear InTime)
                        user.InTime = null;
                        user.TrackedTimeSeconds = 0;
                        user.IdleTimeSeconds = 0;
                        user.UntrackedTimeSeconds = 0;
                    }

                    _databaseService.SaveSession(user);
                    await _apiService.UpdateSessionStatusAsync(user.UserId, user.Email, user.Email, user.Token, true);

                    lblStatus.ForeColor = Color.FromArgb(22, 163, 74);
                    lblStatus.Text = "Login successful!";

                    await Task.Delay(250);

                    this.Hide();
                    var mainForm = new MainForm(user, _apiService, _databaseService, this);
                    mainForm.Show();
                }
                else
                {
                    lblStatus.ForeColor = Color.FromArgb(220, 38, 38);
                    lblStatus.Text = apiResult?.Message ?? "Invalid email or password.";
                }
            }
            catch (Exception ex)
            {
                lblStatus.ForeColor = Color.FromArgb(220, 38, 38);
                lblStatus.Text = $"Connection error: {ex.Message}";
            }
            finally
            {
                btnLogin.Enabled = true;
                btnLogin.Text = "Sign In";
            }
        }
    }
}
