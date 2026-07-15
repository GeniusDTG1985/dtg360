using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Microsoft.UI.Windowing;
using WinRT.Interop;
using DTG360.Models;
using DTG360.Services;
using DTG360.Helpers;

namespace DTG360.Views
{
    public sealed class TimeTrackWindow : Window
    {
        // P/Invoke for inactivity detection
        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        private static uint GetLastInputTime()
        {
            LASTINPUTINFO lii = new LASTINPUTINFO();
            lii.cbSize = (uint)Marshal.SizeOf(lii);
            if (GetLastInputInfo(ref lii))
            {
                return lii.dwTime;
            }
            return 0;
        }

        /// <summary>
        /// FIX BUG 6: Returns idle time in milliseconds using 64-bit tick count
        /// to avoid wraparound after ~24.9 days of uptime.
        /// </summary>
        private static long GetLastInputTime64()
        {
            LASTINPUTINFO lii = new LASTINPUTINFO();
            lii.cbSize = (uint)Marshal.SizeOf(lii);
            if (GetLastInputInfo(ref lii))
            {
                // Convert the 32-bit dwTime to 64-bit by combining with TickCount64's upper bits
                long tick64 = Environment.TickCount64;
                long lastInput64 = (tick64 & ~0xFFFFFFFFL) | lii.dwTime;
                // Handle case where dwTime just wrapped but TickCount64 hasn't updated high bits yet
                if (lastInput64 > tick64)
                {
                    lastInput64 -= 0x100000000L;
                }
                return lastInput64;
            }
            return 0;
        }

        private readonly DispatcherTimer _timer;
        private readonly TextBlock UserInfoText;
        private readonly TextBlock StatusText;
        private readonly Ellipse StatusDot;
        
        private readonly StackPanel _taskListContainer;
        private readonly StackPanel _breakListContainer;
        private readonly Grid _listContainerGrid;
        private readonly Grid _detailContainerGrid;
        private readonly Button _meetingButton;
        private readonly Button _breakButton;
        private readonly ApiService _apiService;
        private readonly UserProfile? _currentUser;

        // Stats labels
        private readonly TextBlock _workedTimeText;
        private readonly TextBlock _breakTimeText;
        private readonly TextBlock _totalSumText;
        private readonly ScreenshotService _screenshotService;

        // ── State Machine ──
        // The timer system has these mutually-exclusive states:
        //   1. IDLE        — _activeTaskId == null, _isPaused == true.  No task running. No time counted.
        //   2. RUNNING      — _activeTaskId != null, _isPaused == false. Work time & task time increment.
        //   3. PAUSED       — _activeTaskId != null, _isPaused == true.  Task selected but clock stopped.
        //   4. ON BREAK     — _isOnBreak == true. Manual break; neither work nor task time increment.
        //   5. USER INACTIVE— detected via OS idle time while RUNNING; auto-counted as break.
        //
        // Screenshots are captured ONLY in the RUNNING state (not paused, not on break, not idle).

        // Timers & tracking state
        private TimeSpan _totalWorkedTime = TimeSpan.Zero;
        private TimeSpan _totalBreakTime = TimeSpan.Zero;  // Only updated when a break *ends* or idle ticks while active
        private bool _isPaused = true; // Started as paused until user clicks Start on a task
        private string? _activeTaskId = null;
        private const long InactivityThresholdMs = 300000; // 5 minutes

        // Caching & Periodic fetch counter
        private int _tickCount = 0;

        // Break tracking state
        private bool _isOnBreak = false;
        private bool _isOnMeeting = false;
        private DateTime? _breakStartTime = null;
        private List<BreakRecord> _breakRecords = new();

        // Inactivity tracking state (for pausing/resuming screenshots during idle)
        private bool _wasUserInactive = false;

        // Task timings dictionary and labels dictionary
        private readonly Dictionary<string, TimeSpan> _taskTimes = new();
        private readonly Dictionary<string, TextBlock> _taskTimerLabels = new();
        private readonly Dictionary<string, Button> _startButtons = new();
        private readonly Dictionary<string, Button> _stopButtons = new();
        private readonly Dictionary<string, Button> _doneButtons = new();
        private readonly Dictionary<string, Border> _taskCards = new();

        // Detail Page active states
        private BoardItemDto? _currentDetailTask = null;
        private TextBlock? _detailTimerLabel;
        private Button? _detailStartButton;
        private Button? _detailStopButton;
        private Button? _detailDoneButton;

        public event Action? OnRequestLogout;

