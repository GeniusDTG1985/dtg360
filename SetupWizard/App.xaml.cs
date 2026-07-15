using System.Configuration;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace SetupWizard;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        if (e.Args.Length > 0 && e.Args[0].Equals("/uninstall", System.StringComparison.OrdinalIgnoreCase))
        {
            if (MessageBox.Show("Are you sure you want to completely remove DTG360 and all of its components?", 
                "Uninstall DTG360", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                RunUninstall();
            }
            Shutdown();
            return;
        }

        base.OnStartup(e);
    }

    private void RunUninstall()
    {
        try
        {
            // 1. Kill running app if exists
            var processes = Process.GetProcessesByName("DTG360");
            foreach (var process in processes)
            {
                try { process.Kill(); } catch { }
            }

            string installDir = System.AppDomain.CurrentDomain.BaseDirectory;

            // 2. Remove Shortcuts
            string desktopPath = System.Environment.GetFolderPath(System.Environment.SpecialFolder.DesktopDirectory);
            string desktopShortcut = Path.Combine(desktopPath, "DTG360.lnk");
            if (File.Exists(desktopShortcut)) File.Delete(desktopShortcut);

            string startMenuPath = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.CommonPrograms), "DTG360.lnk");
            if (File.Exists(startMenuPath)) File.Delete(startMenuPath);

            // 3. Remove Registry Keys
            using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true))
            {
                if (key != null && key.GetValue("DTG360") != null)
                {
                    key.DeleteValue("DTG360", false);
                }
            }

            using (RegistryKey uninstallKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", true))
            {
                if (uninstallKey != null)
                {
                    uninstallKey.DeleteSubKeyTree("DTG360", false);
                }
            }

            // 4. Self-delete folder
            // Create a batch script in temp to delete the folder
            string tempScript = Path.Combine(Path.GetTempPath(), "dtg360_uninstall.bat");
            File.WriteAllText(tempScript, 
                $"@echo off\r\n" +
                $"timeout /t 3 /nobreak > nul\r\n" +
                $"rmdir /s /q \"{installDir.TrimEnd('\\')}\"\r\n" +
                $"del \"%~f0\""
            );

            Process.Start(new ProcessStartInfo
            {
                FileName = tempScript,
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden
            });

            MessageBox.Show("DTG360 has been successfully removed from your computer.", "Uninstall Complete", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (System.Exception ex)
        {
            MessageBox.Show($"An error occurred during uninstallation: {ex.Message}", "Uninstall Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}


