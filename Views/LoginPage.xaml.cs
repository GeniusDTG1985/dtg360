using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using DTG360.Services;
using DTG360.Models;
using System.Numerics;

namespace DTG360.Views
{
    public sealed partial class LoginPage : Page
    {
        private readonly ApiService _apiService;
        private readonly Random _rand = new();
        private readonly System.Collections.Generic.List<Dot> _dots = new();
        private const int DotCount = 1200;

        // Color brushes
        private Microsoft.UI.Xaml.Media.SolidColorBrush _cyanBrush = null!;
        private Microsoft.UI.Xaml.Media.SolidColorBrush _greenBrush = null!;
        private Microsoft.UI.Xaml.Media.SolidColorBrush _whiteBrush = null!;
        private Microsoft.UI.Xaml.Media.SolidColorBrush _errorBrush = null!;
        private Microsoft.UI.Xaml.Media.SolidColorBrush _successBrush = null!;

        // Composition colors
        private Windows.UI.Color _cyanColor = Windows.UI.Color.FromArgb(255, 0, 180, 216);
        private Windows.UI.Color _greenColor = Windows.UI.Color.FromArgb(255, 46, 196, 182);
        private Windows.UI.Color _whiteColor = Windows.UI.Color.FromArgb(255, 255, 255, 255);
        private Windows.UI.Color _errorColor = Windows.UI.Color.FromArgb(255, 239, 68, 68);
        private Windows.UI.Color _successColor = Windows.UI.Color.FromArgb(255, 52, 211, 153);

        private Microsoft.UI.Composition.ContainerVisual _containerVisual = null!;

        // Text formation point lists
        private readonly System.Collections.Generic.List<Windows.Foundation.Point> _pointsDG = new();
        private readonly System.Collections.Generic.List<Windows.Foundation.Point> _pointsProject = new();
        private readonly System.Collections.Generic.List<Windows.Foundation.Point> _pointsDTG = new();
        private readonly System.Collections.Generic.List<Windows.Foundation.Point> _pointsGalaxy = new();
        private readonly System.Collections.Generic.List<Windows.Foundation.Point> _pointsFeedback = new();

        // Config cycling: 0=DG, 1=Project, 2=DTG360, 3=Galaxy, 4=Feedback (special)
        private int _currentConfig = 0;
        private double _configTimer = 0.0;
        private bool _isSpreading = false;
        private const int NormalConfigCount = 4;

        // Feedback state
        private bool _isShowingFeedback = false;
        private double _feedbackTimer = 0.0;
        private bool _feedbackIsError = false;


        public event Action<UserProfile>? OnLoginSuccess;

        private class Dot
        {
            public Microsoft.UI.Composition.SpriteVisual Visual { get; set; } = null!;
            public Microsoft.UI.Composition.CompositionColorBrush Brush { get; set; } = null!;
            public double X { get; set; }
            public double Y { get; set; }
            public double Vx { get; set; }
            public double Vy { get; set; }
            public double OriginalSpeed { get; set; }
            public double Phase { get; set; }
            public double Size { get; set; }
        }