        public TimeTrackWindow(UserProfile? user, DateTime sessionStartTime, ScreenshotService screenshotService)
        {
            _currentUser = user;
            _apiService = new ApiService();
            _screenshotService = screenshotService;

            // Load saved state (including in-progress break if app was restarted mid-break)
            if (_currentUser != null)
            {
                var state = TimeTrackingStorageHelper.LoadState(_currentUser.UserId);
                _totalWorkedTime = state.TotalWorkedTime;
                _totalBreakTime = state.TotalBreakTime;
                _breakRecords = state.BreakRecords ?? new List<BreakRecord>();
                _activeTaskId = state.ActiveTaskId;
                _isPaused = state.IsPaused;
                _isOnMeeting = state.IsOnMeeting;

                // Restore in-progress break state
                _isOnBreak = state.IsOnBreak;
                _breakStartTime = state.BreakStartTime;

                foreach (var kvp in state.TaskTimes)
                {
                    _taskTimes[kvp.Key] = kvp.Value;
                }
                
                // Keep the screenshot service paused at startup until task timer starts
                _screenshotService.Pause();
            }

            this.Title = "Time Track";
            this.Closed += (s, e) => { SaveCurrentState(); };

            // Grid Layout
            var mainGrid = new Grid();
            mainGrid.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 248, 250, 252)); // Slate 50 background

            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(50) });                  // Custom light header
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Content
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(60) });                  // Bottom bar

            // --- Header Grid (Light Clean Style) ---
            var headerGrid = new Grid { Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 255, 255)) };
            headerGrid.BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 226, 232, 240)); // Slate 200 border
            headerGrid.BorderThickness = new Thickness(0, 0, 0, 1);

            var headerTitle = new TextBlock
            {
                Text = "Time Tracker",
                Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 15, 23, 42)), // Slate 900
                FontSize = 16,
                FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(20, 0, 0, 0)
            };
            headerGrid.Children.Add(headerTitle);

            // User Info and Status in header
            var userStatusStack = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 60, 0)
            };

            UserInfoText = new TextBlock
            {
                Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 71, 85, 105)),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };
            userStatusStack.Children.Add(UserInfoText);

            StatusDot = new Ellipse
            {
                Width = 8,
                Height = 8,
                VerticalAlignment = VerticalAlignment.Center
            };
            userStatusStack.Children.Add(StatusDot);

            StatusText = new TextBlock
            {
                FontSize = 11,
                FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            userStatusStack.Children.Add(StatusText);
            headerGrid.Children.Add(userStatusStack);

            // Close / Hide Button on Top Right
            var closeButton = new Button
            {
                Content = new FontIcon { Glyph = "\uE8BB", FontSize = 12, Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 100, 116, 139)) },
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                BorderThickness = new Thickness(0),
                Width = 40,
                Height = 40,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            };
            closeButton.Click += HideButton_Click;
            headerGrid.Children.Add(closeButton);
            mainGrid.Children.Add(headerGrid);

            // --- Content Grid ---
            var contentGrid = new Grid
            {
                Padding = new Thickness(24),
                RequestedTheme = ElementTheme.Light
            };
            Grid.SetRow(contentGrid, 1);

            contentGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });                  // Stats Display (Row 0)
            contentGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Split Columns or Details (Row 1)

            // Stats Panel (Worked and Break Times)
            var statsGrid = new Grid { Margin = new Thickness(0, 0, 0, 16) };
            statsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            statsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var workedCard = new Border
            {
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 226, 232, 240)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(16, 12, 16, 12),
                Margin = new Thickness(0, 0, 8, 0)
            };
            var workedStack = new StackPanel { Spacing = 4 };
            workedStack.Children.Add(new TextBlock { Text = "TOTAL WORKED TIME", FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 100, 116, 139)) });
            _workedTimeText = new TextBlock { Text = string.Format("{0:00}:{1:00}:{2:00}", (int)_totalWorkedTime.TotalHours, _totalWorkedTime.Minutes, _totalWorkedTime.Seconds), FontSize = 22, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 15, 23, 42)) };
            workedStack.Children.Add(_workedTimeText);
            workedCard.Child = workedStack;
            Grid.SetColumn(workedCard, 0);
            statsGrid.Children.Add(workedCard);

            var breakCard = new Border
            {
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 226, 232, 240)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(16, 12, 16, 12),
                Margin = new Thickness(8, 0, 0, 0)
            };
            var breakStack = new StackPanel { Spacing = 4 };
            breakStack.Children.Add(new TextBlock { Text = "TOTAL BREAK TIME", FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 100, 116, 139)) });
            _breakTimeText = new TextBlock { Text = string.Format("{0:00}:{1:00}:{2:00}", (int)_totalBreakTime.TotalHours, _totalBreakTime.Minutes, _totalBreakTime.Seconds), FontSize = 22, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 15, 23, 42)) };
            breakStack.Children.Add(_breakTimeText);
            breakCard.Child = breakStack;
            Grid.SetColumn(breakCard, 1);
            statsGrid.Children.Add(breakCard);

            Grid.SetRow(statsGrid, 0);
            contentGrid.Children.Add(statsGrid);

            // Two-column split layout for Tasks and Breaks (List View)
            _listContainerGrid = new Grid();
            _listContainerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star) }); // Left Column: Tasks
            _listContainerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) }); // Right Column: Breaks
            Grid.SetRow(_listContainerGrid, 1);
            contentGrid.Children.Add(_listContainerGrid);

            // Column 0: Tasks list
            var tasksGrid = new Grid();
            tasksGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
            tasksGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // List
            tasksGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer
            tasksGrid.Margin = new Thickness(0, 0, 12, 0);

            var tasksHeader = new TextBlock
            {
                Text = "MY ASSIGNED TASKS (TAP TO MANAGE)",
                FontSize = 13,
                FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 71, 85, 105)),
                Margin = new Thickness(0, 0, 0, 8),
                CharacterSpacing = 50
            };
            Grid.SetRow(tasksHeader, 0);
            tasksGrid.Children.Add(tasksHeader);

            var scrollViewer = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Margin = new Thickness(0, 0, 0, 8)
            };
            _taskListContainer = new StackPanel { Spacing = 6 }; // Compact spacing for list rows
            scrollViewer.Content = _taskListContainer;
            Grid.SetRow(scrollViewer, 1);
            tasksGrid.Children.Add(scrollViewer);

            _totalSumText = new TextBlock
            {
                Text = "Total Task Time: 0 hrs 0 mins 0 secs",
                FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                FontSize = 12,
                Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 100, 116, 139)),
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 4, 0, 4)
            };
            Grid.SetRow(_totalSumText, 2);
            tasksGrid.Children.Add(_totalSumText);

            Grid.SetColumn(tasksGrid, 0);
            _listContainerGrid.Children.Add(tasksGrid);

            // Column 1: Breaks list
            var breaksGrid = new Grid();
            breaksGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
            breaksGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // List
            breaksGrid.Margin = new Thickness(12, 0, 0, 0);

            var breaksHeader = new TextBlock
            {
                Text = "TODAY'S BREAKS",
                FontSize = 13,
                FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 71, 85, 105)),
                Margin = new Thickness(0, 0, 0, 8),
                CharacterSpacing = 50
            };
            Grid.SetRow(breaksHeader, 0);
            breaksGrid.Children.Add(breaksHeader);

            var breaksScrollViewer = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            _breakListContainer = new StackPanel { Spacing = 8 };
            breaksScrollViewer.Content = _breakListContainer;
            Grid.SetRow(breaksScrollViewer, 1);
            breaksGrid.Children.Add(breaksScrollViewer);

            Grid.SetColumn(breaksGrid, 1);
            _listContainerGrid.Children.Add(breaksGrid);

            // Detail view panel (hidden by default)
            _detailContainerGrid = new Grid { Visibility = Visibility.Collapsed };
            Grid.SetRow(_detailContainerGrid, 1);
            contentGrid.Children.Add(_detailContainerGrid);

            mainGrid.Children.Add(contentGrid);

            // --- Bottom Bar ---
            var bottomBarGrid = new Grid
            {
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 241, 245, 249)), // Slate 100
                Padding = new Thickness(24, 0, 24, 0),
                BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 226, 232, 240)),
                BorderThickness = new Thickness(0, 1, 0, 0)
            };
            Grid.SetRow(bottomBarGrid, 2);

            // Left actions stack: Pause + Break Buttons
            var leftStack = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 12,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left
            };

            _meetingButton = new Button
            {
                Content = "Meeting",
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 168, 85, 247)), // Purple
                Foreground = new SolidColorBrush(Microsoft.UI.Colors.White),
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(24, 8, 24, 8),
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                IsEnabled = false // Enabled when active task is started
            };
            _meetingButton.Click += MeetingButton_Click;
            leftStack.Children.Add(_meetingButton);

            _breakButton = new Button
            {
                Content = "Take Break",
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 59, 130, 246)), // Blue
                Foreground = new SolidColorBrush(Microsoft.UI.Colors.White),
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(24, 8, 24, 8),
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
            };
            _breakButton.Click += BreakButton_Click;
            leftStack.Children.Add(_breakButton);

            bottomBarGrid.Children.Add(leftStack);

            var logoutBtn = new Button
            {
                Content = "Logout",
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 239, 68, 68)), // Red
                Foreground = new SolidColorBrush(Microsoft.UI.Colors.White),
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(24, 8, 24, 8),
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
            };
            logoutBtn.Click += (s, e) => {
                SaveCurrentState();
                OnRequestLogout?.Invoke();
            };
            bottomBarGrid.Children.Add(logoutBtn);

            mainGrid.Children.Add(bottomBarGrid);

            this.Content = mainGrid;

            // Setup dispatcher timer to update tracker duration
            _timer = new DispatcherTimer();
            _timer.Interval = TimeSpan.FromSeconds(1);
            _timer.Tick += Timer_Tick;

            if (user != null)
            {
                UserInfoText.Text = user.Email;
                _timer.Start();
                _ = LoadUserTasksAsync();
                RenderBreakRecords();

                // Restore UI to match persisted state
                if (_isOnBreak)
                {
                    // App restarted mid-break — restore break UI
                    StatusDot.Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 245, 158, 11)); // Amber
                    StatusText.Text = "ON BREAK";
                    StatusText.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 245, 158, 11));
                    _breakButton.Content = "End Break";
                    _breakButton.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 239, 68, 68)); // Red
                }
                else if (_isOnMeeting)
                {
                    StatusDot.Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 168, 85, 247)); // Purple
                    StatusText.Text = "IN MEETING";
                    StatusText.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 168, 85, 247));
                }
                else
                {
                    StatusDot.Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 16, 185, 129));
                    StatusText.Text = "ACTIVE";
                    StatusText.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 16, 185, 129));
                }
            }
            else
            {
                UserInfoText.Text = "No active session (Not Logged In)";
                StatusDot.Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 239, 68, 68));
                StatusText.Text = "INACTIVE";
                StatusText.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 239, 68, 68));
            }

            var hWnd = WindowNative.GetWindowHandle(this);
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hWnd);
            var appWindow = AppWindow.GetFromWindowId(windowId);
            
            int width = 900;
            int height = 650;
            appWindow.Resize(new Windows.Graphics.SizeInt32(width, height));
            
            // Position at right bottom side of desktop work area
            var displayArea = DisplayArea.GetFromWindowId(windowId, DisplayAreaFallback.Primary);
            int x = displayArea.WorkArea.X + displayArea.WorkArea.Width - width;
            int y = displayArea.WorkArea.Y + displayArea.WorkArea.Height - height;
            appWindow.Move(new Windows.Graphics.PointInt32(x, y));
            
            if (appWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.IsResizable = false;
                presenter.IsMaximizable = false;
                presenter.IsMinimizable = false;
                presenter.SetBorderAndTitleBar(false, false); // Hides custom title bar
            }
        }

        private async Task LoadUserTasksAsync()
        {
            if (_currentUser == null) return;

            // 1. Immediately render cached tasks for instant UI response without waiting for network
            var cachedTasks = TimeTrackingStorageHelper.LoadCachedTasks(_currentUser.UserId);
            if (cachedTasks.Count > 0)
            {
                RenderTasksList(cachedTasks);
            }
            else
            {
                _taskListContainer.Children.Clear();
                _taskListContainer.Children.Add(new TextBlock 
                { 
                    Text = "Loading tasks...", 
                    Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 100, 116, 139)),
                    Margin = new Thickness(10) 
                });
            }

            // 2. Fetch fresh tasks from API in the background
            _ = FetchTasksFromApiAsync();
        }

        private async Task FetchTasksFromApiAsync()
        {
            if (_currentUser == null) return;

            try
            {
                var projectsResponse = await _apiService.GetUserProjectsAsync(_currentUser.UserId, _currentUser.Token);
                if (projectsResponse == null || projectsResponse.Status != 1 || projectsResponse.Data == null) return;

                var allUserTasks = new List<BoardItemDto>();
                foreach (var project in projectsResponse.Data)
                {
                    var tasksResponse = await _apiService.GetProjectTasksAsync(project.ProjectId, _currentUser.Token);
                    if (tasksResponse != null && tasksResponse.Status == 1 && tasksResponse.Data != null)
                    {
                        // Filter tasks assigned to current user
                        var userTasks = tasksResponse.Data.FindAll(t => t.AssigneeId == _currentUser.UserId);
                        allUserTasks.AddRange(userTasks);
                    }
                }

                var previousCachedTasks = TimeTrackingStorageHelper.LoadCachedTasks(_currentUser.UserId);
                foreach (var cachedTask in previousCachedTasks)
                {
                    if (_taskTimes.ContainsKey(cachedTask.ItemId) && _taskTimes[cachedTask.ItemId] > TimeSpan.Zero)
                    {
                        if (!allUserTasks.Any(t => t.ItemId == cachedTask.ItemId))
                        {
                            allUserTasks.Add(cachedTask);
                        }
                    }
                }

                // Cache the newly fetched tasks locally
                TimeTrackingStorageHelper.SaveCachedTasks(_currentUser.UserId, allUserTasks);

                // Update UI on UI thread
                this.DispatcherQueue.TryEnqueue(() =>
                {
                    if (_listContainerGrid.Visibility == Visibility.Visible)
                    {
                        RenderTasksList(allUserTasks);
                    }
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to background fetch tasks: {ex.Message}");
            }
        }

        private void RenderTasksList(List<BoardItemDto> tasks)
        {
            _taskListContainer.Children.Clear();
            _taskTimerLabels.Clear();
            _startButtons.Clear();
            _stopButtons.Clear();
            _doneButtons.Clear();
            _taskCards.Clear();

            // Group tasks by Project Name
            var groupedTasks = new Dictionary<string, List<BoardItemDto>>();
            foreach (var task in tasks)
            {
                string projName = string.IsNullOrEmpty(task.ProjectName) ? "Uncategorized" : task.ProjectName;
                if (!groupedTasks.ContainsKey(projName))
                {
                    groupedTasks[projName] = new List<BoardItemDto>();
                }
                groupedTasks[projName].Add(task);
            }

            foreach (var group in groupedTasks)
            {
                // Add a Project Header
                var projectHeader = new TextBlock
                {
                    Text = group.Key.ToUpper(),
                    FontWeight = Microsoft.UI.Text.FontWeights.ExtraBold,
                    FontSize = 10,
                    Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 99, 102, 241)), // Indigo
                    Margin = new Thickness(0, 10, 0, 4),
                    CharacterSpacing = 60
                };
                _taskListContainer.Children.Add(projectHeader);

                foreach (var task in group.Value)
                {
                    var taskCard = CreateTaskCard(task);
                    _taskListContainer.Children.Add(taskCard);
                }
            }

            // Restore active task UI state if loaded
            if (!string.IsNullOrEmpty(_activeTaskId))
            {
                if (_taskCards.TryGetValue(_activeTaskId, out var cardBorder))
                {
                    cardBorder.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 240, 253, 250)); // Active bg
                    cardBorder.BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 34, 197, 94));
                    cardBorder.BorderThickness = new Thickness(1);
                }

                _meetingButton.IsEnabled = true;
                if (_isOnMeeting)
                {
                    _meetingButton.Content = "End Meeting";
                    _meetingButton.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 239, 68, 68)); // Red
                }
                else
                {
                    _meetingButton.Content = "Meeting";
                    _meetingButton.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 168, 85, 247)); // Purple
                }
                if (!_isPaused && !_isOnBreak)
                {
                    _screenshotService.Resume();
                }
            }

            UpdateTotalSumFooter();
        }

        private UIElement CreateTaskCard(BoardItemDto task)
        {
            // Compact row border style instead of a large card
            var cardBorder = new Border
            {
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 241, 245, 249)),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(8, 8, 8, 8)
            };
            _taskCards[task.ItemId] = cardBorder;

            var mainGrid = new Grid();
            mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // text details
            mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });                  // status & arrows

            // Left: Project badge + Task Name in compact horizontal layout
            var leftStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
            
            var projBadge = new Border
            {
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 241, 245, 249)),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(5, 1, 5, 1),
                VerticalAlignment = VerticalAlignment.Center
            };
            projBadge.Child = new TextBlock
            {
                Text = task.ProjectName.ToUpper(),
                FontSize = 9,
                FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 100, 116, 139))
            };
            leftStack.Children.Add(projBadge);

            var titleText = new TextBlock
            {
                Text = task.ItemName,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                FontSize = 13,
                Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 15, 23, 42)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 280,
                VerticalAlignment = VerticalAlignment.Center
            };
            leftStack.Children.Add(titleText);

            Grid.SetColumn(leftStack, 0);
            mainGrid.Children.Add(leftStack);

            // Right: Active badge / Status / Arrow
            var rightStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
            
            bool isActive = (_activeTaskId == task.ItemId);

            if (!_taskTimes.ContainsKey(task.ItemId))
            {
                _taskTimes[task.ItemId] = TimeSpan.Zero;
            }
            var tTime = _taskTimes[task.ItemId];
            var timerLabel = new TextBlock
            {
                Text = string.Format("{0:00}:{1:00}:{2:00}", (int)tTime.TotalHours, tTime.Minutes, tTime.Seconds),
                FontSize = 11,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = isActive ? new SolidColorBrush(Windows.UI.Color.FromArgb(255, 34, 197, 94)) : new SolidColorBrush(Windows.UI.Color.FromArgb(255, 100, 116, 139)),
                VerticalAlignment = VerticalAlignment.Center
            };
            _taskTimerLabels[task.ItemId] = timerLabel;
            rightStack.Children.Add(timerLabel);

            if (isActive)
            {
                var activeBadge = new Border
                {
                    Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 220, 252, 231)), // Green 50
                    CornerRadius = new CornerRadius(3),
                    Padding = new Thickness(6, 2, 6, 2)
                };
                activeBadge.Child = new TextBlock 
                { 
                    Text = "ACTIVE", 
                    FontSize = 8, 
                    FontWeight = Microsoft.UI.Text.FontWeights.Bold, 
                    Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 34, 197, 94)) 
                };
                rightStack.Children.Add(activeBadge);
                
                cardBorder.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 240, 253, 250)); // Teal active row
                cardBorder.BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 34, 197, 94));
                cardBorder.BorderThickness = new Thickness(1);
            }

            var statusBadge = new Border
            {
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 248, 250, 252)),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(5, 2, 5, 2)
            };
            statusBadge.Child = new TextBlock
            {
                Text = task.Status.ToUpper(),
                FontSize = 9,
                Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 100, 116, 139))
            };
            rightStack.Children.Add(statusBadge);

            var arrowIcon = new FontIcon 
            { 
                Glyph = "\uE76C", 
                FontSize = 10, 
                Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 148, 163, 184)) 
            };
            rightStack.Children.Add(arrowIcon);

            Grid.SetColumn(rightStack, 1);
            mainGrid.Children.Add(rightStack);

            cardBorder.Child = mainGrid;

            // Handle selection / click -> navigate to details page
            cardBorder.Tapped += (s, e) =>
            {
                ShowTaskDetail(task);
            };

            return cardBorder;
        }

        private void ShowTaskDetail(BoardItemDto task)
        {
            _currentDetailTask = task;
            _detailContainerGrid.Children.Clear();

            // Root vertical panel for details
            var mainStack = new StackPanel { Spacing = 14, Margin = new Thickness(12, 12, 12, 12) };

            // Back button
            var backBtn = new Button
            {
                Content = new StackPanel 
                { 
                    Orientation = Orientation.Horizontal, 
                    Spacing = 8,
                    Children = 
                    {
                        new FontIcon { Glyph = "\uE72B", FontSize = 12 },
                        new TextBlock { Text = "Back to Tasks" }
                    }
                },
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0, 8, 8, 8)
            };
            backBtn.Click += (s, e) =>
            {
                _currentDetailTask = null;
                _detailContainerGrid.Visibility = Visibility.Collapsed;
                _listContainerGrid.Visibility = Visibility.Visible;
                _ = LoadUserTasksAsync(); // Refresh list to update any state changes
            };
            mainStack.Children.Add(backBtn);

            // BUTTONS ON TOP (no scroll needed to click)
            var actionsGrid = new Grid { HorizontalAlignment = HorizontalAlignment.Left };
            actionsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            actionsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            actionsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _detailStartButton = new Button
            {
                Content = "Start Task",
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 34, 197, 94)), // Green
                Foreground = new SolidColorBrush(Microsoft.UI.Colors.White),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(20, 8, 20, 8),
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 8, 0)
            };

            _detailStopButton = new Button
            {
                Content = "Stop Task",
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 239, 68, 68)), // Red
                Foreground = new SolidColorBrush(Microsoft.UI.Colors.White),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(20, 8, 20, 8),
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Margin = new Thickness(8, 0, 8, 0),
                IsEnabled = false
            };

            _detailDoneButton = new Button
            {
                Content = "Mark as Done",
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 99, 102, 241)), // Indigo
                Foreground = new SolidColorBrush(Microsoft.UI.Colors.White),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(20, 8, 20, 8),
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Margin = new Thickness(8, 0, 0, 0)
            };

            Grid.SetColumn(_detailStartButton, 0);
            Grid.SetColumn(_detailStopButton, 1);
            Grid.SetColumn(_detailDoneButton, 2);
            actionsGrid.Children.Add(_detailStartButton);
            actionsGrid.Children.Add(_detailStopButton);
            actionsGrid.Children.Add(_detailDoneButton);
            mainStack.Children.Add(actionsGrid);

            // Timer display
            var timerStack = new StackPanel { Spacing = 2, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 6) };
            timerStack.Children.Add(new TextBlock 
            { 
                Text = "TIME ELAPSED ON THIS TASK", 
                FontSize = 10, 
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, 
                Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 148, 163, 184))
            });

            if (!_taskTimes.ContainsKey(task.ItemId))
            {
                _taskTimes[task.ItemId] = TimeSpan.Zero;
            }
            var tTime = _taskTimes[task.ItemId];

            _detailTimerLabel = new TextBlock
            {
                Text = string.Format("{0:00}:{1:00}:{2:00}", (int)tTime.TotalHours, tTime.Minutes, tTime.Seconds),
                FontSize = 32, // slightly smaller to fit beautifully at top
                FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 15, 23, 42))
            };
            timerStack.Children.Add(_detailTimerLabel);
            mainStack.Children.Add(timerStack);

            // Project Badge & Status Badge Row
            var badgesStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 2) };
            
            var projectBadge = new Border
            {
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 238, 242, 255)), // Indigo 50
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(8, 4, 8, 4)
            };
            projectBadge.Child = new TextBlock 
            { 
                Text = task.ProjectName.ToUpper(), 
                FontSize = 10, 
                FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 79, 70, 229)) 
            };
            badgesStack.Children.Add(projectBadge);

            var statusBadge = new Border
            {
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 241, 245, 249)),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(8, 4, 8, 4)
            };
            var statusText = new TextBlock
            {
                Text = task.Status.ToUpper(),
                FontSize = 10,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 71, 85, 105))
            };
            statusBadge.Child = statusText;
            badgesStack.Children.Add(statusBadge);
            mainStack.Children.Add(badgesStack);

            // Task Name
            var titleText = new TextBlock
            {
                Text = task.ItemName,
                FontSize = 20,
                FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 15, 23, 42)),
                TextWrapping = TextWrapping.Wrap
            };
            mainStack.Children.Add(titleText);

            // Description Section (Scrollable description only)
            if (!string.IsNullOrEmpty(task.TaskDescription))
            {
                var descScrollViewer = new ScrollViewer
                {
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    MaxHeight = 220, // keeps description block bounded and scrollable
                    Margin = new Thickness(0, 4, 0, 0)
                };

                var descBorder = new Border
                {
                    Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 255, 255)),
                    BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 241, 245, 249)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(16)
                };

                descBorder.Child = new TextBlock
                {
                    Text = task.TaskDescription,
                    FontSize = 14,
                    Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 71, 85, 105)),
                    TextWrapping = TextWrapping.Wrap
                };

                descScrollViewer.Content = descBorder;
                mainStack.Children.Add(descScrollViewer);
            }

            // Set button and label states based on active task and status
            bool isCurrentActive = (_activeTaskId == task.ItemId);
            bool isDone = task.Status.Equals("Done", StringComparison.OrdinalIgnoreCase);

            if (isDone)
            {
                _detailStartButton.IsEnabled = false;
                _detailStopButton.IsEnabled = false;
                _detailDoneButton.IsEnabled = false;
                _detailTimerLabel.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 21, 128, 61)); // Success Green
            }
            else if (isCurrentActive)
            {
                _detailStartButton.IsEnabled = false;
                _detailStopButton.IsEnabled = true;
                _detailDoneButton.IsEnabled = false;
                _detailTimerLabel.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 34, 197, 94)); // Active Green
            }
            else
            {
                _detailStartButton.IsEnabled = true;
                _detailStopButton.IsEnabled = false;
                _detailDoneButton.IsEnabled = true;
                _detailTimerLabel.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 71, 85, 105)); // Neutral
            }

            _detailStartButton.Click += (s, e) =>
            {
                if (_isOnBreak) return;

                // Stop any other active tasks
                if (_activeTaskId != null && _activeTaskId != task.ItemId)
                {
                    StopTask(_activeTaskId);
                }

                _activeTaskId = task.ItemId;
                _isPaused = false;
                _screenshotService.Resume();

                _detailStartButton.IsEnabled = false;
                _detailStopButton.IsEnabled = true;
                _detailDoneButton.IsEnabled = false;
                _detailTimerLabel.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 34, 197, 94));

                if (_isOnMeeting)
                {
                    _meetingButton.Content = "End Meeting";
                    _meetingButton.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 239, 68, 68)); // Red
                }
                else
                {
                    _meetingButton.Content = "Meeting";
                    _meetingButton.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 168, 85, 247)); // Purple
                }
                _meetingButton.IsEnabled = true;
                SaveCurrentState();
            };

            _detailStopButton.Click += (s, e) =>
            {
                StopTask(task.ItemId);
                _detailStartButton.IsEnabled = true;
                _detailStopButton.IsEnabled = false;
                _detailDoneButton.IsEnabled = true;
                _detailTimerLabel.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 71, 85, 105));
            };

            _detailDoneButton.Click += async (s, e) =>
            {
                if (_currentUser == null) return;
                _detailDoneButton.IsEnabled = false;
                
                // Get project statuses to find the "Done" status ID
                var statusesResponse = await _apiService.GetProjectStatusesAsync(task.ProjectId, _currentUser.Token);
                string? doneStatusId = null;

                if (statusesResponse != null && statusesResponse.Status == 1 && statusesResponse.Data != null)
                {
                    var doneStatus = statusesResponse.Data.Find(s => s.StatusName.Equals("Done", StringComparison.OrdinalIgnoreCase) ||
                                                                     s.StatusName.Equals("Completed", StringComparison.OrdinalIgnoreCase) ||
                                                                     s.StatusName.Contains("Done", StringComparison.OrdinalIgnoreCase));
                    if (doneStatus != null) doneStatusId = doneStatus.StatusId;
                    else if (statusesResponse.Data.Count > 0) doneStatusId = statusesResponse.Data[statusesResponse.Data.Count - 1].StatusId;
                }

                if (string.IsNullOrEmpty(doneStatusId))
                {
                    ShowSimpleDialog("Status Update Failed", "Could not find a 'Done' status column in the project.");
                    _detailDoneButton.IsEnabled = true;
                    return;
                }

                var updateDto = new UpdateBoardItemStatusDto
                {
                    ItemId = task.ItemId,
                    ProjectId = task.ProjectId,
                    StatusId = doneStatusId
                };

                bool success = await _apiService.UpdateTaskStatusAsync(updateDto, _currentUser.Token);
                if (success)
                {
                    task.Status = "Done";
                    statusText.Text = "DONE";
                    statusBadge.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 220, 252, 231));
                    statusText.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 21, 128, 61));
                    
                    _detailStartButton.IsEnabled = false;
                    _detailStopButton.IsEnabled = false;
                    _detailDoneButton.IsEnabled = false;
                    _detailTimerLabel.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 21, 128, 61));

                    if (_activeTaskId == task.ItemId)
                    {
                        _activeTaskId = null;
                        _isPaused = true;
                        _isOnMeeting = false;
                        _screenshotService.Pause();
                        _meetingButton.IsEnabled = false;
                        _meetingButton.Content = "Meeting";
                        _meetingButton.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 168, 85, 247));
                        SaveCurrentState();
                    }
                }
                else
                {
                    ShowSimpleDialog("Status Update Failed", "Failed to update status on the server.");
                    _detailDoneButton.IsEnabled = true;
                }
            };

            // Wrap whole page stack in a ScrollViewer just in case (e.g. extremely small devices),
            // but keeps description separately bounded for maximum visibility of top actions.
            var detailScrollViewer = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            detailScrollViewer.Content = mainStack;
            _detailContainerGrid.Children.Add(detailScrollViewer);

            // Toggle visibility
            _listContainerGrid.Visibility = Visibility.Collapsed;
            _detailContainerGrid.Visibility = Visibility.Visible;
        }

        private void StopTask(string taskId)
        {
            if (_activeTaskId == taskId)
            {
                _activeTaskId = null;
                _isPaused = true;
                _isOnMeeting = false;
                _screenshotService.Pause();
                _meetingButton.IsEnabled = false;
                _meetingButton.Content = "Meeting";
                _meetingButton.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 168, 85, 247));
                SaveCurrentState();
            }

            if (_startButtons.TryGetValue(taskId, out var startBtn)) startBtn.IsEnabled = true;
            if (_stopButtons.TryGetValue(taskId, out var stopBtn)) stopBtn.IsEnabled = false;
            if (_doneButtons.TryGetValue(taskId, out var doneBtn)) doneBtn.IsEnabled = true;

            if (_taskCards.TryGetValue(taskId, out var card))
            {
                card.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 255, 255));
                card.BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 241, 245, 249));
                card.BorderThickness = new Thickness(0, 0, 0, 1);
            }
            if (_taskTimerLabels.TryGetValue(taskId, out var label))
            {
                label.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 71, 85, 105));
            }

            // Sync with detail page buttons if the detail page is currently open for the stopped task
            if (_currentDetailTask != null && _currentDetailTask.ItemId == taskId)
            {
                if (_detailStartButton != null) _detailStartButton.IsEnabled = true;
                if (_detailStopButton != null) _detailStopButton.IsEnabled = false;
                if (_detailDoneButton != null) _detailDoneButton.IsEnabled = true;
                if (_detailTimerLabel != null) _detailTimerLabel.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 71, 85, 105));
            }
        }

        private async void BreakButton_Click(object sender, RoutedEventArgs e)
        {
            if (!_isOnBreak)
            {
                // Start Break
                _isOnBreak = true;
                _breakStartTime = DateTime.Now;

                // Stop screenshot captures
                _screenshotService.Pause();

                // Update Status Bar info
                StatusDot.Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 245, 158, 11)); // Amber
                StatusText.Text = "ON BREAK";
                StatusText.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 245, 158, 11));

                _breakButton.Content = "End Break";
                _breakButton.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 239, 68, 68)); // Red

                // Save state
                SaveCurrentState();
            }
            else
            {
                // End Break -> Prompt for reason
                string? reason = await PromptForBreakReasonAsync();
                
                // Record the break if reason is provided or default to Unspecified
                DateTime endTime = DateTime.Now;
                DateTime startTime = _breakStartTime ?? endTime.AddSeconds(-1);
                TimeSpan duration = endTime - startTime;

                if (reason == "Internal Meeting")
                {
                    _totalWorkedTime = _totalWorkedTime.Add(duration);
                    // Add it to the active task if any is running
                    if (_activeTaskId != null && _taskTimes.ContainsKey(_activeTaskId))
                    {
                        _taskTimes[_activeTaskId] = _taskTimes[_activeTaskId].Add(duration);
                    }
                }
                else
                {
                    var record = new BreakRecord
                    {
                        StartTime = startTime,
                        EndTime = endTime,
                        Duration = duration,
                        Reason = reason ?? "Unspecified Break"
                    };
                    _breakRecords.Add(record);
                    _totalBreakTime = _totalBreakTime.Add(duration);
                }

                _isOnBreak = false;
                _breakStartTime = null;

                // Restore active status
                StatusDot.Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 16, 185, 129)); // Green
                StatusText.Text = "ACTIVE";
                StatusText.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 16, 185, 129));

                _breakButton.Content = "Take Break";
                _breakButton.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 59, 130, 246)); // Blue

                // Resume screenshot if task is active and not paused
                if (!_isPaused && !string.IsNullOrEmpty(_activeTaskId))
                {
                    _screenshotService.Resume();
                }

                // Render lists & Save State
                RenderBreakRecords();
                SaveCurrentState();
            }
        }

        private async Task<string?> PromptForBreakReasonAsync()
        {
            var comboBox = new ComboBox
            {
                Width = 300,
                Margin = new Thickness(0, 10, 0, 0),
                SelectedIndex = 0
            };
            comboBox.Items.Add("Tea");
            comboBox.Items.Add("Lunch");
            comboBox.Items.Add("Out");
            comboBox.Items.Add("Short Break");
            comboBox.Items.Add("Internal Meeting");
            comboBox.Items.Add("Other");

            var textBox = new TextBox
            {
                PlaceholderText = "Please enter reason...",
                Width = 300,
                Margin = new Thickness(0, 10, 0, 0),
                Visibility = Visibility.Collapsed
            };

            comboBox.SelectionChanged += (s, e) =>
            {
                if (comboBox.SelectedItem?.ToString() == "Other")
                    textBox.Visibility = Visibility.Visible;
                else
                    textBox.Visibility = Visibility.Collapsed;
            };

            var stack = new StackPanel { Spacing = 8 };
            stack.Children.Add(new TextBlock { Text = "What was the break for?", FontSize = 13 });
            stack.Children.Add(comboBox);
            stack.Children.Add(textBox);

            ContentDialog dialog = new ContentDialog
            {
                Title = "Break Comment",
                Content = stack,
                PrimaryButtonText = "Submit",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = this.Content.XamlRoot
            };

            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
            {
                string reason = comboBox.SelectedItem?.ToString() ?? "Unspecified Break";
                if (reason == "Other")
                {
                    return string.IsNullOrWhiteSpace(textBox.Text) ? "Unspecified Break" : textBox.Text.Trim();
                }
                return reason;
            }
            return "Unspecified Break";
        }

        private void RenderBreakRecords()
        {
            _breakListContainer.Children.Clear();

            if (_breakRecords.Count == 0)
            {
                _breakListContainer.Children.Add(new TextBlock 
                { 
                    Text = "No breaks taken today.", 
                    Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 148, 163, 184)), // Slate 400
                    FontSize = 12,
                    Margin = new Thickness(4)
                });
                return;
            }

            // Render from latest to oldest
            for (int i = _breakRecords.Count - 1; i >= 0; i--)
            {
                var record = _breakRecords[i];
                var card = new Border
                {
                    Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 255, 255)),
                    BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 241, 245, 249)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(12, 10, 12, 10)
                };

                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var leftStack = new StackPanel { Spacing = 2 };
                var timeRangeText = new TextBlock
                {
                    Text = $"{record.StartTime:HH:mm} – {record.EndTime:HH:mm}",
                    FontSize = 12,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 71, 85, 105))
                };
                leftStack.Children.Add(timeRangeText);

                var reasonText = new TextBlock
                {
                    Text = record.Reason,
                    FontSize = 11,
                    Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 148, 163, 184)),
                    TextWrapping = TextWrapping.Wrap
                };
                leftStack.Children.Add(reasonText);
                Grid.SetColumn(leftStack, 0);
                grid.Children.Add(leftStack);

                var durationText = new TextBlock
                {
                    Text = string.Format("{0}m {1}s", (int)record.Duration.TotalMinutes, record.Duration.Seconds),
                    FontSize = 11,
                    FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                    Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 245, 158, 11)), // Amber
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(durationText, 1);
                grid.Children.Add(durationText);

                card.Child = grid;
                _breakListContainer.Children.Add(card);
            }
        }

        private void MeetingButton_Click(object sender, RoutedEventArgs e)
        {
            if (_activeTaskId == null) return; // shouldn't be clickable, but just in case

            _isOnMeeting = !_isOnMeeting;

            if (_isOnMeeting)
            {
                _meetingButton.Content = "End Meeting";
                _meetingButton.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 239, 68, 68)); // Red
                StatusDot.Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 168, 85, 247)); // Purple
                StatusText.Text = "IN MEETING";
                StatusText.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 168, 85, 247));
            }
            else
            {
                _meetingButton.Content = "Meeting";
                _meetingButton.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 168, 85, 247)); // Purple
                StatusDot.Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 16, 185, 129)); // Green
                StatusText.Text = "ACTIVE";
                StatusText.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 16, 185, 129));
            }

            SaveCurrentState();
        }

        private void Timer_Tick(object? sender, object e)
        {
            _tickCount++;

            // Periodically fetch fresh tasks from API in the background (every 60 seconds)
            if (_tickCount % 60 == 0)
            {
                _ = FetchTasksFromApiAsync();
            }

            // FIX BUG 6: Use TickCount64 to avoid 24.9-day wraparound
            long idleMs = Environment.TickCount64 - GetLastInputTime64();
            bool isUserInactive = idleMs >= InactivityThresholdMs && !_isOnMeeting;

            if (_isOnBreak)
            {
                // STATE: ON BREAK — running break duration is calculated dynamically for display only.
                // _totalBreakTime is NOT modified here; it's updated once when break ends.
            }
            else if (!_isPaused && _activeTaskId != null && isUserInactive)
            {
                // STATE: USER INACTIVE while task is RUNNING
                // FIX BUG 2: Only count inactivity as break time when a task is actively running.
                _totalBreakTime = _totalBreakTime.Add(TimeSpan.FromSeconds(1));
                
                // FIX BUG 5: Pause screenshots during inactivity
                if (!_wasUserInactive)
                {
                    _wasUserInactive = true;
                    _screenshotService.Pause();
                }

                // Dim active task visual to indicate idle state
                if (_taskTimerLabels.TryGetValue(_activeTaskId, out var label))
                {
                    label.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 148, 163, 184)); // Dim slate
                }
                if (_currentDetailTask != null && _currentDetailTask.ItemId == _activeTaskId && _detailTimerLabel != null)
                {
                    _detailTimerLabel.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 148, 163, 184)); // Dim slate
                }
            }
            else
            {
                // FIX BUG 5: Resume screenshots when user returns from inactivity (only if task is running)
                if (_wasUserInactive && !_isPaused && !_isOnBreak && _activeTaskId != null)
                {
                    _wasUserInactive = false;
                    _screenshotService.Resume();
                }
                else if (_wasUserInactive)
                {
                    _wasUserInactive = false; // Reset flag even if no task is active
                }

                // STATE: RUNNING — increment worked and task time
                if (!_isPaused && _activeTaskId != null)
                {
                    _totalWorkedTime = _totalWorkedTime.Add(TimeSpan.FromSeconds(1));

                    if (_taskTimes.TryGetValue(_activeTaskId, out var currentTaskTime))
                    {
                        var updatedTime = currentTaskTime.Add(TimeSpan.FromSeconds(1));
                        _taskTimes[_activeTaskId] = updatedTime;

                        // Update local lists
                        if (_taskTimerLabels.TryGetValue(_activeTaskId, out var label))
                        {
                            label.Text = string.Format("{0:00}:{1:00}:{2:00}", 
                                (int)updatedTime.TotalHours, 
                                updatedTime.Minutes, 
                                updatedTime.Seconds);
                            label.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 34, 197, 94)); // Active green
                        }

                        // Update detail page view
                        if (_currentDetailTask != null && _currentDetailTask.ItemId == _activeTaskId && _detailTimerLabel != null)
                        {
                            _detailTimerLabel.Text = string.Format("{0:00}:{1:00}:{2:00}", 
                                (int)updatedTime.TotalHours, 
                                updatedTime.Minutes, 
                                updatedTime.Seconds);
                            _detailTimerLabel.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 34, 197, 94)); // Active green
                        }
                    }
                }
            }

            // Update stats text UI
            _workedTimeText.Text = string.Format("{0:00}:{1:00}:{2:00}", 
                (int)_totalWorkedTime.TotalHours, 
                _totalWorkedTime.Minutes, 
                _totalWorkedTime.Seconds);

            // Display break time = base total + live running break duration (if currently on break)
            var displayBreakTime = _totalBreakTime;
            if (_isOnBreak && _breakStartTime.HasValue)
            {
                displayBreakTime = displayBreakTime.Add(DateTime.Now - _breakStartTime.Value);
            }

            _breakTimeText.Text = string.Format("{0:00}:{1:00}:{2:00}", 
                (int)displayBreakTime.TotalHours, 
                displayBreakTime.Minutes, 
                displayBreakTime.Seconds);
            UpdateTotalSumFooter();

            // FIX BUG 4: Save state reliably every 10 ticks using tick counter
            if (_tickCount % 10 == 0)
            {
                SaveCurrentState();
            }
        }

        private void UpdateTotalSumFooter()
        {
            TimeSpan totalSum = TimeSpan.Zero;
            foreach (var tTime in _taskTimes.Values)
            {
                totalSum = totalSum.Add(tTime);
            }

            _totalSumText.Text = string.Format("Total Task Time: {0} hrs {1} mins {2} secs", 
                (int)totalSum.TotalHours, 
                totalSum.Minutes, 
                totalSum.Seconds);
        }

        public void SaveCurrentState()
        {
            if (_currentUser != null)
            {
                // FIX BUG 1: Save the base _totalBreakTime only.
                // Do NOT add the running break's elapsed time here — that caused inflation
                // on every periodic save. The running break is reconstructed on load
                // from IsOnBreak + BreakStartTime.
                var state = new TimeTrackingState
                {
                    TotalWorkedTime = _totalWorkedTime,
                    TotalBreakTime = _totalBreakTime,
                    TaskTimes = new Dictionary<string, TimeSpan>(_taskTimes),
                    BreakRecords = new List<BreakRecord>(_breakRecords),
                    ActiveTaskId = _activeTaskId,
                    IsOnBreak = _isOnBreak,
                    BreakStartTime = _breakStartTime,
                    IsPaused = _isPaused,
                    IsOnMeeting = _isOnMeeting
                };
                TimeTrackingStorageHelper.SaveState(_currentUser.UserId, state);
            }
        }

        private async void ShowSimpleDialog(string title, string content)
        {
            try
            {
                ContentDialog dialog = new ContentDialog
                {
                    Title = title,
                    Content = content,
                    CloseButtonText = "OK",
                    XamlRoot = this.Content.XamlRoot
                };
                await dialog.ShowAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to show dialog: {ex}");
            }
        }

        private void HideButton_Click(object sender, RoutedEventArgs e)
        {
            this.AppWindow.Hide();
        }
    }
}
