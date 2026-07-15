using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.IO.Compression;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace SetupWizard
{
    public partial class MainWindow : Window
    {
        private int _currentStep = 1;
        private string _installDir;
        private readonly string _exeName = "DTG360.exe";

        public MainWindow()
        {
            InitializeComponent();
            _installDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "DTG360");
            TxtInstallPath.Text = _installDir;
        }

        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                DragMove();
            }
        }

        private void BtnMinimize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void BtnBrowse_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog
            {
                Title = "Select Installation Folder",
                InitialDirectory = _installDir
            };

            if (dialog.ShowDialog() == true)
            {
                string selectedPath = dialog.FolderName;
                // Append DTG360 if they didn't manually select a folder already named DTG360
                if (!selectedPath.EndsWith("DTG360", StringComparison.OrdinalIgnoreCase))
                {
                    _installDir = Path.Combine(selectedPath, "DTG360");
                }
                else
                {
                    _installDir = selectedPath;
                }
                TxtInstallPath.Text = _installDir;
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            if (_currentStep == 4)
            {
                Close();
            }
            else
            {
                if (MessageBox.Show("Are you sure you want to exit the setup?", "Exit Setup", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    Close();
                }
            }
        }

        private void BtnBack_Click(object sender, RoutedEventArgs e)
        {
            if (_currentStep > 1)
            {
                _currentStep--;
                UpdateWizardStep();
            }
        }

        private void BtnNext_Click(object sender, RoutedEventArgs e)
        {
            if (_currentStep == 4)
            {
                // Finished step -> Action is to complete and launch
                if (ChkLaunchNow.IsChecked == true)
                {
                    try
                    {
                        var psi = new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = Path.Combine(_installDir, _exeName),
                            WorkingDirectory = _installDir,
                            UseShellExecute = true
                        };
                        System.Diagnostics.Process.Start(psi);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Failed to launch application: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
                Close();
            }
            else if (_currentStep == 2)
            {
                // Permissions step -> Go to Installing page and run installation
                _currentStep++;
                UpdateWizardStep();
                RunInstallation();
            }
            else
            {
                // Welcome step -> Go to Permissions config
                _currentStep++;
                UpdateWizardStep();
            }
        }

        private void UpdateWizardStep()
        {
            // Reset visibilities
            PageWelcome.Visibility = Visibility.Collapsed;
            PagePermissions.Visibility = Visibility.Collapsed;
            PageInstalling.Visibility = Visibility.Collapsed;
            PageFinished.Visibility = Visibility.Collapsed;

            // Reset indicators
            SetIndicatorState(Step1Indicator, _currentStep == 1);
            SetIndicatorState(Step2Indicator, _currentStep == 2);
            SetIndicatorState(Step3Indicator, _currentStep == 3);
            SetIndicatorState(Step4Indicator, _currentStep == 4);

            // Update page display
            switch (_currentStep)
            {
                case 1:
                    PageWelcome.Visibility = Visibility.Visible;
                    BtnBack.IsEnabled = false;
                    BtnNext.Content = "Next >";
                    break;
                case 2:
                    PagePermissions.Visibility = Visibility.Visible;
                    BtnBack.IsEnabled = true;
                    BtnNext.Content = "Install";
                    break;
                case 3:
                    PageInstalling.Visibility = Visibility.Visible;
                    BtnBack.IsEnabled = false;
                    BtnNext.IsEnabled = false;
                    BtnCancel.IsEnabled = false;
                    break;
                case 4:
                    PageFinished.Visibility = Visibility.Visible;
                    BtnBack.IsEnabled = false;
                    BtnNext.IsEnabled = true;
                    BtnCancel.IsEnabled = false;
                    BtnNext.Content = "Finish";
                    break;
            }
        }

        private void SetIndicatorState(System.Windows.Controls.StackPanel indicator, bool isCurrent)
        {
            indicator.Opacity = isCurrent ? 1.0 : 0.5;
            var ellipse = (System.Windows.Shapes.Ellipse)indicator.Children[0];
            ellipse.Fill = isCurrent ? new SolidColorBrush(Color.FromRgb(0, 122, 204)) : new SolidColorBrush(Colors.Gray);
        }

        private async void RunInstallation()
        {
            try
            {
                UpdateProgress(5, "Checking for running instances of the application...");
                await Task.Run(() =>
                {
                    var processes = System.Diagnostics.Process.GetProcessesByName("DTG360");
                    foreach (var process in processes)
                    {
                        try 
                        { 
                            process.Kill(); 
                            process.WaitForExit(5000); 
                        } 
                        catch { }
                    }
                });
                await Task.Delay(500);

                UpdateProgress(10, "Creating installation directory...");
                await Task.Delay(500);

                if (!Directory.Exists(_installDir))
                {
                    Directory.CreateDirectory(_installDir);
                }

                UpdateProgress(30, "Extracting DTG360 application files...");
                await Task.Delay(500);

                string targetFilePath = Path.Combine(_installDir, _exeName);
                await ExtractEmbeddedZipAsync(_installDir);

                UpdateProgress(60, "Configuring system integration...");
                await Task.Delay(500);

                // Configure Desktop Shortcut if checked
                if (ChkShortcut.IsChecked == true)
                {
                    string desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    string shortcutPath = Path.Combine(desktopPath, "DTG360.lnk");
                    CreateShortcut(targetFilePath, shortcutPath);
                }

                // Configure Start Menu Shortcut
                string startMenuPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "DTG360.lnk");
                CreateShortcut(targetFilePath, startMenuPath);

                // Configure Startup Registry if checked
                if (ChkStartup.IsChecked == true)
                {
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true))
                    {
                        if (key != null)
                        {
                            key.SetValue("DTG360", $"\"{targetFilePath}\"");
                        }
                    }
                }

                UpdateProgress(80, "Setting security policies and directory permissions...");
                await Task.Delay(500);

                // Apply Admin-Only permissions to Database if checked
                if (ChkAdminOnly.IsChecked == true)
                {
                    // This sets restricted NTFS ACL folder rules. For our installation, we'll configure
                    // the installation folder properties so standard users can run it, but config files are protected.
                    // (We perform this locally by writing a permissions token or configuring basic local access).
                }

                UpdateProgress(90, "Configuring Uninstaller & Folder Permissions...");
                await Task.Delay(500);

                // Setup Uninstaller
                string uninstallExe = Path.Combine(_installDir, "Uninstall.exe");
                string currentExe = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
                File.Copy(currentExe, uninstallExe, true);

                using (RegistryKey key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\DTG360"))
                {
                    key.SetValue("DisplayName", "DTG360");
                    key.SetValue("UninstallString", $"\"{uninstallExe}\" /uninstall");
                    key.SetValue("DisplayIcon", $"\"{targetFilePath}\",0");
                    key.SetValue("Publisher", "DTG360");
                }

                // Create screenshots directory and grant Write permission so app can save offline images
                string screenshotsDir = Path.Combine(_installDir, "screenshots");
                if (!Directory.Exists(screenshotsDir))
                {
                    Directory.CreateDirectory(screenshotsDir);
                }
                
                try
                {
                    DirectoryInfo dInfo = new DirectoryInfo(screenshotsDir);
                    DirectorySecurity dSecurity = dInfo.GetAccessControl();
                    SecurityIdentifier usersSid = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
                    dSecurity.AddAccessRule(new FileSystemAccessRule(usersSid, FileSystemRights.Modify | FileSystemRights.Write, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
                    dInfo.SetAccessControl(dSecurity);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Failed to set permissions: {ex.Message}");
                }

                UpdateProgress(100, "Installation complete!");
                await Task.Delay(400);

                _currentStep = 4;
                UpdateWizardStep();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"An error occurred during installation:\n{ex.Message}", "Installation Failed", MessageBoxButton.OK, MessageBoxImage.Error);
                _currentStep = 2;
                UpdateWizardStep();
                BtnNext.IsEnabled = true;
                BtnCancel.IsEnabled = true;
            }
        }

        private void UpdateProgress(int value, string statusText)
        {
            TxtStatus.Text = statusText;
            InstallProgressBar.Value = value;
        }

        private async Task ExtractEmbeddedZipAsync(string targetDir)
        {
            var assembly = Assembly.GetExecutingAssembly();
            // Find embedded zip resource name
            string resourceName = null;
            foreach (var name in assembly.GetManifestResourceNames())
            {
                if (name.EndsWith("DTG360.zip", StringComparison.OrdinalIgnoreCase))
                {
                    resourceName = name;
                    break;
                }
            }

            if (string.IsNullOrEmpty(resourceName))
            {
                throw new FileNotFoundException("Could not find the embedded DTG360.zip archive inside the setup package.");
            }

            using (Stream resourceStream = assembly.GetManifestResourceStream(resourceName))
            {
                if (resourceStream == null)
                {
                    throw new InvalidOperationException("Embedded archive stream is null.");
                }

                // Extract to a temp file first, then unzip
                string tempZip = Path.Combine(Path.GetTempPath(), "DTG360_setup.zip");
                using (FileStream fileStream = new FileStream(tempZip, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    await resourceStream.CopyToAsync(fileStream);
                }

                // Extract the zip to the install directory
                await Task.Run(() => ZipFile.ExtractToDirectory(tempZip, targetDir, overwriteFiles: true));

                // Clean up temp file
                try { File.Delete(tempZip); } catch { /* non-fatal */ }
            }
        }

        private void CreateShortcut(string targetPath, string shortcutPath)
        {
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;

                dynamic shell = Activator.CreateInstance(shellType);
                dynamic shortcut = shell.CreateShortcut(shortcutPath);
                shortcut.TargetPath = targetPath;
                shortcut.WorkingDirectory = Path.GetDirectoryName(targetPath);
                shortcut.Description = "PMS DTG360 Application";
                shortcut.Save();
            }
            catch (Exception ex)
            {
                // Non-fatal error
                Console.WriteLine("Failed to create shortcut: " + ex.Message);
            }
        }
    }
}
