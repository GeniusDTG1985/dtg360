using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using DTG360.Helpers;
using DTG360.Models;

namespace DTG360.Services
{
    public class ScreenshotService
    {
        private Timer? _timer;
        private UserProfile? _currentUser;
        private volatile bool _isPaused;
        private DateTime _lastScreenshotTime = DateTime.MinValue;
        private int _isCapturing = 0;
        private const string ApiBaseUrl = "http://pms-v1.runasp.net";
        public ScreenshotService()
        {
        }

        public void Start(UserProfile user)
        {
            _currentUser = user;
            _isPaused = true;
            // Initially start the timer in a disabled state. It will be enabled when a task is started.
            _timer = new Timer(async _ => await CaptureAndUpload(), null, Timeout.Infinite, Timeout.Infinite);
        }
        public void Stop()
        {
            _timer?.Dispose();
            _timer = null;
        }

        public void Pause()
        {
            _isPaused = true;
            _timer?.Change(Timeout.Infinite, Timeout.Infinite);
        }

        public void Resume()
        {
            if (!_isPaused) return; // Already running
            _isPaused = false;

            var timeSinceLast = DateTime.Now - _lastScreenshotTime;
            int delay = 0;
            if (timeSinceLast < TimeSpan.FromMinutes(5))
            {
                delay = (int)(TimeSpan.FromMinutes(5) - timeSinceLast).TotalMilliseconds;
                if (delay < 0) delay = 0;
            }
            _timer?.Change(delay, 5 * 60 * 1000);
        }

        private async Task CaptureAndUpload()
        {
            if (_currentUser == null || _isPaused) return;

            // Reentrancy guard to prevent parallel screenshot captures or duplicate uploads
            if (Interlocked.CompareExchange(ref _isCapturing, 1, 0) != 0)
            {
                return;
            }

            try
            {
                _lastScreenshotTime = DateTime.Now;
                string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                string fileName = $"screenshot_{_currentUser.UserId}_{timestamp}.dat";
                
                // Use the LocalAppData directory's screenshots folder
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string localFolder = Path.Combine(appData, "DTG360", "screenshots");
                if (!Directory.Exists(localFolder))
                {
                    Directory.CreateDirectory(localFolder);
                }

                string localFilePath = Path.Combine(localFolder, fileName);
                string tempFilePath = Path.Combine(Path.GetTempPath(), $"temp_{timestamp}.jpg");

                // 1. Capture screenshot to temp file first
                int width = (int)Microsoft.UI.Windowing.DisplayArea.Primary.OuterBounds.Width;
                int height = (int)Microsoft.UI.Windowing.DisplayArea.Primary.OuterBounds.Height;

                using (Bitmap bmp = new Bitmap(width, height))
                {
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.CopyFromScreen(0, 0, 0, 0, bmp.Size);
                    }

                    // Compress and scale down to guarantee size is under 500KB
                    byte[] compressedBytes = ImageCompressionHelper.CompressImage(bmp);
                    File.WriteAllBytes(tempFilePath, compressedBytes);
                }

                // 2. Encrypt the temp file into the local offline folder
                EncryptionHelper.EncryptFile(tempFilePath, localFilePath);

                // Clean up the unencrypted temp file immediately
                if (File.Exists(tempFilePath)) File.Delete(tempFilePath);

                // 3. If online, try to upload all pending encrypted screenshots
                if (NetworkInterface.GetIsNetworkAvailable())
                {
                    await UploadPendingScreenshots(localFolder);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Capture error: {ex.Message}");
            }
            finally
            {
                Volatile.Write(ref _isCapturing, 0);
            }
        }

        private async Task UploadPendingScreenshots(string folderPath)
        {
            if (!Directory.Exists(folderPath)) return;

            string[] files = Directory.GetFiles(folderPath, "*.dat");
            foreach (var file in files)
            {
                try
                {
                    // Decrypt to memory
                    byte[] imageBytes = EncryptionHelper.DecryptFileToMemory(file);

                    // Upload
                    bool success = await UploadBytesViaApiAsync(imageBytes, Path.GetFileNameWithoutExtension(file) + ".jpg");

                    if (success)
                    {
                        // Delete local encrypted file on success
                        File.Delete(file);
                        System.Diagnostics.Debug.WriteLine($"Uploaded and deleted: {file}");
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Failed to upload {file}: {ex.Message}");
                }
            }
        }

        private async Task<bool> UploadBytesViaApiAsync(byte[] imageBytes, string fileName)
        {
            using var httpClient = new HttpClient();
            using var form = new MultipartFormDataContent();
            using var stream = new MemoryStream(imageBytes);

            form.Add(new StreamContent(stream), "file", fileName);

            var apiUrl = $"{ApiBaseUrl}/api/ScreenShot/uploadfile?userId={_currentUser.UserId}";

            System.Diagnostics.Debug.WriteLine($"Uploading to: {apiUrl}");

            var response = await httpClient.PostAsync(apiUrl, form);

            if (response.IsSuccessStatusCode)
            {
                var result = await response.Content.ReadAsStringAsync();
                System.Diagnostics.Debug.WriteLine($"Upload success: {result}");
                return true;
            }
            else
            {
                var error = await response.Content.ReadAsStringAsync();
                System.Diagnostics.Debug.WriteLine($"Upload failed ({response.StatusCode}): {error}");
                return false;
            }
        }
    }
}

