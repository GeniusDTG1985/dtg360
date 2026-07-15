using System;
using System.IO;
using System.IO.Compression;
using System.Diagnostics;
using System.Reflection;
using System.Threading;

namespace Standalone
{
    public class Program
    {
        [STAThread]
        public static void Main()
        {
            try
            {
                string appName = "DTG360";
                string tempPath = Path.Combine(Path.GetTempPath(), appName + "_" + Guid.NewGuid().ToString().Substring(0, 8));
                
                if (!Directory.Exists(tempPath))
                {
                    Directory.CreateDirectory(tempPath);
                }

                // Extract embedded resource
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
                {
                    if (stream == null)
                    {
                        return;
                    }

                    using (ZipArchive archive = new ZipArchive(stream))
                    {
                        archive.ExtractToDirectory(tempPath);
                    }
                }

                // Start the app
                ProcessStartInfo startInfo = new ProcessStartInfo();
                startInfo.FileName = Path.Combine(tempPath, "DTG360.exe");
                startInfo.WorkingDirectory = tempPath;
                startInfo.UseShellExecute = false;

                Process.Start(startInfo);
            }
            catch (Exception ex)
            {
                string logPath = Path.Combine(Path.GetTempPath(), "Standalone_Wrapper_Error.log");
                File.WriteAllText(logPath, ex.ToString());
            }
        }
    }
}

