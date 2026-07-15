using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Windowing;
using WinRT.Interop;
using DTG360.Services;
using DTG360.Models;

namespace DTG360.Views
{
    public sealed class LogoutWindow : Window
    {
        private readonly ApiService _apiService;
        private readonly UserProfile _user;
        public event Action? OnLogout;
        private readonly TextBlock UserInfoText;

        public LogoutWindow(UserProfile user, ApiService apiService)
        {
            _user = user;
            _apiService = apiService;

            this.Title = "Session Details";

            // Grid Layout
            var mainGrid = new Grid();
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Header Grid
            var headerGrid = new Grid { Height = 80 };
            headerGrid.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 17, 24, 39)); // #FF111827

            var headerStack = new StackPanel 
            { 
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center, 
                HorizontalAlignment = HorizontalAlignment.Center,
                Spacing = 10 
            };
            
            var logoImage = new Image 
            { 
                Source = new BitmapImage(new Uri("ms-appx:///Assets/Logo.png")), 
                Height = 30, 
                Stretch = Stretch.Uniform 
            };
            
            var headerText = new TextBlock 
            { 
                Text = "Active Session", 
                Foreground = new SolidColorBrush(Microsoft.UI.Colors.White), 
                FontSize = 16, 
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold 
            };
            
            headerStack.Children.Add(logoImage);
            headerStack.Children.Add(headerText);

            // Close / Hide Button on Top Right of Header
            var closeButton = new Button
            {
                Content = new FontIcon { Glyph = "\uE8BB", FontSize = 10, Foreground = new SolidColorBrush(Microsoft.UI.Colors.White) },
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                BorderThickness = new Thickness(0),
                Width = 28,
                Height = 28,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 5, 5, 0),
                Padding = new Thickness(0)
            };
            closeButton.Click += (s, e) => this.Close();
            
            headerGrid.Children.Add(closeButton);
            headerGrid.Children.Add(headerStack);

            // Body StackPanel
            var bodyStack = new StackPanel 
            { 
                Padding = new Thickness(20), 
                Spacing = 15, 
                Background = new SolidColorBrush(Microsoft.UI.Colors.White),
                RequestedTheme = ElementTheme.Light
            };
            Grid.SetRow(bodyStack, 1);

            var infoStack = new StackPanel { Spacing = 3 };
            var labelText = new TextBlock { Text = "Currently Logged In As", FontSize = 11, Opacity = 0.6 };
            UserInfoText = new TextBlock 
            { 
                Text = user.Email, 
                FontSize = 15, 
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, 
                TextWrapping = TextWrapping.Wrap 
            };
            infoStack.Children.Add(labelText);
            infoStack.Children.Add(UserInfoText);

            var logoutButton = new Button 
            { 
                Content = "Logout", 
                HorizontalAlignment = HorizontalAlignment.Stretch, 
                Height = 40, 
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0, 120, 212)), // #FF0078D4
                Foreground = new SolidColorBrush(Microsoft.UI.Colors.White),
                CornerRadius = new CornerRadius(4)
            };
            logoutButton.Click += LogoutButton_Click;

            bodyStack.Children.Add(infoStack);
            bodyStack.Children.Add(logoutButton);

            mainGrid.Children.Add(headerGrid);
            mainGrid.Children.Add(bodyStack);

            this.Content = mainGrid;

            var hWnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hWnd);
            var appWindow = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(windowId);
            
            int width = 450;
            int height = 300;
            appWindow.Resize(new Windows.Graphics.SizeInt32(width, height));
            
            // Position centered inside the 900x600 tracker window area (at bottom right)
            var displayArea = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(windowId, Microsoft.UI.Windowing.DisplayAreaFallback.Primary);
            int x = displayArea.WorkArea.X + displayArea.WorkArea.Width - 900 + (900 - width) / 2;
            int y = displayArea.WorkArea.Y + displayArea.WorkArea.Height - 600 + (600 - height) / 2;
            appWindow.Move(new Windows.Graphics.PointInt32(x, y));
            
            if (appWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
            {
                presenter.IsResizable = false;
                presenter.IsMaximizable = false;
                presenter.IsMinimizable = false;
                presenter.SetBorderAndTitleBar(false, false); // Hides the title bar and border entirely, making it non-draggable
            }
        }

        private async void LogoutButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await _apiService.UpdateSessionStatusAsync(
                    _user.UserId,
                    _user.UserName ?? "",
                    _user.Email,
                    _user.Token,
                    false
                );
                OnLogout?.Invoke();
                this.Close();
            }
            catch
            {
                OnLogout?.Invoke();
                this.Close();
            }
        }
    }
}

