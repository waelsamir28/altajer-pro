using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AlTajerPro.Services;

namespace AlTajerPro;

public sealed class ActivationWindow : Window
{
    private readonly LicensingService _licensing;
    private readonly TextBox _keyBox;
    private readonly TextBlock _message;

    public ActivationWindow(LicensingService licensing)
    {
        _licensing = licensing;
        Title = "تفعيل التاجر برو";
        Width = 520;
        Height = 370;
        MinWidth = 460;
        MinHeight = 340;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = FlowDirection.RightToLeft;
        Background = new SolidColorBrush(Color.FromRgb(244, 246, 248));
        FontFamily = new FontFamily("Cairo, Segoe UI, Tahoma");

        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(new TextBlock
        {
            Text = "تفعيل البرنامج",
            FontSize = 22,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(26, 107, 138)),
            Margin = new Thickness(0, 0, 0, 4)
        });
        root.Children.Add(new TextBlock
        {
            Text = "انسخ كود الجهاز وأرسله إلى الدعم الفني للحصول على مفتاح التفعيل.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brushes.DimGray,
            Margin = new Thickness(0, 0, 0, 14)
        });

        var codeRow = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 14) };
        var copyButton = new Button { Content = "نسخ الكود", Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 8, 0) };
        copyButton.Click += (_, _) =>
        {
            Clipboard.SetText(_licensing.GetMachineCode());
            _message.Text = "تم نسخ كود الجهاز.";
        };
        DockPanel.SetDock(copyButton, Dock.Right);
        codeRow.Children.Add(copyButton);
        codeRow.Children.Add(new TextBox
        {
            Text = _licensing.GetMachineCode(),
            IsReadOnly = true,
            FlowDirection = FlowDirection.LeftToRight,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 18,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new Thickness(8)
        });
        root.Children.Add(codeRow);

        root.Children.Add(new TextBlock { Text = "كود التفعيل", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        _keyBox = new TextBox
        {
            FlowDirection = FlowDirection.LeftToRight,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 13,
            MinHeight = 38,
            Padding = new Thickness(8),
            MaxLength = 80
        };
        root.Children.Add(_keyBox);

        var actionRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 15, 0, 4) };
        var activateButton = new Button
        {
            Content = "تفعيل البرنامج الآن",
            Padding = new Thickness(14, 7, 14, 7),
            Background = new SolidColorBrush(Color.FromRgb(26, 107, 138)),
            Foreground = Brushes.White
        };
        activateButton.Click += Activate_Click;
        var supportButton = new Button { Content = "واتساب الدعم الفني", Padding = new Thickness(14, 7, 14, 7) };
        supportButton.Click += (_, _) => OpenSupport();
        var cancelButton = new Button { Content = "إغلاق", Padding = new Thickness(14, 7, 14, 7) };
        cancelButton.Click += (_, _) => DialogResult = false;
        actionRow.Children.Add(activateButton);
        actionRow.Children.Add(supportButton);
        actionRow.Children.Add(cancelButton);
        root.Children.Add(actionRow);

        _message = new TextBlock
        {
            Text = "الدعم الفني: 01222355769",
            Foreground = Brushes.DimGray,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 0)
        };
        root.Children.Add(_message);
        Content = root;
    }

    private void Activate_Click(object? sender, RoutedEventArgs e)
    {
        if (_licensing.TryActivate(_keyBox.Text, out var error))
        {
            MessageBox.Show("تم تفعيل البرنامج بنجاح.", "التاجر برو", MessageBoxButton.OK, MessageBoxImage.Information);
            DialogResult = true;
        }
        else
        {
            _message.Text = error;
            _message.Foreground = Brushes.Firebrick;
        }
    }

    private static void OpenSupport()
    {
        try
        {
            Process.Start(new ProcessStartInfo("https://wa.me/201222355769") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show($"تعذر فتح واتساب: {ex.Message}", "التاجر برو", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
