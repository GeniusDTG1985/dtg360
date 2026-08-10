using System;
using System.Drawing;
using System.IO;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using DTG360.Lite.Helpers;
using DTG360.Lite.Models;

namespace DTG360.Lite.Services
{
    public class ScreenshotService
    {
        private System.Threading.Timer? _timer;
        private UserProfile? _currentUser;
        private volatile bool _isPaused = true;
        private DateTime _lastScreenshotTime = DateTime.MinValue;
        private int _isCapturing = 0;
        private int _isUploading = 0;
        private const string ApiBaseUrl = "http://pms-v1.runasp.net";
        private static readonly HttpClient _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };

        public bool IsPaused => _isPaused;
        public bool IsRunning => _timer != null && !_isPaused;

        public void Start(UserProfile user)
        {
            _currentUser = user;
            _isPaused = false;
            _timer?.Dispose();
            // Fire immediately on start, then repeat every 5 minutes
            _timer = new System.Threading.Timer(async _ => await CaptureAndUpload(), null, 0, 5 * 60 * 1000);
        }

        public void Stop()
        {
            _isPaused = true;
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
            if (_currentUser == null) return;
            _isPaused = false;

            var timeSinceLast = DateTime.Now - _lastScreenshotTime;
            int delay = 0;
            if (_lastScreenshotTime != DateTime.MinValue && timeSinceLast < TimeSpan.FromMinutes(5))
            {
                delay = (int)(TimeSpan.FromMinutes(5) - timeSinceLast).TotalMilliseconds;
                if (delay < 0) delay = 0;
            }

            if (_timer == null)
            {
                _timer = new System.Threading.Timer(async _ => await CaptureAndUpload(), null, delay, 5 * 60 * 1000);
            }
            else
            {
                _timer.Change(delay, 5 * 60 * 1000);
            }
        }

        private async Task CaptureAndUpload()
        {
            if (_currentUser == null || _isPaused) return;

            // Prevent parallel captures
            if (Interlocked.CompareExchange(ref _isCapturing, 1, 0) != 0)
            {
                return;
            }

            try
            {
                _lastScreenshotTime = DateTime.Now;
                string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                string fileName = $"screenshot_{_currentUser.UserId}_{timestamp}.dat";

                string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string localFolder = Path.Combine(appData, "DTG360", "screenshots");
                if (!Directory.Exists(localFolder))
                {
                    Directory.CreateDirectory(localFolder);
                }

                string localFilePath = Path.Combine(localFolder, fileName);
                string tempFilePath = Path.Combine(Path.GetTempPath(), $"temp_{timestamp}.jpg");

                // Capture primary screen bounds
                Rectangle bounds = Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1920, 1080);
                using (Bitmap bmp = new Bitmap(bounds.Width, bounds.Height))
                {
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
                    }

                    byte[] compressedBytes = ImageCompressionHelper.CompressImage(bmp);
                    File.WriteAllBytes(tempFilePath, compressedBytes);
                }

                // Encrypt temp file to local encrypted file
                EncryptionHelper.EncryptFile(tempFilePath, localFilePath);

                if (File.Exists(tempFilePath)) File.Delete(tempFilePath);

                // If online, upload pending encrypted screenshots in a background task so it doesn't block capture
                if (NetworkInterface.GetIsNetworkAvailable())
                {
                    _ = Task.Run(async () => await UploadPendingScreenshots(localFolder));
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Screenshot capture error: {ex.Message}");
            }
            finally
            {
                Volatile.Write(ref _isCapturing, 0);
            }
        }

        private async Task UploadPendingScreenshots(string folderPath)
        {
            // Prevent parallel uploads
            if (Interlocked.CompareExchange(ref _isUploading, 1, 0) != 0)
                return;

            try
            {
                if (!Directory.Exists(folderPath)) return;

                string[] files = Directory.GetFiles(folderPath, "*.dat");
                foreach (var file in files)
                {
                    if (_isPaused || _currentUser == null) break;

                    try
                    {
                        byte[] imageBytes = EncryptionHelper.DecryptFileToMemory(file);
                        bool success = await UploadBytesViaApiAsync(imageBytes, Path.GetFileNameWithoutExtension(file) + ".jpg");

                        if (success)
                        {
                            File.Delete(file);
                            System.Diagnostics.Debug.WriteLine($"Uploaded and deleted offline screenshot: {file}");
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Failed to upload {file}: {ex.Message}");
                    }
                }
            }
            finally
            {
                Volatile.Write(ref _isUploading, 0);
            }
        }

        private async Task<bool> UploadBytesViaApiAsync(byte[] imageBytes, string fileName)
        {
            if (_currentUser == null) return false;

            using var form = new MultipartFormDataContent();
            using var stream = new MemoryStream(imageBytes);

            form.Add(new StreamContent(stream), "file", fileName);

            var apiUrl = $"{ApiBaseUrl}/api/ScreenShot/uploadfile?userId={_currentUser.UserId}";

            try
            {
                var response = await _httpClient.PostAsync(apiUrl, form);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Upload API exception: {ex.Message}");
                return false;
            }
        }
    }
}
