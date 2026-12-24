using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AlTajerPro.Models;

namespace AlTajerPro.Views;

public sealed class CustomerEditorWindow : Window
{
    private readonly TextBox _name = new();
    private readonly TextBox _phone = new();
    private readonly TextBox _address = new();
    private readonly TextBox _openingBalance = new();
    private readonly StackPanel _panel = new();

    public Customer? ResultCustomer { get; private set; }

    public CustomerEditorWindow()
    {
        Title = "إضافة عميل";
        Width = 520;
        Height = 430;
        MinWidth = 450;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        FlowDirection = FlowDirection.RightToLeft;
        Background = new SolidColorBrush(Color.FromRgb(246, 248, 251));

        foreach (var box in new[] { _name, _phone, _address, _openingBalance })
        {
            box.MinHeight = 36;
            box.Padding = new Thickness(8, 5, 8, 5);
            box.VerticalContentAlignment = VerticalAlignment.Center;
        }
        _address.AcceptsReturn = true;
        _address.Height = 62;
        _address.TextWrapping = TextWrapping.Wrap;
        _openingBalance.Text = "0";
        _openingBalance.FlowDirection = FlowDirection.LeftToRight;

        _panel.Margin = new Thickness(22);
        _panel.Children.Add(new TextBlock { Text = "بيانات العميل", FontSize = 20, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(26, 107, 138)), Margin = new Thickness(0, 0, 0, 12) });
        Add("اسم العميل *", _name);
        Add("رقم الهاتف", _phone);
        Add("العنوان", _address);
        Add("الرصيد الافتتاحي (الموجب مدين والسالب دائن)", _openingBalance);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 14, 0, 0) };
        var save = new Button { Content = "حفظ العميل", MinWidth = 120, Padding = new Thickness(14, 7, 14, 7), IsDefault = true };
        save.Click += (_, _) => Save();
        var cancel = new Button { Content = "إلغاء", MinWidth = 90, Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(8, 0, 0, 0), IsCancel = true };
        buttons.Children.Add(save);
        buttons.Children.Add(cancel);
        _panel.Children.Add(buttons);
        Content = _panel;
    }

    private void Add(string label, Control control)
    {
        var row = new StackPanel { Margin = new Thickness(0, 4, 0, 4) };
        row.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 0, 0, 3), FontWeight = FontWeights.SemiBold });
        row.Children.Add(control);
        _panel.Children.Add(row);
    }

    private void Save()
    {
        if (string.IsNullOrWhiteSpace(_name.Text))
        {
            MessageBox.Show(this, "يرجى إدخال اسم العميل.", "التحقق من البيانات", MessageBoxButton.OK, MessageBoxImage.Warning);
            _name.Focus();
            return;
        }
        var balanceText = NormalizeDigits(_openingBalance.Text.Trim());
        if (!decimal.TryParse(balanceText, NumberStyles.Number, CultureInfo.CurrentCulture, out var balance) &&
            !decimal.TryParse(balanceText, NumberStyles.Number, CultureInfo.InvariantCulture, out balance))
        {
            MessageBox.Show(this, "أدخل رصيداً افتتاحياً رقمياً صحيحاً.", "التحقق من البيانات", MessageBoxButton.OK, MessageBoxImage.Warning);
            _openingBalance.Focus();
            _openingBalance.SelectAll();
            return;
        }
        ResultCustomer = new Customer
        {
            Name = _name.Text.Trim(),
            Phone = string.IsNullOrWhiteSpace(_phone.Text) ? null : _phone.Text.Trim(),
            Address = string.IsNullOrWhiteSpace(_address.Text) ? null : _address.Text.Trim(),
            Balance = balance,
            CreatedAt = DateTime.Now
        };
        DialogResult = true;
    }

    private static string NormalizeDigits(string value)
    {
        var chars = value.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (chars[i] is >= '٠' and <= '٩') chars[i] = (char)('0' + chars[i] - '٠');
            else if (chars[i] is >= '۰' and <= '۹') chars[i] = (char)('0' + chars[i] - '۰');
            else if (chars[i] == '٫') chars[i] = '.';
            else if (chars[i] == '٬') chars[i] = ',';
        }
        return new string(chars);
    }
}
