using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace AlTajerPro;

/// <summary>A short, code-built branded splash screen.</summary>
public sealed class SplashWindow : Window
{
    private static readonly TimeSpan TotalDisplayTime = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan FadeOutTime = TimeSpan.FromMilliseconds(500);
    private readonly ScaleTransform _progressScale;
    private bool _hasBeenShown;

    public SplashWindow()
    {
        Title = "AL-TAJER PRO | التاجر برو";
        Width = 510;
        Height = 300;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = new FontFamily("Cairo, Segoe UI, Tahoma");
        Opacity = 1;

        var card = new Border
        {
            CornerRadius = new CornerRadius(22),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.FromArgb(55, 255, 255, 255)),
            Background = new LinearGradientBrush(
                Color.FromRgb(16, 35, 57),
                Color.FromRgb(10, 25, 43),
                90),
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = Color.FromRgb(4, 13, 24),
                BlurRadius = 32,
                ShadowDepth = 8,
                Opacity = 0.42
            },
            Padding = new Thickness(36, 28, 36, 27)
        };

        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(18) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(11) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(22) });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(7) });

        var brandRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            FlowDirection = FlowDirection.LeftToRight
        };

        var logo = new Border
        {
            Width = 72,
            Height = 72,
            CornerRadius = new CornerRadius(20),
            Background = new LinearGradientBrush(
                Color.FromRgb(42, 177, 174),
                Color.FromRgb(30, 119, 158),
                45),
            Child = new Grid
            {
                Children =
                {
                    new Ellipse
                    {
                        Width = 52,
                        Height = 52,
                        Stroke = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)),
                        StrokeThickness = 1.2,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    },
                    new TextBlock
                    {
                        Text = "ت",
                        FontSize = 37,
                        FontWeight = FontWeights.Bold,
                        Foreground = Brushes.White,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, -3, 0, 0),
                        FlowDirection = FlowDirection.RightToLeft
                    }
                }
            }
        };
        brandRow.Children.Add(logo);

        var brandName = new StackPanel
        {
            Margin = new Thickness(18, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            FlowDirection = FlowDirection.RightToLeft
        };
        brandName.Children.Add(new TextBlock
        {
            Text = "AL-TAJER PRO | التاجر برو",
            FlowDirection = FlowDirection.RightToLeft,
            TextAlignment = TextAlignment.Right,
            FontSize = 23,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
            TextWrapping = TextWrapping.NoWrap
        });
        brandName.Children.Add(new TextBlock
        {
            Text = "نظام متكامل لإدارة أعمالك التجارية",
            TextAlignment = TextAlignment.Right,
            FontSize = 13,
            Foreground = new SolidColorBrush(Color.FromRgb(166, 190, 205)),
            Margin = new Thickness(0, 6, 0, 0)
        });
        brandRow.Children.Add(brandName);
        layout.Children.Add(brandRow);
        Grid.SetRow(brandRow, 0);

        var divider = new Border
        {
            Height = 1,
            Background = new SolidColorBrush(Color.FromArgb(35, 213, 235, 242)),
            VerticalAlignment = VerticalAlignment.Center
        };
        layout.Children.Add(divider);
        Grid.SetRow(divider, 1);

        var status = new TextBlock
        {
            Text = "جاري تجهيز متجرك...",
            FontSize = 15,
            Foreground = new SolidColorBrush(Color.FromRgb(223, 235, 241)),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        layout.Children.Add(status);
        Grid.SetRow(status, 2);

        var hint = new TextBlock
        {
            Text = "لحظات ونبدأ",
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.FromRgb(126, 158, 176)),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        layout.Children.Add(hint);
        Grid.SetRow(hint, 4);

        var progressTrack = new Border
        {
            Height = 7,
            CornerRadius = new CornerRadius(4),
            Background = new SolidColorBrush(Color.FromRgb(37, 58, 76)),
            ClipToBounds = true
        };
        var progressFill = new Border
        {
            CornerRadius = new CornerRadius(4),
            Background = new LinearGradientBrush(
                Color.FromRgb(49, 210, 185),
                Color.FromRgb(54, 157, 216),
                0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            RenderTransformOrigin = new Point(0, 0.5)
        };
        _progressScale = new ScaleTransform(0, 1);
        progressFill.RenderTransform = _progressScale;
        progressTrack.Child = progressFill;
        layout.Children.Add(progressTrack);
        Grid.SetRow(progressTrack, 6);

        card.Child = layout;
        Content = card;
    }

    /// <summary>
    /// Shows the splash immediately without blocking the UI thread, keeps it visible
    /// for approximately five seconds in total, then fades out and closes it.
    /// </summary>
    public async Task ShowForFiveSecondsAsync()
    {
        if (_hasBeenShown)
            throw new InvalidOperationException("This splash window has already been shown.");

        _hasBeenShown = true;
        Show();

        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        _progressScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation
        {
            From = 0,
            To = 1,
            Duration = new Duration(TotalDisplayTime),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.HoldEnd
        });

        var visibleBeforeFade = TotalDisplayTime - FadeOutTime;
        if (visibleBeforeFade > TimeSpan.Zero)
            await Task.Delay(visibleBeforeFade);

        var fade = new DoubleAnimation
        {
            From = Opacity,
            To = 0,
            Duration = new Duration(FadeOutTime),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn },
            FillBehavior = FillBehavior.HoldEnd
        };
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fade.Completed += (_, _) => completion.TrySetResult();
        BeginAnimation(OpacityProperty, fade);
        await completion.Task;
        Close();

        // Account for minor dispatcher/timer scheduling differences while never blocking the UI thread.
        var remaining = TotalDisplayTime - elapsed.Elapsed;
        if (remaining > TimeSpan.Zero)
            await Task.Delay(remaining);
    }
}
