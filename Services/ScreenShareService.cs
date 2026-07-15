using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR.Client;
using DTG360.Helpers;
using DTG360.Models;

namespace DTG360.Services
{
    public class ScreenShareService
    {
        private HubConnection? _hubConnection;
        private UserProfile? _currentUser;
        private CancellationTokenSource? _streamCts;
        private const string HubUrl = "http://pms-v1.runasp.net/api/boardHub";
        private bool _isStreaming = false;

        public ScreenShareService()
        {
        }

        public async Task StartAsync(UserProfile user)
        {
            _currentUser = user;

            _hubConnection = new HubConnectionBuilder()
                .WithUrl(HubUrl)
                .WithAutomaticReconnect()
                .Build();

            _hubConnection.On("RequestScreenShare", async () =>
            {
                System.Diagnostics.Debug.WriteLine("Screen share request received from hub.");
                await StartStreamingAsync();
            });

            _hubConnection.On("StopScreenShare", () =>
            {
                System.Diagnostics.Debug.WriteLine("Stop screen share request received from hub.");
                StopStreaming();
            });

            try
            {
                await _hubConnection.StartAsync();
                System.Diagnostics.Debug.WriteLine("Connected to BoardHub successfully.");
                // Register user connection
                await _hubConnection.SendAsync("RegisterUser", _currentUser.UserId);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to connect to BoardHub: {ex.Message}");
            }
        }

        public async Task StartStreamingAsync()
        {
            if (_isStreaming) return;
            _isStreaming = true;

            _streamCts = new CancellationTokenSource();
            var token = _streamCts.Token;

            try
            {
                if (_hubConnection != null && _hubConnection.State == HubConnectionState.Connected)
                {
                    System.Diagnostics.Debug.WriteLine("Starting client-to-server screen stream.");
                    await _hubConnection.SendAsync("UploadScreenStream", StreamFrames(token), token);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error during streaming: {ex.Message}");
                _isStreaming = false;
            }
        }

        public void StopStreaming()
        {
            if (!_isStreaming) return;
            _isStreaming = false;
            _streamCts?.Cancel();
            _streamCts?.Dispose();
            _streamCts = null;
            System.Diagnostics.Debug.WriteLine("Streaming stopped.");
        }

        public async Task StopAsync()
        {
            StopStreaming();
            if (_hubConnection != null)
            {
                await _hubConnection.StopAsync();
                await _hubConnection.DisposeAsync();
                _hubConnection = null;
            }
        }

        private async IAsyncEnumerable<byte[]> StreamFrames([EnumeratorCancellation] CancellationToken cancellationToken)
        {
            int width = (int)Microsoft.UI.Windowing.DisplayArea.Primary.OuterBounds.Width;
            int height = (int)Microsoft.UI.Windowing.DisplayArea.Primary.OuterBounds.Height;

            while (!cancellationToken.IsCancellationRequested && _isStreaming)
            {
                byte[] frameBytes;
                try
                {
                    using (Bitmap bmp = new Bitmap(width, height))
                    {
                        using (Graphics g = Graphics.FromImage(bmp))
                        {
                            g.CopyFromScreen(0, 0, 0, 0, bmp.Size);
                        }
                        frameBytes = ImageCompressionHelper.CompressImage(bmp);
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Error capturing frame: {ex.Message}");
                    await Task.Delay(100, cancellationToken);
                    continue;
                }

                yield return frameBytes;

                try
                {
                    await Task.Delay(100, cancellationToken);
                }
                catch (TaskCanceledException)
                {
                    break;
                }
            }
        }
    }
}

