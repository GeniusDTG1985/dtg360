using System;
using System.Windows.Forms;
using DTG360.Lite.Services;

namespace DTG360.Lite
{
    internal static class Program
    {
        private static System.Threading.Mutex? mutex = null;

        [STAThread]
        static void Main()
        {
            const string appName = "DTG360.Lite";
            bool createdNew;

            mutex = new System.Threading.Mutex(true, appName, out createdNew);

            if (!createdNew)
            {
                MessageBox.Show("An instance of the application is already running.", "DTG360 Lite", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                ApplicationConfiguration.Initialize();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                var databaseService = new DatabaseService();
                var apiService = new ApiService();

                var existingSession = databaseService.GetSession();
                var loginForm = new LoginForm(apiService, databaseService);

                if (existingSession != null && existingSession.IsLoggedIn)
                {
                    var mainForm = new MainForm(existingSession, apiService, databaseService, loginForm);
                    Application.Run(mainForm);
                }
                else
                {
                    Application.Run(loginForm);
                }
            }
            finally
            {
                mutex.ReleaseMutex();
                mutex.Dispose();
            }
        }
    }
}
