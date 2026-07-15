using System;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace DTG360;

public class Program
{
    private static Mutex? _singleInstanceMutex;

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern IntPtr FindWindow(string? lpClassName, string lpWindowName);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    private const int SwRestore = 9;

    [STAThread]
    static void Main(string[] args)
    {
        // Single-instance check using a named mutex
        const string mutexName = "Global\\DTG360_SingleInstance_Mutex";
        _singleInstanceMutex = new Mutex(true, mutexName, out bool createdNew);

        if (!createdNew)
        {
            // Another instance is already running — try to bring it to front
            BringExistingInstanceToFront();
            _singleInstanceMutex.Dispose();
            return;
        }

        try
        {
            WinRT.ComWrappersSupport.InitializeComWrappers();

            // Required for Single-File apps
            Environment.SetEnvironmentVariable("MICROSOFT_WINDOWSAPPRUNTIME_BASE_DIRECTORY", AppContext.BaseDirectory);

            Application.Start((p) =>
            {
                var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
                SynchronizationContext.SetSynchronizationContext(context);
                new App();
            });
        }
        catch (Exception ex)
        {
            string logPath = Path.Combine(Path.GetTempPath(), "DTG360_Error.log");
            File.WriteAllText(logPath, ex.ToString());
        }
        finally
        {
            _singleInstanceMutex?.ReleaseMutex();
            _singleInstanceMutex?.Dispose();
        }
    }

    private static void BringExistingInstanceToFront()
    {
        // Try to find the existing DTG360 window by title
        IntPtr hWnd = FindWindow(null, "DTG360");
        if (hWnd != IntPtr.Zero)
        {
            ShowWindow(hWnd, SwRestore);
            SetForegroundWindow(hWnd);
        }
    }
}