        public LoginPage()
        {
            this.InitializeComponent();
            _apiService = new ApiService();

            // Initialize color brushes
            _cyanBrush = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 0, 180, 216));
            _greenBrush = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 46, 196, 182));
            _whiteBrush = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White);
            _errorBrush = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 239, 68, 68));
            _successBrush = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 52, 211, 153));

            this.Loaded += LoginPage_Loaded;
            this.Unloaded += LoginPage_Unloaded;

            // Recalculate points when canvas size changes
            DotCanvas.SizeChanged += async (s, e) =>
            {
                double w = DotCanvas.ActualWidth > 0 ? DotCanvas.ActualWidth : 900;
                double h = DotCanvas.ActualHeight > 0 ? DotCanvas.ActualHeight : 600;
                await RecalculateTextPointsAsync(w, h);
                if (_currentConfig < NormalConfigCount)
                {
                    TransitionToConfig(_currentConfig);
                }
            };
        }

        private async void LoginPage_Loaded(object sender, RoutedEventArgs e)
        {
            LoadRememberedEmail();
            if (_dots.Count == 0)
            {
                await InitDotsAsync();
            }
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += AnimateDots;
        }

        private void LoadRememberedEmail()
        {
            try
            {
                string appDataFolder = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DTG360");
                string filePath = System.IO.Path.Combine(appDataFolder, "remembered_email.txt");
                if (System.IO.File.Exists(filePath))
                {
                    string email = System.IO.File.ReadAllText(filePath).Trim();
                    if (!string.IsNullOrEmpty(email))
                    {
                        EmailBox.Text = email;
                        RememberEmailCheckBox.IsChecked = true;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to load remembered email: {ex.Message}");
            }
        }

        private void LoginPage_Unloaded(object sender, RoutedEventArgs e)
        {
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= AnimateDots;
        }

        // ─── Particle Initialization ───────────────────────────────────────

        private async System.Threading.Tasks.Task InitDotsAsync()
        {
            double canvasWidth = DotCanvas.ActualWidth > 0 ? DotCanvas.ActualWidth : 900;
            double canvasHeight = DotCanvas.ActualHeight > 0 ? DotCanvas.ActualHeight : 600;

            var compositor = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(DotCanvas).Compositor;
            _containerVisual = compositor.CreateContainerVisual();
            Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.SetElementChildVisual(DotCanvas, _containerVisual);

            for (int i = 0; i < DotCount; i++)
            {
                var size = _rand.NextDouble() * 1.4 + 1.2;
                
                var visual = compositor.CreateSpriteVisual();
                visual.Size = new Vector2((float)size, (float)size);
                
                var brush = compositor.CreateColorBrush(_whiteColor);
                visual.Brush = brush;
                visual.Opacity = 0.85f;

                double x = _rand.NextDouble() * canvasWidth;
                double y = _rand.NextDouble() * canvasHeight;
                
                visual.Offset = new Vector3((float)x, (float)y, 0);

                var speed = _rand.NextDouble() * 0.15 + 0.05;
                var delay = _rand.NextDouble() * 10;

                _dots.Add(new Dot
                {
                    Visual = visual,
                    Brush = brush,
                    X = x,
                    Y = y,
                    Vx = (_rand.NextDouble() - 0.5) * 1.5,
                    Vy = (_rand.NextDouble() - 0.5) * 1.5,
                    OriginalSpeed = speed,
                    Phase = delay,
                    Size = size
                });

                _containerVisual.Children.InsertAtTop(visual);
            }

            await RecalculateTextPointsAsync(canvasWidth, canvasHeight);
            TransitionToConfig(0);
        }

        // ─── Text Point Generation ─────────────────────────────────────────

        private async System.Threading.Tasks.Task RecalculateTextPointsAsync(double width, double height)
        {
            _pointsDG.Clear();
            _pointsProject.Clear();
            _pointsDTG.Clear();
            _pointsGalaxy.Clear();

            var pointsDGTask = System.Threading.Tasks.Task.Run(() => GetTextPointsForDG(width, height));
            var pointsProjectTask = System.Threading.Tasks.Task.Run(() => GetTextPointsForText("Project\nManagement", width, height, 22f));
            var pointsDTGTask = System.Threading.Tasks.Task.Run(() => GetTextPointsForText("DTG360", width, height, 30f));
            var pointsGalaxyTask = System.Threading.Tasks.Task.Run(() => GetGalaxyPoints(width, height));

            await System.Threading.Tasks.Task.WhenAll(pointsDGTask, pointsProjectTask, pointsDTGTask, pointsGalaxyTask);

            _pointsDG.AddRange(pointsDGTask.Result);
            _pointsProject.AddRange(pointsProjectTask.Result);
            _pointsDTG.AddRange(pointsDTGTask.Result);
            _pointsGalaxy.AddRange(pointsGalaxyTask.Result);
        }

        private System.Collections.Generic.List<Windows.Foundation.Point> GetTextPointsForText(string text, double canvasWidth, double canvasHeight, float fontSize)
        {
            var points = new System.Collections.Generic.List<Windows.Foundation.Point>();
            // Render text in the left ~55% of the canvas to avoid overlapping the login card
            int textAreaWidth = (int)(canvasWidth * 0.55);
            int bmpWidth = textAreaWidth > 0 ? textAreaWidth : 360;
            int bmpHeight = (int)(canvasHeight > 0 ? canvasHeight : 600);

            using (System.Drawing.Bitmap bmp = new System.Drawing.Bitmap(bmpWidth, bmpHeight))
            {
                using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(bmp))
                {
                    g.Clear(System.Drawing.Color.Black);
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.SingleBitPerPixelGridFit;
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;

                    using (var font = new System.Drawing.Font("Segoe UI", fontSize, System.Drawing.FontStyle.Bold))
                    using (var brush = new System.Drawing.SolidBrush(System.Drawing.Color.White))
                    {
                        var sf = new System.Drawing.StringFormat
                        {
                            Alignment = System.Drawing.StringAlignment.Center,
                            LineAlignment = System.Drawing.StringAlignment.Center
                        };
                        g.DrawString(text, font, brush, new System.Drawing.RectangleF(5, 5, bmpWidth - 10, bmpHeight - 10), sf);
                    }
                }

                var candidates = new System.Collections.Generic.List<Windows.Foundation.Point>();
                int step = 2;
                for (int y = 5; y < bmpHeight - 5; y += step)
                {
                    for (int x = 5; x < bmpWidth - 5; x += step)
                    {
                        System.Drawing.Color c = bmp.GetPixel(x, y);
                        if (c.R > 40)
                        {
                            candidates.Add(new Windows.Foundation.Point(x, y));
                        }
                    }
                }

                if (candidates.Count > 0)
                {
                    double indexFactor = (double)candidates.Count / DotCount;
                    for (int i = 0; i < DotCount; i++)
                    {
                        int candidateIndex = (int)(i * indexFactor);
                        if (candidateIndex >= candidates.Count)
                            candidateIndex = candidates.Count - 1;

                        var basePt = candidates[candidateIndex];
                        double jitterX = (_rand.NextDouble() - 0.5) * 2.0;
                        double jitterY = (_rand.NextDouble() - 0.5) * 2.0;
                        points.Add(new Windows.Foundation.Point(basePt.X + jitterX, basePt.Y + jitterY));
                    }
                }
                else
                {
                    for (int i = 0; i < DotCount; i++)
                    {
                        points.Add(new Windows.Foundation.Point(bmpWidth / 2 + _rand.Next(-50, 50), bmpHeight / 2 + _rand.Next(-50, 50)));
                    }
                }
            }
            return points;
        }

        private System.Collections.Generic.List<Windows.Foundation.Point> GetTextPointsForDG(double canvasWidth, double canvasHeight)
        {
            var points = new System.Collections.Generic.List<Windows.Foundation.Point>();
            int textAreaWidth = (int)(canvasWidth * 0.55);
            int bmpWidth = textAreaWidth > 0 ? textAreaWidth : 360;
            int bmpHeight = (int)(canvasHeight > 0 ? canvasHeight : 600);

            using (System.Drawing.Bitmap bmp = new System.Drawing.Bitmap(bmpWidth, bmpHeight))
            {
                using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(bmp))
                {
                    g.Clear(System.Drawing.Color.Black);
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.SingleBitPerPixelGridFit;
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;

                    // Draw "DG" large
                    using (var fontLarge = new System.Drawing.Font("Segoe UI", 56f, System.Drawing.FontStyle.Bold))
                    using (var brush = new System.Drawing.SolidBrush(System.Drawing.Color.White))
                    {
                        var sf = new System.Drawing.StringFormat
                        {
                            Alignment = System.Drawing.StringAlignment.Center,
                            LineAlignment = System.Drawing.StringAlignment.Center
                        };
                        g.DrawString("DG", fontLarge, brush, new System.Drawing.RectangleF(5, bmpHeight * 0.22f, bmpWidth - 10, bmpHeight * 0.25f), sf);
                    }

                    // Draw "Datatech Genius" below
                    using (var fontSmall = new System.Drawing.Font("Segoe UI", 23f, System.Drawing.FontStyle.Bold))
                    using (var brush = new System.Drawing.SolidBrush(System.Drawing.Color.White))
                    {
                        var sf = new System.Drawing.StringFormat
                        {
                            Alignment = System.Drawing.StringAlignment.Center,
                            LineAlignment = System.Drawing.StringAlignment.Center
                        };
                        g.DrawString("Datatech Genius", fontSmall, brush, new System.Drawing.RectangleF(5, bmpHeight * 0.48f, bmpWidth - 10, bmpHeight * 0.18f), sf);
                    }
                }

                var candidates = new System.Collections.Generic.List<Windows.Foundation.Point>();
                int step = 2;
                for (int y = 5; y < bmpHeight - 5; y += step)
                {
                    for (int x = 5; x < bmpWidth - 5; x += step)
                    {
                        System.Drawing.Color c = bmp.GetPixel(x, y);
                        if (c.R > 40)
                        {
                            candidates.Add(new Windows.Foundation.Point(x, y));
                        }
                    }
                }

                if (candidates.Count > 0)
                {
                    double indexFactor = (double)candidates.Count / DotCount;
                    for (int i = 0; i < DotCount; i++)
                    {
                        int candidateIndex = (int)(i * indexFactor);
                        if (candidateIndex >= candidates.Count)
                            candidateIndex = candidates.Count - 1;

                        var basePt = candidates[candidateIndex];
                        double jitterX = (_rand.NextDouble() - 0.5) * 2.0;
                        double jitterY = (_rand.NextDouble() - 0.5) * 2.0;
                        points.Add(new Windows.Foundation.Point(basePt.X + jitterX, basePt.Y + jitterY));
                    }
                }
                else
                {
                    for (int i = 0; i < DotCount; i++)
                    {
                        points.Add(new Windows.Foundation.Point(bmpWidth / 2, bmpHeight / 2));
                    }
                }
            }
            return points;
        }

        /// <summary>
        /// Generates a tilted spiral galaxy formation in the left portion of the canvas.
        /// </summary>
        private System.Collections.Generic.List<Windows.Foundation.Point> GetGalaxyPoints(double canvasWidth, double canvasHeight)
        {
            var points = new System.Collections.Generic.List<Windows.Foundation.Point>();
            double cx = canvasWidth * 0.275;
            double cy = canvasHeight * 0.5;
            double maxRadius = Math.Min(canvasWidth * 0.24, canvasHeight * 0.40);

            for (int i = 0; i < DotCount; i++)
            {
                double normIndex = (double)i / DotCount;
                double r, theta;

                if (normIndex < 0.15)
                {
                    // Dense core bulge (15% of stars clustered at center)
                    r = _rand.NextDouble() * maxRadius * 0.25;
                    theta = _rand.NextDouble() * Math.PI * 2.0;
                }
                else if (i % 4 == 0)
                {
                    // Scattered disk particles (25% of remaining stars)
                    r = Math.Pow(normIndex, 1.2) * maxRadius + 3.0;
                    theta = _rand.NextDouble() * Math.PI * 2.0;
                }
                else
                {
                    // Spiral arm particles (75% of remaining stars)
                    r = Math.Pow(normIndex, 1.3) * maxRadius + 5.0;
                    double armAngle = (i % 2) * Math.PI; // 2 spiral arms, 180° apart
                    double spiralTightness = 0.045;
                    theta = armAngle + r * spiralTightness;
                }

                // Cloud-like fuzzy spread
                double spread = 5.0 + r * 0.12;
                double noiseX = (_rand.NextDouble() - 0.5) * spread;
                double noiseY = (_rand.NextDouble() - 0.5) * spread;

                double xLocal = r * Math.Cos(theta) + noiseX;
                double yLocal = r * Math.Sin(theta) + noiseY;

                // Return the flat uncompressed coordinates
                double px = cx + xLocal;
                double py = cy + yLocal;

                points.Add(new Windows.Foundation.Point(px, py));
            }
            return points;
        }

        /// <summary>
        /// Generates particle text points for login feedback messages.
        /// </summary>
        private void GenerateFeedbackPoints(string text)
        {
            _pointsFeedback.Clear();
            double canvasWidth = DotCanvas.ActualWidth > 0 ? DotCanvas.ActualWidth : 900;
            double canvasHeight = DotCanvas.ActualHeight > 0 ? DotCanvas.ActualHeight : 600;
            _pointsFeedback.AddRange(GetTextPointsForText(text, canvasWidth, canvasHeight, 24f));
        }

        // ─── Config Transitions ────────────────────────────────────────────

        private void TransitionToConfig(int newConfig)
        {
            _currentConfig = newConfig;
            double canvasWidth = DotCanvas.ActualWidth > 0 ? DotCanvas.ActualWidth : 900;
            double canvasHeight = DotCanvas.ActualHeight > 0 ? DotCanvas.ActualHeight : 600;

            for (int i = 0; i < _dots.Count; i++)
            {
                var dot = _dots[i];
                var targetPos = GetHomePosition(i, _currentConfig);

                switch (_currentConfig)
                {
                    case 0: // DG + Datatech Genius: cyan/green split
                        dot.Brush.Color = targetPos.X < canvasWidth * 0.275 ? _cyanColor : _greenColor;
                        break;

                    case 3: // Galaxy: gradient from cyan core → green mid → white edge
                        double gcx = canvasWidth * 0.275;
                        double gcy = canvasHeight * 0.5;
                        double gdx = targetPos.X - gcx;
                        double gdy = targetPos.Y - gcy;
                        double gdistSq = gdx * gdx + gdy * gdy;
                        double maxR = Math.Min(canvasWidth * 0.24, canvasHeight * 0.40);
                        double maxRSq = maxR * maxR;
                        if (gdistSq < maxRSq * 0.09)
                            dot.Brush.Color = _cyanColor; // Inner 30%
                        else if (gdistSq < maxRSq * 0.36)
                            dot.Brush.Color = _greenColor; // Mid 60%
                        else
                            dot.Brush.Color = _whiteColor; // Outer edge
                        break;

                    case 4: // Feedback: red for errors, emerald green for success
                        dot.Brush.Color = _feedbackIsError ? _errorColor : _successColor;
                        break;

                    default: // Project Management (1), DTG360 (2)
                        dot.Brush.Color = _whiteColor;
                        break;
                }
            }
        }

        private Windows.Foundation.Point GetHomePosition(int index, int config)
        {
            double canvasWidth = DotCanvas.ActualWidth > 0 ? DotCanvas.ActualWidth : 900;
            double canvasHeight = DotCanvas.ActualHeight > 0 ? DotCanvas.ActualHeight : 600;

            var list = config switch
            {
                0 => _pointsDG,
                1 => _pointsProject,
                2 => _pointsDTG,
                3 => _pointsGalaxy,
                4 => _pointsFeedback,
                _ => _pointsDG
            };

            if (index < list.Count)
            {
                return list[index];
            }
            return new Windows.Foundation.Point(canvasWidth / 2, canvasHeight / 2);
        }

        private void ExplodeDots()
        {
            foreach (var dot in _dots)
            {
                double angle = _rand.NextDouble() * Math.PI * 2.0;
                double speed = _rand.NextDouble() * 3.0 + 3.0;
                dot.Vx += Math.Cos(angle) * speed;
                dot.Vy += Math.Sin(angle) * speed;
            }
        }

        // ─── Animation Loop ────────────────────────────────────────────────

        private void AnimateDots(object? sender, object e)
        {
            double t = DateTime.Now.TimeOfDay.TotalSeconds;
            double canvasWidth = DotCanvas.ActualWidth > 0 ? DotCanvas.ActualWidth : 900;
            double canvasHeight = DotCanvas.ActualHeight > 0 ? DotCanvas.ActualHeight : 600;

            // --- Timer logic: feedback mode or normal config cycle ---
            if (_isShowingFeedback)
            {
                _feedbackTimer += 0.016;
                if (_feedbackTimer >= 6.5) // Show feedback for 6.5s (fast form ~1s + 5.5s visible)
                {
                    _isShowingFeedback = false;
                    _feedbackTimer = 0.0;
                    _configTimer = 0.0;
                    _isSpreading = true;
                    ExplodeDots(); // Scatter feedback text, then resume normal cycle
                }
            }
            else
            {
                _configTimer += 0.016;
                double durationLimit = _isSpreading ? 2.5 : 7.5; // 7.5s total forming (fast form ~1s + 6.5s visible), 2.5s spread
                if (_configTimer >= durationLimit)
                {
                    _configTimer = 0.0;
                    if (_isSpreading)
                    {
                        // Pick a new random config (0-3) different from current
                        _isSpreading = false;
                        int nextConfig = _rand.Next(NormalConfigCount);
                        while (nextConfig == _currentConfig)
                        {
                            nextConfig = _rand.Next(NormalConfigCount);
                        }
                        TransitionToConfig(nextConfig);
                    }
                    else
                    {
                        // Start spreading/exploding
                        _isSpreading = true;
                        ExplodeDots();
                    }
                }
            }

            // --- Galaxy uses per-dot differential rotation (computed inline) ---
            bool isGalaxyForming = _currentConfig == 3 && !_isSpreading;
            double galaxyCx = 0, galaxyCy = 0;
            if (isGalaxyForming)
            {
                galaxyCx = canvasWidth * 0.275;
                galaxyCy = canvasHeight * 0.5;
            }

            // --- Per-dot physics ---
            for (int i = 0; i < _dots.Count; i++)
            {
                var dot = _dots[i];
                var homePos = GetHomePosition(i, _currentConfig);

                // Differential rotation: inner stars orbit faster (Kepler-like)
                if (isGalaxyForming)
                {
                    double relX = homePos.X - galaxyCx;
                    double relY = homePos.Y - galaxyCy;
                    double dist = Math.Sqrt(relX * relX + relY * relY);

                    // Angular speed falls off with distance: inner stars spin fast, outer slow
                    double angularSpeed = dist < 1.0 ? 0.25 : 0.25 / Math.Sqrt(dist / 18.0);
                    double rotAngle = t * angularSpeed;
                    double cos = Math.Cos(rotAngle);
                    double sin = Math.Sin(rotAngle);

                    // Rotate in the flat plane first
                    double rotX = relX * cos - relY * sin;
                    double rotY = relX * sin + relY * cos;

                    // Apply the 3D perspective tilt (compress vertically, rotate slope)
                    double compression = 0.32; // Beautiful edge-on compression factor
                    double slopeAngle = -Math.PI / 6.0; // -30 degrees slope angle for a dynamic sloped galaxy view
                    double yFlat = rotY * compression;

                    double screenX = galaxyCx + rotX * Math.Cos(slopeAngle) - yFlat * Math.Sin(slopeAngle);
                    double screenY = galaxyCy + rotX * Math.Sin(slopeAngle) + yFlat * Math.Cos(slopeAngle);

                    homePos = new Windows.Foundation.Point(screenX, screenY);
                }

                // Base slow drift
                double driftX = Math.Sin(t + dot.Phase) * dot.OriginalSpeed * 0.05;
                double driftY = Math.Cos(t + dot.Phase * 0.5) * dot.OriginalSpeed * 0.05;
                dot.Vx += driftX;
                dot.Vy += driftY;

                // Home pull (when forming text or galaxy, not when spreading)
                if (!_isSpreading)
                {
                    // Stronger pull for feedback text (forms fast), normal pull for others
                    double homePull = _currentConfig == 4 ? 0.35 : 0.18;
                    double hdx = homePos.X - dot.X;
                    double hdy = homePos.Y - dot.Y;
                    double hdist = Math.Sqrt(hdx * hdx + hdy * hdy);
                    if (hdist > 0.5)
                    {
                        dot.Vx += (hdx / hdist) * homePull;
                        dot.Vy += (hdy / hdist) * homePull;
                    }
                }

                // Subtle jiggle
                dot.Vx += (_rand.NextDouble() - 0.5) * 0.03;
                dot.Vy += (_rand.NextDouble() - 0.5) * 0.03;

                // Damping/friction
                dot.Vx *= 0.92;
                dot.Vy *= 0.92;

                // Position update
                dot.X += dot.Vx;
                dot.Y += dot.Vy;

                // Wrap-around
                if (dot.X < -50) dot.X = canvasWidth + 50;
                else if (dot.X > canvasWidth + 50) dot.X = -50;
                if (dot.Y < -50) dot.Y = canvasHeight + 50;
                else if (dot.Y > canvasHeight + 50) dot.Y = -50;

                dot.Visual.Offset = new Vector3((float)dot.X, (float)dot.Y, 0);

                // Opacity: galaxy has bright core glow, others are uniform
                if (isGalaxyForming)
                {
                    var flatHome = GetHomePosition(i, _currentConfig);
                    double dx = flatHome.X - galaxyCx;
                    double dy = flatHome.Y - galaxyCy;
                    double distSq = dx * dx + dy * dy;
                    double maxR = Math.Min(canvasWidth * 0.24, canvasHeight * 0.40);
                    double maxRSq = maxR * maxR;
                    double coreFactor = Math.Max(0.0, 1.0 - distSq / maxRSq);
                    dot.Visual.Opacity = (float)(0.60 + coreFactor * 0.4); // Brighter core, higher base visibility
                }
                else if (!_isSpreading)
                {
                    dot.Visual.Opacity = 0.90f; // High visibility when text is formed
                }
                else
                {
                    dot.Visual.Opacity = 0.55f; // Lower visibility when drifting randomly
                }
            }
        }

        // ─── Login and Particle Feedback ───────────────────────────────────

        /// <summary>
        /// Triggers a particle text animation to display feedback (errors or welcome).
        /// </summary>
        private async System.Threading.Tasks.Task ShowFeedbackAsync(string text, bool isError)
        {
            var pts = await GenerateFeedbackPointsAsync(text);
            _pointsFeedback.Clear();
            _pointsFeedback.AddRange(pts);
            _feedbackIsError = isError;
            _isShowingFeedback = true;
            _feedbackTimer = 0.0;
            _isSpreading = false; // Ensure home pull is active so particles form the text
            _configTimer = 0.0;
            TransitionToConfig(4);
        }

        private async System.Threading.Tasks.Task<System.Collections.Generic.List<Windows.Foundation.Point>> GenerateFeedbackPointsAsync(string text)
        {
            double canvasWidth = DotCanvas.ActualWidth > 0 ? DotCanvas.ActualWidth : 900;
            double canvasHeight = DotCanvas.ActualHeight > 0 ? DotCanvas.ActualHeight : 600;
            return await System.Threading.Tasks.Task.Run(() => GetTextPointsForText(text, canvasWidth, canvasHeight, 28f));
        }

        private async void LoginButton_Click(object sender, RoutedEventArgs e)
        {
            string email = EmailBox.Text.Trim();
            string password = PasswordBox.Password;

            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
            {
                await ShowFeedbackAsync("Enter Both\nCredentials", true);
                return;
            }

            LoadingRing.IsActive = true;
            LoginButton.IsEnabled = false;
            StatusText.Text = "";

            try
            {
                var apiResult = await _apiService.LoginAsync(email, password);

                if (apiResult != null && apiResult.Status == 1 && apiResult.Data != null)
                {
                    var data = apiResult.Data;

                    // Save or clear email based on checkbox state
                    try
                    {
                        string appDataFolder = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DTG360");
                        System.IO.Directory.CreateDirectory(appDataFolder);
                        string filePath = System.IO.Path.Combine(appDataFolder, "remembered_email.txt");

                        if (RememberEmailCheckBox.IsChecked == true)
                        {
                            System.IO.File.WriteAllText(filePath, email);
                        }
                        else
                        {
                            if (System.IO.File.Exists(filePath))
                            {
                                System.IO.File.Delete(filePath);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Failed to save remembered email: {ex.Message}");
                    }

                    await _apiService.UpdateSessionStatusAsync(
                        data.UserId, data.Email, data.Email, data.Token, true
                    );

                    var profile = new UserProfile
                    {
                        UserId = data.UserId,
                        Email = data.Email,
                        UserName = data.Email,
                        Token = data.Token,
                        IsLoggedIn = true
                    };

                    // Show welcome particle text with the display name
                    string displayName = data.Email.Contains('@') ? data.Email.Split('@')[0] : data.Email;
                    await ShowFeedbackAsync($"Welcome\n{displayName}", false);

                    // Wait for the welcome animation to play before navigating
                    await System.Threading.Tasks.Task.Delay(4000);
                    OnLoginSuccess?.Invoke(profile);
                }
                else
                {
                    string msg = apiResult?.Message ?? "Invalid credentials";
                    string lowerMsg = msg.ToLowerInvariant();

                    if (lowerMsg.Contains("password"))
                    {
                        await ShowFeedbackAsync("Incorrect\nPassword", true);
                    }
                    else if (lowerMsg.Contains("not found") || lowerMsg.Contains("user"))
                    {
                        await ShowFeedbackAsync("User Not\nFound", true);
                    }
                    else
                    {
                        await ShowFeedbackAsync("Login\nFailed", true);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Login error: {ex}");
                await ShowFeedbackAsync("Login\nFailed", true);
            }
            finally
            {
                LoadingRing.IsActive = false;
                LoginButton.IsEnabled = true;
            }
        }

        // ─── Button Hover Effects ──────────────────────────────────────────

        private void LoginButton_PointerEntered(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            LoginButton.Translation = new System.Numerics.Vector3(0, -2, 0);
        }

        private void LoginButton_PointerExited(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            LoginButton.Translation = new System.Numerics.Vector3(0, 0, 0);
        }

        private void MinimizeBtn_Click(object sender, RoutedEventArgs e)
        {
            (App.MainWindow as MainWindow)?.HideWindow();
        }
    }
}

